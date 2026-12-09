using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace MealPlanner.IntegrationTests.Abuse;

internal sealed record TestAmount([property: Range(1, 20)] int Servings);

/// <summary>
/// API endpoints that exist only in the abuse suite's own tests. They take the kinds of field
/// the app's endpoints will (text, a password, a token, a number), so the suite has something to
/// attack until the app's own endpoints arrive, and so that a test can show it catches a failure.
/// </summary>
internal static class AbuseTestEndpoints
{
    // 43 URL-safe characters, the shape of a token.
    private const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNO_-";

    public static IReadOnlyList<AbuseEndpoint> Registry { get; } =
    [
        AbuseEndpoint.TakesJson("POST", "/api/test/profile", """{"name":"Maria","parent":"Diego"}"""),
        AbuseEndpoint.TakesJson("POST", "/api/test/credentials", $$"""{"token":"{{Token}}","password":"Password 1"}"""),
        AbuseEndpoint.TakesJson("POST", "/api/test/amount", """{"servings":4}"""),
    ];

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/test/profile", (TestProfile profile) => Results.Ok(profile));
        endpoints.MapPost("/api/test/credentials", (TestCredentials credentials) => Results.Ok(credentials));
        endpoints.MapPost("/api/test/amount", (TestAmount amount) => Results.Ok(amount));
    }

    /// <summary>An endpoint with a flaw: it fails on SQL in a name, as one that built a query from it would.</summary>
    public static void MapFragile(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/test/fragile", IResult (TestProfile profile) =>
            profile.Name.Contains("DROP TABLE", StringComparison.Ordinal)
                ? throw new InvalidOperationException("syntax error at or near \"DROP\"")
                : Results.Ok(profile));
}
