namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Response body for the branch due report
/// (GET /branches/{branchId}/due, M10 — bonus, brief §1.6).
/// All students enrolled at one branch, grouped by program:
/// per program the number of enrolled students, total payable,
/// total paid and total due, plus the branch's grand totals.
/// <see cref="TotalPaid"/> is the sum of the students' payments
/// minus the amounts of their reversed payments (M8) and
/// <see cref="TotalDue"/> is total payable minus total paid —
/// the same due rule as the student list (M5) and details (M6),
/// so the three can never disagree. Programs with no enrolments
/// at this branch do not appear; programs are ordered
/// alphabetically by name, like GET /programs.
/// </summary>
public sealed record BranchDueReportResponse(
    Guid BranchId,
    string BranchName,
    int StudentCount,
    int TotalPayable,
    int TotalPaid,
    int TotalDue,
    IReadOnlyList<DueReportProgramItemResponse> Programs)
{
    public static BranchDueReportResponse From(
        Guid branchId,
        string branchName,
        BranchDueReport report)
    {
        var programs = report.Programs
            .Select(DueReportProgramItemResponse.From)
            .ToList();
        var totalPayable = programs.Sum(p => p.TotalPayable);
        var totalPaid = programs.Sum(p => p.TotalPaid);
        var totalDue = programs.Sum(p => p.TotalDue);
        return new BranchDueReportResponse(
            branchId,
            branchName,
            programs.Sum(p => p.StudentCount),
            totalPayable,
            totalPaid,
            totalDue,
            programs);
    }
}

/// <summary>One program inside a branch due report: the enrolments in that program at this branch, with their totals.</summary>
public sealed record DueReportProgramItemResponse(
    Guid ProgramId,
    string ProgramName,
    int StudentCount,
    int TotalPayable,
    int TotalPaid,
    int TotalDue)
{
    public static DueReportProgramItemResponse From(DueReportProgramRow row) =>
        new(row.ProgramId, row.ProgramName, row.StudentCount, row.TotalPayable, row.TotalPaid, row.TotalDue);
}
