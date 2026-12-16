using MealPlanner.Server.Domain;
using MealPlanner.Server.Email;
using MealPlanner.Server.Features.Diagnostics.Ping;
using MealPlanner.Server.Features.Families.CancelInvite;
using MealPlanner.Server.Features.Families.GetFamily;
using MealPlanner.Server.Features.Families.ResendInvite;
using MealPlanner.Server.Features.Families.SendInvite;
using MealPlanner.Server.Features.Session.AntiforgeryToken;
using MealPlanner.Server.Features.Session.Me;
using MealPlanner.Server.Features.Session.SignIn;
using MealPlanner.Server.Features.Session.SignOut;
using MealPlanner.ServiceDefaults;

namespace MealPlanner.Server;

/// <summary>
/// <c>mealplanner</c> without a command: the ASP.NET Core host for the API and the
/// WebAssembly app.
/// </summary>
internal static class ServerApp
{
    public static async Task<int> RunAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddServiceDefaults();
        builder.Services.AddErrorResponses();
        builder.Services.AddRequestLimits();
        builder.Services.AddRequestValidation();
        // The only way the server reads the clock (architecture §2), so tests can set it.
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddTrustedProxies();
        builder.Services.AddRequestLogging();
        builder.Services.AddEmail();
        builder.Services.AddServerDatabase();
        builder.Services.AddSingleton<Invites>();
        builder.Services.AddSessions();

        var app = builder.Build();
        // First, so everything after it sees the phone's scheme, host and address rather than
        // the proxy's.
        app.UseForwardedHeaders();
        app.UseSecurityHeaders();
        app.UseHttpLogging();
        // Inside the request log, so a failed request is logged with the status it ends with.
        app.UseErrorResponses();
        // Here, so that a failure of the session check is logged and answered like any other.
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapDefaultEndpoints();

        var api = app.MapApiGroup();
        api.MapPing();
        api.MapSignIn();
        api.MapSignOut();
        api.MapMe();
        api.MapAntiforgeryToken();
        api.MapGetFamily();
        api.MapSendInvite();
        api.MapResendInvite();
        api.MapCancelInvite();
        // Without this, the client's fallback below would answer a mistyped API path with
        // index.html and a 200, which a caller would take as success. Not on the group: there
        // is nothing here to sign in for or to protect with a token.
        app.MapFallback("/api/{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));

        // The client's files, with index.html for every other path that isn't a file, so a
        // link to /family opens the app there (StaticWebAssetSpaFallbackEnabled in the client).
        app.MapStaticAssets();

        await app.RunAsync();
        return 0;
    }
}
