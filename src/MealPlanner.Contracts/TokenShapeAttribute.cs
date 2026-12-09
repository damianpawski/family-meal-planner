using System.ComponentModel.DataAnnotations;

namespace MealPlanner.Contracts;

/// <summary>
/// A token that has the shape of one we issue: 43 URL-safe characters, which is 32 random
/// bytes. Anything else is refused at once, before it is hashed or looked up, so a very
/// long one costs nothing.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class TokenShapeAttribute : ValidationAttribute
{
    public const int Length = 43;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
        value is Secret { Value: { } token } && token.Length == Length && token.All(IsUrlSafe)
            ? ValidationResult.Success
            : new ValidationResult($"{validationContext.DisplayName}: isn't a valid token", [validationContext.MemberName!]);

    private static bool IsUrlSafe(char c) => c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';
}
