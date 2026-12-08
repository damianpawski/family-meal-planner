using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MealPlanner.IntegrationTests.Data;

// The tests share one database, so each makes its own families.
public sealed class FamilyIsolationTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DOM_10_read_of_another_familys_row_through_the_filter_finds_nothing()
    {
        var ours = await AddFamilyWithDishAsync();
        var theirs = await AddFamilyWithDishAsync();

        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(ours.FamilyId);

        Assert.Equal([ours.Id], await db.Set<TestDish>().Select(d => d.Id).ToListAsync(Cancellation));
        Assert.Null(await db.Set<TestDish>().SingleOrDefaultAsync(d => d.Id == theirs.Id, Cancellation));
        Assert.Equal([ours.FamilyId], await db.Set<Family>().Select(f => f.Id).ToListAsync(Cancellation));
    }

    [Fact]
    public async Task DOM_10_filter_throws_when_no_family_is_set()
    {
        await using var db = postgres.CreateTestModelDbContext();

        await AssertNoFamilyAsync(() => db.Set<TestDish>().ToListAsync(Cancellation));
        await AssertNoFamilyAsync(() => db.Set<Family>().ToListAsync(Cancellation));
    }

    [Fact]
    public async Task DOM_10_link_to_another_familys_row_is_refused_by_the_database()
    {
        var ours = await AddFamilyWithDishAsync();
        var theirs = await AddFamilyWithDishAsync();
        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(ours.FamilyId);

        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.WriteAsync(
            () =>
            {
                db.Add(new TestIngredient { FamilyId = ours.FamilyId, DishId = theirs.Id });
                return Task.CompletedTask;
            },
            Cancellation));
        var refusal = Assert.IsType<PostgresException>(failure.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, refusal.SqlState);
    }

    private static async Task AssertNoFamilyAsync(Func<Task> query)
    {
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.StartsWith("No family is set", failure.GetBaseException().Message, StringComparison.Ordinal);
    }

    private async Task<TestDish> AddFamilyWithDishAsync()
    {
        await using var db = postgres.CreateTestModelDbContext();
        var family = new Family { Name = "Rivera", TimeZone = "Europe/Warsaw" };
        var dish = new TestDish { FamilyId = family.Id, Name = "Soup" };
        await db.CreateFamilyAsync(
            family,
            () =>
            {
                db.Add(dish);
                return Task.CompletedTask;
            },
            Cancellation);
        return dish;
    }
}
