namespace MealPlanner.Server;

/// <summary>
/// What a caller gets when a request fails, as ProblemDetails with the CSP and the other
/// headers like any response.
/// </summary>
internal static class ErrorResponses
{
    public static IServiceCollection AddErrorResponses(this IServiceCollection services) =>
        services.AddProblemDetails();

    /// <summary>Early, so it catches what every middleware after it throws.</summary>
    public static IApplicationBuilder UseErrorResponses(this IApplicationBuilder app) =>
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            // A request Kestrel refused, such as a body over the limit, keeps its own status
            // (413, 400): it's the caller's mistake, not ours.
            StatusCodeSelector = exception => exception is BadHttpRequestException bad
                ? bad.StatusCode
                : StatusCodes.Status500InternalServerError,
        });
}
