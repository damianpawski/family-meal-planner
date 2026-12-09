using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace MealPlanner.IntegrationTests.Abuse;

/// <summary>
/// Finds the API's endpoints from what the server maps, so a new one is found without anyone
/// listing it, and compares them with the registry. The static files and the health
/// endpoints are outside /api and take nothing a person typed.
/// </summary>
internal static class AbuseDiscovery
{
    /// <summary>The keys of the endpoints under /api, one for each method.</summary>
    public static IReadOnlySet<string> ApiEndpoints(IServiceProvider services) =>
        services.GetServices<EndpointDataSource>()
            .Concat(services.GetRequiredService<TestRoutes>().Builder?.DataSources ?? [])
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText is { } pattern && (pattern == "/api" || pattern.StartsWith("/api/", StringComparison.Ordinal)))
            .SelectMany(endpoint =>
            {
                var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [AbuseEndpoint.AnyMethod];
                return methods.Select(method => new AbuseEndpoint(method, endpoint.RoutePattern.RawText!).Key);
            })
            .ToHashSet();

    /// <summary>Endpoints the server maps that have no entry in the registry.</summary>
    public static IReadOnlyList<string> Unregistered(IServiceProvider services, IEnumerable<AbuseEndpoint> registry) =>
        [.. ApiEndpoints(services).Except(registry.Select(entry => entry.Key)).Order()];

    /// <summary>Entries for endpoints the server no longer maps, which would otherwise stay for ever.</summary>
    public static IReadOnlyList<string> Stale(IServiceProvider services, IEnumerable<AbuseEndpoint> registry) =>
        [.. registry.Select(entry => entry.Key).Except(ApiEndpoints(services)).Order()];
}
