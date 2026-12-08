using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MealPlanner.Data;

/// <summary>
/// How someone signs in. It belongs to no family: membership is <see cref="Person"/>, so an
/// account stays when its person is removed from a family (ADR 10, ACC-54).
/// </summary>
public sealed class Account : IdentityUser<Guid>
{
    public Account() => Id = Guid.CreateVersion7();

    /// <summary>The version of the terms agreed to on joining (ACC-22).</summary>
    public required string TermsVersion { get; set; }

    public required DateTimeOffset TermsAcceptedAt { get; set; }
}

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> account)
    {
        // Every account comes from an invite, so it has an address. NOT NULL matters,
        // because a unique index lets any number of NULLs in.
        account.Property(a => a.Email).IsRequired();
        account.Property(a => a.NormalizedEmail).IsRequired();

        // The database, not a check made first, settles two families inviting one address
        // at the same moment (DOM-01). Identity's index on this column isn't unique.
        account.HasIndex(a => a.NormalizedEmail).IsUnique().HasDatabaseName("ix_account_normalized_email");
        account.HasIndex(a => a.NormalizedUserName).HasDatabaseName("ix_account_normalized_user_name");
    }
}
