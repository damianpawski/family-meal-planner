using System.Net;
using System.Text.Json;
using MealPlanner.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.IntegrationTests.Server;

// Escapes are written with \U and eight digits, so that the characters being tested can be
// seen in the source.
public sealed class SecretFieldTests
{
    // 43 characters, all of them URL-safe.
    private const string ValidToken = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNO_-";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SEC_03_a_secret_field_is_not_trimmed_or_stripped()
    {
        var sent = "  pa\U00000000ss\U00000007 \U0000200B word\n\t ";
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsJsonAsync("/test/raw", new { value = sent }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(sent, await ReadAsync(response, "value"));
    }

    [Fact]
    public async Task SEC_03_a_password_arrives_the_same_whether_its_accents_are_composed_or_not()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        var composed = await SendPasswordAsync(client, "Caf\U000000E9 1234");
        var separate = await SendPasswordAsync(client, "Cafe\U00000301 1234");

        Assert.Equal(composed, separate);
        Assert.Equal("Caf\U000000E9 1234", composed);
    }

    [Fact]
    public async Task SEC_03_a_password_keeps_its_spaces_and_control_characters()
    {
        var sent = " Pass\tword 1 \n";
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        Assert.Equal(sent, await SendPasswordAsync(client, sent));
    }

    [Fact]
    public async Task LIM_18_a_password_is_limited_to_128_unicode_code_points()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        var grin = "\U0001F600";

        using var atLimit = await PostCredentialsAsync(client, ValidToken, string.Concat(Enumerable.Repeat(grin, 128)));
        using var overLimit = await PostCredentialsAsync(client, ValidToken, string.Concat(Enumerable.Repeat(grin, 129)));
        // Stacked accents look like one letter, but each is a code point.
        using var stacked = await PostCredentialsAsync(client, ValidToken, "e" + string.Concat(Enumerable.Repeat("\U00000301", 200)));

        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, stacked.StatusCode);
        // The handler is where a password would be hashed. Only the one at the limit got there.
        Assert.Equal(1, server.Services.GetRequiredService<TestCalls>().Count);
    }

    [Fact]
    public async Task A_secret_that_is_not_the_shape_of_a_token_is_refused_before_hashing()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        string[] refused =
        [
            ValidToken[..42],
            ValidToken + "A",
            ValidToken[..42] + " ",
            ValidToken[..42] + "+",
            ValidToken[..42] + "\U000000E9",
            new string('A', 5_000),
            "",
        ];
        foreach (var token in refused)
        {
            using var response = await PostCredentialsAsync(client, token, "Password 1");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        // Only a token of the right shape reaches the handler, where it would be hashed.
        using var accepted = await PostCredentialsAsync(client, ValidToken, "Password 1");
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(1, server.Services.GetRequiredService<TestCalls>().Count);
    }

    [Fact]
    public void A_password_or_secret_never_shows_its_value_when_turned_into_text()
    {
        Assert.DoesNotContain("hunter2", new Password("hunter2").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", new Secret("hunter2").ToString(), StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> PostCredentialsAsync(HttpClient client, string token, string password) =>
        client.PostAsJsonAsync("/test/credentials", new { token, password }, Cancellation);

    private static async Task<string> SendPasswordAsync(HttpClient client, string password)
    {
        using var response = await PostCredentialsAsync(client, ValidToken, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response, "password");
    }

    private static async Task<string> ReadAsync(HttpResponseMessage response, string property)
    {
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(Cancellation), cancellationToken: Cancellation);
        return json.RootElement.GetProperty(property).GetString()!;
    }
}
