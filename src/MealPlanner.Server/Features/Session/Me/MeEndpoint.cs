using MealPlanner.Contracts;
using Microsoft.AspNetCore.Http.Features;

namespace MealPlanner.Server.Features.Session.Me;

/// <summary><c>GET /api/me</c>: who is signed in, and in which family.</summary>
internal static class MeEndpoint
{
    public static IEndpointRouteBuilder MapMe(this IEndpointRouteBuilder api)
    {
        // Everything it says was read by the session check, so it asks the database nothing.
        api.MapGet("/me", (HttpContext context) =>
        {
            var membership = context.Features.GetRequiredFeature<SignedIn>().Membership;
            return new MeResponse(membership is null
                ? null
                : new FamilyMembership(
                    membership.PersonId, membership.DisplayName, membership.IsOwner, membership.FamilyName, membership.TimeZone));
        }).WithMetadata(new WithoutFamily());
        return api;
    }
}
