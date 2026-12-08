using System.Data;
using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Application.Students;
using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Domain.Payments;
using StudentFeeLedger.Domain.Programs;
using StudentFeeLedger.Domain.Students;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IStudentRepository"/>.
/// <see cref="CreateAsync"/> saves the student and its snapshot rows
/// in one <c>SaveChanges</c> call, so an enrolment can never be left
/// half-created. Lookups return null for unknown ids; the service
/// turns that into the 404. <see cref="TakePaymentAsync"/> runs the
/// due check, the receipt-number allocation and the payment insert
/// in one serializable transaction, so a failed payment never
/// consumes a receipt number.
/// </summary>
public sealed class StudentRepository : IStudentRepository
{
    private readonly LedgerDbContext _db;

    public StudentRepository(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<Branch?> GetBranchAsync(Guid branchId, CancellationToken cancellationToken)
    {
        return await _db.Branches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);
    }

    public async Task<Program?> GetProgramAsync(Guid programId, CancellationToken cancellationToken)
    {
        // Courses are needed to validate the requested course ids
        // and to snapshot their fees. Read-only, like the branch
        // lookup above.
        return await _db.Programs
            .AsNoTracking()
            .Include(p => p.Courses)
            .FirstOrDefaultAsync(p => p.Id == programId, cancellationToken);
    }

    public async Task<Student> CreateAsync(Student student, CancellationToken cancellationToken)
    {
        _db.Students.Add(student);
        await _db.SaveChangesAsync(cancellationToken);
        return student;
    }

