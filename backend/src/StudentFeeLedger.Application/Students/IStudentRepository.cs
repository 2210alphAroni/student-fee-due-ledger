using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Domain.Payments;
using StudentFeeLedger.Domain.Programs;
using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Persistence contract for enrolments. The branch and program
/// lookups live here (not on the branch/program repositories) because
/// enrolment is the use case that needs them, and the lookup plus the
/// insert belong to one enrolment transaction: the student and its
/// snapshot rows are saved atomically, so an enrolment can never be
/// left half-created.
/// </summary>
public interface IStudentRepository
{
    /// <summary>The branch with the given id, or null when it does not exist.</summary>
    Task<Branch?> GetBranchAsync(Guid branchId, CancellationToken cancellationToken);

    /// <summary>
    /// The program with the given id, with its courses, or null when
    /// it does not exist.
    /// </summary>
    Task<Program?> GetProgramAsync(Guid programId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the student with its snapshot rows. The student is
    /// already fully validated by the service; this only persists it.
    /// </summary>
    Task<Student> CreateAsync(Student student, CancellationToken cancellationToken);

    /// <summary>
    /// The student with the given id, with its snapshot rows, or null
    /// when it does not exist. Used by the student details endpoint
    /// (M6) and by tests that verify an enrolment survived a later
    /// fee change.
    /// </summary>
    Task<Student?> GetByIdAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>
    /// All enrolments for the student list (M5), each with the name
    /// of the branch it was enrolled at and the name of its program.
    /// <paramref name="search"/> is the already-trimmed search term
    /// (null or empty means no filter): it matches case-insensitively
    /// against the student name (partial) or the mobile number
    /// (partial, spaces and hyphens ignored). The list is ordered by
    /// student name, then id — deterministic on every provider.
    /// (Ordering by enrolment time was considered and rejected:
    /// SQLite, the test double, cannot translate ORDER BY on
    /// DateTimeOffset.)
    /// </summary>
    Task<IReadOnlyList<StudentListRow>> ListAsync(string? search, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a payment from a student, atomically: the due check,
    /// the receipt-number allocation and the payment insert run in
    /// one serializable transaction, so two concurrent payments can
    /// never overpay the student and can never receive the same
    /// receipt number. Throws <see cref="StudentNotFoundException"/>
    /// for an unknown student, <see cref="BranchNotFoundException"/>
    /// for an unknown branch, <see cref="PaymentExceedsDueException"/>
    /// when the amount is larger than the remaining due, and
    /// <see cref="ReceiptSequenceExhaustedException"/> when the
    /// branch has no receipt numbers left. A failed payment consumes
    /// no receipt number — the counter and the insert commit or roll
    /// back together. The due is computed against the live total
    /// paid, which excludes reversed payments (M8).
    /// </summary>
    Task<PaymentResult> TakePaymentAsync(
        Guid studentId,
        Guid branchId,
        int amount,
        DateTimeOffset receivedAtUtc,
        CancellationToken cancellationToken);

    /// <summary>
    /// The payment with the given id, or null when it does not
    /// exist. Used by the reversal use case (M8) to find the
    /// student the per-student lock must cover before reversing.
    /// </summary>
    Task<Payment?> GetPaymentAsync(Guid paymentId, CancellationToken cancellationToken);

    /// <summary>
    /// Reverses a payment, atomically: the already-reversed check
    /// and the reversal insert run in one serializable transaction,
    /// so two concurrent reversals of the same payment can never
    /// both succeed. Throws <see cref="PaymentNotFoundException"/>
    /// for an unknown payment and
    /// <see cref="PaymentAlreadyReversedException"/> when the
    /// payment was already reversed. The reversed amount stops
    /// counting towards the student's total paid (the due goes back
    /// up), and the reversed receipt number is never reused — the
    /// receipt counter is not touched by a reversal, so the next
    /// payment simply takes the next sequence number.
    /// </summary>
    Task<ReversalResult> ReversePaymentAsync(
        Guid paymentId,
        string reason,
        CancellationToken cancellationToken);

    /// <summary>
    /// Every payment for one student, oldest first (by
    /// <c>ReceivedAtUtc</c>, then receipt number). Reversals are
    /// listed separately by <see cref="ListReversalsAsync"/>; a
    /// reversed payment still appears here (it happened), but its
    /// amount no longer counts towards the total paid.
    /// </summary>
    Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>
    /// Every reversal for one student, oldest first (by
    /// <c>ReversedAtUtc</c>, then receipt number). A reversal
    /// belongs to the student through its payment.
    /// </summary>
    Task<IReadOnlyList<Reversal>> ListReversalsAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>
    /// One branch's daily collection (M9): every payment taken at
    /// this branch whose <c>receivedAt</c> falls in the half-open
    /// UTC window [<paramref name="dayStartUtc"/>,
    /// <paramref name="dayEndUtc"/>), and every reversal whose
    /// reversal time falls in the same window and whose original
    /// payment was taken at this branch. The caller computes the
    /// window from the requested Asia/Dhaka day, so the repository
    /// only ever compares instants — a payment counts on its
    /// <c>receivedAt</c> day and a reversal on its reversal day,
    /// and a later reversal never changes an earlier day's report.
    /// Payments are oldest first (by <c>ReceivedAtUtc</c>, then
    /// receipt number), reversals oldest first (by
    /// <c>ReversedAtUtc</c>, then receipt number). A payment that
    /// was reversed still appears in the payments list of its
    /// <c>receivedAt</c> day — it happened that day — and its
    /// reversal appears in the reversals list of the reversal day.
    /// </summary>
    Task<DailyCollections> GetDailyCollectionsAsync(
        Guid branchId,
        DateTimeOffset dayStartUtc,
        DateTimeOffset dayEndUtc,
        CancellationToken cancellationToken);

    /// <summary>
    /// One branch's due report (M10 — bonus, brief §1.6): every
    /// student enrolled at this branch, grouped by program. Each
    /// program row carries the number of enrolments in that
    /// program at this branch, the summed total payable (from the
    /// enrolment snapshots), the summed total paid (payments
    /// minus reversed amounts, M8) and the summed due. Programs
    /// are ordered alphabetically by name; a program with no
    /// enrolments at this branch does not appear. A payment taken
    /// at another branch still counts towards the student's due
    /// here: the due belongs to the enrolment, and the enrolment
    /// belongs to this branch (the brief groups the branch's
    /// enrolled students, not the branch's counters).
    /// </summary>
    Task<BranchDueReport> GetBranchDueReportAsync(
        Guid branchId,
        CancellationToken cancellationToken);
}

/// <summary>
/// The outcome of taking a payment: the created payment, the name
/// of the branch counter where the money was taken, and the
/// student's totals after this payment.
/// </summary>
public sealed record PaymentResult(Payment Payment, string BranchName, int TotalPaid, int Due);

/// <summary>
/// The outcome of reversing a payment: the created reversal, the
/// student it belongs to, the name of the original payment's branch
/// (a reversal counts in that branch's daily collection report),
/// and the student's totals after this reversal — the reversed
/// amount no longer counts towards what was paid, so the due goes
/// back up.
/// </summary>
public sealed record ReversalResult(Reversal Reversal, Guid StudentId, string BranchName, int TotalPaid, int Due);

/// <summary>
/// One row of the student list: the enrolment plus the names the
/// list shows. The program and branch names come from joins — the
/// foreign keys are delete-restricted, so every enrolment has both.
/// <see cref="TotalPaid"/> is the sum of the student's payments
/// minus the amounts of its reversed payments.
/// </summary>
public sealed record StudentListRow(Student Student, string BranchName, string ProgramName, int TotalPaid);

/// <summary>
/// One branch's daily collection (M9): the payments taken that
/// day and the reversals made that day, each with the student's
/// name (from a join — every payment belongs to an enrolment, so
/// the name always exists).
/// </summary>
public sealed record DailyCollections(
    IReadOnlyList<CollectionPaymentRow> Payments,
    IReadOnlyList<CollectionReversalRow> Reversals);

/// <summary>One payment inside a daily collection report.</summary>
public sealed record CollectionPaymentRow(
    Guid PaymentId,
    Guid StudentId,
    string StudentName,
    string ReceiptNumber,
    int Amount,
    DateTimeOffset ReceivedAtUtc);

/// <summary>One reversal inside a daily collection report.</summary>
public sealed record CollectionReversalRow(
    Guid ReversalId,
    Guid PaymentId,
    Guid StudentId,
    string StudentName,
    string ReceiptNumber,
    int Amount,
    string Reason,
    DateTimeOffset ReversedAtUtc);

/// <summary>
/// One branch's due report (M10): the per-program rows for the
/// branch's enrolled students. The totals are computed from the
/// rows by the response DTO, so the rows and the totals can never
/// disagree.
/// </summary>
public sealed record BranchDueReport(IReadOnlyList<DueReportProgramRow> Programs);

/// <summary>One program inside a branch due report.</summary>
public sealed record DueReportProgramRow(
    Guid ProgramId,
    string ProgramName,
    int StudentCount,
    int TotalPayable,
    int TotalPaid,
    int TotalDue);
