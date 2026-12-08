using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Data;

/// <summary>
/// The app's tables. Identity's user context, not its role context, because there are no
/// roles: the owner is a flag on <see cref="Person"/>.
/// </summary>
public sealed class MealPlannerDbContext(DbContextOptions<MealPlannerDbContext> options)
    : IdentityUserContext<Account, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Identity names its tables itself, which the snake_case convention leaves alone. The
        // account goes first: the foreign keys of the other three take its table name for
        // their own names at the moment they are renamed.
        builder.Entity<Account>().ToTable("account");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("account_claim");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("account_login");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("account_token");

        builder.ApplyConfigurationsFromAssembly(typeof(MealPlannerDbContext).Assembly);
    }
}
