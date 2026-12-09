using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace MealPlanner.Contracts;

/// <summary>
/// A text of at least <see cref="Minimum"/> and at most <paramref name="maximum"/> characters,
/// counted as a person sees them (SEC-03), so an emoji or a letter with its accent is one.
/// A missing text counts as an empty one. The reason names the field: "Name: up to 80
/// characters" (SEC-01).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter | AttributeTargets.Field)]
public sealed class TextLengthAttribute(int maximum) : ValidationAttribute
{
    public int Maximum { get; } = maximum;

    /// <summary>1 unless the field may be left empty.</summary>
    public int Minimum { get; init; } = 1;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var length = value is string text ? new StringInfo(text).LengthInTextElements : 0;
        var reason = length switch
        {
            _ when length < Minimum => Minimum == 1 ? "can't be empty" : $"at least {Minimum} characters",
            _ when length > Maximum => $"up to {Maximum} characters",
            _ => null,
        };

        return reason is null ? ValidationResult.Success : new ValidationResult($"{validationContext.DisplayName}: {reason}", [validationContext.MemberName!]);
    }
}
