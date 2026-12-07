using StudentFeeLedger.Domain.Programs;

namespace StudentFeeLedger.Application.Programs;

/// <summary>
/// Persistence contract for programs and courses. The implementation
/// owns the transaction boundary for creates: the program, its courses
/// and the uniqueness checks are saved atomically, so a program can
/// never be left half-created.
/// </summary>
public interface IProgramRepository
{
    /// <summary>
    /// Creates a program with its courses. Throws
    /// <see cref="DuplicateProgramNameException"/> when the (trimmed,
    /// case-insensitive) program name already exists, and
    /// <see cref="DuplicateCourseNameException"/> when a course name is
    /// already in use inside the program.
    /// </summary>
    Task<Program> CreateAsync(Program program, CancellationToken cancellationToken);

    /// <summary>All programs with their courses, ordered by name.</summary>
    Task<IReadOnlyList<Program>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Changes a course's current fee. Throws
    /// <see cref="CourseNotFoundException"/> when no course has the
    /// given id. Only the current fee changes; already-enrolled
    /// students keep their enrolment-time snapshot (M4).
    /// </summary>
    Task<Course> ChangeCourseFeeAsync(Guid courseId, int newFee, CancellationToken cancellationToken);
}
