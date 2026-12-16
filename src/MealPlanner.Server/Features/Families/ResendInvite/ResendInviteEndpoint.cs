using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;

namespace MealPlanner.Server.Features.Families.ResendInvite;

/// <summary><c>POST /api/invites/{id}/resend</c>: the owner sends an open invite again (ACC-02, ACC-21).</summary>
internal static class ResendInviteEndpoint
{
    public static IEndpointRouteBuilder MapResendInvite(this IEndpointRouteBuilder api)
    {
        api.MapPost("/invites/{id:guid}/resend", ResendAsync).RequireOwner();
        return api;
    }

    private static async Task<IResult> ResendAsync(
        Guid id,
        HttpContext context,
        MealPlannerDbContext db,
        Invites invites,
        InviteDelivery delivery,
        CancellationToken cancellationToken)
    {
        var owner = context.Member();
        Secret? token = null;
        var address = "";

        await db.WriteAsync(
            async () =>
            {
                if (await invites.FindOpenAsync(db, id, cancellationToken) is { } invite)
                {
                    token = invites.Renew(invite);
                    address = invite.Email;
                }
            },
            cancellationToken);

        // The new token is kept even when the email fails, and the old link is dead either way.
        // The owner can press Resend again.
        return token is { } renewed
            ? await delivery.SendAsync(address, owner, renewed, cancellationToken)
            : InviteAnswers.NotOpen();
    }
}
