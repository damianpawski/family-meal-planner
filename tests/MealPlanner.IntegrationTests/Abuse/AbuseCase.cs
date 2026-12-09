using System.Net;

namespace MealPlanner.IntegrationTests.Abuse;

/// <summary>The kinds of hostile input SEC-10 lists, so a test can ask for the ones it proves.</summary>
internal static class AbuseKind
{
    public const string LongText = "very long text";
    public const string Sql = "SQL snippets";
    public const string Script = "script snippets";
    public const string EmojiAndRightToLeft = "emoji and right-to-left text";
    public const string ControlCharacters = "control characters";
    public const string WrongTypes = "wrong types";
    public const string Numbers = "negative and huge numbers";
    public const string UnknownFields = "unknown fields";
    public const string Malformed = "malformed requests";
    public const string Oversized = "oversized bodies";

    // Another family's ids are the one kind in the list that no endpoint gets from here: they
    // need the endpoint's ids and a second family, so each endpoint that has ids adds them as
    // extra cases of its own.
    public static IReadOnlySet<string> Standard { get; } = new HashSet<string>
    {
        LongText, Sql, Script, EmojiAndRightToLeft, ControlCharacters, WrongTypes, Numbers, UnknownFields, Malformed, Oversized,
    };
}

/// <summary>One hostile request, which must be refused or stored harmlessly and never answered with a server error.</summary>
internal sealed record AbuseCase(string Kind, string Name, Func<HttpRequestMessage> Request)
{
    /// <summary>The answer must be a 4xx: there is nothing in the request that could be stored.</summary>
    public bool MustBeRefused { get; init; }

    /// <summary>The one status the answer must have, when the spec names it.</summary>
    public HttpStatusCode? MustBe { get; init; }
}
