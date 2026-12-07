using StudentFeeLedger.Application.Branches;

namespace StudentFeeLedger.Api.Endpoints;

/// <summary>
/// Branch endpoints (assignment API #1 and #2). Error mapping is
/// explicit and predictable: invalid input → 400, duplicate name or
/// exhausted code space → 409. Anything unexpected is left to the
/// framework's default 500 handling.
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

        return app;
    }
}
