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
    /// back together.
    /// </summary>
    Task<PaymentResult> TakePaymentAsync(
        Guid studentId,
        Guid branchId,
        int amount,
        DateTimeOffset receivedAtUtc,
        CancellationToken cancellationToken);

    /// <summary>
    /// Every payment for one student, oldest first (by
    /// <c>ReceivedAtUtc</c>, then receipt number). Reversals are
    /// listed separately by the reversal feature (M8); until then
    /// every payment counts towards the total paid.
    /// </summary>
    Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid studentId, CancellationToken cancellationToken);
}

/// <summary>
/// The outcome of taking a payment: the created payment, the name
/// of the branch counter where the money was taken, and the
/// student's totals after this payment.
/// </summary>
public sealed record PaymentResult(Payment Payment, string BranchName, int TotalPaid, int Due);

/// <summary>
/// One row of the student list: the enrolment plus the names the
/// list shows. The program and branch names come from joins — the
/// foreign keys are delete-restricted, so every enrolment has both.
/// <see cref="TotalPaid"/> is the sum of the student's payments
/// (all of them count until reversals arrive in M8).
/// </summary>
public sealed record StudentListRow(Student Student, string BranchName, string ProgramName, int TotalPaid);
