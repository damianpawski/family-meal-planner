using System.Net;
using MealPlanner.Server.Email;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace MealPlanner.IntegrationTests.Features.Families;

// What inviting an address does, case by case (ACC-02, ACC-21). The tests share one database,
// so each makes a family of its own.
public sealed class InvitedAddressTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingSender _sender = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_02_inviting_a_person_already_in_the_family_is_refused()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var maria = await postgres.AddMemberAsync(carlos.FamilyId, "Maria");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        // In capitals, which makes no difference to an address.
        using var response = await InviteAsync(browser, maria.Email.ToUpperInvariant());
        using var theOwnersOwn = await InviteAsync(browser, carlos.Email);

        await AssertRefusedAsync(response, "Maria is already in your family");
        await AssertRefusedAsync(theOwnersOwn, "Carlos is already in your family");
        Assert.Empty(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ACC_21_inviting_an_address_with_an_open_invite_is_refused_and_points_to_resend()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);
        using var first = await InviteAsync(browser, "ava@example.com");

        using var again = await InviteAsync(browser, "AVA@example.com");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        await AssertRefusedAsync(again, "That address has an invite already. Use Resend to send it again");
        Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Single(_sender.Sent);
    }

    [Fact]
    public async Task ACC_21_an_address_whose_invite_expired_or_was_cancelled_can_be_invited_again()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var now = _clock.GetUtcNow();
        await postgres.AddInviteAsync(carlos.FamilyId, "expired@example.com", now);
        await postgres.AddInviteAsync(carlos.FamilyId, "cancelled@example.com", now.AddDays(7), cancelledAt: now);
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var expired = await InviteAsync(browser, "expired@example.com");
        using var cancelled = await InviteAsync(browser, "cancelled@example.com");

        Assert.Equal(HttpStatusCode.NoContent, expired.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Equal(2, _sender.Sent.Count);
    }

    [Fact]
    public async Task ACC_02_inviting_an_address_with_an_account_elsewhere_gets_the_same_answer_as_a_new_address()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var inAnotherFamily = await postgres.CreateMemberAsync(name: "Diego");
        var withNoFamily = TestAccounts.New($"ava.{Guid.NewGuid():N}@example.com", TestAccounts.Password);
        await using (var db = postgres.CreateDbContext())
        {
            db.Add(withNoFamily);
            await db.SaveChangesAsync(Cancellation);
        }

        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        var answers = new List<(HttpStatusCode Status, string Body)>();
        foreach (var address in new[] { $"new.{Guid.NewGuid():N}@example.com", inAnotherFamily.Email, withNoFamily.Email! })
        {
            using var response = await InviteAsync(browser, address);
            answers.Add((response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation)));
        }

        Assert.Equal([answers[0], answers[0], answers[0]], answers);
        Assert.Equal(HttpStatusCode.NoContent, answers[0].Status);
        Assert.Equal(3, _sender.Sent.Count);
    }

    [Fact]
    public async Task ACC_21_two_invites_for_one_address_at_once_make_one_invite()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        // Two sessions of the owner, because one browser keeps its cookies in a plain dictionary.
        using var one = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);
        using var other = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        var responses = await Task.WhenAll(InviteAsync(one, "ava@example.com"), InviteAsync(other, "ava@example.com"));
        using var first = responses[0];
        using var second = responses[1];

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
            new[] { first.StatusCode, second.StatusCode }.Order());
        Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Single(_sender.Sent);
    }

    private ServerFactory Server() => new(
        _clock,
        new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString },
        services => services.AddSingleton<IEmailSender>(_sender));

    private static Task<HttpResponseMessage> InviteAsync(Browser browser, string email) =>
        browser.Client.PostAsJsonAsync("/api/invites", new { email }, Cancellation);

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string reason)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(reason, (await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation))!.Title);
    }
}
