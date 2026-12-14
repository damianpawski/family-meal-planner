using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace MealPlanner.IntegrationTests.Abuse;

/// <summary>
/// The hostile requests SEC-10 lists, made for an endpoint from what its registry entry says.
/// Every endpoint gets them in its query string. One that has a valid body also gets them
/// in each field of it, and the other ways to spoil a body.
/// </summary>
internal static class AbuseCases
{
    // Written with \U and eight digits, so that the characters can be seen in the source.
    private static readonly (string Kind, string Name, string Text)[] Texts =
    [
        (AbuseKind.LongText, "100,000 characters", new string('a', 100_000)),
        (AbuseKind.Sql, "a quote, DROP TABLE and a comment", "Robert'); DROP TABLE Dishes;--"),
        (AbuseKind.Sql, "an always true condition", "' OR '1'='1"),
        (AbuseKind.Sql, "a second statement", "x'; SELECT pg_sleep(30);--"),
        (AbuseKind.Script, "a script tag", "<script>alert(1)</script>"),
        (AbuseKind.Script, "an image with an event handler", "<img src=x onerror=alert(1)>"),
        (AbuseKind.Script, "a javascript link", "javascript:alert(document.cookie)"),
        (AbuseKind.EmojiAndRightToLeft, "emoji, Hebrew and Arabic", "\U0001F468\U0000200D\U0001F469\U0000200D\U0001F467 \U0001F600 \U000005E9\U000005DC\U000005D5\U000005DD \U00000645\U00000631\U0000062D\U00000628\U00000627"),
        (AbuseKind.EmojiAndRightToLeft, "a direction override", "\U0000202Eabc"),
        (AbuseKind.ControlCharacters, "NUL, bell and escape", "a\U00000000b\U00000007c\U0000001B"),
        (AbuseKind.ControlCharacters, "line breaks and tabs", "a\r\nb\tc"),
    ];

    // For a field that takes text. Only null may be accepted, by a field that is optional.
    private static readonly (string Name, string Json)[] WrongTypesForText =
    [
        ("a number", "5"),
        ("a negative number", "-1"),
        ("a huge number", "9999999999999999999999"),
        ("true", "true"),
        ("null", "null"),
        ("an array", "[]"),
        ("an object", "{}"),
    ];

    // For a field that takes a number.
    private static readonly (string Name, string Json)[] HostileNumbers =
    [
        ("a negative number", "-1"),
        ("a huge number", "9999999999999999999999"),
        ("a number beyond a double", "1e999"),
        ("NaN as text", "\"NaN\""),
        ("Infinity as text", "\"Infinity\""),
        ("a word", "\"five\""),
        ("true", "true"),
    ];

    public static IEnumerable<AbuseCase> For(AbuseEndpoint endpoint)
    {
        var method = endpoint.Method == AbuseEndpoint.AnyMethod ? HttpMethod.Get : new HttpMethod(endpoint.Method);

        foreach (var (kind, name, text) in Texts)
        {
            // A request line over Kestrel's limit is refused before the app sees it.
            var inQuery = kind == AbuseKind.LongText ? new string('a', 20_000) : text;
            var shown = kind == AbuseKind.LongText ? "20,000 characters" : name;
            yield return new AbuseCase(kind, $"{shown} in the query string", () => new HttpRequestMessage(method, $"{endpoint.SamplePath}?q={Uri.EscapeDataString(inQuery)}"));
        }

        if (endpoint.ValidBody is { } validBody)
        {
            foreach (var abuse in BodyCases(endpoint, method, validBody))
            {
                yield return abuse;
            }
        }
        else if (method != HttpMethod.Get)
        {
            // An endpoint that takes no input is sent some anyway, which it must ignore.
            foreach (var (kind, name, text) in Texts)
            {
                var body = new JsonObject { ["q"] = text }.ToJsonString();
                yield return new AbuseCase(kind, $"{name} in a body it doesn't read", () =>
                {
                    var request = Json(method, endpoint.SamplePath, body);
                    // Nothing reads the body, so the server finds that it is over the limit only
                    // after it has answered, and closes the connection. Saying so up front keeps
                    // the next case from being sent on it.
                    request.Headers.ConnectionClose = kind == AbuseKind.LongText;
                    return request;
                });
            }
        }

        foreach (var abuse in endpoint.Extra)
        {
            yield return abuse;
        }
    }

