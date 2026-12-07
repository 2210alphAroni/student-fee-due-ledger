using StudentFeeLedger.Domain.Common;

namespace StudentFeeLedger.Domain.Branches;

/// <summary>
/// A physical branch of the institute (e.g. "Dhanmondi", "Chattogram").
/// Students enrol at a branch, payments are taken at a branch, and the
/// daily collection report is per branch.
///
/// The <see cref="Code"/> is a small system-assigned number (1–99) that
/// identifies the branch. It exists so the receipt-number scheme in M7
/// can derive a branch-identifiable receipt number from it: the first
/// digits of a 10-digit receipt number will be the branch code. Codes are
/// assigned in creation order, are unique, and are never reused.
/// </summary>
public sealed class Branch
{
    /// <summary>Maximum length of a branch name, in characters.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Smallest assignable branch code.</summary>
    public const int MinCode = 1;

    /// <summary>
    /// Largest assignable branch code. A 10-digit receipt number reserves
    /// two digits for the branch code, so at most 99 branches fit.
    /// </summary>
    public const int MaxCode = 99;

    // EF Core needs a parameterless constructor.
    private Branch()
    {
    }

    private Branch(Guid id, int code, string name, string normalizedName, DateTimeOffset createdAtUtc)
    {
        Id = id;
        Code = code;
        Name = name;
        NormalizedName = normalizedName;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    public int Code { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Upper-case, trimmed form of <see cref="Name"/>. Used only for the
    /// case-insensitive uniqueness check; never shown to users.
    /// </summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// Creates a branch, enforcing its invariants. Throws
    /// <see cref="ArgumentException"/> (or a derived type) when an
    /// invariant is violated; callers map that to a 400 response.
    /// </summary>
    public static Branch Create(int code, string name, DateTimeOffset createdAtUtc)
    {
        if (code < MinCode || code > MaxCode)
        {
            throw new ArgumentOutOfRangeException(
                nameof(code), code, $"Branch code must be between {MinCode} and {MaxCode}.");
        }

        var trimmed = Guard.AgainstNullOrWhiteSpace(name, nameof(name)).Trim();
        Guard.AgainstTooLong(trimmed, MaxNameLength, nameof(name));

        return new Branch(Guid.NewGuid(), code, trimmed, trimmed.ToUpperInvariant(), createdAtUtc);
    }
}
