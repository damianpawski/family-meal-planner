using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;

namespace MealPlanner.IntegrationTests.Server;

public sealed partial class SecurityHeadersTests
{
    private const string IndexUrl = "/";

    [GeneratedRegex(@"<script type=""importmap"">(?<content>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex ImportMap();

    // Not the code under test: the policy as ADR 14 writes it, with the hash of the import map
    // that index.html really carries.
    private static string ProductionPolicy(string importMap) =>
        "default-src 'self'; "
        + $"script-src 'self' 'wasm-unsafe-eval' 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(importMap)))}'; "
        + "style-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; "
        + "frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    private static async Task<string> ImportMapOfAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var index = await client.GetStringAsync(IndexUrl, cancellationToken);
        var match = ImportMap().Match(index);
        Assert.True(match.Success, "index.html has no import map, so there's no hash to check.");
        // As the browser reads it: its HTML parser turns CRLF into LF, and it hashes that.
        return match.Groups["content"].Value.Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    // A development-only source such as ws:, or an added 'unsafe-inline', fails the equality.
    [Theory]
    [InlineData("GET", "/api/ping", 0)]
    [InlineData("GET", "/", 0)]
    [InlineData("GET", "/family", 0)]
    [InlineData("GET", "/css/app.css", 0)]
    [InlineData("GET", "/api/typo", 0)] // 404
    [InlineData("GET", "/test/throw", 0)] // 500
    [InlineData("POST", "/test/echo", 64 * 1024 + 1)] // 413
    public async Task SEC_05_every_app_response_has_the_production_csp(string method, string path, int bodyBytes)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();
        var expected = ProductionPolicy(await ImportMapOfAsync(client, cancellationToken));
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (bodyBytes > 0)
        {
            request.Content = new ByteArrayContent(new byte[bodyBytes]);
        }

        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(expected, Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Theory]
    [InlineData("/api/ping")]
    [InlineData("/")]
    [InlineData("/test/throw")]
    public async Task Every_app_response_has_the_other_security_headers_and_hsts(string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory();
        using var client = server.CreateClient();

        using var response = await client.GetAsync(path, cancellationToken);

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("camera=(), microphone=(), geolocation=()", Assert.Single(response.Headers.GetValues("Permissions-Policy")));
        Assert.Equal("max-age=31536000", Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));
    }

    [Fact]
    public async Task Development_adds_only_the_hot_reload_websocket_to_the_policy_and_sends_no_hsts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var server = new ServerFactory(environment: Environments.Development);
        using var client = server.CreateClient();
        var production = ProductionPolicy(await ImportMapOfAsync(client, cancellationToken));

        using var response = await client.GetAsync("/api/ping", cancellationToken);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Equal(
            production.Replace("connect-src 'self';", "connect-src 'self' ws://localhost:* wss://localhost:*;", StringComparison.Ordinal),
            policy);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }
}
