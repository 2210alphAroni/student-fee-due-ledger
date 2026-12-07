namespace StudentFeeLedger.Application.Common;

/// <summary>
/// Thrown when a request fails input validation. Carries the field errors
/// so the Api layer can return a 400 Validation Problem response.
///
/// Shared by the features added from M3 onwards. The Branch feature (M2)
/// has its own identical type under
/// <c>StudentFeeLedger.Application.Branches</c>, which stays untouched;
/// the two are consolidated in the M12 final audit.
/// </summary>
public sealed class ValidationException : Exception
{
    public ValidationException(Dictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        Errors = errors;
    }

    public ValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] })
    {
    }

    public Dictionary<string, string[]> Errors { get; }
}
