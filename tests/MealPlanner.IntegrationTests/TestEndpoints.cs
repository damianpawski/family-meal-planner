using MealPlanner.Contracts;
using MealPlanner.Server.Email;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.IntegrationTests;

/// <summary>
/// Endpoints that exist only in tests, to give the server's guardrails something to act on:
/// one that reads a body, some that take a validated request and one that fails. The app
/// has no code that maps them; only the test fixture adds them, through this filter.
/// </summary>
internal sealed class TestEndpoints(IEnumerable<ExtraTestEndpoints> extra, TestRoutes routes) : IStartupFilter
{
    // The name UseRouting stores its route builder under; the app's own endpoints are added to
    // the same one, so these sit inside the app's middleware like any other endpoint.
    private const string RouteBuilderKey = "__EndpointRouteBuilder";

    /// <summary>What <c>GET /test/throw</c> fails with, which no response may show.</summary>
    public const string SecretDetail = @"SELECT * FROM secrets in C:\inetpub\app";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseRouting();
        var endpoints = (IEndpointRouteBuilder)app.Properties[RouteBuilderKey]!;
        routes.Builder = endpoints;

        // Reads the whole body, which is when Kestrel refuses one over its limit.
        endpoints.MapPost("/test/echo", async (HttpRequest request, CancellationToken cancellationToken) =>
        {
            using var body = new MemoryStream();
            await request.Body.CopyToAsync(body, cancellationToken);
            return Results.Text(body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        });
        // Take request types with limits, which are checked before these run, and answer with
        // what they were given, to show what the server did to it.
        endpoints.MapPost("/test/profile", (TestProfile profile, TestCalls calls) =>
        {
            calls.Record();
            return Results.Ok(profile);
        });
        endpoints.MapPost("/test/raw", (TestRaw raw) => Results.Ok(raw));
        endpoints.MapPost("/test/credentials", (TestCredentials credentials, TestCalls calls) =>
        {
            calls.Record();
            return Results.Ok(credentials);
        });
        // Writes an invite email while a request is being handled, as the invite endpoints will.
        endpoints.MapGet("/test/invite-email", (InviteEmails invites) =>
            invites.Compose("diego@example.com", "Rivera", "Maria", new Secret("a-token")).Body);
        endpoints.MapGet("/test/throw", IResult () => throw new InvalidOperationException(SecretDetail));
        foreach (var more in extra)
        {
            more.Map(endpoints);
        }

        next(app);
    };
}

/// <summary>Endpoints that one test adds to the server, such as an API endpoint the abuse suite hasn't been told about.</summary>
internal sealed record ExtraTestEndpoints(Action<IEndpointRouteBuilder> Map);

/// <summary>
/// The route builder the test endpoints are mapped on. Its endpoints aren't among the ones the
/// server registers for itself, so whoever lists endpoints has to ask for both.
/// </summary>
internal sealed class TestRoutes
{
    public IEndpointRouteBuilder? Builder { get; set; }

    /// <summary>Every endpoint the server maps: its own, and the ones a test added.</summary>
    public static IEnumerable<RouteEndpoint> AllEndpoints(IServiceProvider services) =>
        services.GetServices<EndpointDataSource>()
            .Concat(services.GetRequiredService<TestRoutes>().Builder?.DataSources ?? [])
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>();
}
