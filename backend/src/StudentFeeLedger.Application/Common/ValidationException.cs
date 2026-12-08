namespace StudentFeeLedger.Application.Common;

/// <summary>
/// Thrown when a request fails input validation. Carries the field errors
/// so the Api layer can return a 400 Validation Problem response.
///
/// Shared by all features. (M12: the Branch feature's own identical
/// type was consolidated into this one; there is now a single
/// ValidationException in the codebase.)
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
