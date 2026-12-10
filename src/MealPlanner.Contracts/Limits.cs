namespace MealPlanner.Contracts;

/// <summary>
/// The numbers of the spec's limits table (0.3b) that requests are checked against. The
/// server and the app both read them from here, so what the app hints at is what the server
/// enforces (SEC-01).
/// </summary>
public static class Limits
{
    /// <summary>LIM-08: a name (family, person) is 1 to this many characters, as a person sees them.</summary>
    public const int NameCharacters = 80;

    /// <summary>LIM-11: people in a family.</summary>
    public const int PeopleInFamily = 12;

    /// <summary>LIM-12: invites open at once.</summary>
    public const int OpenInvites = 10;

    /// <summary>LIM-12 and ACC-21: how long an invite can be used.</summary>
    public const int InviteValidDays = 7;

    /// <summary>LIM-17: an email address.</summary>
    public const int EmailCharacters = 254;

    /// <summary>LIM-18: a password, in Unicode code points (SEC-03).</summary>
    public const int PasswordCodePoints = 128;
}
