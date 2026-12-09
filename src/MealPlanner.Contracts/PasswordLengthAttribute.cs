using System.ComponentModel.DataAnnotations;

namespace MealPlanner.Contracts;

/// <summary>
/// A password that isn't empty and has at most <see cref="Limits.PasswordCodePoints"/> code
/// points (LIM-18). It is checked before a handler runs, so a very long password never
/// reaches the hasher, which spends time on whatever it's given. The minimum and the
/// character rules are ACC-32's, checked where a password is chosen.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class PasswordLengthAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var password = value is Password { Value: { } text } ? text : "";
        var reason = password.Length == 0 ? "can't be empty"
            : Password.Length(password) > Limits.PasswordCodePoints ? $"up to {Limits.PasswordCodePoints} characters"
            : null;

        return reason is null ? ValidationResult.Success : new ValidationResult($"{validationContext.DisplayName}: {reason}", [validationContext.MemberName!]);
    }
}
