using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MealPlanner.IntegrationTests;

/// <summary>
/// The real server on Kestrel, so its limits apply as in production, in the Production
/// environment unless a test asks for another, so no development-only behaviour is tested
/// by accident.
/// </summary>
public sealed class ServerFactory : WebApplicationFactory<Program>
{
    private readonly TimeProvider? _clock;
    private readonly string _environment;
    private readonly IReadOnlyDictionary<string, string>? _settings;
    private readonly Action<IServiceCollection>? _services;
    private readonly Action<IEndpointRouteBuilder>? _endpoints;

    /// <param name="clock">Replaces the server's clock.</param>
    /// <param name="settings">Overrides configuration values, as an environment variable would.</param>
    /// <param name="services">Adds or replaces services, for example to observe requests.</param>
    /// <param name="environment">For behaviour that only exists outside Production.</param>
    /// <param name="endpoints">Maps more endpoints that exist only in this test.</param>
    public ServerFactory(
        TimeProvider? clock = null,
        IReadOnlyDictionary<string, string>? settings = null,
        Action<IServiceCollection>? services = null,
        string? environment = null,
        Action<IEndpointRouteBuilder>? endpoints = null)
    {
        _clock = clock;
        _environment = environment ?? Environments.Production;
        _settings = settings;
        _services = services;
        _endpoints = endpoints;
        UseKestrel(0);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        // Production serves the client from the published wwwroot, which a build doesn't
        // have; this serves the built files instead, as a development run does.
        builder.UseStaticWebAssets();
        // The settings the server won't start without, as the AppHost would give them. Nothing
        // listens at this address: a test that sends email points it at Mailpit.
        builder.UseSetting("Email:Host", "localhost");
        builder.UseSetting("Email:Port", "1");
        builder.UseSetting("Email:Security", "None");
        builder.UseSetting("Email:From", "mealplanner@example.com");
        builder.UseSetting("PublicBaseUrl", "https://meals.example.com");
        foreach (var (key, value) in _settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IStartupFilter, TestEndpoints>();
            services.AddSingleton<TestCalls>();
            services.AddSingleton<TestRoutes>();
            if (_endpoints is not null)
            {
                services.AddSingleton(new ExtraTestEndpoints(_endpoints));
            }

            // The test endpoints' request types are checked by a generator of their own, which
            // runs in this project because it only finds the types of the endpoints it compiles.
            services.AddValidation();
            if (_clock is not null)
            {
                services.AddSingleton(_clock);
            }

            _services?.Invoke(services);
        });
    }
}
