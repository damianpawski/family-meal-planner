using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;

namespace MealPlanner.Server.Features.Families.CreateFamily;

/// <summary>
/// <c>mealplanner create-family</c>, the only way a family is made: there is no page or API for
/// it, so it can't be reached from the internet (ACC-10).
/// </summary>
internal static class CreateFamilyCommand
{
    public const string Usage = "Usage: mealplanner create-family --name <name> --owner <email> --time-zone <IANA id>";

    public static Task<int> RunAsync(string[] args) => RunAsync(args, Console.Out, Console.Error);

    /// <param name="args">The command's options.</param>
    /// <param name="output">Where it says what it did.</param>
    /// <param name="error">Where it says what it couldn't do.</param>
    /// <param name="overrides">For tests: replaces settings or services.</param>
    public static async Task<int> RunAsync(
        string[] args, TextWriter output, TextWriter error, Action<IHostApplicationBuilder>? overrides = null)
    {
        if (!CreateFamilyRequest.TryRead(args, out var request, out var problem))
        {
            await error.WriteLineAsync(problem);
            await error.WriteLineAsync(Usage);
            return ServerCommands.Refused;
        }

        string[] reasons = [.. request.Problems()];
        if (reasons.Length > 0)
        {
            foreach (var reason in reasons)
            {
                await error.WriteLineAsync(reason);
            }

            return ServerCommands.Refused;
        }

        return await CommandHost.RunAsync(
            hostArgs: [],
            configure: builder =>
            {
                // The command's own lines are its report, without the host's and EF Core's.
                builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
                builder.Services.AddSingleton(TimeProvider.System);
                builder.Services.AddEmail();
                builder.Services.AddSingleton<Invites>();
                builder.Services.AddScoped<CreateFamilyHandler>();
                overrides?.Invoke(builder);
            },
            work: (services, stopping) =>
                services.GetRequiredService<CreateFamilyHandler>().RunAsync(request, output, error, stopping));
    }
}
