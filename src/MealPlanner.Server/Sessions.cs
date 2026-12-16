using MealPlanner.Contracts;
using MealPlanner.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;

namespace MealPlanner.Server;

/// <summary>
/// Signing in with a cookie (ADR 2): ASP.NET Core Identity keeps the accounts and checks the
/// passwords, and <see cref="SessionCheck"/> looks every session up again on every request.
/// </summary>
internal static class Sessions
{
    public const string CookieName = "mealplanner.session";

    public const string AntiforgeryCookieName = "mealplanner.antiforgery";

    /// <summary>The policy of the API group: signed in, and in a family.</summary>
    public const string FamilyPolicy = "family";

    /// <summary>Counted from the last contact with the server (ACC-35, SYNC-50).</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    // Only the API reads these cookies, so they never go with a request for one of the app's
    // files, whose answers are cached.
    private const string CookiePath = "/api";

    /// <summary>
    /// Who is making the request, for an endpoint that the API group has already limited to
    /// people in a family.
    /// </summary>
    public static Membership Member(this HttpContext context) =>
        context.Features.GetRequiredFeature<SignedIn>().Membership
        ?? throw new InvalidOperationException("The endpoint is open to people in no family, which have no membership.");

    public static IServiceCollection AddSessions(this IServiceCollection services)
    {
        services.AddIdentityCore<Account>(options =>
            {
                // Identity's password rules are off. ACC-32's are the app's own, because
                // Identity counts UTF-16 units and knows only A to Z and 0 to 9.
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 0;
                options.Password.RequiredUniqueChars = 0;
            })
            .AddEntityFrameworkStores<MealPlannerDbContext>()
            .AddSignInManager();

        services.AddScoped<SessionCheck>();
        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.Path = CookiePath;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                // Lax, so that a tap on a link in an email isn't shown as signed out.
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = Lifetime;
                options.SlidingExpiration = true;
                options.EventsType = typeof(SessionCheck);
            });

        services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeader.Name;
            // The app sends JSON and the header. Without this, a request with no header has its
            // token looked for in a form, and a broken form makes that a server error.
            options.SuppressReadingTokenFromFormBody = true;
            options.Cookie.Name = AntiforgeryCookieName;
            options.Cookie.Path = CookiePath;
            // Secure wherever the request came over HTTPS, which behind the tunnel and Caddy
            // is every request.
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(FamilyPolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new InFamily()))
            .AddOwnerPolicy();
        return services;
    }

    // A requirement that is its own handler needs no registration.
    private sealed class InFamily : AuthorizationHandler<InFamily>, IAuthorizationRequirement
    {
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, InFamily requirement)
        {
            if (context.Resource is HttpContext http
                && (http.Features.Get<SignedIn>()?.Membership is not null
                    || http.GetEndpoint()?.Metadata.GetMetadata<WithoutFamily>() is not null))
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}

/// <summary>Marks an endpoint that someone signed in with no family may call too (ACC-54).</summary>
internal sealed class WithoutFamily;
