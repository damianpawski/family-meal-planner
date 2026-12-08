using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MealPlanner.Data;

/// <summary>Someone's membership of a family (ADR 10).</summary>
public sealed class Person : IFamilyRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FamilyId { get; init; }

    public required Guid AccountId { get; init; }

    public required string DisplayName { get; set; }

    public bool IsOwner { get; set; }

    public long Counter { get; set; }

    public Guid? UpdatedBy { get; set; }
}

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> person)
    {
        person.HasAlternateKey(p => new { p.FamilyId, p.Id });
        person.HasOne<Family>().WithMany().HasForeignKey(p => p.FamilyId).OnDelete(DeleteBehavior.Cascade);

        // Restrict, so deleting an account can't silently take a person with it: removing a
        // person is a change to the family, which has to be recorded like any other.
        person.HasOne<Account>().WithMany().HasForeignKey(p => p.AccountId).OnDelete(DeleteBehavior.Restrict);

        // One family at a time (DOM-01).
        person.HasIndex(p => p.AccountId).IsUnique();

        // At most one owner in a family (DOM-02).
        person.HasIndex(p => p.FamilyId).IsUnique().HasFilter("is_owner");
    }
}
