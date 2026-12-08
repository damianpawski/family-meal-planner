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
        using var db = postgres.CreateDbContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }
}
