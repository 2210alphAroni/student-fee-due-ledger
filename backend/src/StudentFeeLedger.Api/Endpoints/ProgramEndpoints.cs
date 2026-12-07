using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Programs;

namespace StudentFeeLedger.Api.Endpoints;

/// <summary>
/// Program and course endpoints (assignment API #3, #4 and #5).
/// Error mapping is explicit and predictable: invalid input → 400,
/// unknown course → 404, duplicate program or course name → 409.
/// Anything unexpected is left to the framework's default 500 handling.
/// </summary>
public static class ProgramEndpoints
{
    public static WebApplication MapProgramEndpoints(this WebApplication app)
    {
        var programs = app.MapGroup("/programs");

        programs.MapPost("", async (CreateProgramRequest? request, ProgramService service, CancellationToken ct) =>
        {
            try
            {
                var created = await service.CreateProgramAsync(request, ct);
                return Results.Created($"/programs/{created.Id}", created);
            }
            catch (ValidationException ex)
            {
                return Results.ValidationProblem(ex.Errors);
            }
            catch (DuplicateProgramNameException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
            catch (DuplicateCourseNameException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        });

        programs.MapGet("", async (ProgramService service, CancellationToken ct) =>
            Results.Ok(await service.ListProgramsAsync(ct)));

        var courses = app.MapGroup("/courses");

        courses.MapPatch("/{courseId:guid}", async (Guid courseId, ChangeCourseFeeRequest? request, ProgramService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.ChangeCourseFeeAsync(courseId, request, ct);
                return Results.Ok(updated);
            }
            catch (ValidationException ex)
            {
                return Results.ValidationProblem(ex.Errors);
            }
            catch (CourseNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });

        return app;
    }
}
