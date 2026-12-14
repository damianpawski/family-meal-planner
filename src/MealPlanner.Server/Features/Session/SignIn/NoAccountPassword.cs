using MealPlanner.Data;
using Microsoft.AspNetCore.Identity;

namespace MealPlanner.Server.Features.Session.SignIn;

/// <summary>
/// The password check for an address that has no account. It is done so that such an address
/// isn't refused sooner than a wrong password is, which would show which addresses have
/// accounts. Only the time it takes matters: the result is thrown away, and the sign-in is
/// refused whatever it was.
/// </summary>
internal static class NoAccountPassword
{
    // The hasher takes an account and doesn't look at it.
    private static readonly Account Nobody = new() { TermsVersion = "", TermsAcceptedAt = DateTimeOffset.UnixEpoch };

    // Made once, so that each check costs one hashing, as a real account's does.
    private static string? _hash;

    public static void Check(IPasswordHasher<Account> hasher, string password)
    {
        _hash ??= hasher.HashPassword(Nobody, "stands in for an account's password");
        hasher.VerifyHashedPassword(Nobody, _hash, password);
    }
}
