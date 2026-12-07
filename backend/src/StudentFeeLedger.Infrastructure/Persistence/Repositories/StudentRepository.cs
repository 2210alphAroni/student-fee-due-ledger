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
}
