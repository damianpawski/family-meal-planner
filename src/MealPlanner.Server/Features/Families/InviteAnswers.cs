namespace MealPlanner.Server.Features.Families;

/// <summary>What the invite endpoints answer in more than one place.</summary>
internal static class InviteAnswers
{
    /// <summary>
    /// For an invite that isn't there to act on: it never was, it is another family's, or it is
    /// used, cancelled or expired. One answer for all, so it says nothing about which.
    /// </summary>
    public static IResult NotOpen() =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "There is no open invite with that id");
}
