namespace MealPlanner.AppHost;

/// <summary>
/// The mail catcher of local development. The AppHost and the integration tests run this exact
/// image.
/// </summary>
internal static class MailpitImage
{
    public const string Name = "axllent/mailpit";
    public const string Tag = "v1.31.2";
    public const string Reference = $"{Name}:{Tag}";
}
