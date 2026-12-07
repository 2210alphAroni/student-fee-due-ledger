namespace StudentFeeLedger.Domain.Students;

/// <summary>
/// One course inside an enrolment, snapshotted at enrolment time.
/// The fee, discount and payable are the values in force when the
/// student enrolled — a later course-fee change (M3,
/// <see cref="Programs.Course.ChangeFee"/>) changes only the course's
/// current fee and never touches this row, so an enrolled student's
/// fee, discount, payable and due can never change.
///
/// <see cref="CourseId"/> is stored for traceability only: it has no
/// foreign key, because the snapshot must survive even if the live
/// course row is ever removed, and the snapshot is the source of
/// truth for the student's money, never the live course.
/// </summary>
public sealed class StudentCourse
{
    // EF Core needs a parameterless constructor.
    private StudentCourse()
    {
    }

    internal StudentCourse(Guid id, Guid studentId, Guid courseId, string courseName, int position, int fee, int discount, int payable)
    {
        Id = id;
        StudentId = studentId;
        CourseId = courseId;
        CourseName = courseName;
        Position = position;
        Fee = fee;
        Discount = discount;
        Payable = payable;
    }

    public Guid Id { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>The live course this row was snapshotted from.</summary>
    public Guid CourseId { get; private set; }

    /// <summary>Course name at enrolment time.</summary>
    public string CourseName { get; private set; } = string.Empty;

    /// <summary>
    /// Zero-based position of the course inside its program, in the
    /// order the courses were created. Rows are shown in this order.
    /// </summary>
    public int Position { get; private set; }

    /// <summary>Course fee at enrolment time, in whole taka.</summary>
    public int Fee { get; private set; }

    /// <summary>This course's share of the enrolment discount, in whole taka.</summary>
    public int Discount { get; private set; }

    /// <summary>Fee minus discount, in whole taka. Never negative.</summary>
    public int Payable { get; private set; }

    /// <summary>The student this row belongs to.</summary>
    public Student Student { get; private set; } = null!;
}
