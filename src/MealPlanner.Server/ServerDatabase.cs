using MealPlanner.Data;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Server;

/// <summary>The database, for the web server and for the <c>mealplanner</c> commands.</summary>
internal static class ServerDatabase
{
    // The database resource's name in the AppHost, which sets ConnectionStrings:mealplanner.
    private const string ConnectionStringName = "mealplanner";

    public static IServiceCollection AddServerDatabase(this IServiceCollection services) =>
        services.AddDbContext<MealPlannerDbContext>((provider, options) => options.UseMealPlannerDatabase(
            provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionStringName} isn't set.")));
}
