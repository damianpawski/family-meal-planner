using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Data;

/// <summary>
/// The app's tables. Identity's user context, not its role context, because there are no
/// roles: the owner is a flag on <see cref="Person"/>. Not sealed, so the integration tests
/// can add stand-ins for tables that later milestones bring.
/// </summary>
public class MealPlannerDbContext(DbContextOptions<MealPlannerDbContext> options)
    : IdentityUserContext<Account, Guid>(options)
{
    private static readonly MethodInfo FilterRows =
        typeof(MealPlannerDbContext).GetMethod(nameof(FilterByFamily), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private Guid? _familyId;

    // Throws rather than matching nothing or everything, so a query that runs before anyone
    // said which family it is for can't pass unnoticed (ADR 6).
    private Guid CurrentFamilyId =>
        _familyId ?? throw new InvalidOperationException($"No family is set. Call {nameof(UseFamily)} first.");

    /// <summary>
    /// Says which family this context works for: the one of the signed-in person, or the one a
    /// <c>mealplanner</c> command names. It can't be changed afterwards.
    /// </summary>
    public void UseFamily(Guid familyId)
    {
        if (_familyId is not null)
        {
            throw new InvalidOperationException("This context already has a family.");
        }

        _familyId = familyId;
    }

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

        // Found from the model, so a new family table is filtered without being listed here.
        var familyTables = builder.Model.GetEntityTypes()
            .Select(entityType => entityType.ClrType)
            .Where(type => type.IsAssignableTo(typeof(IFamilyRow)))
            .ToList();
        foreach (var table in familyTables)
        {
            FilterRows.MakeGenericMethod(table).Invoke(this, [builder]);
        }

        builder.Entity<Family>().HasQueryFilter(family => family.Id == CurrentFamilyId);
    }

    private void FilterByFamily<TRow>(ModelBuilder builder)
        where TRow : class, IFamilyRow =>
        builder.Entity<TRow>().HasQueryFilter(row => row.FamilyId == CurrentFamilyId);
}
