using MealPlanner.Server.Features.Families.CreateFamily;

namespace MealPlanner.UnitTests.Server.Features.Families;

public sealed class CreateFamilyRequestTests
{
    [Theory]
    [InlineData("--name")]
    [InlineData("--owner")]
    [InlineData("--time-zone")]
    public void Each_of_the_three_options_is_required(string left)
    {
        string[] all = ["--name", "Rivera", "--owner", "maria@example.com", "--time-zone", "Europe/Warsaw"];
        var at = Array.IndexOf(all, left);

        AssertNotRead($"Missing: {left}.", [.. all[..at], .. all[(at + 2)..]]);
    }

    [Fact]
    public void An_unknown_option_is_not_read() =>
        AssertNotRead("Unknown option '--if-none'.", "--name", "Rivera", "--if-none");

    [Fact]
    public void An_option_without_a_value_is_not_read() =>
        AssertNotRead("--name needs a value.", "--name", "--owner", "maria@example.com");

    [Fact]
    public void An_option_given_twice_is_not_read() =>
        AssertNotRead("--name is given twice.", "--name", "Rivera", "--name", "Cruz");

    [Fact]
    public void SEC_03_the_values_are_cleaned_as_they_are_read()
    {
        var read = CreateFamilyRequest.TryRead(
            ["--name", "  Rive\u200Bra ", "--owner", " maria@example.com", "--time-zone", "Europe/Warsaw "],
            out var request,
            out _);

        Assert.True(read);
        Assert.Equal(new CreateFamilyRequest("Rivera", "maria@example.com", "Europe/Warsaw"), request);
        Assert.Empty(request!.Problems());
    }

    [Theory]
    [InlineData("maria")]
    [InlineData("Maria <maria@example.com>")]
    [InlineData("maria@example.com, diego@example.com")]
    public void LIM_17_an_owner_that_is_not_one_email_address_is_refused(string owner) =>
        AssertOwnerRefused(owner);

    [Fact]
    public void LIM_17_an_email_over_254_characters_is_refused() =>
        AssertOwnerRefused(new string('a', 255 - "@example.com".Length) + "@example.com");

    private static void AssertOwnerRefused(string owner)
    {
        var problems = new CreateFamilyRequest("Rivera", owner, "Europe/Warsaw").Problems();

        Assert.StartsWith("--owner:", Assert.Single(problems), StringComparison.Ordinal);
    }

    private static void AssertNotRead(string expected, params string[] args)
    {
        var read = CreateFamilyRequest.TryRead(args, out _, out var problem);

        Assert.False(read);
        Assert.Equal(expected, problem);
    }
}
