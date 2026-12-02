using System.Net;

namespace MealPlanner.IntegrationTests.Server;

public sealed class KestrelCanaryTests
{
    // ADR 14 accepts that Kestrel answers some requests itself, before any middleware runs, so
    // they carry none of the security headers: with no body there's nothing for a browser to
    // run. This notices if Kestrel ever changes that. If it fails, revisit M0 task 6's note and
    // ADR 14's consequences.
    [Fact]
    public async Task Canary_kestrel_refuses_oversized_headers_itself()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/ping");
        // Kestrel's limit for all the headers together is 32 KB.
        request.Headers.Add("X-Padding", new string('a', 64 * 1024));

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.RequestHeaderFieldsTooLarge, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }
}
