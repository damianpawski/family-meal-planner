using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Server;

/// <summary>
/// <c>mealplanner migrate</c>: applies the migrations the database doesn't have yet, then
/// exits. The AppHost runs it before the server starts (ADR 7).
/// </summary>
internal static class MigrateCommand
{
    public static Task<int> RunAsync(string[] args) => CommandHost.RunAsync(
        args,
        configure: _ => { },
        work: async (services, stopping) =>
        {
            await services.GetRequiredService<MealPlannerDbContext>().Database.MigrateAsync(stopping);
            return 0;
        });
}
