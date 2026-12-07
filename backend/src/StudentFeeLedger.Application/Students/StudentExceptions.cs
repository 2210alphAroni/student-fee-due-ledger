namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Thrown when the branch an enrolment names does not exist. Mapped
/// to 404 Not Found by the Api layer.
/// </summary>
public sealed class BranchNotFoundException : Exception
{
    public BranchNotFoundException(Guid branchId)
        : base($"No branch exists with id '{branchId}'.")
    {
        BranchId = branchId;
    }

    public Guid BranchId { get; }
}

/// <summary>
/// Thrown when the program an enrolment names does not exist. Mapped
/// to 404 Not Found by the Api layer.
/// </summary>
public sealed class ProgramNotFoundException : Exception
{
    public ProgramNotFoundException(Guid programId)
        : base($"No program exists with id '{programId}'.")
    {
        ProgramId = programId;
    }

    public Guid ProgramId { get; }
}