    public async Task<Student?> GetByIdAsync(Guid studentId, CancellationToken cancellationToken)
    {
        return await _db.Students
            .Include(s => s.Courses)
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);
    }

    public async Task<IReadOnlyList<StudentListRow>> ListAsync(string? search, CancellationToken cancellationToken)
    {
        // Filter first, then join the names: the filter is a plain
        // entity query, which translates the same on PostgreSQL and
        // on the SQLite test double. Name matching is
        // case-insensitive (UPPER on both sides); mobile matching
        // ignores spaces and hyphens in the search term, because
        // stored mobiles are normalized that way. A term of only
        // spaces/hyphens has no mobile part left, so it matches on
        // name only.
        IQueryable<Student> students = _db.Students.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var upperTerm = term.ToUpper();
            var mobileTerm = term.Replace(" ", string.Empty).Replace("-", string.Empty);
            students = mobileTerm.Length == 0
                ? students.Where(s => s.Name.ToUpper().Contains(upperTerm))
                : students.Where(s => s.Name.ToUpper().Contains(upperTerm) || s.Mobile.Contains(mobileTerm));
        }

        // Ordered by name, then id, BEFORE the projection: EF Core
        // cannot translate an OrderBy that reaches into the projected
        // record (row.Student.Name), but ordering the entity query
        // translates on every provider. (Ordering by enrolment time
        // was rejected — SQLite cannot translate ORDER BY on
        // DateTimeOffset.)
        students = students
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id);

        // Inner joins are safe: the branch and program foreign keys
        // are delete-restricted, so every enrolment has both.
        var query =
            from student in students
            join branch in _db.Branches.AsNoTracking() on student.BranchId equals branch.Id
            join program in _db.Programs.AsNoTracking() on student.ProgramId equals program.Id
            select new StudentListRow(student, branch.Name, program.Name, 0);

        var rows = await query.ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return rows;
        }

        // Total paid per student, in one grouped query: the sum of
        // a student's payments minus the amounts of its reversed
        // payments (a reversed payment happened, but its money no
        // longer counts). A separate query instead of a correlated
        // subquery in the projection: the grouped sums translate
        // identically on PostgreSQL and on the SQLite test double,
        // and the list is small.
        var studentIds = rows.Select(r => r.Student.Id).ToList();
        var paidByStudent = await _db.Payments
            .AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId))
            .GroupBy(p => p.StudentId)
            .Select(g => new { StudentId = g.Key, TotalPaid = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.StudentId, x => x.TotalPaid, cancellationToken);
        var reversedByStudent = await _db.Reversals
            .AsNoTracking()
            .Join(_db.Payments, r => r.PaymentId, p => p.Id, (r, p) => new { r.Amount, p.StudentId })
            .Where(x => studentIds.Contains(x.StudentId))
            .GroupBy(x => x.StudentId)
            .Select(g => new { StudentId = g.Key, Reversed = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.StudentId, x => x.Reversed, cancellationToken);

        return rows
            .Select(r =>
            {
                var paid = paidByStudent.TryGetValue(r.Student.Id, out var totalPaid) ? totalPaid : 0;
                var reversed = reversedByStudent.TryGetValue(r.Student.Id, out var reversedAmount) ? reversedAmount : 0;
                return r with { TotalPaid = paid - reversed };
            })
            .ToList();
    }

    /// <summary>
    /// Takes a payment (POST /students/{studentId}/payments, M7).
    /// The whole operation is one serializable transaction, and it
    /// is the single source of truth for correctness:
    ///
    /// 1. The student is re-read and the amount is checked against
    ///    the live due — a 422 if the amount is above it — so no
    ///    payment can ever push a student past fully paid.
    /// 2. The payment branch must exist (404), because its code
    ///    forms the first two digits of the receipt number.
    /// 3. The per-branch receipt counter row is read and updated in
    ///    this transaction (created the first time a branch ever
    ///    takes a payment), so the counter and the payment commit
    ///    or roll back together: a failed payment never consumes a
    ///    receipt number — no gaps, no duplicates.
    /// 4. The payment row is inserted with the new receipt number.
    ///    The unique index on ReceiptNumber is the last line of
    ///    defence: if two transactions somehow produced the same
    ///    number, the second insert fails and rolls back instead
    ///    of writing a duplicate.
    ///
    /// Serializable isolation also means that if two payments for
    /// the same student race, the second transaction is rejected —
    /// the API endpoint turns that into a 409 ("another payment
    /// is in progress"), never into an overpayment or a duplicate
    /// receipt.
    /// </summary>
    public async Task<PaymentResult> TakePaymentAsync(Guid studentId, Guid branchId, int amount, DateTimeOffset receivedAtUtc, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var student = await _db.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);
            if (student is null)
            {
                throw new StudentNotFoundException(studentId);
            }

            var totalPaid = await NonReversedTotalPaidAsync(studentId, cancellationToken);
            var due = student.TotalPayable - totalPaid;
            if (amount > due)
            {
                throw new PaymentExceedsDueException(amount, due);
            }

            var branch = await _db.Branches
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == branchId, cancellationToken);
            if (branch is null)
            {
                throw new BranchNotFoundException(branchId);
            }

            var counter = await _db.ReceiptCounters
                .FirstOrDefaultAsync(c => c.BranchId == branchId, cancellationToken);
            if (counter is null)
            {
                counter = new ReceiptCounter(branchId);
                _db.ReceiptCounters.Add(counter);
            }

            int sequence;
            try
            {
                sequence = counter.AllocateNext();
            }
            catch (InvalidOperationException)
            {
                throw new ReceiptSequenceExhaustedException(branchId);
            }

            var receiptNumber = ReceiptNumber.Format(branch.Code, sequence);
            var payment = Payment.Create(studentId, branchId, receiptNumber, amount, receivedAtUtc, DateTimeOffset.UtcNow);
            _db.Payments.Add(payment);

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new PaymentResult(payment, branch.Name, TotalPaid: totalPaid + amount, Due: due - amount);
        }
        catch (DbUpdateException)
        {
            // The transaction could not commit: a serialization
            // conflict (two payments for the same student raced
            // past the lock) or a unique-receipt collision. Either
            // way the payment did not happen and no receipt number
            // was consumed — the cashier retries and the retry
            // succeeds. The API maps this to 409. (The lock is the
            // primary serialization mechanism; this is the backstop
            // for the case where the lock store was unavailable.)
            await transaction.RollbackAsync(cancellationToken);
            throw new StudentOperationInProgressException(studentId);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<Payment?> GetPaymentAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        return await _db.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
    }

    /// <summary>
    /// Reverses a payment (POST /payments/{paymentId}/reversal,
    /// M8). The whole operation is one serializable transaction,
    /// and it is the single source of truth for correctness:
    ///
    /// 1. The payment must exist (404), and must not already be
    ///    reversed (409) — the check and the insert are in the same
    ///    transaction, so two reversals of the same payment can
    ///    never both succeed.
    /// 2. The reversal row snapshots the payment's branch, receipt
    ///    number and amount, with the cashier's reason and the
    ///    reversal time. The payment row itself is never touched:
    ///    payments are never edited or deleted, only reversed.
    /// 3. The student's totals after the reversal are computed from
    ///    the live non-reversed total paid, minus this payment's
    ///    amount — the due goes back up by exactly the reversed
    ///    amount. The receipt counter is not touched: the reversed
    ///    receipt number is never reused, and the next payment
    ///    simply takes the next sequence number.
    ///
    /// Serializable isolation also means that if two reversals of
    /// the same payment race, the second transaction is rejected —
    /// the API endpoint turns that into a 409 ("already reversed"
    /// when the winner's row is now visible, "in progress"
    /// otherwise), never into a second reversal.
    /// </summary>
    public async Task<ReversalResult> ReversePaymentAsync(Guid paymentId, string reason, CancellationToken cancellationToken)
    {
        Payment? payment = null;
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            payment = await _db.Payments
                .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);
            if (payment is null)
            {
                throw new PaymentNotFoundException(paymentId);
            }

            var alreadyReversed = await _db.Reversals
                .AnyAsync(r => r.PaymentId == paymentId, cancellationToken);
            if (alreadyReversed)
            {
                throw new PaymentAlreadyReversedException(paymentId, payment.ReceiptNumber);
            }

            var student = await _db.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == payment.StudentId, cancellationToken);
            if (student is null)
            {
                // Unreachable in practice: the payment's student
                // foreign key is delete-restricted, so the student
                // always exists. Defensive, like the branch lookup
                // in the details query.
                throw new StudentNotFoundException(payment.StudentId);
            }

            var reversal = Reversal.Create(payment, reason, DateTimeOffset.UtcNow);
            _db.Reversals.Add(reversal);

            // The reversal row is added but not yet saved, so the
            // live total still counts this payment: subtract it
            // here to get the totals after the reversal.
            var totalPaid = await NonReversedTotalPaidAsync(payment.StudentId, cancellationToken) - payment.Amount;
            var due = student.TotalPayable - totalPaid;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var branch = await _db.Branches
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == payment.BranchId, cancellationToken);
            return new ReversalResult(reversal, payment.StudentId, branch?.Name ?? string.Empty, totalPaid, due);
        }
        catch (DbUpdateException)
        {
            // The transaction could not commit: a serialization
            // conflict (two reversals of the same payment raced
            // past the lock) or a unique-index collision on
            // PaymentId. Either way no second reversal was written.
            // Re-check after the rollback: if a reversal row is now
            // visible, the other reversal won and this one is
            // "already reversed"; otherwise the cashier retries.
            await transaction.RollbackAsync(cancellationToken);
            var nowReversed = payment is not null
                && await _db.Reversals.AnyAsync(r => r.PaymentId == paymentId, cancellationToken);
            if (nowReversed)
            {
                throw new PaymentAlreadyReversedException(paymentId, payment!.ReceiptNumber);
            }

            throw new StudentOperationInProgressException(payment?.StudentId ?? Guid.Empty);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// All reversals for one student, oldest first (by reversal
    /// time, then receipt number). A reversal belongs to the
    /// student through its payment. Ordered in memory after a plain
    /// read: SQLite, the test double, cannot translate ORDER BY on
    /// DateTimeOffset (same reason the payments list orders in
    /// memory); one student's reversals are few, so the in-memory
    /// sort is cheap and behaves identically on PostgreSQL.
    /// </summary>
    public async Task<IReadOnlyList<Reversal>> ListReversalsAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var paymentIds = await _db.Payments
            .AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);
        if (paymentIds.Count == 0)
        {
            return [];
        }

        var reversals = await _db.Reversals
            .AsNoTracking()
            .Where(r => paymentIds.Contains(r.PaymentId))
            .ToListAsync(cancellationToken);
        return reversals
            .OrderBy(r => r.ReversedAtUtc)
            .ThenBy(r => r.ReceiptNumber)
            .ToList();
    }

    /// <summary>
    /// One branch's daily collection (GET
    /// /branches/{branchId}/collections, M9). Two plain reads,
    /// each filtered by its own timestamp against the caller's
    /// UTC window — payments by <c>ReceivedAtUtc</c>, reversals
    /// by <c>ReversedAtUtc</c> (the reversal's branch is the
    /// original payment's branch, snapshotted in M8). A payment
    /// that was reversed still appears in the payments list of
    /// its <c>receivedAt</c> day: it happened that day, and the
    /// reversal is a separate row on the reversal day. Both lists
    /// are ordered in memory after a plain read: SQLite, the test
    /// double, cannot translate ORDER BY on DateTimeOffset (same
    /// reason the payments and reversals lists order in memory);
    /// one branch's one day of rows is small, so the in-memory
    /// sort is cheap and behaves identically on PostgreSQL.
    /// The day window itself is also applied in memory, after a
    /// branch-scoped read: EF Core's SQLite provider cannot
    /// translate DateTimeOffset comparisons (>=, &lt;) at all, so
    /// a server-side range filter would fail on the test double
    /// even though it translates fine on PostgreSQL timestamptz.
    /// The branch filter does translate and uses the index, so
    /// the read is scoped to one branch's rows; see DECISIONS.md
    /// M9 for the production alternative (a persisted Dhaka-day
    /// column). The caller passes instants, never local times,
    /// and every stored timestamp is UTC (payments are normalized
    /// to UTC in the service, reversals are stamped with UtcNow),
    /// so the window means the same instant on the SQLite test
    /// double and on PostgreSQL timestamptz.
    /// </summary>
    public async Task<DailyCollections> GetDailyCollectionsAsync(
        Guid branchId,
        DateTimeOffset dayStartUtc,
        DateTimeOffset dayEndUtc,
        CancellationToken cancellationToken)
    {
        var payments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.BranchId == branchId)
            .Join(_db.Students.AsNoTracking(), p => p.StudentId, s => s.Id,
                (p, s) => new CollectionPaymentRow(p.Id, p.StudentId, s.Name, p.ReceiptNumber, p.Amount, p.ReceivedAtUtc))
            .ToListAsync(cancellationToken);
        payments = payments
            .Where(p => p.ReceivedAtUtc >= dayStartUtc && p.ReceivedAtUtc < dayEndUtc)
            .OrderBy(p => p.ReceivedAtUtc)
            .ThenBy(p => p.ReceiptNumber)
            .ToList();

        var reversals = await _db.Reversals
            .AsNoTracking()
            .Where(r => r.BranchId == branchId)
            .Join(_db.Payments.AsNoTracking(), r => r.PaymentId, p => p.Id,
                (r, p) => new { Reversal = r, p.StudentId })
            .Join(_db.Students.AsNoTracking(), x => x.StudentId, s => s.Id,
                (x, s) => new CollectionReversalRow(
                    x.Reversal.Id, x.Reversal.PaymentId, x.StudentId, s.Name,
                    x.Reversal.ReceiptNumber, x.Reversal.Amount, x.Reversal.Reason, x.Reversal.ReversedAtUtc))
            .ToListAsync(cancellationToken);
        reversals = reversals
            .Where(r => r.ReversedAtUtc >= dayStartUtc && r.ReversedAtUtc < dayEndUtc)
            .OrderBy(r => r.ReversedAtUtc)
            .ThenBy(r => r.ReceiptNumber)
            .ToList();

        return new DailyCollections(payments, reversals);
    }

    /// <summary>
    /// One branch's due report (GET /branches/{branchId}/due,
    /// M10 — bonus, brief §1.6): the branch's enrolled students,
    /// grouped by program. Two plain reads (students, then the
    /// grouped payment and reversal sums, like the student list
    /// in <see cref="ListAsync"/>) and the grouping in memory:
    /// a GroupBy over joins would translate differently on the
    /// SQLite test double than on PostgreSQL, and one branch's
    /// students are few, so the in-memory grouping is cheap and
    /// behaves identically on both providers. The due is the
    /// enrolment snapshot's total payable minus the student's
    /// non-reversed payments — the same rule as the list and the
    /// details, so the three can never disagree. A payment taken
    /// at another branch counts here: the query is by the
    /// student's enrolment branch, not by the payment branch.
    /// Programs are ordered alphabetically by name, like GET
    /// /programs; a program with no enrolments at this branch
    /// does not appear.
    /// </summary>
    public async Task<BranchDueReport> GetBranchDueReportAsync(Guid branchId, CancellationToken cancellationToken)
    {
        var students = await _db.Students
            .AsNoTracking()
            .Where(s => s.BranchId == branchId)
            .ToListAsync(cancellationToken);
        if (students.Count == 0)
        {
            return new BranchDueReport([]);
        }

        var programIds = students.Select(s => s.ProgramId).Distinct().ToList();
        var programNames = await _db.Programs
            .AsNoTracking()
            .Where(p => programIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);

        var studentIds = students.Select(s => s.Id).ToList();
        var paidByStudent = await _db.Payments
            .AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId))
            .GroupBy(p => p.StudentId)
            .Select(g => new { StudentId = g.Key, TotalPaid = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.StudentId, x => x.TotalPaid, cancellationToken);
        var reversedByStudent = await _db.Reversals
            .AsNoTracking()
            .Join(_db.Payments, r => r.PaymentId, p => p.Id, (r, p) => new { r.Amount, p.StudentId })
            .Where(x => studentIds.Contains(x.StudentId))
            .GroupBy(x => x.StudentId)
            .Select(g => new { StudentId = g.Key, Reversed = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.StudentId, x => x.Reversed, cancellationToken);

        var rows = students
            .GroupBy(s => s.ProgramId)
            .OrderBy(g => programNames[g.Key])
            .Select(g =>
            {
                var totalPayable = g.Sum(s => s.TotalPayable);
                var totalPaid = g.Sum(s =>
                {
                    var paid = paidByStudent.TryGetValue(s.Id, out var total) ? total : 0;
                    var reversed = reversedByStudent.TryGetValue(s.Id, out var reversedAmount) ? reversedAmount : 0;
                    return paid - reversed;
                });
                return new DueReportProgramRow(
                    g.Key,
                    programNames[g.Key],
                    g.Count(),
                    totalPayable,
                    totalPaid,
                    totalPayable - totalPaid);
            })
            .ToList();
        return new BranchDueReport(rows);
    }

    /// <summary>
    /// What a student has actually paid: the sum of their payments
    /// minus the amounts of their reversed payments. A reversed
    /// payment happened, but its money no longer counts.
    /// </summary>
    private async Task<int> NonReversedTotalPaidAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var paid = await _db.Payments
            .Where(p => p.StudentId == studentId)
            .SumAsync(p => p.Amount, cancellationToken);
        var reversed = await _db.Reversals
            .Join(_db.Payments, r => r.PaymentId, p => p.Id, (r, p) => new { r.Amount, p.StudentId })
            .Where(x => x.StudentId == studentId)
            .SumAsync(x => x.Amount, cancellationToken);
        return paid - reversed;
    }

    /// <summary>
    /// All payments for one student, oldest first (by received
    /// time, then receipt number). Payments are never deleted or
    /// edited — only reversed (M8) — so this list is the student's
    /// full payment history. Ordered in memory after a plain read:
    /// SQLite, the test double, cannot translate ORDER BY on
    /// DateTimeOffset (same reason the student list orders by name,
    /// not enrolment time); one student's payments are few, so the
    /// in-memory sort is cheap and translates identically on
    /// PostgreSQL.
    /// </summary>
    public async Task<IReadOnlyList<Payment>> ListPaymentsAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var payments = await _db.Payments
            .AsNoTracking()
            .Where(p => p.StudentId == studentId)
            .ToListAsync(cancellationToken);
        return payments
            .OrderBy(p => p.ReceivedAtUtc)
            .ThenBy(p => p.ReceiptNumber)
            .ToList();
    }
}
