using StudentFeeLedger.Domain.Common;

namespace StudentFeeLedger.Domain.Students;

/// <summary>
/// One enrolment: a student enrols in a program at a branch, choosing
/// one or more of the program's courses, with an optional discount
/// percentage. One <see cref="Student"/> row is one enrolment — the
/// same person enrolling in another program (or at another branch) is
/// a separate row, because the brief's student list shows each
/// enrolment with its own program, payable, paid and due. The mobile
/// number is therefore not unique.
///
/// The money is fixed at enrolment time and stored as a snapshot:
/// each chosen course contributes a <see cref="StudentCourse"/> row
/// with the course's name and fee at that moment, its share of the
/// discount, and its payable. A later course-fee change can never
/// change an enrolled student's fee, discount, payable or due.
///
/// Discount: <c>totalFee × discountPercent ÷ 100</c>, rounded to
/// whole taka, .5 rounding up, split across the courses by the
/// largest-remainder method (see <see cref="EnrollmentPricing"/>).
/// Due is <c>totalPayable − sum of non-reversed payments</c>; payments
/// arrive in M7, so until then due always equals total payable.
/// </summary>
public sealed class Student
{
    /// <summary>Maximum length of a student name, in characters.</summary>
    public const int MaxNameLength = 100;

    /// <summary>Maximum length of a stored (normalized) mobile number.</summary>
    public const int MaxMobileLength = 20;

    // EF Core needs a parameterless constructor.
    private Student()
    {
    }

    private Student(Guid id, string name, string mobile, Guid branchId, Guid programId, decimal discountPercent, int totalFee, int totalDiscount, int totalPayable, DateTimeOffset createdAtUtc, List<StudentCourse> courses)
    {
        Id = id;
        Name = name;
        Mobile = mobile;
        BranchId = branchId;
        ProgramId = programId;
        DiscountPercent = discountPercent;
        TotalFee = totalFee;
        TotalDiscount = totalDiscount;
        TotalPayable = totalPayable;
        CreatedAtUtc = createdAtUtc;
        _courses = courses;
    }

    // Backing field for Courses. EF Core maps the collection through
    // this field (configured explicitly in StudentConfiguration).
    private readonly List<StudentCourse> _courses = [];

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// Mobile number, normalized: spaces and hyphens removed, an
    /// optional leading '+' kept. Normalized so a mobile typed with
    /// spaces still matches when searched (M5).
    /// </summary>
    public string Mobile { get; private set; } = string.Empty;

    /// <summary>The branch the student enrolled at.</summary>
    public Guid BranchId { get; private set; }

    /// <summary>The program the student enrolled in.</summary>
    public Guid ProgramId { get; private set; }

    /// <summary>Discount percentage at enrolment, 0–100, max 2 decimals.</summary>
    public decimal DiscountPercent { get; private set; }

    /// <summary>Sum of the snapshotted course fees, in whole taka.</summary>
    public int TotalFee { get; private set; }

    /// <summary>Total discount, in whole taka (see <see cref="EnrollmentPricing"/>).</summary>
    public int TotalDiscount { get; private set; }

