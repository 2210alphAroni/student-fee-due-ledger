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
}
