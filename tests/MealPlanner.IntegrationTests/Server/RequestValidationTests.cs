using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.IntegrationTests.Server;

public sealed class RequestValidationTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SEC_01_request_with_an_invalid_field_is_refused_whole_with_a_reason_per_field()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/test/profile", new { name = new string('x', 81), parent = "" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.Equal("Name: up to 80 characters", Assert.Single(problem!.Errors["Name"]));
        Assert.Equal("Parent: can't be empty", Assert.Single(problem.Errors["Parent"]));
        Assert.Equal(0, server.Services.GetRequiredService<TestCalls>().Count);
    }

    [Fact]
    public async Task SEC_01_a_field_left_out_of_the_request_is_refused_like_an_empty_one()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsJsonAsync("/test/profile", new { name = "Maria" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancellation);
        Assert.Equal("Parent: can't be empty", Assert.Single(problem!.Errors["Parent"]));
    }

    [Fact]
    public async Task LIM_08_name_of_80_characters_is_accepted_and_81_is_refused()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var accepted = await client.PostAsJsonAsync(
            "/test/profile", new { name = new string('x', 80), parent = "Maria" }, Cancellation);
        using var refused = await client.PostAsJsonAsync(
            "/test/profile", new { name = new string('x', 81), parent = "Maria" }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(1, server.Services.GetRequiredService<TestCalls>().Count);
    }

    [Fact]
    public async Task SEC_06_a_field_the_request_does_not_have_is_refused()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/test/profile", new { name = "Maria", parent = "Diego", owner = true }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, server.Services.GetRequiredService<TestCalls>().Count);
    }

    [Fact]
    public async Task SEC_07_a_number_in_place_of_text_is_refused_with_a_400_not_a_500()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/test/profile", new { name = 5, parent = "Diego" }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, server.Services.GetRequiredService<TestCalls>().Count);
    }

    [Fact]
    public async Task SEC_03_length_counts_emoji_and_accented_letters_as_one_character()
    {
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        var family = "\U0001F468\U0000200D\U0001F469\U0000200D\U0001F467";
        var accented = "e\U00000301";

        using var emoji = await client.PostAsJsonAsync(
            "/test/profile", new { name = string.Concat(Enumerable.Repeat(family, 80)), parent = accented }, Cancellation);
        using var tooMany = await client.PostAsJsonAsync(
            "/test/profile", new { name = string.Concat(Enumerable.Repeat(accented, 81)), parent = accented }, Cancellation);

        Assert.Equal(HttpStatusCode.OK, emoji.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }
}
