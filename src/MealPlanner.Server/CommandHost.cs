using MealPlanner.Data;
using MealPlanner.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Server;

/// <summary>
/// What every <c>mealplanner</c> command that works with the database runs in: a host with
/// configuration, logging, telemetry and the database, and no web server.
/// </summary>
internal static class CommandHost
{
    // The database resource's name in the AppHost, which sets ConnectionStrings:mealplanner.
    private const string ConnectionStringName = "mealplanner";

    /// <param name="hostArgs">Host options, which become configuration.</param>
    /// <param name="configure">Adds what the command needs.</param>
    /// <param name="work">The command itself. What it returns is the exit code.</param>
    public static async Task<int> RunAsync(
        string[] hostArgs,
        Action<IHostApplicationBuilder> configure,
        Func<IServiceProvider, CancellationToken, Task<int>> work)
    {
        var builder = Host.CreateApplicationBuilder(hostArgs);
        builder.AddServiceDefaults();
        builder.Services.AddDbContext<MealPlannerDbContext>((services, options) => options.UseMealPlannerDatabase(
            services.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionStringName} isn't set.")));
        configure(builder);

        // Started, not run, so the settings are checked and the telemetry exporters are up
        // before the work. Stopped even when it fails, so that error is flushed too.
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            // Ctrl+C stops the application, which cancels the work.
            var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
            await using var scope = host.Services.CreateAsyncScope();
            return await work(scope.ServiceProvider, stopping);
        }
        finally
        {
            await host.StopAsync();
        }
    }
}
