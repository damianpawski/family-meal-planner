using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MealPlanner.IntegrationTests.Server;

public sealed partial class ErrorResponseTests
{
    [GeneratedRegex("^[0-9A-F]{8}$")]
    private static partial Regex EightCapitalHexCharacters();

    [Fact]
    public async Task SEC_09_error_response_has_a_ref_and_no_internal_details()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/test/throw", cancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var problem = System.Text.Json.JsonSerializer.Deserialize<ProblemDetails>(body, System.Text.Json.JsonSerializerOptions.Web);
        Assert.Equal("Something went wrong", problem?.Title);
        Assert.Matches(EightCapitalHexCharacters(), problem?.Extensions["ref"]?.ToString());
        Assert.Null(problem?.Detail);
        Assert.False(problem?.Extensions.ContainsKey("traceId"));
        // Nothing the exception says, and nothing of where it came from.
        Assert.DoesNotContain(TestEndpoints.SecretDetail, body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.DoesNotContain(" at ", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SEC_09_error_ref_is_in_the_server_log()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var log = new LogCapture();
        await using var server = new ServerFactory(services: services => services.AddSingleton<ILoggerProvider>(log));
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/test/throw", cancellationToken);

        var reference = (await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken))?.Extensions["ref"]?.ToString();
        var entry = Assert.Single(log.Entries, entry => entry.Message.Contains("Ref " + reference, StringComparison.Ordinal));
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(TestEndpoints.SecretDetail, entry.Exception?.Message);
        // Once, with the ref: the framework's own line for the same exception has none, so a
        // search by ref would find one of the two.
        Assert.Single(log.Entries, entry => entry.Exception is not null);
    }

    // One search for the ref finds the trace, so the ref has to be the start of the trace's id.
    [Fact]
    public async Task SEC_09_error_ref_is_the_start_of_the_traces_id()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/test/throw");
        request.Headers.Add("traceparent", "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01");

        using var response = await client.SendAsync(request, cancellationToken);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        Assert.Equal("4BF92F35", problem?.Extensions["ref"]?.ToString());
    }

    // A person on the internet mustn't get these, but the developer running the app does need them.
    [Fact]
    public async Task Error_response_in_development_has_the_exception_as_its_detail()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory(environment: Environments.Development);
        using var client = server.CreateClient();

        using var response = await client.GetAsync("/test/throw", cancellationToken);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken);
        Assert.Contains(TestEndpoints.SecretDetail, problem?.Detail, StringComparison.Ordinal);
    }
}
