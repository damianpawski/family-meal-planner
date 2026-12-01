using IPNetwork = System.Net.IPNetwork;
using Microsoft.AspNetCore.HttpOverrides;

namespace MealPlanner.Server;

/// <summary>
/// The proxies whose <c>X-Forwarded-For</c>, <c>-Proto</c> and <c>-Host</c> the server believes
/// (architecture §1). The app is reached from a phone only through a proxy: the tunnel locally,
/// Caddy in production. Without these headers every request looks like plain HTTP from the
/// proxy's address, so HTTPS redirection, HSTS and per-address rate limiting would all be wrong.
/// A request from anywhere else keeps its own address and scheme, so nobody can claim to be
/// another address by sending the headers themselves.
/// </summary>
internal static class TrustedProxies
{
    /// <summary>
    /// The networks the proxies run in, as CIDR ranges separated by spaces, so one environment
    /// variable can set them (<c>ForwardedHeaders__TrustedNetworks</c>). appsettings.json sets
    /// loopback, where the tunnel client runs; M4a adds the Compose network for Caddy.
    /// </summary>
    public const string SettingName = "ForwardedHeaders:TrustedNetworks";

    public static IServiceCollection AddTrustedProxies(this IServiceCollection services)
    {
        // Read when the options are first used, not now, so settings added by the host's
        // configuration sources later (tests, environment variables) still apply.
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            // The framework's defaults trust loopback on their own; clearing them makes the
            // setting the only list, so what the setting says is all that's trusted.
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var network in ParseNetworks(configuration[SettingName]))
            {
                options.KnownIPNetworks.Add(network);
            }
        }).ValidateOnStart(); // A wrong setting stops the server as it starts, not at the first request.
        return services;
    }

    /// <summary>Turns the setting's value into the networks to trust.</summary>
    internal static IReadOnlyList<IPNetwork> ParseNetworks(string? setting)
    {
        // An empty list would trust nobody, and behind the tunnel every request would quietly
        // look like plain HTTP from loopback; a mistyped entry would be dropped just as quietly.
        // Both stop the server instead, naming what's wrong.
        var entries = (setting ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (entries.Length == 0)
        {
            throw new InvalidOperationException($"The setting {SettingName} is empty. List the proxies' networks as CIDR ranges, such as \"127.0.0.0/8 ::1/128\".");
        }

        return [.. entries.Select(entry => IPNetwork.TryParse(entry, out var network)
            ? network
            : throw new InvalidOperationException($"The setting {SettingName} has \"{entry}\", which isn't a CIDR range such as 127.0.0.0/8."))];
    }
}
