using MealPlanner.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace MealPlanner.IntegrationTests.Data;

public sealed class FamilyKeyTests(PostgresFixture postgres)
{
    // ADR 10, read from the model, so a table added later is checked without being listed.
    [Fact]
    public void Every_family_table_has_a_family_id_and_id_key_and_links_to_family_through_it()
    {
        using var db = postgres.CreateDbContext();

        var familyTables = db.Model.GetEntityTypes().Where(IsFamilyTable).ToList();

        // So that a rule that finds nothing can't pass.
        Assert.Superset(
            new HashSet<Type> { typeof(Person), typeof(Invite), typeof(Tombstone) },
            familyTables.Select(table => table.ClrType).ToHashSet());
        Assert.All(familyTables, table =>
        {
            var toFamily = Assert.Single(table.GetForeignKeys(), key => key.PrincipalEntityType.ClrType == typeof(Family));
            Assert.Equal(["FamilyId"], Names(toFamily.Properties));
            Assert.Equal(DeleteBehavior.Cascade, toFamily.DeleteBehavior);

            // A tombstone's key also names the kind of record, and nothing links to it.
            if (table.ClrType != typeof(Tombstone))
            {
                Assert.Contains(table.GetKeys(), key => Names(key.Properties).SequenceEqual(["FamilyId", "Id"]));
            }

            Assert.All(table.GetForeignKeys().Where(key => IsFamilyTable(key.PrincipalEntityType)), link =>
            {
                Assert.Equal("FamilyId", link.Properties[0].Name);
                Assert.Equal(["FamilyId", "Id"], Names(link.PrincipalKey.Properties));
            });
        });
    }

    // ADR 6, read from the model for the same reason. The family itself is filtered by its id.
    [Fact]
    public void Every_family_table_is_filtered_to_the_current_family()
    {
        using var db = postgres.CreateDbContext();

        var filtered = db.Model.GetEntityTypes().Where(table => IsFamilyTable(table) || table.ClrType == typeof(Family));

        Assert.All(filtered, table => Assert.NotEmpty(table.GetDeclaredQueryFilters()));
    }

    private static IEnumerable<string> Names(IReadOnlyList<IProperty> properties) => properties.Select(property => property.Name);

    // Every type but these, so a new table is held to the rules until someone says here that
    // it belongs to no family. Looking for a FamilyId instead would skip the table that
    // forgot one.
    private static bool IsFamilyTable(IEntityType entityType)
    {
        Type[] belongsToNoFamily =
        [
            typeof(Family),
            typeof(Account),
            typeof(IdentityUserClaim<Guid>),
            typeof(IdentityUserLogin<Guid>),
            typeof(IdentityUserToken<Guid>),
        ];

        return !belongsToNoFamily.Contains(entityType.ClrType);
    }
}
