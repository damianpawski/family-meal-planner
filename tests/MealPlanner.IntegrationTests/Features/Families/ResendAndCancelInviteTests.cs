using System.Net;
using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace MealPlanner.IntegrationTests.Features.Families;

// The tests share one database, so each makes a family of its own. Opening a link is task 10's,
// so "the link stops working" is shown as what that task will look for: an open invite with
// the token's hash.
public sealed class ResendAndCancelInviteTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingSender _sender = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_02_only_the_owner_can_invite_resend_or_cancel()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var leo = await postgres.AddMemberAsync(carlos.FamilyId, "Leo");
        var open = await postgres.AddInviteAsync(carlos.FamilyId, "ava@example.com", _clock.GetUtcNow().AddDays(7));
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, leo.Email, leo.Password);

        using var invite = await browser.Client.PostAsJsonAsync("/api/invites", new { email = "diego@example.com" }, Cancellation);
        using var resend = await browser.Client.PostAsync($"/api/invites/{open.Id}/resend", content: null, Cancellation);
        using var cancel = await browser.Client.DeleteAsync($"/api/invites/{open.Id}", Cancellation);

        Assert.Equal(
            [HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden],
            [invite.StatusCode, resend.StatusCode, cancel.StatusCode]);
        // Nothing was made, sent or changed.
        AssertUnchanged(open, Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId)));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ACC_02_a_cancelled_invite_link_stops_working()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);
        await InviteAsync(browser, "ava@example.com");
        var token = RecordingSender.TokenIn(Assert.Single(_sender.Sent));
        var invite = Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.NotNull(await OpenInviteForAsync(carlos.FamilyId, token));

        using var response = await browser.Client.DeleteAsync($"/api/invites/{invite.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await OpenInviteForAsync(carlos.FamilyId, token));
        Assert.Equal(_clock.GetUtcNow(), Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId)).CancelledAt);
        var family = await browser.Client.GetFromJsonAsync<FamilyResponse>("/api/family", Cancellation);
        Assert.Empty(family!.Invites);
    }

    [Fact]
    public async Task ACC_02_a_resent_invite_gets_a_new_link_and_the_old_one_stops()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);
        await InviteAsync(browser, "Ava@Example.com");
        var oldToken = RecordingSender.TokenIn(Assert.Single(_sender.Sent));
        var invite = Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        _clock.Advance(TimeSpan.FromDays(3));

        using var response = await browser.Client.PostAsync($"/api/invites/{invite.Id}/resend", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(2, _sender.Sent.Count);
        var email = _sender.Sent[1];
        var newToken = RecordingSender.TokenIn(email);
        Assert.NotEqual(oldToken, newToken);
        Assert.Equal(("Ava@Example.com", "Carlos invited you to join Rivera"), (email.To, email.Subject));
        // The same invite, with the new token and 7 days from the resend.
        var resent = Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Equal(invite.Id, resent.Id);
        Assert.Equal(_clock.GetUtcNow().AddDays(7), resent.ExpiresAt);
        Assert.Null(await OpenInviteForAsync(carlos.FamilyId, oldToken));
        Assert.Equal(invite.Id, (await OpenInviteForAsync(carlos.FamilyId, newToken))!.Id);
        var family = await browser.Client.GetFromJsonAsync<FamilyResponse>("/api/family", Cancellation);
        Assert.Equal(new InviteSummary(invite.Id, "Ava@Example.com", _clock.GetUtcNow().AddDays(7)), Assert.Single(family!.Invites));
    }

    [Fact]
    public async Task ACC_21_a_failed_resend_is_reported_and_resending_again_works()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);
        await InviteAsync(browser, "ava@example.com");
        var invite = Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        var oldToken = RecordingSender.TokenIn(Assert.Single(_sender.Sent));
        _sender.Failure = new IOException("The mail server hung up.");

        using var failed = await browser.Client.PostAsync($"/api/invites/{invite.Id}/resend", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        var problem = await failed.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("The invite was saved, but its email couldn't be sent. Use Resend to try again", problem!.Title);
        // The invite has a new token that nobody was sent, so the old link is dead already.
        Assert.Null(await OpenInviteForAsync(carlos.FamilyId, oldToken));

        _sender.Failure = null;
        using var again = await browser.Client.PostAsync($"/api/invites/{invite.Id}/resend", content: null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        var token = RecordingSender.TokenIn(_sender.Sent[^1]);
        Assert.Equal(invite.Id, (await OpenInviteForAsync(carlos.FamilyId, token))!.Id);
    }

    [Fact]
    public async Task DOM_10_another_familys_invite_id_gets_404()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var diego = await postgres.CreateMemberAsync(name: "Diego");
        var theirs = await postgres.AddInviteAsync(diego.FamilyId, "ava@example.com", _clock.GetUtcNow().AddDays(7));
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var resend = await browser.Client.PostAsync($"/api/invites/{theirs.Id}/resend", content: null, Cancellation);
        using var cancel = await browser.Client.DeleteAsync($"/api/invites/{theirs.Id}", Cancellation);

        await AssertNotOpenAsync(resend);
        await AssertNotOpenAsync(cancel);
        AssertUnchanged(theirs, Assert.Single(await postgres.ReadInvitesAsync(diego.FamilyId)));
        Assert.Empty(_sender.Sent);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("used")]
    [InlineData("cancelled")]
    public async Task ACC_21_resending_or_cancelling_an_invite_that_is_not_open_gets_404(string state)
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        var now = _clock.GetUtcNow();
        var invite = await postgres.AddInviteAsync(
            carlos.FamilyId,
            "ava@example.com",
            expiresAt: state == "expired" ? now : now.AddDays(7),
            usedAt: state == "used" ? now : null,
            cancelledAt: state == "cancelled" ? now : null);
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var resend = await browser.Client.PostAsync($"/api/invites/{invite.Id}/resend", content: null, Cancellation);
        using var cancel = await browser.Client.DeleteAsync($"/api/invites/{invite.Id}", Cancellation);

        await AssertNotOpenAsync(resend);
        await AssertNotOpenAsync(cancel);
        AssertUnchanged(invite, Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId)));
        Assert.Empty(_sender.Sent);
    }

    private ServerFactory Server() => new(
        _clock,
        new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString },
        services => services.AddSingleton<IEmailSender>(_sender));

    private static async Task InviteAsync(Browser browser, string email)
    {
        using var response = await browser.Client.PostAsJsonAsync("/api/invites", new { email }, Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // What accepting an invite will look for: an open invite with the hash of the token it was given.
    private async Task<Invite?> OpenInviteForAsync(Guid familyId, Secret token)
    {
        var hash = Invites.Hash(token);
        await using var db = postgres.CreateDbContext();
        db.UseFamily(familyId);
        return await db.Set<Invite>()
            .Where(Invites.IsOpen(_clock.GetUtcNow()))
            .SingleOrDefaultAsync(invite => invite.TokenHash == hash, Cancellation);
    }

    // What the three endpoints may change of an invite: its token, its expiry and whether it ended.
    private static void AssertUnchanged(Invite expected, Invite stored)
    {
        Assert.Equal(expected.TokenHash, stored.TokenHash);
        Assert.Equal(expected.ExpiresAt, stored.ExpiresAt);
        Assert.Equal(expected.UsedAt, stored.UsedAt);
        Assert.Equal(expected.CancelledAt, stored.CancelledAt);
    }

    private static async Task AssertNotOpenAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("There is no open invite with that id", (await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation))!.Title);
    }
}
