using MealPlanner.Contracts;
using MealPlanner.Server.Email;

namespace MealPlanner.IntegrationTests;

/// <summary>Takes the place of the mail server: keeps what it is given, or fails as told.</summary>
internal sealed class RecordingSender : IEmailSender
{
    private readonly object _lock = new();
    private readonly List<EmailMessage> _sent = [];

    /// <summary>What was sent, in order.</summary>
    public IReadOnlyList<EmailMessage> Sent
    {
        get
        {
            lock (_lock)
            {
                return [.. _sent];
            }
        }
    }

    /// <summary>What every send fails with, once set.</summary>
    public Exception? Failure { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            return Task.FromException(Failure);
        }

        lock (_lock)
        {
            _sent.Add(message);
        }

        return Task.CompletedTask;
    }

    /// <summary>The token in the link of an invite email: all of it that a test needs to open the invite.</summary>
    public static Secret TokenIn(EmailMessage invite)
    {
        const string Marker = "/join#";
        var start = invite.Body.IndexOf(Marker, StringComparison.Ordinal) + Marker.Length;
        var end = invite.Body.IndexOfAny(['\r', '\n'], start);
        return new Secret(invite.Body[start..end]);
    }
}
