using MealPlanner.Server.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MealPlanner.IntegrationTests.Email;

public sealed class SmtpEmailSenderTests(MailpitFixture mailpit) : IClassFixture<MailpitFixture>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Smtp_sender_delivers_a_plain_text_message_to_mailpit()
    {
        await using var server = new ServerFactory(settings: mailpit.ServerSettings);
        using var client = server.CreateClient();
        var address = $"diego+{Guid.NewGuid():N}@example.com";
        // Markup and letters outside ASCII, both of which must arrive as typed (SEC-05).
        var subject = "Zo\U000000EB <b>invited</b> you";
        var body = "First line\n<script>alert(1)</script>\nZa\U0000017C\U000000F3\U00000142\U00000107 \U0001F600";

        await server.Services.GetRequiredService<IEmailSender>().SendAsync(new EmailMessage(address, subject, body), Cancellation);

        var received = Assert.Single(await mailpit.MessagesToAsync(address, Cancellation));
        Assert.Equal(("Meal Planner", "mealplanner@example.com"), (received.From.Name, received.From.Address));
        Assert.Equal(address, Assert.Single(received.To).Address);
        Assert.Equal(subject, received.Subject);
        Assert.Equal(body, received.Text.ReplaceLineEndings("\n").TrimEnd('\n'));
        Assert.Empty(received.HTML);
    }

    [Fact]
    public async Task Server_refuses_to_start_when_the_smtp_password_could_travel_unencrypted()
    {
        var settings = mailpit.ServerSettings;
        settings["Email:UserName"] = "mailer";
        settings["Email:Password"] = "x";
        await using var server = new ServerFactory(settings: settings);

        var failure = Assert.Throws<OptionsValidationException>(() => server.CreateClient());

        Assert.Contains("Email:Security", failure.Message, StringComparison.Ordinal);
    }
}
