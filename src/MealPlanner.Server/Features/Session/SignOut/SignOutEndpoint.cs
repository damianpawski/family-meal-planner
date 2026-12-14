using MealPlanner.Data;
using Microsoft.AspNetCore.Identity;

namespace MealPlanner.Server.Features.Session.SignOut;

/// <summary><c>DELETE /api/session</c>: end the session on this device (ACC-35).</summary>
internal static class SignOutEndpoint
{
    public static IEndpointRouteBuilder MapSignOut(this IEndpointRouteBuilder api)
    {
        // For anyone, so that signing out of a session that has already ended still works, with
        // a token asked for since: the one from before belongs to the person who was signed in.
        api.MapDelete("/session", async (SignInManager<Account> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).AllowAnonymous();
        return api;
    }
}
