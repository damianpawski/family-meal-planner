namespace MealPlanner.IntegrationTests.Abuse;

public sealed class AbuseSuiteTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static HashSet<string> Kinds(params string[] kinds) => [.. kinds];

    // The app's endpoints, and the endpoints of AbuseTestEndpoints, which take a body.
    private static async Task<AbuseRun> RunAsync(HashSet<string> kinds)
    {
        await using var server = new ServerFactory(endpoints: AbuseTestEndpoints.Map);
        using var client = server.CreateClient();

        return await AbuseSuite.RunAsync(_ => client, [.. AbuseRegistry.All, .. AbuseTestEndpoints.Registry], kinds, Cancellation);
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
    public async Task SEC_10_a_server_error_on_a_hostile_value_fails_the_suite()
    {
        await using var server = new ServerFactory(endpoints: AbuseTestEndpoints.MapFragile);
        using var client = server.CreateClient();
        var fragile = AbuseEndpoint.TakesJson("POST", "/api/test/fragile", """{"name":"Maria","parent":"Diego"}""");

        var run = await AbuseSuite.RunAsync(_ => client, [fragile], AbuseKind.Standard, Cancellation);

        var failure = Assert.Single(run.Failures);
        Assert.Contains("a quote, DROP TABLE and a comment in name: answered 500", failure, StringComparison.Ordinal);
    }
}
