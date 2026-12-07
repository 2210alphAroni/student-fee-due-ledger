using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Students;

namespace StudentFeeLedger.Api.Endpoints;

/// <summary>
/// Enrolment endpoint (assignment API #6). Error mapping is explicit
/// and predictable: invalid input → 400, unknown branch or program →
/// 404, a course that is not part of the chosen program → 400.
/// Anything unexpected is left to the framework's default 500
/// handling.
/// </summary>
public static class StudentEndpoints
{
    public static WebApplication MapStudentEndpoints(this WebApplication app)
    {
        var students = app.MapGroup("/students");

        students.MapPost("", async (EnrollStudentRequest? request, StudentService service, CancellationToken ct) =>
        {
            try
            {
                var created = await service.EnrollStudentAsync(request, ct);
                return Results.Created($"/students/{created.Id}", created);
            }
            catch (ValidationException ex)
            {
                return Results.ValidationProblem(ex.Errors);
            }
            catch (BranchNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
            catch (ProgramNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });

        return app;
    }
}
