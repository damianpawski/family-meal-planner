using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.IntegrationTests.Data;

// The tests share one database, so each makes its own families.
public sealed class FamilyWriteTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Write_bumps_the_counter_once_and_stamps_every_row_with_it()
    {
        var family = await CreateFamilyAsync();

        await WriteAsync(family, async db =>
        {
            db.Add(NewDish(family, "Soup"));
            // A second save inside one write, as Identity's UserManager makes one.
            await db.SaveChangesAsync(Cancellation);
            db.Add(NewDish(family, "Tacos"));
        });

        Assert.Equal(2, (await ReadFamilyAsync(family)).ChangeCounter);
        Assert.Equal([2L, 2L], (await ReadDishesAsync(family)).Select(d => d.Counter));
    }

    [Fact]
    public async Task Write_that_fails_leaves_the_counter_unchanged()
    {
        var family = await CreateFamilyAsync();

        await Assert.ThrowsAsync<TimeoutException>(() => WriteAsync(family, async db =>
        {
            db.Add(NewDish(family, "Soup"));
            await db.SaveChangesAsync(Cancellation);
            throw new TimeoutException();
        }));

        Assert.Equal(1, (await ReadFamilyAsync(family)).ChangeCounter);
        Assert.Empty(await ReadDishesAsync(family));
    }

    [Fact]
    public async Task Deleting_a_row_writes_a_tombstone_with_the_writes_counter()
    {
        var family = await CreateFamilyAsync();
        var dish = NewDish(family, "Soup");
        await WriteAsync(family, db => AddAsync(db, dish));

        await WriteAsync(family, async db => db.Remove(await db.Set<TestDish>().SingleAsync(d => d.Id == dish.Id, Cancellation)));

        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(family);
        var tombstone = await db.Set<Tombstone>().SingleAsync(Cancellation);
        Assert.Equal(("testDish", dish.Id, 3L), (tombstone.Entity, tombstone.Id, tombstone.Counter));
    }

    [Fact]
    public async Task Write_by_a_person_stamps_their_id_and_write_by_a_command_leaves_updated_by_empty()
    {
        var family = await CreateFamilyAsync();
        var maria = Guid.CreateVersion7();
        var dish = NewDish(family, "Soup");
        // As if a request had sent the field: the write path overwrites it (SEC-06).
        dish.UpdatedBy = Guid.CreateVersion7();

        await WriteAsync(family, db => AddAsync(db, dish), maria);
        Assert.Equal(maria, (await ReadDishesAsync(family)).Single().UpdatedBy);

        await WriteAsync(family, async db => (await db.Set<TestDish>().SingleAsync(Cancellation)).Name = "Broth");
        var renamed = (await ReadDishesAsync(family)).Single();
        Assert.Equal((null, 3L), (renamed.UpdatedBy, renamed.Counter));
    }

    [Fact]
    public async Task Family_counter_changes_only_when_its_settings_change()
    {
        var family = await CreateFamilyAsync();

        await WriteAsync(family, db => AddAsync(db, NewDish(family, "Soup")));
        Assert.Equal(1, (await ReadFamilyAsync(family)).Counter);

        await WriteAsync(family, async db => (await db.Set<Family>().SingleAsync(Cancellation)).Name = "Rivera-Cruz");
        var renamed = await ReadFamilyAsync(family);
        Assert.Equal((3L, 3L), (renamed.Counter, renamed.ChangeCounter));
    }

    [Fact]
    public async Task SYNC_20_a_save_based_on_an_older_counter_is_refused()
    {
        var family = await CreateFamilyAsync();
        var dish = NewDish(family, "Soup");
        await WriteAsync(family, db => AddAsync(db, dish));
        var seen = dish.Counter;
        await WriteAsync(family, async db => (await db.Set<TestDish>().SingleAsync(Cancellation)).Name = "Broth");

        // As a handler will: save against the counter the person saw, not the one just read.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => WriteAsync(family, async db =>
        {
            var current = await db.Set<TestDish>().SingleAsync(Cancellation);
            db.Entry(current).Property(d => d.Counter).OriginalValue = seen;
            current.Name = "Stew";
        }));

        Assert.Equal("Broth", (await ReadDishesAsync(family)).Single().Name);
    }

    [Fact]
    public async Task Parallel_writes_to_one_family_get_distinct_counters_and_never_deadlock()
    {
        var family = await CreateFamilyAsync();
        var shared = NewDish(family, "Soup");
        await WriteAsync(family, db => AddAsync(db, shared));

        // Each also changes the same record, which is where writes without the family's lock
        // would wait for each other or overwrite.
        await Task.WhenAll(Enumerable.Range(0, 10).Select(i => Task.Run(
            () => WriteAsync(family, async db =>
            {
                db.Add(NewDish(family, $"Dish {i}"));
                (await db.Set<TestDish>().SingleAsync(d => d.Id == shared.Id, Cancellation)).Name = $"Soup {i}";
            }),
            Cancellation)));

        var added = (await ReadDishesAsync(family)).Where(d => d.Id != shared.Id).Select(d => d.Counter).Order();
        Assert.Equal(Enumerable.Range(3, 10).Select(i => (long)i), added);
        Assert.Equal(12, (await ReadFamilyAsync(family)).ChangeCounter);
    }

    [Fact]
    public async Task Saving_a_familys_row_outside_a_write_is_refused()
    {
        var family = await CreateFamilyAsync();
        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(family);
        db.Add(NewDish(family, "Soup"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Cancellation));

        Assert.Empty(await ReadDishesAsync(family));
    }

    [Fact]
    public async Task DOM_10_write_cannot_set_another_familys_id()
    {
        var ours = await CreateFamilyAsync();
        var theirs = await CreateFamilyAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => WriteAsync(ours, db => AddAsync(db, NewDish(theirs, "Soup"))));

        Assert.Empty(await ReadDishesAsync(theirs));
    }

    [Fact]
    public async Task DOM_10_write_cannot_change_another_familys_row()
    {
        var ours = await CreateFamilyAsync();
        var theirs = await CreateFamilyAsync();
        var dish = NewDish(theirs, "Soup");
        await WriteAsync(theirs, db => AddAsync(db, dish));

        // Their record's id under our family, without having read it.
        // The counter is right, so only the family can stop it.
        var forged = new TestDish { Id = dish.Id, FamilyId = ours, Name = "Mine now", Counter = dish.Counter };
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => WriteAsync(ours, db =>
        {
            db.Update(forged);
            return Task.CompletedTask;
        }));

        Assert.Equal("Soup", (await ReadDishesAsync(theirs)).Single().Name);
    }

    [Fact]
    public async Task Write_refuses_to_start_with_records_already_read()
    {
        var family = await CreateFamilyAsync();
        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(family);
        await db.Set<Family>().SingleAsync(Cancellation);

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.WriteAsync(() => Task.CompletedTask, Cancellation));

        Assert.Equal(1, (await ReadFamilyAsync(family)).ChangeCounter);
    }

    private static TestDish NewDish(Guid family, string name) => new() { FamilyId = family, Name = name };

    private static Task AddAsync(TestModelDbContext db, TestDish dish)
    {
        db.Add(dish);
        return Task.CompletedTask;
    }

    private async Task<Guid> CreateFamilyAsync()
    {
        await using var db = postgres.CreateTestModelDbContext();
        var family = new Family { Name = "Rivera", TimeZone = "Europe/Warsaw" };
        await db.CreateFamilyAsync(family, () => Task.CompletedTask, Cancellation);
        return family.Id;
    }

    private async Task WriteAsync(Guid family, Func<TestModelDbContext, Task> work, Guid? person = null)
    {
        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(family, person);
        await db.WriteAsync(() => work(db), Cancellation);
    }

    private async Task<Family> ReadFamilyAsync(Guid family)
    {
        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(family);
        return await db.Set<Family>().SingleAsync(Cancellation);
    }

    private async Task<List<TestDish>> ReadDishesAsync(Guid family)
    {
        await using var db = postgres.CreateTestModelDbContext();
        db.UseFamily(family);
        return await db.Set<TestDish>().OrderBy(d => d.Name).ToListAsync(Cancellation);
    }
}
