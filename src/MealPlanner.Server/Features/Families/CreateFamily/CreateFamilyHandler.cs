using System.Diagnostics;
using MealPlanner.Contracts;
using MealPlanner.Data;
using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MealPlanner.Server.Features.Families.CreateFamily;

/// <summary>Makes the family and the owner's invite, then emails it (ACC-10, ACC-11).</summary>
internal sealed class CreateFamilyHandler(MealPlannerDbContext db, Invites invites, InviteEmails emails, IEmailSender sender)
{
    public const int Failed = 1;

    public async Task<int> RunAsync(
        CreateFamilyRequest request, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        // As Identity will write it when the invite is accepted, so the letter case of an
        // address makes no difference.
        var normalised = new UpperInvariantLookupNormalizer().NormalizeEmail(request.OwnerEmail);
        if (await db.Users.AnyAsync(account => account.NormalizedEmail == normalised, cancellationToken))
        {
            error.WriteLine($"{request.OwnerEmail} already has an account, so no family was created.");
            return Failed;
        }

        var family = new Family { Name = request.Name, TimeZone = request.TimeZone };
        IssuedInvite invite = default;
        await db.CreateFamilyAsync(
            family,
            async () => invite = await invites.IssueAsync(db, family.Id, request.OwnerEmail, invitedBy: null, cancellationToken),
            cancellationToken);
        var token = invite.Token ?? throw new UnreachableException("A new family is within every limit.");

        // Only now, with the family's lock released: a slow mail server must not hold it.
        try
        {
            await sender.SendAsync(emails.Compose(request.OwnerEmail, family.Name, invitedBy: null, token), cancellationToken);
        }
        catch (Exception failure)
        {
            error.WriteLine(
                $"Created the family \"{family.Name}\", but the invite email to {request.OwnerEmail} wasn't sent: {failure.Message}");
            return Failed;
        }

        output.WriteLine(
            $"Created the family \"{family.Name}\" ({family.TimeZone}) and emailed {request.OwnerEmail} an invite, valid for {Limits.InviteValidDays} days.");
        return 0;
    }
}
