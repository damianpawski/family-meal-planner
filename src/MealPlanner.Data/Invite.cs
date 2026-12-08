using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MealPlanner.Data;

/// <summary>An emailed invitation for one address to join a family (ACC-20).</summary>
public sealed class Invite : IFamilyRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FamilyId { get; init; }

    public required string Email { get; init; }

    /// <summary>The SHA-256 of the token in the link. The token itself is never stored.</summary>
    public required byte[] TokenHash { get; set; }

    /// <summary>The person who sent it, empty for a family's first. A label, not a link (ADR 10).</summary>
    public Guid? InvitedBy { get; set; }

    public bool IsOwnerInvite { get; init; }

    public required DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public long Counter { get; set; }

    public Guid? UpdatedBy { get; set; }
}

internal sealed class InviteConfiguration : IEntityTypeConfiguration<Invite>
{
    public void Configure(EntityTypeBuilder<Invite> invite)
    {
        invite.HasAlternateKey(i => new { i.FamilyId, i.Id });
        invite.HasOne<Family>().WithMany().HasForeignKey(i => i.FamilyId).OnDelete(DeleteBehavior.Cascade);

        // The length of an account's address, so an accepted invite always fits one.
        invite.Property(i => i.Email).HasMaxLength(256);

        // Opening a link finds its invite by the token's hash alone.
        invite.HasIndex(i => i.TokenHash).IsUnique();

        // A family's open invites. Expiry isn't in the filter, because an index can't
        // depend on the current time.
        invite.HasIndex(i => i.FamilyId).HasFilter("used_at IS NULL AND cancelled_at IS NULL");
    }
}
