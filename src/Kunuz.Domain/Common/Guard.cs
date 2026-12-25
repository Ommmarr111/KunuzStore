using Kunuz.Domain.Exceptions;

namespace Kunuz.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, int maxLength, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw Invalid($"{field} is required.");
        return WithinLength(value.Trim(), maxLength, field);
    }

    public static string? Optional(string? value, int maxLength, string field)
        => string.IsNullOrWhiteSpace(value) ? null : WithinLength(value.Trim(), maxLength, field);

    public static decimal Money(decimal value, string field)
    {
        if (value <= 0) throw Invalid($"{field} must be greater than zero.");
        if (decimal.Round(value, 2) != value) throw Invalid($"{field} can have at most 2 decimal places.");
        return value;
    }

    public static DomainException Invalid(string message) => new("VALIDATION_ERROR", message);

    private static string WithinLength(string value, int maxLength, string field)
        => value.Length <= maxLength ? value : throw Invalid($"{field} must be at most {maxLength} characters.");
}
