using System.Text.Json.Serialization;

namespace MealPlanner.Server;

/// <summary>
/// How a request is read and checked before any handler runs (SEC-01, SEC-06): the request
/// types, with the limits they carry from <c>MealPlanner.Contracts</c>, are validated by
/// ASP.NET Core's built-in validation, and a request that fails is refused as a whole.
/// </summary>
internal static class RequestValidation
{
    public static IServiceCollection AddRequestValidation(this IServiceCollection services)
    {
        // The source generator behind this finds the request types of the endpoints in this
        // project, including types from MealPlanner.Contracts.
        services.AddValidation();

        // A field the request type doesn't have is refused instead of ignored, so "owner": true
        // can't ride along on a request that was never meant to take it (SEC-06).
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            // Before validation, so the limits count the text as it will be stored (SEC-03).
            options.SerializerOptions.Converters.Add(new TextJsonConverter());
        });
        return services;
    }
}
