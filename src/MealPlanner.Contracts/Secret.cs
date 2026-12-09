using System.Text.Json;
using System.Text.Json.Serialization;

namespace MealPlanner.Contracts;

/// <summary>
/// A value that is used exactly as it was sent, such as an invite token (SEC-03, D15 of the
/// M1a plan). It is a type of its own so that the one place that trims and strips text can't
/// reach it. It never prints its value, so a log line or an exception can't leak it.
/// </summary>
[JsonConverter(typeof(SecretJsonConverter))]
public readonly record struct Secret(string? Value)
{
    public override string ToString() => "[secret]";
}

public sealed class SecretJsonConverter : JsonConverter<Secret>
{
    public override Secret Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => new Secret(reader.GetString()),
            JsonTokenType.Null => default,
            _ => throw new JsonException("Expected text."),
        };

    public override void Write(Utf8JsonWriter writer, Secret value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value);
}