    /// <summary>Total fee minus total discount, in whole taka.</summary>
    public int TotalPayable { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// The snapshotted courses, in program order. Read-only from
    /// outside the aggregate: enrolment is fixed at creation time,
    /// and nothing after it changes these rows.
    /// </summary>
    public IReadOnlyList<StudentCourse> Courses => _courses;

    /// <summary>
    /// Enrols a student, enforcing the aggregate's invariants and
    /// computing the snapshot. Throws <see cref="ArgumentException"/>
    /// (or a derived type) when an invariant is violated; callers map
    /// that to a 400 response. The caller must already have verified
    /// that the branch and program exist and that every course
    /// belongs to that program — the factory only checks the shape
    /// of what it is given, not the database.
    /// </summary>
    public static Student Enrol(
        string name,
        string mobile,
        Guid branchId,
        Guid programId,
        IEnumerable<(Guid CourseId, string CourseName, int Fee, int Position)> courses,
        decimal discountPercent,
        DateTimeOffset createdAtUtc)
    {
        var trimmedName = Guard.AgainstNullOrWhiteSpace(name, nameof(name)).Trim();
        Guard.AgainstTooLong(trimmedName, MaxNameLength, nameof(name));

        var normalizedMobile = NormalizeMobile(mobile);

        if (branchId == Guid.Empty)
        {
            throw new ArgumentException("Branch id is required.", nameof(branchId));
        }

        if (programId == Guid.Empty)
        {
            throw new ArgumentException("Program id is required.", nameof(programId));
        }

        if (discountPercent < 0 || discountPercent > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(discountPercent), discountPercent, "Discount percent must be between 0 and 100.");
        }

        if (discountPercent * 100m != decimal.Truncate(discountPercent * 100m))
        {
            throw new ArgumentException("Discount percent must have at most 2 decimal places.", nameof(discountPercent));
        }

        var courseList = Guard.AgainstNull(courses, nameof(courses)).ToList();

        if (courseList.Count == 0)
        {
            throw new ArgumentException("At least one course is required.", nameof(courses));
        }

        var seenCourseIds = new HashSet<Guid>();
        var fees = new List<int>(courseList.Count);
        foreach (var course in courseList)
        {
            if (course.CourseId == Guid.Empty)
            {
                throw new ArgumentException("Course id is required.", nameof(courses));
            }

            if (!seenCourseIds.Add(course.CourseId))
            {
                throw new ArgumentException($"A course can be chosen only once: '{course.CourseId}' appears more than once.", nameof(courses));
            }

            var trimmedCourseName = Guard.AgainstNullOrWhiteSpace(course.CourseName, nameof(courses)).Trim();
            if (trimmedCourseName.Length > MaxNameLength)
            {
                throw new ArgumentException($"Course name must be at most {MaxNameLength} characters long.", nameof(courses));
            }

            Guard.AgainstNegative(course.Fee, nameof(courses));
            Guard.AgainstNegative(course.Position, nameof(courses));
            fees.Add(course.Fee);
        }

        // Totals are computed in long so a sum of large fees cannot
        // silently overflow; the totals are stored as int, so a sum
        // beyond the int range is rejected instead of stored wrong.
        var totalFeeLong = fees.Sum(f => (long)f);
        if (totalFeeLong > int.MaxValue)
        {
            throw new ArgumentException("Total fee is too large.", nameof(courses));
        }

        var totalFee = (int)totalFeeLong;
        var totalDiscount = EnrollmentPricing.TotalDiscount(totalFeeLong, discountPercent);
        var perCourseDiscounts = EnrollmentPricing.SplitDiscount(fees, discountPercent);

        var studentId = Guid.NewGuid();
        var snapshotRows = new List<StudentCourse>(courseList.Count);
        for (var i = 0; i < courseList.Count; i++)
        {
            var course = courseList[i];
            var discount = perCourseDiscounts[i];
            snapshotRows.Add(new StudentCourse(
                Guid.NewGuid(),
                studentId,
                course.CourseId,
                course.CourseName.Trim(),
                course.Position,
                course.Fee,
                discount,
                course.Fee - discount));
        }

        return new Student(
            studentId,
            trimmedName,
            normalizedMobile,
            branchId,
            programId,
            discountPercent,
            totalFee,
            totalDiscount,
            totalFee - totalDiscount,
            createdAtUtc,
            snapshotRows);
    }

    /// <summary>
    /// Normalizes a mobile number for storage: trims it, removes
    /// spaces and hyphens, and requires 10–15 digits with an optional
    /// leading '+'. Throws <see cref="ArgumentException"/> when the
    /// number is not a plausible mobile number.
    /// </summary>
    public static string NormalizeMobile(string? mobile)
    {
        var trimmed = Guard.AgainstNullOrWhiteSpace(mobile, nameof(mobile)).Trim();
        var normalized = trimmed.Replace(" ", string.Empty).Replace("-", string.Empty);

        var digits = normalized.StartsWith('+') ? normalized[1..] : normalized;
        if (digits.Length < 10 || digits.Length > 15 || !digits.All(char.IsDigit))
        {
            throw new ArgumentException("Mobile number must be 10–15 digits, with an optional leading '+'.", nameof(mobile));
        }

        if (normalized.Length > MaxMobileLength)
        {
            throw new ArgumentException($"Mobile number must be at most {MaxMobileLength} characters long.", nameof(mobile));
        }

        return normalized;
    }
}
