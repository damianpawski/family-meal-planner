using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server.Domain;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Server.Features.Families.GetFamily;

/// <summary><c>GET /api/family</c>: the people of the family and its open invites (ACC-50).</summary>
internal static class GetFamilyEndpoint
{
    public static IEndpointRouteBuilder MapGetFamily(this IEndpointRouteBuilder api)
    {
        // For everyone in the family: only the actions on the list are the owner's (ACC-02).
        // Both reads are limited to the signed-in person's family by the context (ADR 6), and
        // by what a family may hold: 12 people and 10 open invites (LIM-11, LIM-12).
        api.MapGet("/family", async (MealPlannerDbContext db, TimeProvider clock, CancellationToken cancellationToken) =>
        {
            // Ids are UUID v7, which sort by the millisecond they were made in: the order they joined.
            var people = await db.Set<Person>()
                .OrderBy(person => person.Id)
                .Select(person => new PersonSummary(person.Id, person.DisplayName, person.IsOwner))
                .ToListAsync(cancellationToken);
            var invites = await db.Set<Invite>()
                .Where(Invites.IsOpen(clock.GetUtcNow()))
                .OrderBy(invite => invite.Id)
                .Select(invite => new InviteSummary(invite.Id, invite.Email, invite.ExpiresAt))
                .ToListAsync(cancellationToken);
            return new FamilyResponse(people, invites);
        });
        return api;
    }
}
