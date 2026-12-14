using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Net.Http.Headers;

namespace MealPlanner.IntegrationTests.Features.Session;

public sealed class SessionTests(PostgresFixture postgres)
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACC_30_sign_in_with_the_right_password_gives_a_session()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();

        using var browser = await Browser.SignedInAsync(server, maria.Email.ToUpperInvariant(), maria.Password);

        var me = await MeAsync(browser);
        Assert.Equal(new FamilyMembership(maria.PersonId, "Maria", true, "Rivera", "Europe/Warsaw"), me.Membership);
    }

    [Fact]
    public async Task ACC_30_wrong_password_and_unknown_email_get_the_same_answer()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.OpenAsync(server);

        var wrongPassword = await ProblemAsync(await browser.SignInAsync(maria.Email, "Password 2"));
        var unknownEmail = await ProblemAsync(await browser.SignInAsync("nobody@example.com", maria.Password));

        Assert.Equal((HttpStatusCode.Unauthorized, "Email or password is wrong"), wrongPassword);
        Assert.Equal(wrongPassword, unknownEmail);
        Assert.False(browser.Has(Sessions.CookieName));
    }

    [Fact]
    public async Task ACC_30_unknown_email_costs_a_password_check_like_a_wrong_password()
    {
        var maria = await postgres.CreateMemberAsync();
        var hasher = new CountingHasher();
        await using var server = Server(services => services.AddSingleton<IPasswordHasher<Account>>(hasher));
        using var browser = await Browser.OpenAsync(server);

        using var wrongPassword = await browser.SignInAsync(maria.Email, "Password 2");
        var checksForWrongPassword = hasher.Calls;
        using var unknownEmail = await browser.SignInAsync("nobody@example.com", "Password 2");

        Assert.Equal(1, checksForWrongPassword);
        Assert.Equal(2, hasher.Calls);
    }

    [Fact]
    public async Task SEC_03_a_password_with_a_trailing_space_signs_in_only_with_the_space()
    {
        var maria = await postgres.CreateMemberAsync("Password 1 ");
        await using var server = Server();
        using var browser = await Browser.OpenAsync(server);

        using var without = await browser.SignInAsync(maria.Email, "Password 1");
        using var with = await browser.SignInAsync(maria.Email, "Password 1 ");

        Assert.Equal(HttpStatusCode.Unauthorized, without.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, with.StatusCode);
    }

    [Theory]
    [InlineData(NormalizationForm.FormC)]
    [InlineData(NormalizationForm.FormD)]
    public async Task SEC_03_a_password_with_an_accent_signs_in_whether_composed_or_not(NormalizationForm sentAs)
    {
        var password = "Za\U000000F3\U00000142\U00000107 1";
        var maria = await postgres.CreateMemberAsync(password);
        await using var server = Server();
        using var browser = await Browser.OpenAsync(server);

        using var response = await browser.SignInAsync(maria.Email, password.Normalize(sentAs));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task LIM_18_sign_in_with_a_password_over_128_characters_is_refused_without_hashing()
    {
        var maria = await postgres.CreateMemberAsync();
        var hasher = new CountingHasher();
        await using var server = Server(services => services.AddSingleton<IPasswordHasher<Account>>(hasher));
        using var browser = await Browser.OpenAsync(server);

        using var tooLong = await browser.SignInAsync(maria.Email, new string('a', 129));
        var callsForTooLong = hasher.Calls;
        using var longest = await browser.SignInAsync(maria.Email, new string('a', 128));

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(0, callsForTooLong);
        // The counter does see a password that gets as far as being checked.
        Assert.Equal(HttpStatusCode.Unauthorized, longest.StatusCode);
        Assert.Equal(1, hasher.Calls);
    }

    [Fact]
    public async Task SEC_01_sign_in_with_an_email_over_254_characters_is_refused_naming_the_field()
    {
        await using var server = Server();
        using var browser = await Browser.OpenAsync(server);

        using var response = await browser.SignInAsync(new string('a', 243) + "@example.com", TestAccounts.Password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync(Cancellation))!;
        Assert.Equal("Email: up to 254 characters", (string?)problem["errors"]!["Email"]![0]);
    }

    [Fact]
    public async Task ACC_35_cookie_is_httponly_secure_and_samesite_lax()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.OpenAsync(server);

        using var response = await browser.SignInAsync(maria.Email, maria.Password);

        var cookie = SessionCookie(response);
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Lax, cookie.SameSite);
        Assert.Equal("/api", cookie.Path.ToString());
        Assert.Equal(_clock.GetUtcNow().AddDays(30), cookie.Expires);
    }

    [Fact]
    public async Task ACC_35_the_cookie_is_renewed_on_every_request()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);

        for (var day = 1; day <= 2; day++)
        {
            _clock.Advance(TimeSpan.FromDays(1));
            using var response = await browser.Client.GetAsync("/api/me", Cancellation);

            Assert.Equal(_clock.GetUtcNow().AddDays(30), SessionCookie(response).Expires);
        }
    }

    [Fact]
    public async Task ACC_35_session_lasts_30_days_from_the_last_contact_not_from_sign_in()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);

        _clock.Advance(TimeSpan.FromDays(10));
        Assert.Equal(HttpStatusCode.OK, await StatusOfMeAsync(browser));
        // Day 35, past the 30 days since sign-in.
        _clock.Advance(TimeSpan.FromDays(25));
        Assert.Equal(HttpStatusCode.OK, await StatusOfMeAsync(browser));
        _clock.Advance(TimeSpan.FromDays(31));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfMeAsync(browser));
    }

    [Fact]
    public async Task ACC_35_signing_out_ends_the_session_on_this_device()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);

        using var signOut = await browser.Client.DeleteAsync("/api/session", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.False(browser.Has(Sessions.CookieName));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfMeAsync(browser));
    }

    [Fact]
    public async Task Session_check_reads_stamp_person_and_family_in_one_query()
    {
        var maria = await postgres.CreateMemberAsync();
        using var log = new LogCapture();
        await using var server = Server(services => services.AddSingleton<ILoggerProvider>(log));
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);
        log.Entries.Clear();

        Assert.Equal(HttpStatusCode.OK, await StatusOfMeAsync(browser));

        var command = Assert.Single(log.Entries, entry => entry.Category == "Microsoft.EntityFrameworkCore.Database.Command");
        Assert.Contains("security_stamp", command.Message, StringComparison.Ordinal);
        Assert.Contains("person", command.Message, StringComparison.Ordinal);
        Assert.Contains("family", command.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changed_security_stamp_signs_the_person_out_on_the_next_request()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);

        await using (var db = postgres.CreateDbContext())
        {
            await db.Users.Where(account => account.Id == maria.AccountId)
                .ExecuteUpdateAsync(set => set.SetProperty(account => account.SecurityStamp, "changed"), Cancellation);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfMeAsync(browser));
        Assert.False(browser.Has(Sessions.CookieName));
    }

    [Fact]
    public async Task ACC_54_account_without_a_person_reaches_nothing_but_me_and_sign_out()
    {
        var maria = await postgres.CreateMemberAsync();
        // A stand-in for the endpoints later tasks bring, mapped as the app maps its own.
        await using var server = new ServerFactory(
            _clock,
            Settings(),
            endpoints: endpoints => endpoints.MapApiGroup().MapGet("/test/families-only", () => "family"));
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);
        using var before = await browser.Client.GetAsync("/api/test/families-only", Cancellation);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        await using (var db = postgres.CreateDbContext())
        {
            db.UseFamily(maria.FamilyId);
            await db.WriteAsync(
                async () => db.Remove(await db.Set<Person>().SingleAsync(person => person.Id == maria.PersonId, Cancellation)),
                Cancellation);
        }

        var refused = await ProblemAsync(await browser.Client.GetAsync("/api/test/families-only", Cancellation));
        Assert.Equal((HttpStatusCode.Forbidden, "You're not in a family yet"), refused);
        Assert.Null((await MeAsync(browser)).Membership);
        using var signOut = await browser.Client.DeleteAsync("/api/session", Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Unsafe_request_without_an_antiforgery_token_is_refused(string method)
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);
        browser.Token = null;

        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/session")
        {
            Content = JsonContent.Create(new { email = maria.Email, password = maria.Password }),
        };
        using var response = await browser.Client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        // The session it had is untouched: the sign-out didn't happen.
        Assert.Equal(HttpStatusCode.OK, await StatusOfMeAsync(browser));
    }

    [Theory]
    [InlineData("a part that never starts")]
    [InlineData("70 KB")]
    public async Task SEC_10_a_form_body_in_place_of_the_token_header_is_refused_not_failed(string body)
    {
        await using var server = Server();
        using var browser = await Browser.OpenAsync(server);
        browser.Token = null;
        using var content = new StringContent(body == "70 KB" ? new string('a', 70 * 1024) : body);
        content.Headers.Remove("Content-Type");
        content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=x");
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/session") { Content = content };
        // The server doesn't read this body, so it closes the connection.
        request.Headers.ConnectionClose = true;

        using var response = await browser.Client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ACC_35_signing_out_of_a_session_that_has_ended_needs_a_new_token()
    {
        var maria = await postgres.CreateMemberAsync();
        await using var server = Server();
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);
        await using (var db = postgres.CreateDbContext())
        {
            await db.Users.Where(account => account.Id == maria.AccountId)
                .ExecuteUpdateAsync(set => set.SetProperty(account => account.SecurityStamp, "changed"), Cancellation);
        }

        using var withTheOldToken = await browser.Client.DeleteAsync("/api/session", Cancellation);
        // The refused request has already cleared the cookie of the ended session.
        Assert.False(browser.Has(Sessions.CookieName));
        await browser.RefreshTokenAsync();
        using var withANewOne = await browser.Client.DeleteAsync("/api/session", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, withTheOldToken.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, withANewOne.StatusCode);
    }

    [Fact]
    public async Task SEC_06_family_comes_from_the_session_not_the_request()
    {
        var maria = await postgres.CreateMemberAsync();
        var other = await postgres.CreateMemberAsync(name: "Diego");
        // Reads people as a later endpoint will: through the context the session check set up.
        await using var server = new ServerFactory(
            _clock,
            Settings(),
            endpoints: endpoints => endpoints.MapApiGroup().MapGet(
                "/test/people",
                (MealPlannerDbContext db, CancellationToken cancellationToken) =>
                    db.Set<Person>().Select(person => person.Id).ToListAsync(cancellationToken)));
        using var browser = await Browser.SignedInAsync(server, maria.Email, maria.Password);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/test/people?familyId={other.FamilyId}");
        request.Headers.Add("familyId", other.FamilyId.ToString());

        using var response = await browser.Client.SendAsync(request, Cancellation);

        Assert.Equal([maria.PersonId], (await response.Content.ReadFromJsonAsync<List<Guid>>(Cancellation))!);
    }

    private Dictionary<string, string> Settings() => new() { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString };

    private ServerFactory Server(Action<IServiceCollection>? services = null) => new(_clock, Settings(), services);

    private static SetCookieHeaderValue SessionCookie(HttpResponseMessage response) =>
        SetCookieHeaderValue.ParseList([.. response.Headers.GetValues("Set-Cookie")])
            .Single(cookie => cookie.Name == Sessions.CookieName);

    private static async Task<MeResponse> MeAsync(Browser browser) =>
        (await browser.Client.GetFromJsonAsync<MeResponse>("/api/me", Cancellation))!;

    private static async Task<HttpStatusCode> StatusOfMeAsync(Browser browser)
    {
        using var response = await browser.Client.GetAsync("/api/me", Cancellation);
        return response.StatusCode;
    }

    private static async Task<(HttpStatusCode Status, string? Title)> ProblemAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var problem = JsonNode.Parse(await response.Content.ReadAsStringAsync(Cancellation))!;
            return (response.StatusCode, (string?)problem["title"]);
        }
    }

    private sealed class CountingHasher : PasswordHasher<Account>
    {
        private int _calls;

        public int Calls => _calls;

        public override PasswordVerificationResult VerifyHashedPassword(Account user, string hashedPassword, string providedPassword)
        {
            Interlocked.Increment(ref _calls);
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
