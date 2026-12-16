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

    /// <summary>Whether the endpoint needs someone signed in, so the suite calls it signed in.</summary>
    public bool SignedIn { get; init; }

    /// <summary>A body the endpoint accepts, as JSON. The suite spoils it field by field. Null for an endpoint that reads none.</summary>
    public string? ValidBody { get; init; }

    /// <summary>Cases only this endpoint has, such as another family's ids (SEC-06).</summary>
    public IReadOnlyList<AbuseCase> Extra { get; init; } = [];

    public static AbuseEndpoint TakesNoInput(string method, string pattern, string? samplePath = null) =>
        new(method, pattern) { SamplePath = samplePath ?? pattern };

    public static AbuseEndpoint TakesJson(string method, string pattern, string validBody, string? samplePath = null) =>
        new(method, pattern) { SamplePath = samplePath ?? pattern, ValidBody = validBody };
}

/// <summary>The API's endpoints, each with how to attack it.</summary>
internal static class AbuseRegistry
{
    public static IReadOnlyList<AbuseEndpoint> All { get; } =
    [
        AbuseEndpoint.TakesNoInput("GET", "/api/ping"),
        AbuseEndpoint.TakesJson("POST", "/api/session", """{"email":"nobody@example.com","password":"Password 1"}"""),
        AbuseEndpoint.TakesNoInput("DELETE", "/api/session") with { SignedIn = true },
        AbuseEndpoint.TakesNoInput("GET", "/api/me") with { SignedIn = true },
        AbuseEndpoint.TakesNoInput("GET", "/api/antiforgery"),
        AbuseEndpoint.TakesNoInput("GET", "/api/family") with { SignedIn = true },
        AbuseEndpoint.TakesJson("POST", "/api/invites", """{"email":"ava@example.com"}""") with { SignedIn = true },
        // The id of no invite, so every case gets the one answer for an invite that isn't there.
        AbuseEndpoint.TakesNoInput("POST", "/api/invites/{id:guid}/resend", samplePath: $"/api/invites/{Guid.Empty}/resend") with { SignedIn = true },
        AbuseEndpoint.TakesNoInput("DELETE", "/api/invites/{id:guid}", samplePath: $"/api/invites/{Guid.Empty}") with { SignedIn = true },
        // The 404 for an API path that no endpoint has.
        AbuseEndpoint.TakesNoInput(AbuseEndpoint.AnyMethod, "/api/{**path}", samplePath: "/api/nothing-here"),
    ];
}
