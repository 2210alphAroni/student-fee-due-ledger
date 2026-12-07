using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Application.Programs;
using StudentFeeLedger.Domain.Programs;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IProgramRepository"/>.
/// <see cref="CreateAsync"/> saves the program and its courses in one
/// <c>SaveChanges</c> call, so a program can never be left half-created.
/// Uniqueness is enforced by the database (unique indexes on the
/// normalized program name and on (ProgramId, normalized course
/// name)); a violation is translated back into the matching 409
/// exception instead of leaking a database error.
/// </summary>
public sealed class ProgramRepository : IProgramRepository
{
    private readonly LedgerDbContext _db;

    public ProgramRepository(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<Program> CreateAsync(Program program, CancellationToken cancellationToken)
    {
        _db.Programs.Add(program);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "IX_programs_NormalizedName"))
        {
            throw new DuplicateProgramNameException(program.Name);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, "IX_courses_ProgramId_NormalizedName"))
        {
            // Unreachable through the service (it rejects duplicate
            // course names first, and a fresh program id cannot collide
            // with another program's courses), but the index is the
            // backstop: report the first duplicated name, if any.
            var duplicate = program.Courses
                .GroupBy(c => c.NormalizedName, StringComparer.Ordinal)
                .FirstOrDefault(g => g.Count() > 1)
                ?.First();
            throw new DuplicateCourseNameException(duplicate?.Name ?? program.Courses.FirstOrDefault()?.Name ?? "course");
        }

        return program;
    }

    public async Task<IReadOnlyList<Program>> ListAsync(CancellationToken cancellationToken)
    {
        // Ordered by name: alphabetical order is deterministic, and
        // it translates on every provider. Ordering by CreatedAtUtc
        // was tried first and had to go — SQLite (the test double)
        // cannot translate ORDER BY on DateTimeOffset, and a timestamp
        // is a poor ordering key anyway (two programs can share one).
        return await _db.Programs
            .AsNoTracking()
            .Include(p => p.Courses)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Course> ChangeCourseFeeAsync(Guid courseId, int newFee, CancellationToken cancellationToken)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId, cancellationToken);

        if (course is null)
        {
            throw new CourseNotFoundException(courseId);
        }

        course.ChangeFee(newFee);
        await _db.SaveChangesAsync(cancellationToken);
        return course;
    }

    /// <summary>
    /// True when the failure is a unique-index violation on the named
    /// index. PostgreSQL names the violated constraint in the message
    /// ("duplicate key value violates unique constraint
    /// \"IX_programs_NormalizedName\""); SQLite reports the failed
    /// columns ("UNIQUE constraint failed: programs.NormalizedName").
    /// Anything else (e.g. a down database) must surface as-is.
    /// </summary>
    private static bool IsUniqueViolation(DbUpdateException ex, string indexName)
    {
        var sqliteColumns = indexName switch
        {
            "IX_programs_NormalizedName" => "UNIQUE constraint failed: programs.NormalizedName",
            "IX_courses_ProgramId_NormalizedName" => "UNIQUE constraint failed: courses.ProgramId, courses.NormalizedName",
            _ => null,
        };

        var inner = ex.InnerException;
        while (inner is not null)
        {
            var text = inner.Message;
            if (text.Contains(indexName, StringComparison.Ordinal)
                || (sqliteColumns is not null && text.Contains(sqliteColumns, StringComparison.Ordinal)))
            {
                return true;
            }

            inner = inner.InnerException;
        }

        return false;
    }
}
