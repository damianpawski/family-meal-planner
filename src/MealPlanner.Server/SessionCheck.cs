using System.Security.Claims;
using MealPlanner.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MealPlanner.Server;

/// <summary>Who is signed in on this request, as the database has it now.</summary>
internal sealed record SignedIn(Guid AccountId, Membership? Membership);

/// <summary>Their place in a family (SEC-06: never taken from the cookie or the request).</summary>
internal sealed record Membership(Guid FamilyId, Guid PersonId, string DisplayName, bool IsOwner, string FamilyName, string TimeZone);

/// <summary>
/// What a session cookie is worth is decided again on every request, in one query: the
/// account's security stamp, its person and their family. So a changed password or a removed
/// person takes effect on the next request (ADR 2), and the family is set for the request's
/// database context (ADR 6).
/// </summary>
internal sealed class SessionCheck(IOptions<IdentityOptions> identity) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        // Asked for here and not in the constructor: the cookie handler creates this object for
        // every request, the ones without a cookie too.
        var db = context.HttpContext.RequestServices.GetRequiredService<MealPlannerDbContext>();
        var claims = identity.Value.ClaimsIdentity;
        var stamp = context.Principal?.FindFirstValue(claims.SecurityStampClaimType);
        var found = Guid.TryParse(context.Principal?.FindFirstValue(claims.UserIdClaimType), out var accountId)
            ? await ReadAsync(db, accountId, context.HttpContext.RequestAborted)
            : null;
        if (found is null || stamp is null || found.Value.SecurityStamp != stamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(context.Scheme.Name);
            return;
        }

        var membership = found.Value.Membership;
        if (membership is not null)
        {
            db.UseFamily(membership.FamilyId, membership.PersonId);
        }

        context.HttpContext.Features.Set(new SignedIn(accountId, membership));
        // On every request, not only once half of the 30 days has gone, which is all the
        // sliding expiry does by itself: the 30 days count from the last contact (ACC-35).
        context.ShouldRenew = true;
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context) =>
        RefuseAsync(context.HttpContext, StatusCodes.Status401Unauthorized, title: null);

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context) =>
        RefuseAsync(
            context.HttpContext,
            StatusCodes.Status403Forbidden,
            context.HttpContext.Features.Get<SignedIn>() is { Membership: null } ? "You're not in a family yet" : null);

    // The app is an API: it says so with a status, not by sending the caller to another page.
    private static Task RefuseAsync(HttpContext context, int status, string? title) =>
        Results.Problem(statusCode: status, title: title).ExecuteAsync(context);

    private static async Task<(string? SecurityStamp, Membership? Membership)?> ReadAsync(MealPlannerDbContext db, Guid accountId, CancellationToken cancellationToken)
    {
        // The one read of family tables with no family set: it is what finds the family (ADR 6).
        var row = await (
                from account in db.Users
                where account.Id == accountId
                join person in db.Set<Person>() on account.Id equals person.AccountId into people
                from person in people.DefaultIfEmpty()
                join family in db.Set<Family>() on person.FamilyId equals family.Id into families
                from family in families.DefaultIfEmpty()
                select new { account.SecurityStamp, Person = person, Family = family })
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var membership = row.Person is null
            ? null
            : new Membership(row.Person.FamilyId, row.Person.Id, row.Person.DisplayName, row.Person.IsOwner, row.Family!.Name, row.Family.TimeZone);
        return (row.SecurityStamp, membership);
    }
}
