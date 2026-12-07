using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Application.Branches;

/// <summary>
/// Persistence contract for branches. The implementation owns the
/// transaction boundary: <see cref="CreateAsync"/> performs the duplicate
/// check, the code allocation and the insert atomically, so two cashiers
/// creating branches at the same time can never create the same name or
/// the same code twice.
/// </summary>
public interface IBranchRepository
{
    /// <summary>
    /// Creates a branch with the next free code. Throws
    /// <see cref="DuplicateBranchNameException"/> when the (trimmed,
    /// case-insensitive) name already exists, and
    /// <see cref="BranchCodeSpaceExhaustedException"/> when no code is left.
    /// </summary>
    Task<Branch> CreateAsync(string name, DateTimeOffset createdAtUtc, CancellationToken cancellationToken);

    /// <summary>All branches, ordered by code (creation order).</summary>
    Task<IReadOnlyList<Branch>> ListAsync(CancellationToken cancellationToken);
}
