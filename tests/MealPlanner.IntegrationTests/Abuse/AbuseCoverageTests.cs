using Microsoft.AspNetCore.Builder;

namespace MealPlanner.IntegrationTests.Abuse;

public sealed class AbuseCoverageTests
{
    [Fact]
    public async Task SEC_10_every_api_endpoint_has_abuse_cases_or_says_it_takes_no_input()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        var found = AbuseDiscovery.ApiEndpoints(server.Services);

        // So that a search that finds nothing can't pass.
        Assert.Contains("GET /api/ping", found);
        Assert.Empty(AbuseDiscovery.Unregistered(server.Services, AbuseRegistry.All));
        Assert.Empty(AbuseDiscovery.Stale(server.Services, AbuseRegistry.All));
    }

    [Fact]
    public async Task SEC_10_an_endpoint_without_abuse_cases_fails_the_suite()
    {
        await using var server = new ServerFactory(endpoints: endpoints =>
        {
            endpoints.MapGet("/api/unregistered", () => "no cases");
            endpoints.MapPost("/api/also-unregistered", () => "no cases");
        });
        using var client = server.CreateClient();

        var unregistered = AbuseDiscovery.Unregistered(server.Services, AbuseRegistry.All);

        Assert.Equal(["GET /api/unregistered", "POST /api/also-unregistered"], unregistered);
    }

    [Fact]
    public async Task SEC_10_an_entry_for_an_endpoint_that_is_gone_fails_the_suite()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        AbuseEndpoint[] registry = [.. AbuseRegistry.All, AbuseEndpoint.TakesNoInput("GET", "/api/removed")];

        var stale = AbuseDiscovery.Stale(server.Services, registry);

        Assert.Equal(["GET /api/removed"], stale);
    }
}
