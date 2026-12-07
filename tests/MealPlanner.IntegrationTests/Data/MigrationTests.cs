using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.IntegrationTests.Data;

public sealed class MigrationTests(PostgresFixture postgres)
{
    // Half of ADR 13's condition for an EF Core upgrade, kept true from here on: the model the
    // app builds is the one the migrations describe. It also fails when an entity changes and
    // its migration is forgotten.
    [Fact]
    public void Model_has_no_changes_the_migrations_miss()
    {
        var options = new DbContextOptionsBuilder<MealPlannerDbContext>();
        options.UseMealPlannerDatabase(postgres.ConnectionString);
        using var db = new MealPlannerDbContext(options.Options);

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
