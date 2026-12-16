using System.Diagnostics;
using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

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
        ILookupNormalizer normalizer,
        TimeProvider clock,
        InviteDelivery delivery,
        CancellationToken cancellationToken)
    {
        var owner = context.Member();
        var address = normalizer.NormalizeEmail(request.Email);
        IResult? refused = null;
        Secret? token = null;

        // All of it inside the write, once the family's lock is held, so that two requests for
        // one address can't both pass. A refusal commits an empty write, which moves the
        // family's counter on and changes nothing else.
        await db.WriteAsync(
            async () =>
            {
                if (await NameOfPersonWithAsync(db, address, cancellationToken) is { } name)
                {
                    refused = Refused($"{name} is already in your family");
                    return;
                }

                if (await HasOpenInviteAsync(db, clock, normalizer, address, cancellationToken))
                {
                    refused = Refused("That address has an invite already. Use Resend to send it again");
                    return;
                }

                // An address that has an account somewhere else, or in no family, is invited
                // like any other, so the owner can't use this to find out who has an account
                // (ACC-23 is M1b's).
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

    // The name of the person of this family whose account has the address, if any. The
    // context limits the people to the family; accounts belong to none.
    private static Task<string?> NameOfPersonWithAsync(MealPlannerDbContext db, string address, CancellationToken cancellationToken) =>
        (from person in db.Set<Person>()
         join account in db.Users on person.AccountId equals account.Id
         where account.NormalizedEmail == address
         select person.DisplayName)
        .FirstOrDefaultAsync(cancellationToken);

    // At most 10 invites are open (LIM-12), so they are read and compared here, the way
    // Identity will compare the address of the account that accepts one.
    private static async Task<bool> HasOpenInviteAsync(
        MealPlannerDbContext db, TimeProvider clock, ILookupNormalizer normalizer, string address, CancellationToken cancellationToken)
    {
        var open = await db.Set<Invite>()
            .Where(Invites.IsOpen(clock.GetUtcNow()))
            .Select(invite => invite.Email)
            .ToListAsync(cancellationToken);
        return open.Any(email => normalizer.NormalizeEmail(email) == address);
    }

    // The request is fine, but the family isn't in a state to take it: 409, not 400.
    private static IResult Refused(string title) => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title);
}
