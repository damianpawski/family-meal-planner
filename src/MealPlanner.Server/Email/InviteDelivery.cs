using MealPlanner.Contracts;

namespace MealPlanner.Server.Email;

/// <summary>
/// Sends an invite's email once the write that made the invite has committed, never while the
/// family's lock is held: a slow mail server would stall every write of the family. When the
/// email can't be sent the invite stays, and the owner is told to use Resend.
/// </summary>
internal sealed partial class InviteDelivery(InviteEmails emails, IEmailSender sender, ILogger<InviteDelivery> logger)
{
    /// <param name="to">The invited address.</param>
    /// <param name="from">The owner who invites.</param>
    /// <param name="token">The invite's token, which only the link in the email carries.</param>
    /// <param name="cancellationToken">Stops the work, for example when the owner has left.</param>
    /// <returns>The answer to the request: nothing to return, or why the email isn't on its way.</returns>
    public async Task<IResult> SendAsync(string to, Membership from, Secret token, CancellationToken cancellationToken)
    {
        try
        {
            await sender.SendAsync(emails.Compose(to, from.FamilyName, from.DisplayName, token), cancellationToken);
            return Results.NoContent();
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            NotSent(failure);
            return Results.Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "The invite was saved, but its email couldn't be sent. Use Resend to try again");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An invite email wasn't sent")]
    private partial void NotSent(Exception failure);
}
