using StudentFeeLedger.Domain.Programs;

namespace StudentFeeLedger.Application.Programs;

/// <summary>One course inside a create-program request. The fee is nullable so a missing fee can be reported as a validation error instead of silently becoming 0.</summary>
public sealed record CreateCourseRequest(string? Name, int? Fee);

/// <summary>Request body for POST /programs: a program name and its courses. The program id is assigned by the system.</summary>
public sealed record CreateProgramRequest(string? Name, List<CreateCourseRequest>? Courses);

/// <summary>Request body for PATCH /courses/{courseId}: the new fee. Nullable so a missing fee can be reported as a validation error instead of silently becoming 0.</summary>
public sealed record ChangeCourseFeeRequest(int? Fee);

/// <summary>Response body for a course, used by the program endpoints and by PATCH /courses/{courseId}.</summary>
public sealed record CourseResponse(Guid Id, string Name, int Fee)
{
    public static CourseResponse From(Course course) =>
        new(course.Id, course.Name, course.Fee);
}

/// <summary>Response body for a program with its courses and their current fees, used by POST /programs and GET /programs.</summary>
public sealed record ProgramResponse(Guid Id, string Name, List<CourseResponse> Courses, DateTimeOffset CreatedAtUtc)
{
    public static ProgramResponse From(Program program) =>
        new(
            program.Id,
            program.Name,
            // Courses are returned in creation order (Position), so
            // the response order is deterministic and matches the
            // order the admin entered the courses in.
            program.Courses
                .OrderBy(c => c.Position)
                .Select(CourseResponse.From)
                .ToList(),
            program.CreatedAtUtc);
}
