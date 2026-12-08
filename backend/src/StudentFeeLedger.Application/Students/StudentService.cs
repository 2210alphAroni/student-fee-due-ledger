using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Enrolment use case: POST /students. All request-shape validation
/// happens here and is collected into one
/// <see cref="ValidationException"/> (400) so a form can show every
/// problem at once. Unknown branch or program is a 404; a course
/// that is not part of the chosen program is a 400. The enrolment
/// itself — fee snapshot, discount split, totals — is computed by
/// the <see cref="Student"/> aggregate, so the service never does
/// money arithmetic.
/// </summary>
public sealed class StudentService
{
    private readonly IStudentRepository _students;
    private readonly IStudentOperationLock _lock;
    private readonly TimeZoneInfo _reportTimeZone;

    public StudentService(
        IStudentRepository students,
        IStudentOperationLock studentLock,
        TimeZoneInfo? reportTimeZone = null)
    {
        _students = students;
        _lock = studentLock;
        // The report timezone comes from the App:TimeZone setting
        // (registered in Infrastructure); tests that construct the
        // service directly get the brief's Asia/Dhaka default.
        _reportTimeZone = reportTimeZone ?? TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");
    }

    public async Task<StudentResponse> EnrollStudentAsync(EnrollStudentRequest? request, CancellationToken cancellationToken = default)
    {
        var shape = ValidateShape(request);

        var branch = await _students.GetBranchAsync(shape.BranchId, cancellationToken);
        if (branch is null)
        {
            throw new BranchNotFoundException(shape.BranchId);
        }

        var program = await _students.GetProgramAsync(shape.ProgramId, cancellationToken);
        if (program is null)
        {
            throw new ProgramNotFoundException(shape.ProgramId);
        }

        var courses = ValidateCourses(shape.CourseIds, program);
        var student = Student.Enrol(
            shape.Name,
            shape.Mobile,
            shape.BranchId,
            shape.ProgramId,
            courses,
            shape.DiscountPercent,
            DateTimeOffset.UtcNow);

        var created = await _students.CreateAsync(student, cancellationToken);
        return StudentResponse.From(created);
    }

    /// <summary>
    /// Student list (GET /students, M5). The search term is trimmed
    /// here; a missing or whitespace-only term means "list all".
    /// Matching itself (name, case-insensitive partial; mobile,
    /// partial with spaces and hyphens ignored) lives in the
    /// repository, where the query runs. Totals come from the
    /// enrolment snapshot; total paid is the sum of the student's
    /// payments and due is total payable minus total paid.
    /// </summary>
    public async Task<IReadOnlyList<StudentListItemResponse>> ListStudentsAsync(string? search, CancellationToken cancellationToken = default)
    {
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var rows = await _students.ListAsync(term, cancellationToken);
        return rows.Select(StudentListItemResponse.From).ToList();
    }

    /// <summary>
    /// Full student account (GET /students/{studentId}, M6): the
    /// enrolment snapshot (course-wise fee, discount, payable),
    /// totals, total paid and due, and every payment and reversal.
    /// Unknown id is a 404. The branch and program names come from
    /// the same repository lookups enrolment uses — the foreign keys
    /// are delete-restricted, so both always exist for an enrolment.
    /// Total paid is the sum of the student's payments minus the
    /// amounts of its reversed payments (M8), and due is total
    /// payable minus total paid.
    /// </summary>
    public async Task<StudentDetailsResponse> GetStudentDetailsAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        var student = await _students.GetByIdAsync(studentId, cancellationToken);
        if (student is null)
        {
            throw new StudentNotFoundException(studentId);
        }

