using MealPlanner.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MealPlanner.IntegrationTests.Data;

// The tests share one database, so each makes its own families and addresses.
public sealed class FamilyTablesTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DOM_01_database_refuses_a_second_person_for_one_account()
    {
        Person maria = null!;
        await CreateFamilyAsync((db, family) => maria = AddPerson(db, family));

        await AssertUniqueViolationAsync("ix_person_account_id", () => CreateFamilyAsync((db, second) =>
            db.Add(new Person { FamilyId = second.Id, AccountId = maria.AccountId, DisplayName = "Maria" })));
    }

    [Fact]
    public async Task DOM_01_database_refuses_a_second_account_with_the_same_email_in_any_letter_case()
    {
        await using var db = postgres.CreateDbContext();
        var email = $"maria+{Guid.NewGuid():N}@example.com";
        db.Add(NewAccount(email));
        await db.SaveChangesAsync(Cancellation);

        db.Add(NewAccount(email.ToUpperInvariant()));

        await AssertUniqueViolationAsync("ix_account_normalized_email", () => db.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task DOM_02_database_refuses_a_second_owner_in_one_family()
    {
        // Allowed: one owner, any number of others, and an owner in every other family.
        var rivera = await CreateFamilyAsync((db, family) =>
        {
            AddPerson(db, family, isOwner: true);
            AddPerson(db, family);
            AddPerson(db, family);
        });
        await CreateFamilyAsync((db, family) => AddPerson(db, family, isOwner: true));

        await AssertUniqueViolationAsync("ix_person_family_id", () =>
            WriteAsync(rivera, db => AddPerson(db, rivera, isOwner: true)));
    }

    [Fact]
    public async Task Removing_a_person_neither_fails_nor_changes_the_family_of_rows_that_name_them()
    {
        Person diego = null!;
        Person maria = null!;
        Invite invite = null!;
        var family = await CreateFamilyAsync((db, family) =>
        {
            diego = AddPerson(db, family);
            maria = AddPerson(db, family);
            invite = AddInvite(db, family);
            invite.InvitedBy = diego.Id;
        });
        // A write by Diego, so the records it changes name them.
        await using (var db = postgres.CreateDbContext())
        {
            db.UseFamily(family.Id, diego.Id);
            await db.WriteAsync(
                async () =>
                {
                    (await db.Set<Family>().SingleAsync(Cancellation)).Name = "Rivera-Cruz";
                    (await db.Set<Person>().SingleAsync(p => p.Id == maria.Id, Cancellation)).DisplayName = "Mum";
                    (await db.Set<Invite>().SingleAsync(Cancellation)).CancelledAt = DateTimeOffset.UtcNow;
                },
                Cancellation);
        }

        await WriteAsync(family, db => db.Remove(diego));

        await using var stored = postgres.CreateDbContext();
        stored.UseFamily(family.Id);
        var storedFamily = await stored.Set<Family>().SingleAsync(Cancellation);
        var storedMaria = await stored.Set<Person>().SingleAsync(Cancellation);
        var storedInvite = await stored.Set<Invite>().SingleAsync(Cancellation);
        Assert.Equal(diego.Id, storedFamily.UpdatedBy);
        Assert.Equal((family.Id, diego.Id), (storedMaria.FamilyId, storedMaria.UpdatedBy));
        Assert.Equal(
            (family.Id, diego.Id, diego.Id),
            (storedInvite.FamilyId, storedInvite.InvitedBy, storedInvite.UpdatedBy));
    }

    [Fact]
    public async Task Deleting_a_family_removes_its_people_invites_and_tombstones_only()
    {
        void Fill(MealPlannerDbContext db, Family family)
        {
            AddPerson(db, family, isOwner: true);
            AddInvite(db, family);
            db.Add(new Tombstone { FamilyId = family.Id, Entity = "person", Id = Guid.CreateVersion7(), Counter = 1 });
        }

        var deleted = await CreateFamilyAsync(Fill);
        var kept = await CreateFamilyAsync(Fill);

        // A plain DELETE, so the database's cascades do the work, not EF Core's tracking.
        await using var db = postgres.CreateDbContext();
        await db.Set<Family>().IgnoreQueryFilters().Where(f => f.Id == deleted.Id).ExecuteDeleteAsync(Cancellation);

        Assert.Equal((0, 0, 0), await CountRowsAsync(db, deleted));
        Assert.Equal((1, 1, 1), await CountRowsAsync(db, kept));
    }

    private static async Task<(int People, int Invites, int Tombstones)> CountRowsAsync(MealPlannerDbContext db, Family family) =>
        (await db.Set<Person>().IgnoreQueryFilters().CountAsync(p => p.FamilyId == family.Id, Cancellation),
         await db.Set<Invite>().IgnoreQueryFilters().CountAsync(i => i.FamilyId == family.Id, Cancellation),
         await db.Set<Tombstone>().IgnoreQueryFilters().CountAsync(t => t.FamilyId == family.Id, Cancellation));

    private static async Task AssertUniqueViolationAsync(string index, Func<Task> save)
    {
        var failure = await Assert.ThrowsAsync<DbUpdateException>(save);
        var refusal = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal((PostgresErrorCodes.UniqueViolation, index), (refusal.SqlState, refusal.ConstraintName));
    }

    private async Task<Family> CreateFamilyAsync(Action<MealPlannerDbContext, Family> add)
    {
        await using var db = postgres.CreateDbContext();
        var family = new Family { Name = "Rivera", TimeZone = "Europe/Warsaw" };
        await db.CreateFamilyAsync(
            family,
            () =>
            {
                add(db, family);
                return Task.CompletedTask;
            },
            Cancellation);
        return family;
    }

    private async Task WriteAsync(Family family, Action<MealPlannerDbContext> change)
    {
        await using var db = postgres.CreateDbContext();
        db.UseFamily(family.Id);
        await db.WriteAsync(
            () =>
            {
                change(db);
                return Task.CompletedTask;
            },
            Cancellation);
    }

    private static Person AddPerson(MealPlannerDbContext db, Family family, bool isOwner = false)
    {
        var account = db.Add(NewAccount($"rivera+{Guid.NewGuid():N}@example.com")).Entity;
        var person = new Person { FamilyId = family.Id, AccountId = account.Id, DisplayName = "Maria", IsOwner = isOwner };
        return db.Add(person).Entity;
    }

    private static Invite AddInvite(MealPlannerDbContext db, Family family) =>
        db.Add(new Invite
        {
            FamilyId = family.Id,
            Email = "diego@example.com",
            TokenHash = Guid.NewGuid().ToByteArray(),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
        }).Entity;

    // Normalised as Identity's UserManager does it. The user name is random, so that when
    // two accounts clash it can only be over the address.
    private static Account NewAccount(string email)
    {
        var normalizer = new UpperInvariantLookupNormalizer();
        var userName = Guid.NewGuid().ToString("N");
        return new Account
        {
            UserName = userName,
            NormalizedUserName = normalizer.NormalizeName(userName),
            Email = email,
            NormalizedEmail = normalizer.NormalizeEmail(email),
            TermsVersion = "test",
            TermsAcceptedAt = DateTimeOffset.UtcNow,
        };
    }
}
