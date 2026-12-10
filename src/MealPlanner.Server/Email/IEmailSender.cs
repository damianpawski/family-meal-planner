namespace MealPlanner.Server.Email;

/// <summary>An email of plain text, the only kind the app sends (spec 2.8, SEC-05).</summary>
internal sealed record EmailMessage(string To, string Subject, string Body)
{
    // Not the record's own text, which would put an address and an invite link, with its
    // token, into any log line or exception that mentions the message.
    public override string ToString() => "[email]";
}

internal interface IEmailSender
{
    /// <summary>Sends the message, or throws. Never called while a write holds a family's lock.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
