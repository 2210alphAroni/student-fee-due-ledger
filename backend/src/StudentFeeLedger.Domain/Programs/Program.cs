using StudentFeeLedger.Domain.Common;

namespace StudentFeeLedger.Domain.Programs;

/// <summary>
/// A program the institute runs, e.g. "Web Development — Spring 2027
/// Batch". A program has one or more courses, each with its own fee.
/// Students enrol in a program and choose one or more of its courses
/// (M4). The fee a student pays is fixed at enrolment time from the
/// course fees then in force — changing a course fee later (M3,
/// <see cref="Course.ChangeFee"/>) changes only the course's current
/// fee, never an already-enrolled student's fee, discount, payable or
/// due. That rule is why the enrolment in M4 must snapshot the fees
/// instead of reading the live course rows.
/// </summary>
public sealed class Program
{
    /// <summary>Maximum length of a program name, in characters.</summary>
    public const int MaxNameLength = 100;

    // EF Core needs a parameterless constructor.
    private Program()
    {
    }

    private Program(Guid id, string name, string normalizedName, DateTimeOffset createdAtUtc, List<Course> courses)
    {
        Id = id;
        Name = name;
        NormalizedName = normalizedName;
        CreatedAtUtc = createdAtUtc;
        _courses = courses;
    }

    // Backing field for Courses. EF Core maps the collection through
    // this field (configured explicitly in ProgramConfiguration).
    private readonly List<Course> _courses = [];

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Upper-case, trimmed form of <see cref="Name"/>. Used only for the
    /// case-insensitive uniqueness check; never shown to users.
    /// </summary>
    public string NormalizedName { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// The program's courses, in creation order. The collection is
    /// read-only from outside the aggregate: courses are fixed at
    /// creation time, and only their fees change afterwards.
    /// </summary>
    public IReadOnlyList<Course> Courses => _courses;

    /// <summary>
    /// Creates a program with its courses, enforcing the aggregate's
    /// invariants. Throws <see cref="ArgumentException"/> (or a derived
    /// type) when an invariant is violated; callers map that to a 400
    /// response.
    /// </summary>
    public static Program Create(string name, IEnumerable<(string Name, int Fee)> courses, DateTimeOffset createdAtUtc)
    {
        var trimmedName = Guard.AgainstNullOrWhiteSpace(name, nameof(name)).Trim();
        Guard.AgainstTooLong(trimmedName, MaxNameLength, nameof(name));

        var courseList = Guard.AgainstNull(courses, nameof(courses)).ToList();

        if (courseList.Count == 0)
        {
            throw new ArgumentException("A program must have at least one course.", nameof(courses));
        }

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var createdCourses = new List<Course>();
        var programId = Guid.NewGuid();

        for (var i = 0; i < courseList.Count; i++)
        {
            var (courseName, fee) = courseList[i];
            var trimmedCourseName = Guard.AgainstNullOrWhiteSpace(courseName, nameof(courses)).Trim();
            Guard.AgainstTooLong(trimmedCourseName, Course.MaxNameLength, nameof(courses));

            if (!seenNames.Add(trimmedCourseName))
            {
                throw new ArgumentException(
                    $"Course names must be unique within a program: '{trimmedCourseName}' appears more than once.",
                    nameof(courses));
            }

            createdCourses.Add(Course.Create(programId, trimmedCourseName, fee, i, createdAtUtc));
        }

        return new Program(programId, trimmedName, trimmedName.ToUpperInvariant(), createdAtUtc, createdCourses);
    }
}
