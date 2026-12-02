using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace MealPlanner.Server;

/// <summary>
/// How much of a request the server reads before it refuses it (SEC-02).
/// </summary>
internal static class RequestLimits
{
    /// <summary>
    /// For an ordinary request. The larger limits, 256 KB for a sync batch and 10 MB for a
    /// photo, are set on those endpoints when they arrive.
    /// </summary>
    public const long OrdinaryBodyBytes = 64 * 1024;

    public static IServiceCollection AddRequestLimits(this IServiceCollection services) =>
        // Kestrel stops reading at the limit, whether the size came in Content-Length or in
        // chunks, and the read throws a BadHttpRequestException that UseErrorResponses
        // turns into a 413.
        services.Configure<KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = OrdinaryBodyBytes);
}
