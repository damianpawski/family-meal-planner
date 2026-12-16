using MealPlanner.Data;
using MealPlanner.Server.Domain;

namespace MealPlanner.Server.Features.Families.CancelInvite;

/// <summary><c>DELETE /api/invites/{id}</c>: the owner cancels an open invite (ACC-02, ACC-21).</summary>
internal static class CancelInviteEndpoint
{
    public static IEndpointRouteBuilder MapCancelInvite(this IEndpointRouteBuilder api)
    {
        api.MapDelete("/invites/{id:guid}", CancelAsync).RequireOwner();
        return api;
    }

    private static async Task<IResult> CancelAsync(
        Guid id, MealPlannerDbContext db, Invites invites, CancellationToken cancellationToken)
    {
        var cancelled = false;

        // The invite stays as a row, now ended, so there is nothing to leave a tombstone for.
        await db.WriteAsync(
            async () =>
            {
                if (await invites.FindOpenAsync(db, id, cancellationToken) is { } invite)
                {
                    invites.Cancel(invite);
                    cancelled = true;
                }
            },
            cancellationToken);

        return cancelled ? Results.NoContent() : InviteAnswers.NotOpen();
    }
}
