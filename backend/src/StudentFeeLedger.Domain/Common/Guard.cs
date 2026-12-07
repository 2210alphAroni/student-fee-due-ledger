namespace StudentFeeLedger.Domain.Common;

/// <summary>
/// Small guard helpers for argument validation. Every public method in the
/// domain and application layers validates its inputs through these helpers
/// so that invalid data fails fast, at the boundary, with a predictable
/// exception instead of corrupting state deeper in the system.
/// </summary>
public static class Guard
{
    public static T AgainstNull<T>(T? value, string paramName) where T : class
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }

        return value;
    }

    public static string AgainstNullOrWhiteSpace(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value must not be null, empty or whitespace.", paramName);
        }

        return value;
    }

    public static string AgainstTooLong(string value, int maxLength, string paramName)
    {
        Guard.AgainstNull(value, nameof(value));

        if (value.Length > maxLength)
        {
            throw new ArgumentException($"Value must be at most {maxLength} characters long.", paramName);
        }

        return value;
    }

    public static int AgainstNegative(int value, string paramName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must not be negative.");
        }

        return value;
    }

    public static decimal AgainstNegative(decimal value, string paramName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Value must not be negative.");
        }

        return value;
    }
}
