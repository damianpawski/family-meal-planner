using MealPlanner.Contracts;
using MealPlanner.Server.Email;
using Microsoft.Extensions.Options;

namespace MealPlanner.UnitTests.Server.Email;

public sealed class InviteEmailsTests
{
    private const string Token = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNO_-";

    [Fact]
    public void Invite_email_names_the_family_and_who_sent_it()
    {
        var email = Compose("https://meals.example.com", invitedBy: "Maria");

        Assert.Equal("diego@example.com", email.To);
        Assert.Equal("Maria invited you to join Rivera", email.Subject);
        Assert.StartsWith("Maria invited you to join the family \"Rivera\" on Meal Planner.", email.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Invite_email_for_a_new_familys_owner_says_the_administrator_set_it_up()
    {
        var email = Compose("https://meals.example.com", invitedBy: null);

        Assert.Equal("You're invited to join Rivera", email.Subject);
        Assert.StartsWith("The family \"Rivera\" was set up on this server by its administrator", email.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://meals.example.com")]
    [InlineData("https://meals.example.com/")]
    public void ACC_21_invite_email_gives_the_link_and_says_it_works_for_7_days(string baseUrl)
    {
        var email = Compose(baseUrl, invitedBy: "Maria");

        // A line of its own, so a mail app makes the whole of it, and nothing else, a link.
        Assert.Contains($"\nhttps://meals.example.com/join#{Token}\n", email.Body.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("The link works once, for 7 days.", email.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("meals.example.com")]
    [InlineData("/join")]
    [InlineData("ftp://meals.example.com")]
    [InlineData("https://maria@meals.example.com")]
    [InlineData("https://meals.example.com/?from=mail")]
    [InlineData("https://meals.example.com/#start")]
    public void A_public_base_url_that_could_not_make_a_link_is_refused(string? setting)
    {
        var failure = Assert.Throws<InvalidOperationException>(() => PublicSite.Parse(setting));

        Assert.Contains(PublicSite.SettingName, failure.Message, StringComparison.Ordinal);
    }

    private static EmailMessage Compose(string baseUrl, string? invitedBy)
    {
        var site = Options.Create(new PublicSite { BaseUrl = PublicSite.Parse(baseUrl) });
        return new InviteEmails(site).Compose("diego@example.com", "Rivera", invitedBy, new Secret(Token));
    }
}
