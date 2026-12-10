using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace MealPlanner.Server.Email;

/// <summary>
/// Sends one message over a connection of its own. The app sends a handful of emails a day, so
/// there is no connection to keep open.
/// </summary>
internal sealed class SmtpEmailSender(IOptions<EmailSettings> options, TimeProvider clock) : IEmailSender
{
    // A mail server that accepts the connection and then says nothing would otherwise hold the
    // request or the command that is waiting for it.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(EmailSetup.SenderName, settings.From));
        mime.To.Add(new MailboxAddress(name: null, message.To));
        mime.Subject = message.Subject;
        mime.Date = clock.GetUtcNow();
        mime.Body = new TextPart("plain") { Text = message.Body };

        using var timeout = new CancellationTokenSource(Timeout, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        using var client = new SmtpClient();
        await client.ConnectAsync(settings.Host, settings.Port, settings.Security, either.Token);
        if (!string.IsNullOrEmpty(settings.UserName))
        {
            await client.AuthenticateAsync(settings.UserName, settings.Password!, either.Token);
        }

        await client.SendAsync(new SendRequest(mime), either.Token);
        await client.DisconnectAsync(quit: true, either.Token);
    }
}
