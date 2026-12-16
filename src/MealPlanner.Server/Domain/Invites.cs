using System.Buffers.Text;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using MealPlanner.Contracts;
using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Server.Domain;

/// <summary>Why a family can't be given another invite.</summary>
internal enum InviteRefusal
{
    /// <summary>The family has as many people as it can (LIM-11).</summary>
    FamilyIsFull,

    /// <summary>The family has as many open invites as it can (LIM-12).</summary>
    TooManyOpenInvites,
}

/// <summary>The token of a new invite, or why there is none.</summary>
internal readonly record struct IssuedInvite(Secret? Token, InviteRefusal? Refusal);

/// <summary>Issues the invites that are the only way into a family (ACC-20).</summary>
internal sealed class Invites(TimeProvider clock)
{
    private const int TokenBytes = 32;

    /// <summary>
    /// Adds an invite to a family, as part of the write in progress. The write holds the
    /// family's lock, so two invites issued at once are counted one after the other.
    /// </summary>
    /// <param name="db">A context inside a write of the family.</param>
    /// <param name="familyId">The family of that write.</param>
    /// <param name="email">The invited address.</param>
    /// <param name="invitedBy">The person who sends it; null for a new family's owner.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IssuedInvite> IssueAsync(
        MealPlannerDbContext db, Guid familyId, string email, Guid? invitedBy, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        if (await RefusalAsync(db, now, cancellationToken) is { } refusal)
        {
            return new IssuedInvite(null, refusal);
        }

        var token = NewToken();
        db.Add(new Invite
        {
            FamilyId = familyId,
            Email = email,
            TokenHash = Hash(token),
            InvitedBy = invitedBy,
            IsOwnerInvite = invitedBy is null,
            ExpiresAt = now.AddDays(Limits.InviteValidDays),
        });
        return new IssuedInvite(token, null);
    }

    /// <summary>
    /// An open invite of the current family, or null. Another family's invite, and one that
    /// is used, cancelled or expired, all look the same: there is none (SEC-06).
    /// </summary>
    public Task<Invite?> FindOpenAsync(MealPlannerDbContext db, Guid id, CancellationToken cancellationToken) =>
        db.Set<Invite>().Where(IsOpen(clock.GetUtcNow())).SingleOrDefaultAsync(invite => invite.Id == id, cancellationToken);

    /// <summary>
    /// Gives an invite a new token and 7 days from now. The link that was sent before stops
    /// working, because only the new token's hash is kept.
    /// </summary>
    /// <returns>The new token, which only the email to the invited person carries.</returns>
    public Secret Renew(Invite invite)
    {
        var token = NewToken();
        invite.TokenHash = Hash(token);
        invite.ExpiresAt = clock.GetUtcNow().AddDays(Limits.InviteValidDays);
        return token;
    }

    /// <summary>Ends an invite, so that its link no longer works and it no longer counts as open.</summary>
    public void Cancel(Invite invite) => invite.CancelledAt = clock.GetUtcNow();

    /// <summary>What is stored of a token: never the token itself.</summary>
    public static byte[] Hash(Secret token) => SHA256.HashData(Encoding.UTF8.GetBytes(token.Value!));

    /// <summary>
    /// An invite that can still be accepted. At the moment it expires it is no longer open:
    /// 7 days and not longer (ACC-21). The limit on open invites and the list of them both
    /// count by this, so they can't disagree.
    /// </summary>
    public static Expression<Func<Invite, bool>> IsOpen(DateTimeOffset now) =>
        invite => invite.UsedAt == null && invite.CancelledAt == null && invite.ExpiresAt > now;

    private static Secret NewToken() => new(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes)));

    // Why the current family can't have one more invite, or null when it can. The context's
    // family filter limits every count to that family.
    private static async Task<InviteRefusal?> RefusalAsync(
        MealPlannerDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // First, because cancelling an invite wouldn't help a family that is full.
        if (await db.Set<Person>().CountAsync(cancellationToken) >= Limits.PeopleInFamily)
        {
            return InviteRefusal.FamilyIsFull;
        }

        var open = await db.Set<Invite>().CountAsync(IsOpen(now), cancellationToken);
        return open >= Limits.OpenInvites ? InviteRefusal.TooManyOpenInvites : null;
    }
}
