using Microsoft.AspNetCore.Antiforgery;

namespace MealPlanner.Server;

/// <summary>
/// The group every API endpoint is mapped on, so that a new endpoint gets the rules without
/// asking for them: it needs someone signed in who is in a family (ACC-54), and a request
/// that changes something needs an antiforgery token (ADR 2). An endpoint that is for more
/// people than that says so where it is mapped.
/// </summary>
internal static class Api
{
    public static RouteGroupBuilder MapApiGroup(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");
        api.RequireAuthorization(Sessions.FamilyPolicy);
        api.AddEndpointFilter<AntiforgeryCheck>();
        return api;
    }

    private sealed class AntiforgeryCheck(IAntiforgery antiforgery) : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            var request = context.HttpContext.Request;
            if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
            {
                return await next(context);
            }

            // Reading the request has already refused it, such as a body over the limit. That
            // answer stands, and the handler isn't run.
            if (context.HttpContext.Response.StatusCode >= StatusCodes.Status400BadRequest)
            {
                return Results.Empty;
            }

            return await antiforgery.IsRequestValidAsync(context.HttpContext)
                ? await next(context)
                : Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The antiforgery token is missing or out of date");
        }
    }
}
