namespace MealPlanner.IntegrationTests.Abuse;

/// <summary>
/// What the abuse suite (SEC-10) knows about one API endpoint. Every endpoint under /api has
/// one, added by the pull request that adds the endpoint: it says that the endpoint takes no
/// input, or how to call it. An endpoint with no entry fails the suite.
/// </summary>
internal sealed record AbuseEndpoint(string Method, string Pattern)
{
    /// <summary>For an endpoint mapped without a method, which answers every one.</summary>
    public const string AnyMethod = "*";

    /// <summary>How the entry is matched to the endpoint the server maps.</summary>
    public string Key => $"{Method} {Pattern}";

    /// <summary>A path the suite can call, for a pattern that has a parameter in it.</summary>
    public string SamplePath { get; init; } = Pattern;

    public static AbuseEndpoint TakesNoInput(string method, string pattern, string? samplePath = null) =>
        new(method, pattern) { SamplePath = samplePath ?? pattern };
}

/// <summary>The API's endpoints, each with how to attack it.</summary>
internal static class AbuseRegistry
{
    public static IReadOnlyList<AbuseEndpoint> All { get; } =
    [
        AbuseEndpoint.TakesNoInput("GET", "/api/ping"),
        // The 404 for an API path that no endpoint has.
        AbuseEndpoint.TakesNoInput(AbuseEndpoint.AnyMethod, "/api/{**path}", samplePath: "/api/nothing-here"),
    ];
}
