using MealPlanner.Contracts;
using Microsoft.Extensions.Options;

namespace MealPlanner.Server.Email;

/// <summary>
/// The email that carries an invite (ACC-20). Like every email it names the family and says who
/// triggered it (spec 2.8).
/// </summary>
internal sealed class InviteEmails(IOptions<PublicSite> site)
{
    /// <param name="to">The invited address.</param>
    /// <param name="familyName">The family to join.</param>
    /// <param name="invitedBy">The name of the person who sent it; null for a new family's owner.</param>
    /// <param name="token">The invite's token, which only the link in this email carries.</param>
    public EmailMessage Compose(string to, string familyName, string? invitedBy, Secret token)
    {
        // After the #, which a browser never sends to a server, so the token stays out of the
        // logs of the tunnel or a proxy.
        var link = $"{site.Value.BaseUrl.AbsoluteUri.TrimEnd('/')}/join#{token.Value}";
        var (subject, opening) = invitedBy is null
            ? ($"You're invited to join {familyName}",
               $"The family \"{familyName}\" was set up on this server by its administrator, and you're invited to join it on {EmailSetup.SenderName}.")
            : ($"{invitedBy} invited you to join {familyName}",
               $"{invitedBy} invited you to join the family \"{familyName}\" on {EmailSetup.SenderName}.");

        var body = $"""
            {opening}

            To join, open this link:
            {link}

            The link works once, for {Limits.InviteValidDays} days. If you weren't expecting this email, you can ignore it.
            """;
        return new EmailMessage(to, subject, body);
    }
}
