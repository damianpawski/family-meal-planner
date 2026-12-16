namespace MealPlanner.Contracts;

/// <summary>
/// <c>GET /api/family</c>: what Manage family shows, to everyone in the family (ACC-50). The
/// people come in the order they joined.
/// </summary>
public sealed record FamilyResponse(IReadOnlyList<PersonSummary> People, IReadOnlyList<InviteSummary> Invites);

/// <summary>One person of the family, with the owner marked (DOM-02).</summary>
public sealed record PersonSummary(Guid Id, string DisplayName, bool IsOwner);

/// <summary>An invite that can still be accepted: not used, not cancelled and not expired (ACC-21).</summary>
public sealed record InviteSummary(Guid Id, string Email, DateTimeOffset ExpiresAt);

/// <summary><c>POST /api/invites</c>: the address to invite (ACC-20).</summary>
public sealed record InviteRequest([property: TextLength(Limits.EmailCharacters), SingleEmailAddress] string Email);
