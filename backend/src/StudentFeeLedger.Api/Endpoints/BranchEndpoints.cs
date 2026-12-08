using StudentFeeLedger.Application.Branches;
using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Students;

namespace StudentFeeLedger.Api.Endpoints;

/// <summary>
/// Branch endpoints (assignment API #1, #2 and #11, plus the
/// bonus due report). Error mapping is explicit and predictable:
/// invalid input → 400, duplicate name or exhausted code space →
/// 409, unknown branch → 404. The daily collection report (API
/// #11) takes a <c>?date=YYYY-MM-DD</c> query parameter — a
/// missing or malformed date is a 400. Anything unexpected is
/// left to the framework's default 500 handling.
/// </summary>
public static class BranchEndpoints
{
    public static WebApplication MapBranchEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/branches");

        group.MapPost("", async (CreateBranchRequest? request, BranchService service, CancellationToken ct) =>
        {
            try
            {
                var created = await service.CreateBranchAsync(request?.Name, ct);
                return Results.Created($"/branches/{created.Id}", created);
            }
            catch (ValidationException ex)
            {
                return Results.ValidationProblem(ex.Errors);
            }
            catch (DuplicateBranchNameException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
            catch (BranchCodeSpaceExhaustedException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        });

        group.MapGet("", async (BranchService service, CancellationToken ct) =>
            Results.Ok(await service.ListBranchesAsync(ct)));

        group.MapGet("/{branchId:guid}/collections", async (Guid branchId, string? date, StudentService service, CancellationToken ct) =>
        {
            try
            {
                var report = await service.GetDailyCollectionsAsync(branchId, date, ct);
                return Results.Ok(report);
            }
            catch (ValidationException ex)
            {
                return Results.ValidationProblem(ex.Errors);
            }
            catch (BranchNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });

        group.MapGet("/{branchId:guid}/due", async (Guid branchId, StudentService service, CancellationToken ct) =>
        {
            try
            {
                var report = await service.GetBranchDueReportAsync(branchId, ct);
                return Results.Ok(report);
            }
            catch (BranchNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });

        return app;
    }
}
