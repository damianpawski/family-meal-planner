using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.IntegrationTests.Server;

/// <summary>
/// The tunnel reaches the server over plain HTTP from loopback, with X-Forwarded-* headers
/// (M0 spike notes). These requests come from the test, on loopback, with the same headers.
/// </summary>
public sealed class ForwardedHeadersTests
{
    private const string PhoneAddress = "203.0.113.7";
    private const string PublicHost = "meals.example.com";
    // Written out rather than taken from the server, because it is what deployments set
    // (ForwardedHeaders__TrustedNetworks): renaming it must fail a test.
    private const string TrustedNetworksSetting = "ForwardedHeaders:TrustedNetworks";

    [Fact]
    public async Task Forwarded_proto_from_loopback_is_trusted()
    {
        var seen = await SendForwardedRequestAsync(trustedNetworks: null);

        Assert.Equal("https", seen.Scheme);
        Assert.Equal(IPAddress.Parse(PhoneAddress), seen.RemoteIp);
        Assert.Equal(PublicHost, seen.Host);
    }

    [Fact]
    public async Task Forwarded_headers_from_other_addresses_are_ignored()
    {
        // The test's loopback address isn't in this list, so here it's "another address".
        var seen = await SendForwardedRequestAsync(trustedNetworks: "10.0.0.0/8");

        Assert.Equal("http", seen.Scheme);
        Assert.Equal(IPAddress.Loopback, seen.RemoteIp);
        Assert.NotEqual(PublicHost, seen.Host);
    }

    [Fact]
    public async Task Forwarded_headers_from_a_network_in_the_setting_are_trusted()
    {
        // Loopback only through the second network of the list, as Caddy will be trusted
        // through the Compose network in M4a.
        var seen = await SendForwardedRequestAsync(trustedNetworks: "10.0.0.0/8 127.0.0.0/8");

        Assert.Equal("https", seen.Scheme);
        Assert.Equal(IPAddress.Parse(PhoneAddress), seen.RemoteIp);
        Assert.Equal(PublicHost, seen.Host);
    }

    /// <param name="trustedNetworks">The setting's value, or null to keep appsettings.json's.</param>
    private static async Task<SeenRequest> SendForwardedRequestAsync(string? trustedNetworks)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var seen = new SeenRequest();
        var settings = trustedNetworks is null
            ? null
            : new Dictionary<string, string> { [TrustedNetworksSetting] = trustedNetworks };
        await using var server = new ServerFactory(
            settings: settings,
            services: services => services.AddSingleton<IStartupFilter>(new RecordRequest(seen)));
        using var client = server.CreateClient();
        // Over IPv4 loopback, so the address the server sees is known.
        client.BaseAddress = new UriBuilder(client.BaseAddress!) { Host = "127.0.0.1" }.Uri;

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/ping");
        request.Headers.Add("X-Forwarded-For", PhoneAddress);
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-Host", PublicHost);
        using var response = await client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return seen;
    }

    private sealed class SeenRequest
    {
        public string? Scheme { get; set; }
        public IPAddress? RemoteIp { get; set; }
        public string? Host { get; set; }
    }

    /// <summary>
    /// Runs before the server's own pipeline and reads the request after it, when the
    /// forwarded headers middleware has already changed it, so the server needs no test
    /// endpoint.
    /// </summary>
    private sealed class RecordRequest(SeenRequest seen) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (HttpContext context, RequestDelegate nextMiddleware) =>
            {
                await nextMiddleware(context);
                seen.Scheme = context.Request.Scheme;
                seen.RemoteIp = context.Connection.RemoteIpAddress;
                seen.Host = context.Request.Host.Host;
            });
            next(app);
        };
    }
}
