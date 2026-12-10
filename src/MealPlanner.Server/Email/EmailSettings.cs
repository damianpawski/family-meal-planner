using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace MealPlanner.Server.Email;

/// <summary>
/// The SMTP server the emails go through, from the <c>Email</c> section: Mailpit locally, set
/// by the AppHost, and Gmail in production (M4a), which differs only in these settings.
/// </summary>
internal sealed class EmailSettings
{
    public const string SectionName = "Email";

    [Required]
    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Port { get; set; }

    /// <summary>The address the emails come from.</summary>
    [Required]
    [EmailAddress]
    public string From { get; set; } = "";

    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>
    /// STARTTLS unless a setting says otherwise, and required, not just used when offered, so
    /// someone in the middle can't quietly take it away. Mailpit has none and says so.
    /// </summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public static bool HasUsableCredentials(EmailSettings settings)
    {
        var hasUserName = !string.IsNullOrEmpty(settings.UserName);
        var hasPassword = !string.IsNullOrEmpty(settings.Password);

        // Both or neither, and never a password where the connection may stay unencrypted.
        return hasUserName == hasPassword
            && (!hasPassword || settings.Security is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect);
    }
}
