using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Application.Branches;

/// <summary>
/// Branch use cases: create a branch and list all branches.
/// Input-shape validation happens here (and is reported as a 400);
/// uniqueness and code allocation happen atomically in the repository.
/// </summary>
public sealed class BranchService
{
    private readonly IBranchRepository _branches;

    public BranchService(IBranchRepository branches)
    {
        _branches = branches;
    }

    public async Task<BranchResponse> CreateBranchAsync(string? name, CancellationToken cancellationToken = default)
    {
        var trimmed = ValidateName(name);
        var branch = await _branches.CreateAsync(trimmed, DateTimeOffset.UtcNow, cancellationToken);
        return BranchResponse.From(branch);
    }

    public async Task<IReadOnlyList<BranchResponse>> ListBranchesAsync(CancellationToken cancellationToken = default)
    {
        var branches = await _branches.ListAsync(cancellationToken);
        return branches.Select(BranchResponse.From).ToList();
    }

    private static string ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ValidationException("name", "Branch name is required.");
        }

        var trimmed = name.Trim();

        if (trimmed.Length > Branch.MaxNameLength)
        {
            throw new ValidationException("name", $"Branch name must be at most {Branch.MaxNameLength} characters long.");
        }

        return trimmed;
    }
}
