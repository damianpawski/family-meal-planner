using MealPlanner.Contracts;

namespace MealPlanner.IntegrationTests;

// Request types that exist only in tests, to give the server's request rules something to
// act on, as the endpoints of TestEndpoints do. The attributes and limits are the app's own.
internal sealed record TestProfile(
    [property: TextLength(Limits.NameCharacters)] string Name,
    [property: TextLength(Limits.NameCharacters)] string Parent);

internal sealed record TestRaw(Secret Value);

internal sealed record TestCredentials(
    [property: TokenShape] Secret Token,
    [property: PasswordLength] Password Password);

/// <summary>Counts how often a test endpoint's handler ran, which a refused request must not do.</summary>
internal sealed class TestCalls
{
    private int _count;

    public int Count => _count;

    public void Record() => Interlocked.Increment(ref _count);
}
