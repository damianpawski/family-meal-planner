using System.Text.Json;
using System.Text.Json.Serialization;
using MealPlanner.Contracts;

namespace MealPlanner.Server;

/// <summary>
/// Applies SEC-03 to every text a request carries, as the request is read, so validation and
/// every handler see the cleaned text and none can forget to. A password or an invite token
/// has a type and a converter of its own and doesn't come through here.
/// </summary>
internal sealed class TextJsonConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String ? TextRules.Clean(reader.GetString()!) : throw new JsonException("Expected text.");

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
