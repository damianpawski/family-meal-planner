using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.IntegrationTests.Data;

// Stand-ins for the family tables of later milestones, with a real link between them. The
// app never sees them.
internal sealed class TestDish : IFamilyRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FamilyId { get; init; }

    public required string Name { get; set; }

    public long Counter { get; set; }

    public Guid? UpdatedBy { get; set; }
}

internal sealed class TestIngredient : IFamilyRecord
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid FamilyId { get; init; }

    public required Guid DishId { get; init; }

    public long Counter { get; set; }

    public Guid? UpdatedBy { get; set; }
}

internal sealed class TestModelDbContext(DbContextOptions<MealPlannerDbContext> options) : MealPlannerDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Before the app's own model, so the app treats them as it treats its own tables.
        builder.Entity<TestDish>(dish =>
        {
            dish.HasAlternateKey(d => new { d.FamilyId, d.Id });
            dish.HasOne<Family>().WithMany().HasForeignKey(d => d.FamilyId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<TestIngredient>(ingredient =>
        {
            ingredient.HasAlternateKey(i => new { i.FamilyId, i.Id });
            ingredient.HasOne<Family>().WithMany().HasForeignKey(i => i.FamilyId).OnDelete(DeleteBehavior.Cascade);
            ingredient.HasOne<TestDish>().WithMany()
                .HasForeignKey(i => new { i.FamilyId, i.DishId })
                .HasPrincipalKey(d => new { d.FamilyId, d.Id });
        });

        base.OnModelCreating(builder);
    }
}
