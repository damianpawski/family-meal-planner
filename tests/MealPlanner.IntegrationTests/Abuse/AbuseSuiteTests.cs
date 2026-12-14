using System.Net;
using System.Text;
using MealPlanner.Server;
using Microsoft.AspNetCore.Routing;

namespace MealPlanner.IntegrationTests.Abuse;

public sealed class AbuseSuiteTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static HashSet<string> Kinds(params string[] kinds) => [.. kinds];

    private ServerFactory Server(Action<IEndpointRouteBuilder> endpoints) => new(
        settings: new Dictionary<string, string> { ["ConnectionStrings:mealplanner"] = postgres.ConnectionString },
        endpoints: endpoints);

    // The app's endpoints, and the endpoints of AbuseTestEndpoints, which take a body. Each
    // is called with its antiforgery token, and signed in where it needs that, so the cases
    // get as far as the endpoint's own checks.
    private async Task<AbuseRun> RunAsync(HashSet<string> kinds)
    {
        await using var server = Server(AbuseTestEndpoints.Map);
        var member = await postgres.CreateMemberAsync();
        using var signedOut = await Browser.OpenAsync(server);
        using var signedIn = await Browser.SignedInAsync(server, member.Email, member.Password);

        async Task<HttpClient> ClientForAsync(AbuseEndpoint endpoint)
        {
            if (!endpoint.SignedIn)
            {
                return signedOut.Client;
            }

            // An earlier case may have signed out, as DELETE /api/session does.
            if (!signedIn.Has(Sessions.CookieName))
            {
                await signedIn.StartSessionAsync(member.Email, member.Password);
            }

            return signedIn.Client;
        }

        return await AbuseSuite.RunAsync(
            ClientForAsync,
            [.. AbuseRegistry.All, .. AbuseTestEndpoints.Registry],
            kinds,
            Cancellation);
    }

    [Fact]
    public async Task SEC_10_the_suite_gets_past_sign_in_and_the_antiforgery_check()
    {
        await using var server = Server(AbuseTestEndpoints.Map);
        var member = await postgres.CreateMemberAsync();
        using var signedOut = await Browser.OpenAsync(server);
        using var signedIn = await Browser.SignedInAsync(server, member.Email, member.Password);
        var signIn = AbuseRegistry.All.Single(endpoint => endpoint.Key == "POST /api/session");
        var me = AbuseRegistry.All.Single(endpoint => endpoint.Key == "GET /api/me");

        using var body = new StringContent(signIn.ValidBody!, Encoding.UTF8, "application/json");
        using var signInAnswer = await signedOut.Client.PostAsync(signIn.SamplePath, body, Cancellation);
        using var meAnswer = await signedIn.Client.GetAsync(me.SamplePath, Cancellation);

        // The handler's own answer to an address with no account, not a refusal before it.
        Assert.Equal(HttpStatusCode.Unauthorized, signInAnswer.StatusCode);
        Assert.Equal(HttpStatusCode.OK, meAnswer.StatusCode);
    }

    [Fact]
    public async Task SEC_10_standard_cases_get_no_server_error_from_any_endpoint()
    {
        HashSet<string> kinds = [.. AbuseKind.Standard.Except([AbuseKind.Sql, AbuseKind.WrongTypes, AbuseKind.Numbers])];

        var run = await RunAsync(kinds);

        Assert.Empty(run.Failures);
        Assert.Superset(kinds, run.KindsSent);
    }

    [Fact]
    public async Task SEC_04_sql_snippet_in_a_text_field_is_stored_as_text_or_refused_on_every_endpoint()
    {
        var run = await RunAsync(Kinds(AbuseKind.Sql));

        Assert.Empty(run.Failures);
        Assert.Contains(AbuseKind.Sql, run.KindsSent);
    }

    [Fact]
    public async Task SEC_07_a_number_or_date_in_place_of_text_is_refused_by_every_endpoint()
    {
        var run = await RunAsync(Kinds(AbuseKind.WrongTypes, AbuseKind.Numbers));

        Assert.Empty(run.Failures);
        Assert.Superset(Kinds(AbuseKind.WrongTypes, AbuseKind.Numbers), run.KindsSent);
    }

    [Fact]
    public async Task SEC_10_a_signed_in_case_sent_without_a_session_fails_the_suite()
    {
        await using var server = Server(AbuseTestEndpoints.Map);
        using var signedOut = await Browser.OpenAsync(server);
        var me = AbuseRegistry.All.Single(endpoint => endpoint.Key == "GET /api/me");

        var run = await AbuseSuite.RunAsync(_ => Task.FromResult(signedOut.Client), [me], AbuseKind.Standard, Cancellation);

        Assert.NotEmpty(run.Failures);
        Assert.All(run.Failures, failure => Assert.EndsWith("so the case was not sent signed in", failure, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SEC_10_a_server_error_on_a_hostile_value_fails_the_suite()
    {
        await using var server = Server(AbuseTestEndpoints.MapFragile);
        using var client = server.CreateClient();
        var fragile = AbuseEndpoint.TakesJson("POST", "/api/test/fragile", """{"name":"Maria","parent":"Diego"}""");

        var run = await AbuseSuite.RunAsync(_ => Task.FromResult(client), [fragile], AbuseKind.Standard, Cancellation);

        var failure = Assert.Single(run.Failures);
        Assert.Contains("a quote, DROP TABLE and a comment in name: answered 500", failure, StringComparison.Ordinal);
    }
}