        var branch = await _students.GetBranchAsync(student.BranchId, cancellationToken);
        var program = await _students.GetProgramAsync(student.ProgramId, cancellationToken);
        var payments = await _students.ListPaymentsAsync(studentId, cancellationToken);
        var reversals = await _students.ListReversalsAsync(studentId, cancellationToken);
        return StudentDetailsResponse.From(student, branch?.Name ?? string.Empty, program?.Name ?? string.Empty, payments, reversals);
    }

    /// <summary>
    /// Take a payment (POST /students/{studentId}/payments, M7).
    /// The request shape is validated first (400). Then the
    /// per-student lock is acquired so two operations on the same
    /// student can never run at once, even across app instances:
    /// a lock that stays held means another payment or reversal is
    /// in progress (409); a lock store that cannot be reached means
    /// the operation proceeds with database-only serialization —
    /// the serializable transaction plus the unique receipt index
    /// still guarantee the brief's rules (see DECISIONS.md M7), so
    /// a payment is never refused just because the cache is down.
    /// The due check, the receipt-number allocation and the insert
    /// itself run atomically inside the repository transaction.
    /// </summary>
    public async Task<PaymentResponse> TakePaymentAsync(Guid studentId, TakePaymentRequest? request, CancellationToken cancellationToken = default)
    {
        var (amount, receivedAtUtc, branchId) = ValidatePaymentShape(request);

        var acquisition = await _lock.AcquireAsync(studentId, cancellationToken);
        try
        {
            if (acquisition.Outcome == LockAcquisitionOutcome.Busy)
            {
                throw new StudentOperationInProgressException(studentId);
            }

            // StoreUnavailable falls through: the database transaction
            // is the correctness backstop (see the lock documentation).
            var result = await _students.TakePaymentAsync(studentId, branchId, amount, receivedAtUtc, cancellationToken);
            return PaymentResponse.From(result);
        }
        finally
        {
            if (acquisition.Releaser is not null)
            {
                await acquisition.Releaser.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Daily collection report (GET
    /// /branches/{branchId}/collections?date=YYYY-MM-DD, M9).
    /// The date must be a plain calendar date in YYYY-MM-DD form
    /// (400 otherwise — a datetime or a differently formatted
    /// date is not a day). Unknown branch is a 404. "Day" means
    /// the Asia/Dhaka calendar day (the App:TimeZone setting),
    /// whatever timezone the server runs in: the day's window is
    /// midnight-to-midnight in that zone, converted to UTC, and
    /// the repository compares instants against it. Payments count
    /// on their receivedAt day, reversals on their reversal day
    /// in the original payment's branch, so a later reversal never
    /// changes an earlier day's report.
    /// </summary>
    public async Task<DailyCollectionReportResponse> GetDailyCollectionsAsync(Guid branchId, string? date, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(date))
        {
            throw new ValidationException("date", "Date is required (YYYY-MM-DD).");
        }

        if (!DateOnly.TryParseExact(
                date.Trim(),
                "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var day))
        {
            throw new ValidationException("date", "Date must be in YYYY-MM-DD format.");
        }

        var branch = await _students.GetBranchAsync(branchId, cancellationToken);
        if (branch is null)
        {
            throw new BranchNotFoundException(branchId);
        }

        // Midnight-to-midnight in the report zone, as UTC
        // instants. Asia/Dhaka has no daylight saving, so the
        // window is always exactly 24 hours; ConvertTimeToUtc
        // with an Unspecified DateTime treats it as zone time.
        var dayStartUtc = TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), _reportTimeZone);
        var dayEndUtc = dayStartUtc.AddDays(1);

        var collections = await _students.GetDailyCollectionsAsync(branchId, dayStartUtc, dayEndUtc, cancellationToken);
        return DailyCollectionReportResponse.From(branchId, branch.Name, day, collections);
    }

    /// <summary>
    /// Branch due report (GET /branches/{branchId}/due, M10 —
    /// bonus, brief §1.6). Unknown branch is a 404. The report
    /// covers the students enrolled at this branch, grouped by
    /// program — a payment taken at another branch still counts
    /// towards the student's due here, because the due belongs
    /// to the enrolment and the enrolment belongs to this
    /// branch. Totals come from the repository rows, so the
    /// response and its breakdown can never disagree.
    /// </summary>
    public async Task<BranchDueReportResponse> GetBranchDueReportAsync(Guid branchId, CancellationToken cancellationToken = default)
    {
        var branch = await _students.GetBranchAsync(branchId, cancellationToken);
        if (branch is null)
        {
            throw new BranchNotFoundException(branchId);
        }

        var report = await _students.GetBranchDueReportAsync(branchId, cancellationToken);
        return BranchDueReportResponse.From(branchId, branch.Name, report);
    }

    /// <summary>
    /// Reverse a payment (POST /payments/{paymentId}/reversal, M8).
    /// The reason is validated first (400 — the brief requires a
    /// reason). Then the payment is looked up (404 when unknown)
    /// so the per-student lock can cover the payment's student:
    /// a payment and a reversal on the same student can never run
    /// at once, even across app instances. A lock that stays held
    /// means another operation is in progress (409); a lock store
    /// that cannot be reached means the operation proceeds with
    /// database-only serialization — the serializable transaction
    /// plus the unique index on the payment still guarantee the
    /// brief's rules (see DECISIONS.md M7/M8), so a reversal is
    /// never refused just because the cache is down. The
    /// already-reversed check and the insert run atomically inside
    /// the repository transaction, so a second reversal is a 409.
    /// </summary>
    public async Task<ReversalResponse> ReversePaymentAsync(Guid paymentId, ReversePaymentRequest? request, CancellationToken cancellationToken = default)
    {
        var reason = ValidateReversalReason(request);

        var payment = await _students.GetPaymentAsync(paymentId, cancellationToken);
        if (payment is null)
        {
            throw new PaymentNotFoundException(paymentId);
        }

        var acquisition = await _lock.AcquireAsync(payment.StudentId, cancellationToken);
        try
        {
            if (acquisition.Outcome == LockAcquisitionOutcome.Busy)
            {
                throw new StudentOperationInProgressException(payment.StudentId);
            }

            // StoreUnavailable falls through: the database transaction
            // is the correctness backstop (see the lock documentation).
            var result = await _students.ReversePaymentAsync(paymentId, reason, cancellationToken);
            return ReversalResponse.From(result);
        }
        finally
        {
            if (acquisition.Releaser is not null)
            {
                await acquisition.Releaser.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Validates a reversal request: a reason is required (the
    /// brief says the cashier must write one), trimmed, at most
    /// 500 characters.
    /// </summary>
    private static string ValidateReversalReason(ReversePaymentRequest? request)
    {
        if (request is null)
        {
            throw new ValidationException("reversal", "A reason is required to reverse a payment.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ValidationException("reason", "A reason is required to reverse a payment.");
        }

        var reason = request.Reason.Trim();
        if (reason.Length > Domain.Payments.Reversal.MaxReasonLength)
        {
            throw new ValidationException("reason", $"Reason must be at most {Domain.Payments.Reversal.MaxReasonLength} characters long.");
        }

        return reason;
    }

    /// <summary>
    /// Validates a take-payment request: amount present and greater
    /// than zero, branch present, and a given receivedAt not in the
    /// future. A receivedAt up to 60 seconds ahead is accepted:
    /// the cashier's computer clock and the server clock can differ
    /// by seconds, and a payment "now" must not be rejected for
    /// that. Returns the cleaned values, defaulting receivedAt to
    /// the current time when it is missing.
    /// </summary>
    private static (int Amount, DateTimeOffset ReceivedAtUtc, Guid BranchId) ValidatePaymentShape(TakePaymentRequest? request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request is null)
        {
            throw new ValidationException("payment", "Payment details are required.");
        }

        var amount = 0;
        if (request.Amount is null)
        {
            errors["amount"] = ["Payment amount is required."];
        }
        else if (request.Amount.Value <= 0)
        {
            errors["amount"] = ["Payment amount must be greater than zero."];
        }
        else
        {
            amount = request.Amount.Value;
        }

        var branchId = Guid.Empty;
        if (request.BranchId is null || request.BranchId.Value == Guid.Empty)
        {
            errors["branchId"] = ["Branch is required."];
        }
        else
        {
            branchId = request.BranchId.Value;
        }

        var receivedAtUtc = DateTimeOffset.UtcNow;
        if (request.ReceivedAt is not null)
        {
            // 60 seconds of clock-skew tolerance (see the summary).
            if (request.ReceivedAt.Value > DateTimeOffset.UtcNow.AddSeconds(60))
            {
                errors["receivedAt"] = ["Payment time cannot be in the future."];
            }
            else
            {
                // Normalized to UTC at the boundary: every stored
                // timestamp is UTC, so a range comparison (the M9
                // daily report) means the same instant on the
                // SQLite test double — which compares the stored
                // text — as on PostgreSQL timestamptz. A value
                // kept with its +06:00 offset would compare as a
                // different instant on SQLite.
                receivedAtUtc = request.ReceivedAt.Value.ToUniversalTime();
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return (amount, receivedAtUtc, branchId);
    }

    /// <summary>
    /// Validates everything that does not need the database: name,
    /// mobile, ids present, discount range and scale, course ids
    /// present and not duplicated. Returns the cleaned values.
    /// </summary>
    private static ValidatedEnrolment ValidateShape(EnrollStudentRequest? request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request is null)
        {
            throw new ValidationException("student", "Student details are required.");
        }

        string? name = null;
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Student name is required."];
        }
        else
        {
            name = request.Name.Trim();
            if (name.Length > Student.MaxNameLength)
            {
                errors["name"] = [$"Student name must be at most {Student.MaxNameLength} characters long."];
            }
        }

        string? mobile = null;
        if (string.IsNullOrWhiteSpace(request.Mobile))
        {
            errors["mobile"] = ["Mobile number is required."];
        }
        else
        {
            try
            {
                mobile = Student.NormalizeMobile(request.Mobile);
            }
            catch (ArgumentException)
            {
                errors["mobile"] = ["Mobile number must be 10–15 digits, with an optional leading '+'."];
            }
        }

        Guid branchId = Guid.Empty;
        if (request.BranchId is null || request.BranchId.Value == Guid.Empty)
        {
            errors["branchId"] = ["Branch is required."];
        }
        else
        {
            branchId = request.BranchId.Value;
        }

        Guid programId = Guid.Empty;
        if (request.ProgramId is null || request.ProgramId.Value == Guid.Empty)
        {
            errors["programId"] = ["Program is required."];
        }
        else
        {
            programId = request.ProgramId.Value;
        }

        List<Guid> courseIds = [];
        if (request.CourseIds is null || request.CourseIds.Count == 0)
        {
            errors["courses"] = ["At least one course is required."];
        }
        else
        {
            var seen = new HashSet<Guid>();
            for (var i = 0; i < request.CourseIds.Count; i++)
            {
                var courseId = request.CourseIds[i];
                if (courseId == Guid.Empty)
                {
                    errors[$"courses[{i}]"] = ["Course id is required."];
                }
                else if (!seen.Add(courseId))
                {
                    errors[$"courses[{i}]"] = ["A course can be chosen only once."];
                }
                else
                {
                    courseIds.Add(courseId);
                }
            }
        }

        var discountPercent = request.DiscountPercent ?? 0m;
        if (request.DiscountPercent is not null)
        {
            if (request.DiscountPercent.Value < 0 || request.DiscountPercent.Value > 100)
            {
                errors["discountPercent"] = ["Discount must be between 0 and 100."];
            }
            else if (request.DiscountPercent.Value * 100m != decimal.Truncate(request.DiscountPercent.Value * 100m))
            {
                errors["discountPercent"] = ["Discount must have at most 2 decimal places."];
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return new ValidatedEnrolment(name!, mobile!, branchId, programId, courseIds, discountPercent);
    }

    /// <summary>
    /// Checks every requested course id against the program's
    /// courses and returns the chosen courses in program order
    /// (Position), with their current fees — the snapshot input for
    /// <see cref="Student.Enrol"/>. A course that is not part of
    /// this program is a validation error (400), not a 404: the
    /// request is about this program's courses.
    /// </summary>
    private static List<(Guid CourseId, string CourseName, int Fee, int Position)> ValidateCourses(
        List<Guid> courseIds,
        Domain.Programs.Program program)
    {
        var errors = new Dictionary<string, string[]>();
        var chosen = new List<(Guid, string, int, int)>();

        var byId = program.Courses.ToDictionary(c => c.Id);
        for (var i = 0; i < courseIds.Count; i++)
        {
            var courseId = courseIds[i];
            if (!byId.TryGetValue(courseId, out var course))
            {
                errors[$"courses[{i}]"] = ["This course is not part of the selected program."];
            }
            else
            {
                chosen.Add((course.Id, course.Name, course.Fee, course.Position));
            }
        }

        // The total fee must fit in an int (the stored type). A sum
        // of ordinary course fees never comes close, but the check
        // keeps an absurd total a 400 instead of a silent overflow.
        if (errors.Count == 0 && chosen.Sum(c => (long)c.Item3) > int.MaxValue)
        {
            errors["courses"] = ["Total fee is too large."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        // Program order, not request order: the snapshot rows (and
        // the response) are deterministic.
        chosen.Sort((a, b) => a.Item4.CompareTo(b.Item4));
        return chosen;
    }

    private sealed record ValidatedEnrolment(
        string Name,
        string Mobile,
        Guid BranchId,
        Guid ProgramId,
        List<Guid> CourseIds,
        decimal DiscountPercent);
}
