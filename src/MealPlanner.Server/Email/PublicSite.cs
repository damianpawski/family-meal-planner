namespace MealPlanner.Server.Email;

/// <summary>
/// Where people open the app. Every link in an email is built from this setting and never from
/// the request that caused the email, whose Host header the caller chooses: a link to their
/// own site, in our email, would collect the token it carries.
/// </summary>
internal sealed class PublicSite
{
    public const string SettingName = "PublicBaseUrl";

    public Uri BaseUrl { get; set; } = null!;

    /// <summary>Turns the setting's value into the address, or says why it can't be one.</summary>
    internal static Uri Parse(string? setting) =>
        Uri.TryCreate(setting, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)
        && url.UserInfo.Length == 0
        && url.Query.Length == 0
        && url.Fragment.Length == 0
            ? url
            // Without the value, which could hold a password that was typed into the address.
            : throw new InvalidOperationException(
                $"The setting {SettingName} is missing or isn't an address such as https://meals.example.com.");
}
