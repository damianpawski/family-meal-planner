using System.ComponentModel.DataAnnotations;
using MealPlanner.Contracts;

namespace MealPlanner.UnitTests.Contracts;

public sealed class SingleEmailAddressTests
{
    [Theory]
    [InlineData("maria@example.com")]
    [InlineData("Maria.Rivera+meals@Example.co.uk")]
    [InlineData("o'brien@example.com")]
    [InlineData("maria@localhost")]
    [InlineData("maría@example.com")]
    public void SEC_01_an_email_address_is_accepted(string text) => Assert.Null(Validate(text));

    [Theory]
    [InlineData("maria")]
    [InlineData("@example.com")]
    [InlineData("maria@")]
    [InlineData("maria@@example.com")]
    public void SEC_01_text_that_is_not_an_address_is_refused_naming_the_field(string text) =>
        Assert.Equal("Email: isn't an email address", Validate(text)?.ErrorMessage);

    // A name with the address in brackets and a space, which the platform's check lets through
    // and create-family refuses, and a list, which both refuse. A quoted part is refused here
    // and accepted by create-family: no one has an address like it.
    [Theory]
    [InlineData("Maria <maria@example.com>")]
    [InlineData("<maria@example.com>")]
    [InlineData("maria rivera@example.com")]
    [InlineData("\"maria rivera\"@example.com")]
    [InlineData("maria@example.com, diego@example.com")]
    [InlineData("maria@example.com;diego@example.com")]
    public void SEC_01_a_name_a_list_or_a_space_in_an_address_is_refused(string text) =>
        Assert.Equal("Email: isn't an email address", Validate(text)?.ErrorMessage);

    [Fact]
    public void SEC_01_an_empty_text_is_left_to_the_length_rule() => Assert.Null(Validate(""));

    [Fact]
    public void SEC_01_a_missing_text_is_left_to_the_length_rule() => Assert.Null(Validate(null));

    private static ValidationResult? Validate(string? text) => new SingleEmailAddressAttribute()
        .GetValidationResult(text, new ValidationContext(new object()) { DisplayName = "Email", MemberName = "Email" });
}