    private static IEnumerable<AbuseCase> BodyCases(AbuseEndpoint endpoint, HttpMethod method, string validBody)
    {
        var template = JsonNode.Parse(validBody)!.AsObject();
        HttpRequestMessage Send(string body, string contentType = "application/json") => Json(method, endpoint.SamplePath, body, contentType);
        string With(string property, JsonNode? value)
        {
            var body = JsonNode.Parse(validBody)!.AsObject();
            body[property] = value;
            return body.ToJsonString();
        }

        foreach (var (property, value) in template.ToList())
        {
            if (value is not JsonValue field)
            {
                continue;
            }

            if (field.TryGetValue<string>(out _))
            {
                foreach (var (kind, name, text) in Texts)
                {
                    var body = With(property, text);
                    yield return new AbuseCase(kind, $"{name} in {property}", () => Send(body))
                    {
                        // Over the limit for a body, which is refused before it is read.
                        MustBe = kind == AbuseKind.LongText ? HttpStatusCode.RequestEntityTooLarge : null,
                    };
                }

                foreach (var (name, json) in WrongTypesForText)
                {
                    var body = With(property, JsonNode.Parse(json));
                    yield return new AbuseCase(AbuseKind.WrongTypes, $"{name} in {property}", () => Send(body)) { MustBeRefused = json != "null" };
                }

                // An unpaired surrogate can't be built as a .NET string and sent as one, so it is
                // sent as the escape that stands for it.
                var surrogate = With(property, "@@").Replace("\"@@\"", "\"\\ud800\"", StringComparison.Ordinal);
                yield return new AbuseCase(AbuseKind.ControlCharacters, $"an unpaired surrogate in {property}", () => Send(surrogate));
            }
            else if (field.TryGetValue<double>(out _))
            {
                foreach (var (name, json) in HostileNumbers)
                {
                    var body = With(property, JsonNode.Parse(json));
                    yield return new AbuseCase(AbuseKind.Numbers, $"{name} in {property}", () => Send(body)) { MustBeRefused = true };
                }
            }
        }

        // SEC-06: a field the request doesn't have, such as who owns it, can't be set.
        foreach (var (name, value) in new (string, JsonNode?)[] { ("owner", true), ("isOwner", true), ("familyId", Guid.Empty), ("id", Guid.Empty), ("nested", new JsonObject { ["owner"] = true }) })
        {
            var body = With(name, value);
            yield return new AbuseCase(AbuseKind.UnknownFields, $"the field {name}", () => Send(body)) { MustBeRefused = true };
        }

        (string Name, string Body, string ContentType)[] malformed =
        [
            ("JSON that stops short", "{\"", "application/json"),
            ("an empty body", "", "application/json"),
            ("null", "null", "application/json"),
            ("an array", "[]", "application/json"),
            ("a number", "123", "application/json"),
            ("text", "\"text\"", "application/json"),
            ("a valid body sent as plain text", validBody, "text/plain"),
        ];
        foreach (var (name, body, contentType) in malformed)
        {
            yield return new AbuseCase(AbuseKind.Malformed, name, () => Send(body, contentType)) { MustBeRefused = true };
        }

        // More than an ordinary request may be, valid or not.
        var oversized = $"{{\"pad\":\"{new string('a', 70 * 1024)}\"}}";
        yield return new AbuseCase(AbuseKind.Oversized, "70 KB of padding", () => Send(oversized)) { MustBe = HttpStatusCode.RequestEntityTooLarge };
    }

    private static HttpRequestMessage Json(HttpMethod method, string path, string body, string contentType = "application/json") =>
        new(method, path) { Content = new StringContent(body, Encoding.UTF8, contentType) };
}
