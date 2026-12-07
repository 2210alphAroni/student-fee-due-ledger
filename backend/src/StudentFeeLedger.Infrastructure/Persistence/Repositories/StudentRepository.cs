using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Application.Students;
using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Domain.Programs;
using StudentFeeLedger.Domain.Students;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IStudentRepository"/>.
/// <see cref="CreateAsync"/> saves the student and its snapshot rows
/// in one <c>SaveChanges</c> call, so an enrolment can never be left
/// half-created. Lookups return null for unknown ids; the service
/// turns that into the 404.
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
            select new StudentListRow(student, branch.Name, program.Name);

        return await query.ToListAsync(cancellationToken);
    }
}
