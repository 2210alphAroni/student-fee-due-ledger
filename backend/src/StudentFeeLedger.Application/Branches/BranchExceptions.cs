namespace StudentFeeLedger.Application.Branches;

/// <summary>
/// Thrown when a request fails input validation. Carries the field errors
/// so the Api layer can return a 400 Validation Problem response.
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

/// <summary>
/// Thrown when a branch name is already in use (case-insensitive).
/// Mapped to 409 Conflict by the Api layer.
/// </summary>
public sealed class DuplicateBranchNameException : Exception
{
    public DuplicateBranchNameException(string name)
        : base($"A branch named '{name.Trim()}' already exists.")
    {
        Name = name.Trim();
    }

    public string Name { get; }
}

/// <summary>
/// Thrown when no branch code is left (all codes 1–99 are taken).
/// Mapped to 409 Conflict by the Api layer. Practically unreachable —
/// an institute has far fewer than 99 branches — but the rule is explicit
/// rather than silently overflowing the receipt-number scheme.
/// </summary>
public sealed class BranchCodeSpaceExhaustedException : Exception
{
    public BranchCodeSpaceExhaustedException()
        : base("No branch code is available: all branch codes 1–99 are already in use.")
    {
    }
}
