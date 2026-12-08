using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MealPlanner.Data;

/// <summary>
/// The record of a deletion, so a phone that still holds the deleted record can remove it
/// (sync contract §6).
/// </summary>
public sealed class Tombstone : IFamilyRow
{
    public required Guid FamilyId { get; init; }

    /// <summary>The kind of record that was deleted.</summary>
    public required string Entity { get; init; }

    /// <summary>The id the deleted record had.</summary>
    public required Guid Id { get; init; }

    public required long Counter { get; init; }
}

internal sealed class TombstoneConfiguration : IEntityTypeConfiguration<Tombstone>
{
    public void Configure(EntityTypeBuilder<Tombstone> tombstone)
    {
        tombstone.HasKey(t => new { t.FamilyId, t.Entity, t.Id });
        tombstone.HasOne<Family>().WithMany().HasForeignKey(t => t.FamilyId).OnDelete(DeleteBehavior.Cascade);

        // A pull reads a family's deletions after a counter.
        tombstone.HasIndex(t => new { t.FamilyId, t.Counter });
    }
}
