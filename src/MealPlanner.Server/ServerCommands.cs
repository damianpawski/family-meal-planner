namespace MealPlanner.Server;

/// <summary>
/// The server executable's command line. Without a command it serves the app; with
/// <c>migrate</c> it brings the database schema up to date and exits (D6); with
/// <c>create-family</c> it makes a family and invites its owner (ACC-10). Host options such as
/// <c>--urls</c> or <c>--environment=Production</c> may be given to the server and to
/// <c>migrate</c> and become configuration; <c>create-family</c> takes only its own options.
/// </summary>
public sealed class ServerCommands(
    Func<string[], Task<int>> serve, Func<string[], Task<int>> migrate, Func<string[], Task<int>> createFamily)
{
    /// <summary>The exit code for a command line that isn't understood.</summary>
    public const int Refused = 2;

    private const string Migrate = "migrate";
    private const string CreateFamily = "create-family";

    public static IReadOnlyList<string> Names { get; } = [Migrate, CreateFamily];

    public Task<int> RunAsync(string[] args, TextWriter error) => args switch
    {
        [] => serve(args),
        [var first, ..] when first.StartsWith('-') => serve(args),
        [Migrate, .. var hostArgs] => migrate(hostArgs),
        [CreateFamily, .. var options] => createFamily(options),
        [var unknown, ..] => RefuseAsync(unknown, error),
    };

    private static async Task<int> RefuseAsync(string command, TextWriter error)
    {
        await error.WriteLineAsync($"Unknown command '{command}'. Commands: {string.Join(", ", Names)}. Without a command, the server serves the app.");
        return Refused;
    }
}
