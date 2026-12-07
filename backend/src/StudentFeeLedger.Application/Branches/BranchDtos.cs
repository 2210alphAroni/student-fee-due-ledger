using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Application.Branches;

/// <summary>Request body for POST /branches. Only the name is supplied by the caller; the branch code is assigned by the system.</summary>
public sealed record CreateBranchRequest(string? Name);

/// <summary>Response body for a branch, used by POST /branches and GET /branches.</summary>
public sealed record BranchResponse(Guid Id, int Code, string Name, DateTimeOffset CreatedAtUtc)
{
    public static BranchResponse From(Branch branch) =>
        new(branch.Id, branch.Code, branch.Name, branch.CreatedAtUtc);
}
