using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace MealPlanner.Data;

// The one way a family's data is written (ADR 5).
public partial class MealPlannerDbContext
{
    // The family's counter value of the write in progress.
    private long? _writeCounter;

    /// <summary>
    /// Runs <paramref name="work"/> as one write of the current family: in one transaction,
    /// behind the family's lock, with every record it changes stamped with one new counter
    /// value. <paramref name="work"/> reads what it needs itself, so that it sees the family
    /// as it is once the lock is held.
    /// </summary>
    public Task WriteAsync(Func<Task> work, CancellationToken cancellationToken) =>
        InTransactionAsync(
            async () =>
            {
                _writeCounter = await LockFamilyAndCountAsync(cancellationToken);
                await work();
            },
            cancellationToken);

    /// <summary>The first write of a new family, which has no row to lock yet.</summary>
    public Task CreateFamilyAsync(Family family, Func<Task> work, CancellationToken cancellationToken)
    {
        UseFamily(family.Id);
        return InTransactionAsync(
            async () =>
            {
                // Nobody else can see the row before the commit.
                _writeCounter = family.ChangeCounter = 1;
                Add(family);
                await SaveChangesAsync(cancellationToken);
                await work();
            },
            cancellationToken);
    }

    // The other overloads of SaveChanges and SaveChangesAsync end up in these two.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampFamilyRows();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampFamilyRows();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task InTransactionAsync(Func<Task> write, CancellationToken cancellationToken)
    {
        if (ChangeTracker.Entries().Any())
        {
            // What was read before the lock may be out of date, and a change still pending
            // would be saved as part of this write.
            throw new InvalidOperationException("A write starts with a context that tracks nothing.");
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await write();
            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            _writeCounter = null;
            // After a failure too, so a later write can't save what this one left behind.
            ChangeTracker.Clear();
        }
    }

    private async Task<long> LockFamilyAndCountAsync(CancellationToken cancellationToken)
    {
        var familyId = CurrentFamilyId;

        // The lock comes first in every write, so two writes can't wait for each other's rows
        // in opposite orders, and counter values are committed in the order they are given.
        var counters = await Database
            .SqlQuery<long>($"SELECT change_counter AS \"Value\" FROM family WHERE id = {familyId} FOR UPDATE")
            .ToListAsync(cancellationToken);
        var next = counters.Single() + 1;
        await Database.ExecuteSqlAsync($"UPDATE family SET change_counter = {next} WHERE id = {familyId}", cancellationToken);
        return next;
    }

    private void StampFamilyRows()
    {
        // A copy of the entries, because stamping a deletion adds one.
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
        {
            Guid? familyId = entry.Entity switch
            {
                IFamilyRow row => row.FamilyId,
                Family family => family.Id,
                // Accounts and Identity's tables belong to no family.
                _ => null,
            };
            if (familyId is null)
            {
                continue;
            }

            // Otherwise the row would carry no counter value and no phone would ever pull it.
            var counter = _writeCounter ?? throw new InvalidOperationException(
                $"A family's rows are saved only by {nameof(WriteAsync)} or {nameof(CreateFamilyAsync)}.");
            if (familyId != CurrentFamilyId)
            {
                throw new InvalidOperationException("A write can't change another family's rows.");
            }

            Stamp(entry, counter);
        }
    }

    private void Stamp(EntityEntry entry, long counter)
    {
        if (entry.State == EntityState.Deleted)
        {
            // Only a record leaves a tombstone. A deleted family takes its tombstones with
            // it, and nothing needs to hear that a tombstone itself was purged.
            if (entry.Entity is IFamilyRecord deleted)
            {
                Add(TombstoneFor(deleted, counter));
            }
        }
        else if (entry.Entity is IStampedRecord changed)
        {
            changed.Counter = counter;
            // Always set, so a value that came in with a request never survives (SEC-06).
            changed.UpdatedBy = _personId;
        }
    }

    // The kind is the name the sync protocol uses, such as "person" (sync contract §2).
    private static Tombstone TombstoneFor(IFamilyRecord record, long counter) => new()
    {
        FamilyId = record.FamilyId,
        Entity = JsonNamingPolicy.CamelCase.ConvertName(record.GetType().Name),
        Id = record.Id,
        Counter = counter,
    };
}
