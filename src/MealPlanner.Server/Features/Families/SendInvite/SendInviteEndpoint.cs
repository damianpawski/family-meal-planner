using System.Diagnostics;
using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;

namespace MealPlanner.Server.Features.Families.SendInvite;

/// <summary><c>POST /api/invites</c>: the owner invites an address (ACC-02, ACC-20).</summary>
internal static class SendInviteEndpoint
{
    public static IEndpointRouteBuilder MapSendInvite(this IEndpointRouteBuilder api)
    {
        api.MapPost("/invites", SendAsync).RequireOwner();
        return api;
    }

    private static async Task<IResult> SendAsync(
        InviteRequest request,
        HttpContext context,
        MealPlannerDbContext db,
        Invites invites,
        InviteDelivery delivery,
        CancellationToken cancellationToken)
    {
        var owner = context.Member();
        IResult? refused = null;
        Secret? token = null;

        // Inside the write, once the family's lock is held, so that the limits are counted one
        // request after the other. A refusal commits an empty write, which moves the family's
        // counter on and changes nothing else.
        await db.WriteAsync(
            async () =>
            {
                var issued = await invites.IssueAsync(db, owner.FamilyId, request.Email, owner.PersonId, cancellationToken);
                token = issued.Token;
                refused = issued.Refusal switch
                {
                    null => null,
                    InviteRefusal.FamilyIsFull => Refused($"A family has up to {Limits.PeopleInFamily} people, and yours has that many"),
                    InviteRefusal.TooManyOpenInvites => Refused($"There are {Limits.OpenInvites} open invites. Cancel one to invite someone else"),
                    _ => throw new UnreachableException("Every refusal of the invite service has a message."),
                };
            },
            cancellationToken);

        return refused ?? await delivery.SendAsync(request.Email, owner, token!.Value, cancellationToken);
    }

    // The request is fine, but the family isn't in a state to take it: 409, not 400.
    private static IResult Refused(string title) => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title);
}
