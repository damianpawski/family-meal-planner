using Microsoft.AspNetCore.HttpLogging;

namespace MealPlanner.Server;

/// <summary>
/// One log line for each request, so that a request's trace has a log line even when the
/// code that handled it wrote none.
/// </summary>
internal static class RequestLogging
{
    public static IServiceCollection AddRequestLogging(this IServiceCollection services) =>
        services.AddHttpLogging(options =>
        {
            // A list of what is logged, never of what is left out. The query string, headers
            // and bodies can carry passwords, codes and what people typed. A path is logged
            // as it is, so a secret must never be put in one.
            options.LoggingFields = HttpLoggingFields.RequestMethod
                | HttpLoggingFields.RequestPath
                | HttpLoggingFields.ResponseStatusCode
                | HttpLoggingFields.Duration;
            // One line when the request ends, instead of one for each part.
            options.CombineLogs = true;
        });
}
