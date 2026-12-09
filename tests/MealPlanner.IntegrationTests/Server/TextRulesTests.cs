using System.Net;

namespace MealPlanner.IntegrationTests.Server;

// Escapes are written with \U and eight digits, so that the invisible characters being tested
// can be seen in the source.
public sealed class TextRulesTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SEC_03_text_is_trimmed_normalised_and_stripped_of_control_characters()
    {
        (string Sent, string Stored)[] cases =
        [
            ("  Maria  ", "Maria"),
            // No-break space and em space are whitespace too.
            ("\U000000A0Maria\U00002003", "Maria"),
            ("e\U00000301", "\U000000E9"),
            ("Ma\U00000000r\U00000007ia\U0000001B", "Maria"),
            // Tab, line feed, carriage return, and the line and paragraph separators.
            ("one\ntwo\r\nthree\tfour\U00002028five\U00002029", "onetwothreefourfive"),
            // Direction overrides and isolates, which make a name read backwards.
            ("\U0000202Eevil\U0000202C a\U00002066b\U00002069", "evil ab"),
            // Zero-width space, word joiner and byte order mark.
            ("a\U0000200Bb\U00002060c\U0000FEFFd", "abcd"),
            // The accent is the next character once the space between has gone.
            ("e\U0000200B\U00000301", "\U000000E9"),
        ];
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        foreach (var (sent, stored) in cases)
        {
            var answer = await PostProfileAsync(client, sent);

            Assert.Equal(stored, answer.Name);
        }
    }

    [Fact]
    public async Task SEC_03_a_name_of_nothing_but_invisible_characters_is_refused_as_empty()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/test/profile", new { name = " \U0000200B\U00000000\U000000A0", parent = "Diego" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SEC_03_emoji_joiners_and_right_to_left_text_are_kept()
    {
        string[] kept =
        [
            // A family: three emoji joined by zero-width joiners.
            "\U0001F468\U0000200D\U0001F469\U0000200D\U0001F467",
            "\U0001F600 \U0001F44D\U0001F3FD",
            // Hebrew and Arabic, the second with a right-to-left mark inside it.
            "\U000005E9\U000005DC\U000005D5\U000005DD",
            "\U00000645\U0000200F\U00000631\U0000062D\U00000628\U00000627",
            "Zo\U000000EB",
        ];
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        foreach (var text in kept)
        {
            var answer = await PostProfileAsync(client, text);

            Assert.Equal(text, answer.Name);
        }
    }

    private static async Task<TestProfile> PostProfileAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/test/profile", new { name, parent = "Diego" }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TestProfile>(Cancellation))!;
    }
}
