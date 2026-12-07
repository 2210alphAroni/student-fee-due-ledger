using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Request body for POST /students: enrol a student in a program at
/// a branch. <see cref="DiscountPercent"/> is optional — when it is
/// missing the enrolment has no discount. It is nullable so a missing
/// value can be told apart from an explicit 0, and so an out-of-range
/// value can be reported as a validation error.
/// </summary>
public sealed record EnrollStudentRequest(
    string? Name,
    string? Mobile,
    Guid? BranchId,
    Guid? ProgramId,
    List<Guid>? CourseIds,
    decimal? DiscountPercent);

/// <summary>One snapshotted course inside an enrolment response: the course's fee, discount and payable at enrolment time.</summary>
public sealed record EnrolledCourseResponse(Guid CourseId, string CourseName, int Fee, int Discount, int Payable)
{
    public static EnrolledCourseResponse From(StudentCourse course) =>
        new(course.CourseId, course.CourseName, course.Fee, course.Discount, course.Payable);
}

/// <summary>
/// One row of the student list (GET /students, M5): an enrolment
/// with its program and branch names, total payable, total paid and
/// due. <see cref="TotalPaid"/> is always 0 and <see cref="Due"/>
/// always equals <see cref="TotalPayable"/> until payments arrive
/// in M7.
/// </summary>
public sealed record StudentListItemResponse(
    Guid Id,
    string Name,
    string Mobile,
    Guid BranchId,
    string BranchName,
    Guid ProgramId,
    string ProgramName,
    decimal DiscountPercent,
    int TotalFee,
    int TotalDiscount,
    int TotalPayable,
    int TotalPaid,
    int Due,
    DateTimeOffset CreatedAtUtc)
{
    public static StudentListItemResponse From(StudentListRow row) =>
        new(
            row.Student.Id,
            row.Student.Name,
            row.Student.Mobile,
            row.Student.BranchId,
            row.BranchName,
            row.Student.ProgramId,
            row.ProgramName,
            row.Student.DiscountPercent,
            row.Student.TotalFee,
            row.Student.TotalDiscount,
            row.Student.TotalPayable,
            TotalPaid: 0,
            Due: row.Student.TotalPayable,
            row.Student.CreatedAtUtc);
}

/// <summary>
/// Response body for an enrolment (POST /students). <see
/// cref="TotalPaid"/> is always 0 here and <see cref="Due"/> always
/// equals <see cref="TotalPayable"/> — payments arrive in M7, so
/// nothing has been paid yet. Both fields are included now so the
/// student list (M5) and details (M6) can reuse this shape.
/// </summary>
public sealed record StudentResponse(
    Guid Id,
    string Name,
    string Mobile,
    Guid BranchId,
    Guid ProgramId,
    decimal DiscountPercent,
    int TotalFee,
    int TotalDiscount,
    int TotalPayable,
    int TotalPaid,
    int Due,
    List<EnrolledCourseResponse> Courses,
    DateTimeOffset CreatedAtUtc)
{
    public static StudentResponse From(Student student) =>
        new(
            student.Id,
            student.Name,
            student.Mobile,
            student.BranchId,
            student.ProgramId,
            student.DiscountPercent,
            student.TotalFee,
            student.TotalDiscount,
            student.TotalPayable,
            TotalPaid: 0,
            Due: student.TotalPayable,
            student.Courses
                .OrderBy(c => c.Position)
                .Select(EnrolledCourseResponse.From)
                .ToList(),
            student.CreatedAtUtc);
}
