using StudentFeeLedger.Domain.Branches;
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
}

/// <summary>
/// One row of the student list: the enrolment plus the names the
/// list shows. The program and branch names come from joins — the
/// foreign keys are delete-restricted, so every enrolment has both.
/// </summary>
public sealed record StudentListRow(Student Student, string BranchName, string ProgramName);
