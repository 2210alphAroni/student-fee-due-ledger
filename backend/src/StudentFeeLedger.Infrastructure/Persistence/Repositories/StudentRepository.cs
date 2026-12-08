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

        // Total paid per student, in one grouped query (all of a
        // student's payments count until reversals arrive in M8).
        // A separate query instead of a correlated subquery in the
        // projection: the grouped sum translates identically on
        // PostgreSQL and on the SQLite test double, and the list is
        // small.
        var studentIds = rows.Select(r => r.Student.Id).ToList();
        var paidByStudent = await _db.Payments
            .AsNoTracking()
            .Where(p => studentIds.Contains(p.StudentId))
            .GroupBy(p => p.StudentId)
            .Select(g => new { StudentId = g.Key, TotalPaid = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.StudentId, x => x.TotalPaid, cancellationToken);

        return rows
            .Select(r => paidByStudent.TryGetValue(r.Student.Id, out var totalPaid)
                ? r with { TotalPaid = totalPaid }
                : r)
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

            var totalPaid = await _db.Payments
                .Where(p => p.StudentId == studentId)
                .SumAsync(p => p.Amount, cancellationToken);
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
