using System.ComponentModel.DataAnnotations;

namespace qatu_Backend.Bussiness.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NotOnlyWhitespaceAttribute : ValidationAttribute
{
    public NotOnlyWhitespaceAttribute()
        : base("The {0} field must not consist only of whitespace.")
    {
    }

    public override bool IsValid(object? value) =>
        value is null || value is string text && !string.IsNullOrWhiteSpace(text);
}
