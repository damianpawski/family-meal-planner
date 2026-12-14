using MealPlanner.Data;
using MealPlanner.Server.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MealPlanner.IntegrationTests.Domain;

// The tests share one database, so each makes its own family.
public sealed class InvitesTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_21_invite_is_valid_for_7_days_and_not_longer()
    {
        var family = await CreateFamilyAsync();

        var issued = await IssueAsync(family);

        var invite = Assert.Single(await ReadInvitesAsync(family));
        Assert.Equal(_clock.GetUtcNow().AddDays(7), invite.ExpiresAt);
        Assert.Equal(Invites.Hash(issued.Token!.Value), invite.TokenHash);
        Assert.Equal(43, issued.Token.Value.Value!.Length);
        Assert.True(invite.IsOwnerInvite);
    }

    [Fact]
    public async Task LIM_12_eleventh_open_invite_is_refused()
    {
        var family = await CreateFamilyAsync();
        for (var i = 0; i < 10; i++)
        {
            Assert.Null((await IssueAsync(family)).Refusal);
        }

        _clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1));
        var eleventh = await IssueAsync(family);

        Assert.Equal(new IssuedInvite(null, InviteRefusal.TooManyOpenInvites), eleventh);
        Assert.Equal(10, (await ReadInvitesAsync(family)).Count);
    }

    [Fact]
    public async Task LIM_12_expired_used_and_cancelled_invites_are_not_open()
    {
        var family = await CreateFamilyAsync();
        for (var i = 0; i < 10; i++)
        {
            await IssueAsync(family);
        }

        await WriteAsync(family, async db =>
        {
            var invites = await db.Set<Invite>().ToListAsync(Cancellation);
            invites[0].UsedAt = _clock.GetUtcNow();
            invites[1].CancelledAt = _clock.GetUtcNow();
        });
        Assert.Null((await IssueAsync(family)).Refusal);
        Assert.Null((await IssueAsync(family)).Refusal);
        Assert.Equal(InviteRefusal.TooManyOpenInvites, (await IssueAsync(family)).Refusal);

        // The moment they expire, they stop counting.
        _clock.Advance(TimeSpan.FromDays(7));

        Assert.Null((await IssueAsync(family)).Refusal);
    }

    [Fact]
    public async Task LIM_11_a_family_of_12_gets_no_more_invites()
    {
        var family = await CreateFamilyAsync();
        await AddPeopleAsync(family, 11);
        // Open invites don't count as people: all ten are issued.
        for (var i = 0; i < 10; i++)
        {
            Assert.Null((await IssueAsync(family)).Refusal);
        }

        await AddPeopleAsync(family, 1);

        // With both limits reached, the one that cancelling can't lift is the reason.
        Assert.Equal(InviteRefusal.FamilyIsFull, (await IssueAsync(family)).Refusal);
    }

    private async Task<Guid> CreateFamilyAsync()
    {
        await using var db = postgres.CreateDbContext();
        var family = new Family { Name = "Rivera", TimeZone = "Europe/Warsaw" };
        await db.CreateFamilyAsync(family, () => Task.CompletedTask, Cancellation);
        return family.Id;
    }

    private async Task<IssuedInvite> IssueAsync(Guid family)
    {
        IssuedInvite issued = default;
        await WriteAsync(family, async db => issued = await new Invites(_clock)
            .IssueAsync(db, family, "diego@example.com", invitedBy: null, Cancellation));
        return issued;
    }

    private Task AddPeopleAsync(Guid family, int count) => WriteAsync(family, db =>
    {
        for (var i = 0; i < count; i++)
        {
            var account = TestAccounts.New($"person.{Guid.NewGuid():N}@example.com");
            db.Add(account);
            db.Add(new Person { FamilyId = family, AccountId = account.Id, DisplayName = "Diego" });
        }

        return Task.CompletedTask;
    });

    private async Task WriteAsync(Guid family, Func<MealPlannerDbContext, Task> work)
    {
        await using var db = postgres.CreateDbContext();
        db.UseFamily(family);
        await db.WriteAsync(() => work(db), Cancellation);
    }

    private async Task<List<Invite>> ReadInvitesAsync(Guid family)
    {
        await using var db = postgres.CreateDbContext();
        db.UseFamily(family);
        return await db.Set<Invite>().ToListAsync(Cancellation);
    }
}
