using MealPlanner.Contracts;
using Microsoft.AspNetCore.Antiforgery;

namespace MealPlanner.Server.Features.Session.AntiforgeryToken;

/// <summary>
/// <c>GET /api/antiforgery</c>: sets the antiforgery cookie and returns the token to send
/// back in a header. A token is for whoever was signed in when it was asked for, so the app
/// asks again after signing in or out.
/// </summary>
internal static class AntiforgeryTokenEndpoint
{
    public static IEndpointRouteBuilder MapAntiforgeryToken(this IEndpointRouteBuilder api)
    {
        api.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
            new AntiforgeryResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)).AllowAnonymous();
        return api;
    }
}
