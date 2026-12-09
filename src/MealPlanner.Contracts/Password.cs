using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MealPlanner.Contracts;

/// <summary>
/// A password. Like <see cref="Secret"/> it is never trimmed or stripped, but it is put into
/// Unicode normal form C, so a password typed with a composed accent and one typed with a
/// separate accent mark are the same one, whichever the phone's keyboard sends (SEC-03).
/// </summary>
[JsonConverter(typeof(PasswordJsonConverter))]
public readonly record struct Password(string? Value)
{
    public override string ToString() => "[password]";

    /// <summary>Counted in code points, so stacked accent marks can't hide a long password (LIM-18).</summary>
    public static int Length(string password) => password.EnumerateRunes().Count();
}

public sealed class PasswordJsonConverter : JsonConverter<Password>
{
    public override Password Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                try
                {
                    return new Password(reader.GetString()!.Normalize(NormalizationForm.FormC));
                }
                catch (ArgumentException)
                {
                    // Text with an unpaired surrogate, which isn't text.
                    throw new JsonException("Expected text.");
                }

            case JsonTokenType.Null:
                return default;
            default:
                throw new JsonException("Expected text.");
        }
    }

    public override void Write(Utf8JsonWriter writer, Password value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value);
}
