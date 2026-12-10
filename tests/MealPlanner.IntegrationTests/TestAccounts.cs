using MealPlanner.Data;

namespace MealPlanner.IntegrationTests;

internal static class TestAccounts
{
    /// <summary>An account as accepting an invite will make one, without a password.</summary>
    public static Account New(string email) => new()
    {
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        UserName = email,
        NormalizedUserName = email.ToUpperInvariant(),
        TermsVersion = "test",
        TermsAcceptedAt = DateTimeOffset.UnixEpoch,
    };
}
