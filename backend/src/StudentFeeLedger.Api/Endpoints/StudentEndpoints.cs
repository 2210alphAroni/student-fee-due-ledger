using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Students;

namespace StudentFeeLedger.Api.Endpoints;

/// <summary>
/// Enrolment, student-list and student-details endpoints (assignment
/// API #6, #7 and #8). Error mapping is explicit and predictable:
/// invalid input → 400, unknown branch, program or student → 404, a
/// course that is not part of the chosen program → 400. The list
/// takes an optional <c>?search=</c> query parameter (name or
/// mobile, partial, case-insensitive); a missing or blank search
/// lists everyone. Anything unexpected is left to the framework's
/// default 500 handling.
/// </summary>
public static class StudentEndpoints
{
    public static WebApplication MapStudentEndpoints(this WebApplication app)
    {
        var students = app.MapGroup("/students");

        students.MapGet("", async (string? search, StudentService service, CancellationToken ct) =>
        {
            var list = await service.ListStudentsAsync(search, ct);
            return Results.Ok(list);
        });

        students.MapGet("/{id:guid}", async (Guid id, StudentService service, CancellationToken ct) =>
        {
            try
            {
                var details = await service.GetStudentDetailsAsync(id, ct);
                return Results.Ok(details);
            }
            catch (StudentNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
        });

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
