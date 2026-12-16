using MealPlanner.Contracts;
using Microsoft.Extensions.Time.Testing;

namespace MealPlanner.IntegrationTests.Features.Families;

// The tests share one database, so each makes a family of its own.
public sealed class GetFamilyTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_50_the_family_lists_its_people_in_the_order_they_joined_with_the_owner_marked()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var maria = await postgres.AddMemberAsync(carlos.FamilyId, "Maria");
        var leo = await postgres.AddMemberAsync(carlos.FamilyId, "Leo");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        var family = await FamilyAsync(browser);

        Assert.Equal(
            [
                new PersonSummary(carlos.PersonId, "Carlos", IsOwner: true),
                new PersonSummary(maria.PersonId, "Maria", IsOwner: false),
                new PersonSummary(leo.PersonId, "Leo", IsOwner: false),
            ],
            family.People);
    }

    [Fact]
    public async Task ACC_50_the_family_lists_open_invites_and_not_used_cancelled_or_expired_ones()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var now = _clock.GetUtcNow();
        var ava = await postgres.AddInviteAsync(carlos.FamilyId, "ava@example.com", now.AddDays(7));
        var diego = await postgres.AddInviteAsync(carlos.FamilyId, "diego@example.com", now.AddSeconds(1));
        await postgres.AddInviteAsync(carlos.FamilyId, "used@example.com", now.AddDays(7), usedAt: now.AddDays(-1));
        await postgres.AddInviteAsync(carlos.FamilyId, "cancelled@example.com", now.AddDays(7), cancelledAt: now.AddDays(-1));
        await postgres.AddInviteAsync(carlos.FamilyId, "expired@example.com", now);
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        var family = await FamilyAsync(browser);

        Assert.Equal(
            [
                new InviteSummary(ava.Id, "ava@example.com", now.AddDays(7)),
                new InviteSummary(diego.Id, "diego@example.com", now.AddSeconds(1)),
            ],
            family.Invites);
        // The moment an invite expires it leaves the list.
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal([ava.Id], (await FamilyAsync(browser)).Invites.Select(invite => invite.Id));
    }

    [Fact]
    public async Task ACC_01_a_person_who_is_not_the_owner_can_read_the_family()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var leo = await postgres.AddMemberAsync(carlos.FamilyId, "Leo");
        await postgres.AddInviteAsync(carlos.FamilyId, "ava@example.com", _clock.GetUtcNow().AddDays(7));
        await using var server = Server();
        using var asOwner = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);
        using var asLeo = await Browser.SignedInAsync(server, leo.Email, leo.Password);

        var seenByLeo = await FamilyAsync(asLeo);
        var seenByOwner = await FamilyAsync(asOwner);

        Assert.Equal(2, seenByLeo.People.Count);
        Assert.Single(seenByLeo.Invites);
        Assert.Equal(seenByOwner.People, seenByLeo.People);
        Assert.Equal(seenByOwner.Invites, seenByLeo.Invites);
    }

    [Fact]
    public async Task DOM_10_the_family_lists_none_of_another_familys_people_or_invites()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var other = await postgres.CreateMemberAsync(name: "Diego");
        await postgres.AddInviteAsync(other.FamilyId, "ava@example.com", _clock.GetUtcNow().AddDays(7));
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        var family = await FamilyAsync(browser);

        Assert.Equal([carlos.PersonId], family.People.Select(person => person.Id));
        Assert.Empty(family.Invites);
    }

    private ServerFactory Server() => new(
        _clock, new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString });

    private static async Task<FamilyResponse> FamilyAsync(Browser browser) =>
        (await browser.Client.GetFromJsonAsync<FamilyResponse>("/api/family", Cancellation))!;
}
