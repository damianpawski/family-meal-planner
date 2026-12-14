namespace MealPlanner.Server;

/// <summary>
/// The group every API endpoint is mapped on, so that a new endpoint gets the rules without
/// asking for them: it needs someone signed in who is in a family (ACC-54). An endpoint that
/// is for more people than that says so where it is mapped.
/// </summary>
internal static class Api
{
    public static RouteGroupBuilder MapApiGroup(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api");
        api.RequireAuthorization(Sessions.FamilyPolicy);
        return api;
    }
}
