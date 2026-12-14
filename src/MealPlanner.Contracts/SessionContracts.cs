namespace MealPlanner.Contracts;

/// <summary><c>POST /api/session</c>.</summary>
public sealed record SignInRequest(
    [property: TextLength(Limits.EmailCharacters)] string Email,
    [property: PasswordLength] Password Password);

/// <summary>
/// <c>GET /api/me</c>, for someone who is signed in. Without a membership they are in no
/// family (ACC-54).
/// </summary>
public sealed record MeResponse(FamilyMembership? Membership);

/// <summary>Who the signed-in person is in their family.</summary>
public sealed record FamilyMembership(Guid PersonId, string DisplayName, bool IsOwner, string FamilyName, string TimeZone);

/// <summary><c>GET /api/antiforgery</c>.</summary>
public sealed record AntiforgeryResponse(string Token);

public static class AntiforgeryHeader
{
    /// <summary>Every request that changes something carries the token in this header (ADR 2).</summary>
    public const string Name = "X-CSRF-TOKEN";
}
