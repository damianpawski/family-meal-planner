using System.Buffers;
using System.ComponentModel.DataAnnotations;

namespace MealPlanner.Contracts;

/// <summary>
/// A text that is one email address and nothing else: not a name with an address in angle
/// brackets, and not a list of addresses, as <c>create-family</c> also has it (SEC-01). An
/// empty text passes, so that a field which also has <see cref="TextLengthAttribute"/> gets
/// one reason and not two. The reason names the field, like the other limits: "Email: isn't
/// an email address".
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class SingleEmailAddressAttribute : ValidationAttribute
{
    // One @ with something on each side: all that the platform's check asks.
    private static readonly EmailAddressAttribute Platform = new();

    // What turns an address into a name with an address in brackets, a list, or a quoted part.
    private static readonly SearchValues<char> OnlyInMoreThanAnAddress = SearchValues.Create("<>,;\"");

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        value is not string { Length: > 0 } text || IsSingleAddress(text)
            ? ValidationResult.Success
            : new ValidationResult($"{validationContext.DisplayName}: isn't an email address", [validationContext.MemberName!]);

    /// <summary>
    /// Whether the text is one address. It has been cleaned already (SEC-03): trimmed, in
    /// Unicode normal form C and without control characters. Its length is somebody else's job.
    /// </summary>
    public static bool IsSingleAddress(string text) =>
        Platform.IsValid(text)
        && !text.AsSpan().ContainsAny(OnlyInMoreThanAnAddress)
        && !text.Any(char.IsWhiteSpace);
}
