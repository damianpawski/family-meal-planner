using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MealPlanner.Data;

/// <summary>
/// The app's tables. Identity's user context, not its role context, because there are no
/// roles: the owner is a flag on <see cref="Person"/>. Not sealed, so the integration tests
/// can add stand-ins for tables that later milestones bring.
/// </summary>
public partial class MealPlannerDbContext(DbContextOptions<MealPlannerDbContext> options)
    : IdentityUserContext<Account, Guid>(options)
{
    private static readonly MethodInfo FilterRows =
        typeof(MealPlannerDbContext).GetMethod(nameof(FilterByFamily), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private Guid? _familyId;
    private Guid? _personId;

    // Throws rather than matching nothing or everything, so a query that runs before anyone
    // said which family it is for can't pass unnoticed (ADR 6).
    private Guid CurrentFamilyId =>
        _familyId ?? throw new InvalidOperationException($"No family is set. Call {nameof(UseFamily)} first.");

    /// <summary>
    /// Says which family this context works for: the one of the signed-in person, or the one a
    /// <c>mealplanner</c> command names. It can't be changed afterwards.
    /// </summary>
    /// <param name="familyId">The family.</param>
    /// <param name="personId">Who is signed in, to record who wrote; empty for the system.</param>
    public void UseFamily(Guid familyId, Guid? personId = null)
    {
        if (_familyId is not null)
        {
            throw new InvalidOperationException("This context already has a family.");
        }

        _familyId = familyId;
        _personId = personId;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Identity names its tables itself, which the snake_case convention leaves alone. The
        // account goes first: the foreign keys of the other three take its table name for
        // their own names at the moment they are renamed.
        builder.Entity<Account>().ToTable("account");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("account_claim");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("account_login");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("account_token");

        builder.ApplyConfigurationsFromAssembly(typeof(MealPlannerDbContext).Assembly);

        // Found from the model, so a new family table is filtered without being listed here.
        var familyTables = builder.Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .Where(type => type.IsAssignableTo(typeof(IFamilyRow)))
            .ToList();
        foreach (var table in familyTables)
        {
            FilterRows.MakeGenericMethod(table).Invoke(this, [builder]);
        }

        // A record's counter changes on every write of it, so it is the concurrency token too
        // and no version column is needed (architecture §2).
        var stampedTables = builder.Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .Where(type => type.IsAssignableTo(typeof(IStampedRecord)))
            .ToList();
        foreach (var table in stampedTables)
        {
            builder.Entity(table).Property(nameof(IStampedRecord.Counter)).IsConcurrencyToken();
        }

        builder.Entity<Family>().HasQueryFilter(family => family.Id == CurrentFamilyId);
        // Only the write path moves the counter, with its own statement. A family saved with
        // an old value in memory must not put it back.
        builder.Entity<Family>().Property(family => family.ChangeCounter).Metadata
            .SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
    }

    private void FilterByFamily<TRow>(ModelBuilder builder)
        where TRow : class, IFamilyRow
    {
        builder.Entity<TRow>().HasQueryFilter(row => row.FamilyId == CurrentFamilyId);
        // Puts the family into the WHERE of every update and delete. The primary key is the
        // id alone, so a record built by hand with another family's id would otherwise be
        // saved over that family's row.
        builder.Entity<TRow>().Property(row => row.FamilyId).IsConcurrencyToken();
    }
}
