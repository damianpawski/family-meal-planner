using MealPlanner.Contracts;
using MealPlanner.Data;
using Microsoft.AspNetCore.Identity;

namespace MealPlanner.Server.Features.Session.SignIn;

/// <summary><c>POST /api/session</c>: sign in with email and password (ACC-30).</summary>
internal static class SignInEndpoint
{
    // One message for every failure, so it doesn't say which addresses have an account.
    private const string Refusal = "Email or password is wrong";

    public static IEndpointRouteBuilder MapSignIn(this IEndpointRouteBuilder api)
    {
        api.MapPost("/session", async (SignInRequest request, UserManager<Account> accounts, SignInManager<Account> signIn) =>
        {
            var account = await accounts.FindByEmailAsync(request.Email);
            // No lockout: ACC-31 is M1b's, and Identity's own would tell which addresses
            // have accounts (open point 7 of the M1a plan).
            if (account is null
                || !(await signIn.CheckPasswordSignInAsync(account, request.Password.Value!, lockoutOnFailure: false)).Succeeded)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: Refusal);
            }

            // Persistent, so that closing the app doesn't end the session.
            await signIn.SignInAsync(account, isPersistent: true);
            return Results.NoContent();
        }).AllowAnonymous();
        return api;
    }
}
