using StudentFeeLedger.Domain.Common;

namespace StudentFeeLedger.Domain.Programs;

/// <summary>
/// One course inside a program, e.g. "Frontend" inside
/// "Web Development — Spring 2027 Batch". A course has a single current
/// fee, in whole taka. Changing the fee
/// (<see cref="ChangeFee"/>) changes only the current fee: students
/// who already enrolled keep the fee that was in force when they
/// enrolled (their fees are snapshotted at enrolment in M4), so a fee
/// change never changes an enrolled student's fee, discount, payable
/// or due.
/// </summary>
public sealed class Course
{
    /// <summary>Maximum length of a course name, in characters.</summary>
    public const int MaxNameLength = 100;

    // EF Core needs a parameterless constructor.
    private Course()
    {
    }

    private Course(Guid id, Guid programId, string name, string normalizedName, int fee, int position, DateTimeOffset createdAtUtc)
    {
        Id = id;
        ProgramId = programId;
        Name = name;
        NormalizedName = normalizedName;
        Fee = fee;
        Position = position;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid ProgramId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Upper-case, trimmed form of <see cref="Name"/>. Used only for the
    /// case-insensitive uniqueness check within a program; never shown
    /// to users.
    /// </summary>
    public string NormalizedName { get; private set; } = string.Empty;

    /// <summary>
    /// Current fee in whole taka. Never negative. This is the fee a new
    /// enrolment pays; enrolled students keep their snapshot (M4).
    /// </summary>
    public int Fee { get; private set; }

    /// <summary>
    /// Zero-based position of the course inside its program, in the
    /// order the courses were created. The display order of a
    /// program's courses is this position — never alphabetical, and
    /// never the database's unspecified row order.
    /// </summary>
    public int Position { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>The program this course belongs to.</summary>
    public Program Program { get; private set; } = null!;

    /// <summary>
    /// Creates a course, enforcing its invariants. Called only from
    /// <see cref="Program.Create"/> so a course can never exist outside
    /// a program. Throws <see cref="ArgumentException"/> (or a derived
    /// type) when an invariant is violated.
    /// </summary>
    internal static Course Create(Guid programId, string name, int fee, int position, DateTimeOffset createdAtUtc)
    {
        var trimmed = Guard.AgainstNullOrWhiteSpace(name, nameof(name)).Trim();
        Guard.AgainstTooLong(trimmed, MaxNameLength, nameof(name));
        Guard.AgainstNegative(fee, nameof(fee));
        Guard.AgainstNegative(position, nameof(position));

        return new Course(Guid.NewGuid(), programId, trimmed, trimmed.ToUpperInvariant(), fee, position, createdAtUtc);
    }

    /// <summary>
    /// Changes the course's current fee. Only the current fee changes:
    /// already-enrolled students keep their enrolment-time snapshot
    /// (M4), so this never changes any student's fee, discount,
    /// payable or due. Throws <see cref="ArgumentOutOfRangeException"/>
    /// when the fee is negative.
    /// </summary>
    public void ChangeFee(int newFee)
    {
        Fee = Guard.AgainstNegative(newFee, nameof(newFee));
    }
}
