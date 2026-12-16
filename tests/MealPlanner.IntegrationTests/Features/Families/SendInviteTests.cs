using System.Net;
using MealPlanner.Contracts;
using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MealPlanner.IntegrationTests.Features.Families;

// The tests share one database, so each makes a family of its own.
public sealed class SendInviteTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingSender _sender = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_20_the_owner_inviting_an_address_stores_an_invite_and_emails_its_link()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var response = await InviteAsync(browser, "Ava@Example.com");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var invite = Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Equal("Ava@Example.com", invite.Email);
        Assert.False(invite.IsOwnerInvite);
        // Who sent it comes from the session (SEC-06), and the write path stamps the row.
        Assert.Equal(carlos.PersonId, invite.InvitedBy);
        Assert.Equal(carlos.PersonId, invite.UpdatedBy);
        Assert.Equal(_clock.GetUtcNow().AddDays(7), invite.ExpiresAt);
        var email = Assert.Single(_sender.Sent);
        Assert.Equal("Ava@Example.com", email.To);
        Assert.Equal("Carlos invited you to join Rivera", email.Subject);
        Assert.Equal(Invites.Hash(RecordingSender.TokenIn(email)), invite.TokenHash);
        var family = await browser.Client.GetFromJsonAsync<FamilyResponse>("/api/family", Cancellation);
        Assert.Equal(invite.Id, Assert.Single(family!.Invites).Id);
    }

    [Fact]
    public async Task LIM_12_the_eleventh_open_invite_is_refused_with_the_limit_in_the_message()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        for (var i = 0; i < 10; i++)
        {
            await postgres.AddInviteAsync(carlos.FamilyId, $"person{i}@example.com", _clock.GetUtcNow().AddDays(7));
        }

        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var response = await InviteAsync(browser, "ava@example.com");

        await AssertRefusedAsync(response, "There are 10 open invites. Cancel one to invite someone else");
        Assert.Equal(10, (await postgres.ReadInvitesAsync(carlos.FamilyId)).Count);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task LIM_11_a_family_of_12_people_cannot_invite_anyone_more()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        for (var i = 0; i < 11; i++)
        {
            await postgres.AddMemberAsync(carlos.FamilyId, "Leo");
        }

        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var response = await InviteAsync(browser, "ava@example.com");

        await AssertRefusedAsync(response, "A family has up to 12 people, and yours has that many");
        Assert.Empty(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task LIM_17_an_email_over_254_characters_is_refused_naming_the_field()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var response = await InviteAsync(browser, new string('a', 243) + "@example.com");

        await AssertInvalidAsync(response, "Email: up to 254 characters");
        Assert.Empty(await postgres.ReadInvitesAsync(carlos.FamilyId));
    }

    [Fact]
    public async Task SEC_01_a_text_that_is_not_an_email_address_is_refused_naming_the_field()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var response = await InviteAsync(browser, "ava");

        await AssertInvalidAsync(response, "Email: isn't an email address");
        Assert.Empty(await postgres.ReadInvitesAsync(carlos.FamilyId));
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task ACC_21_a_failed_send_is_reported_and_the_invite_stays()
    {
        var carlos = await postgres.CreateMemberAsync(name: "Carlos");
        _sender.Failure = new IOException("The mail server hung up.");
        using var log = new LogCapture();
        await using var server = Server(services => services.AddSingleton<ILoggerProvider>(log));
        using var browser = await Browser.SignedInAsync(server, carlos.Email, carlos.Password);

        using var response = await InviteAsync(browser, "ava@example.com");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation);
        Assert.Equal("The invite was saved, but its email couldn't be sent. Use Resend to try again", problem!.Title);
        // The invite is there to be resent, and the owner's list shows it.
        var invite = Assert.Single(await postgres.ReadInvitesAsync(carlos.FamilyId));
        var family = await browser.Client.GetFromJsonAsync<FamilyResponse>("/api/family", Cancellation);
        Assert.Equal(invite.Id, Assert.Single(family!.Invites).Id);
        // The log says what failed, with the exception, and not whom the email was for.
        var warning = Assert.Single(log.Entries, entry => entry.Category == typeof(InviteDelivery).FullName);
        Assert.Equal((LogLevel.Warning, "An invite email wasn't sent"), (warning.Level, warning.Message));
        Assert.Equal("The mail server hung up.", warning.Exception!.Message);
    }

    private ServerFactory Server(Action<IServiceCollection>? services = null) => new(
        _clock,
        new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString },
        collection =>
        {
            collection.AddSingleton<IEmailSender>(_sender);
            services?.Invoke(collection);
        });

    private static Task<HttpResponseMessage> InviteAsync(Browser browser, string email) =>
        browser.Client.PostAsJsonAsync("/api/invites", new { email }, Cancellation);

    // A request that was right but can't be done: 409 with the reason.
    private static async Task AssertRefusedAsync(HttpResponseMessage response, string reason)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(reason, (await response.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation))!.Title);
    }

    // A request that was wrong: 400 with a reason for the field.
    private static async Task AssertInvalidAsync(HttpResponseMessage response, string reason)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.Contains(reason, problem!.Errors["Email"]);
    }
}
