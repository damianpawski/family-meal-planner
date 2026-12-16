using Microsoft.AspNetCore.Authorization;

namespace MealPlanner.Server;

/// <summary>
/// What only the family's owner may do (ACC-02). The server decides it on every request,
/// whatever the app shows or hides (ACC-04). The owner comes from the session check's lookup,
/// not from the cookie, so a hand-over takes effect on the next request (ADR 2).
/// </summary>
internal static class OwnerOnly
{
    /// <summary>The policy's name. The test that finds every owner-only endpoint looks for it.</summary>
    public const string Policy = "OwnerOnly";

    public static AuthorizationBuilder AddOwnerPolicy(this AuthorizationBuilder builder) =>
        builder.AddPolicy(Policy, policy => policy.RequireAuthenticatedUser().AddRequirements(new IsOwner()));

    /// <summary>Limits an endpoint to the owner, on top of what the API group asks of everyone.</summary>
    public static TBuilder RequireOwner<TBuilder>(this TBuilder endpoint)
        where TBuilder : IEndpointConventionBuilder => endpoint.RequireAuthorization(Policy);

    // A requirement that is its own handler needs no registration.
    private sealed class IsOwner : AuthorizationHandler<IsOwner>, IAuthorizationRequirement
    {
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, IsOwner requirement)
        {
            if (context.Resource is HttpContext http && http.Features.Get<SignedIn>()?.Membership is { IsOwner: true })
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}
