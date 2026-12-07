using System.Data;
using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Application.Branches;
using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IBranchRepository"/>.
/// <see cref="CreateAsync"/> runs the duplicate check, the code
/// allocation and the insert inside one serializable transaction:
/// two concurrent creates can never produce the same name or the same
/// code. A unique index on <c>Code</c> and on <c>NormalizedName</c> is
/// the backstop; if a concurrent insert still collides, the attempt is
/// retried once, then the caller is told to try again.
/// </summary>
public sealed class BranchRepository : IBranchRepository
{
    private readonly LedgerDbContext _db;

    public BranchRepository(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<Branch> CreateAsync(string name, DateTimeOffset createdAtUtc, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var transaction =
                await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
                var normalized = name.Trim().ToUpperInvariant();

                if (await _db.Branches.AnyAsync(b => b.NormalizedName == normalized, cancellationToken))
                {
                    throw new DuplicateBranchNameException(name);
                }

                var maxCode = await _db.Branches.MaxAsync(b => (int?)b.Code, cancellationToken) ?? 0;
                var code = maxCode + 1;

                if (code > Branch.MaxCode)
                {
                    throw new BranchCodeSpaceExhaustedException();
                }

                var branch = Branch.Create(code, name, createdAtUtc);
                _db.Branches.Add(branch);
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return branch;
            }
            catch (DbUpdateException ex) when (IsConcurrencyConflict(ex) && attempt == 0)
            {
                // A concurrent insert raced us (unique violation on Code or
                // NormalizedName, or a serialization failure). Roll back and
                // retry once with a fresh read of the current state.
                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();
            }
        }

        throw new InvalidOperationException(
            "Could not create the branch because of a concurrent change. Please try again.");
    }

    public async Task<IReadOnlyList<Branch>> ListAsync(CancellationToken cancellationToken)
    {
        return await _db.Branches
            .AsNoTracking()
            .OrderBy(b => b.Code)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// True when the failure is a uniqueness or serialization conflict
    /// caused by a concurrent writer (PostgreSQL 23505 unique violation
    /// or 40001 serialization failure; SQLite "UNIQUE constraint failed").
    /// Anything else (e.g. a down database) must surface as-is.
    /// </summary>
    private static bool IsConcurrencyConflict(DbUpdateException ex)
    {
        var inner = ex.InnerException;
        while (inner is not null)
        {
            var text = inner.Message;
            if (text.Contains("23505", StringComparison.Ordinal)
                || text.Contains("40001", StringComparison.Ordinal)
                || text.Contains("UNIQUE constraint failed", StringComparison.Ordinal))
            {
                return true;
            }

            inner = inner.InnerException;
        }

        return false;
    }
}
