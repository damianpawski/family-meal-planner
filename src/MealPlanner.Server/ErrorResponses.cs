using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;

namespace MealPlanner.Server;

/// <summary>
/// What a caller gets when a request fails (SEC-09): ProblemDetails with a ref of 8 hex
/// characters, the same ref that's in the server log next to the exception, and no internal
/// details. The CSP and the other headers are on it like on any response.
/// </summary>
internal static partial class ErrorResponses
{
    public const string Title = "Something went wrong";

    private const string RefKey = "ref";

    public static IServiceCollection AddErrorResponses(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            // Only a failure of ours has a ref. A refused request (a 413, a 404) has nothing
            // in the log to look up.
            if (context.Exception is null or BadHttpRequestException)
            {
                return;
            }

            var problem = context.ProblemDetails;
            problem.Title = Title;
            problem.Extensions[RefKey] = RefFor(context.HttpContext);
            // The default adds the whole trace id; the ref is its start, which is what a
            // person can read out.
            problem.Extensions.Remove("traceId");
            // The exception's text and stack show file paths and SQL; a developer wants them,
            // a person on the internet mustn't get them.
            problem.Detail = context.HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment()
                ? context.Exception.ToString()
                : null;
        });
        services.AddExceptionHandler<ErrorLog>();
        return services;
    }

    /// <summary>Early, so it catches what every middleware after it throws.</summary>
    public static IApplicationBuilder UseErrorResponses(this IApplicationBuilder app) =>
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            // A request Kestrel refused, such as a body over the limit, keeps its own status
            // (413, 400): it's the caller's mistake, not ours.
            StatusCodeSelector = exception => exception is BadHttpRequestException bad
                ? bad.StatusCode
                : StatusCodes.Status500InternalServerError,
            // ErrorLog writes the line that has the ref. The middleware's own line for the same
            // exception has none, and a search by ref would find one of the two.
            SuppressDiagnosticsCallback = context => context.Exception is not BadHttpRequestException,
        });

    /// <summary>
    /// The first 8 characters of the request's trace id, in capitals as the person reads them
    /// out ("4F2A91C0"). One search for it in the logs finds the trace. Four characters would
    /// repeat after a few hundred errors. Worked out once for each request, because without
    /// tracing the id would be a new random one every time it's asked for.
    /// </summary>
    internal static string RefFor(HttpContext context)
    {
        if (context.Items.TryGetValue(RefKey, out var known))
        {
            return (string)known!;
        }

        var traceId = Activity.Current?.TraceId ?? ActivityTraceId.CreateRandom();
        var reference = traceId.ToString()[..8].ToUpperInvariant();
        context.Items[RefKey] = reference;
        return reference;
    }

    /// <summary>
    /// Writes the exception to the log with its ref, then leaves the response to the
    /// ProblemDetails above.
    /// </summary>
    private sealed partial class ErrorLog(ILogger<ErrorLog> logger) : IExceptionHandler
    {
        public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            // Not ours: the caller's mistake, or a caller who left.
            if (exception is not BadHttpRequestException
                && !(exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested))
            {
                RequestFailed(exception, RefFor(httpContext));
            }

            return ValueTask.FromResult(false);
        }

        [LoggerMessage(Level = LogLevel.Error, Message = "The request failed. Ref {Ref}")]
        private partial void RequestFailed(Exception exception, string @ref);
    }
}
