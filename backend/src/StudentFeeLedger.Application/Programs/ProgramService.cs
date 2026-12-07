using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Domain.Programs;

namespace StudentFeeLedger.Application.Programs;

/// <summary>
/// Program use cases: create a program with its courses, list all
/// programs with their courses and current fees, and change a course's
/// fee. All request-shape validation happens here and is collected
/// into one <see cref="ValidationException"/> (400) so a form can show
/// every problem at once. Uniqueness is enforced by the repository
/// (409) and by unique database indexes.
/// </summary>
public sealed class ProgramService
{
    private readonly IProgramRepository _programs;

    public ProgramService(IProgramRepository programs)
    {
        _programs = programs;
    }

    public async Task<ProgramResponse> CreateProgramAsync(CreateProgramRequest? request, CancellationToken cancellationToken = default)
    {
        var (name, courses) = ValidateCreateRequest(request);
        var program = Program.Create(name, courses, DateTimeOffset.UtcNow);
        var created = await _programs.CreateAsync(program, cancellationToken);
        return ProgramResponse.From(created);
    }

    public async Task<IReadOnlyList<ProgramResponse>> ListProgramsAsync(CancellationToken cancellationToken = default)
    {
        var programs = await _programs.ListAsync(cancellationToken);
        return programs.Select(ProgramResponse.From).ToList();
    }

    public async Task<CourseResponse> ChangeCourseFeeAsync(Guid courseId, ChangeCourseFeeRequest? request, CancellationToken cancellationToken = default)
    {
        var fee = ValidateFee(request?.Fee);
        var course = await _programs.ChangeCourseFeeAsync(courseId, fee, cancellationToken);
        return CourseResponse.From(course);
    }

    /// <summary>
    /// Validates the whole create-program request and returns the
    /// cleaned values: a trimmed program name and a list of trimmed
    /// course names with their fees. Every problem is collected and
    /// reported together.
    /// </summary>
    private static (string Name, List<(string Name, int Fee)> Courses) ValidateCreateRequest(CreateProgramRequest? request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request is null)
        {
            throw new ValidationException("program", "Program details are required.");
        }

        string? name = null;
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Program name is required."];
        }
        else
        {
            name = request.Name.Trim();
            if (name.Length > Program.MaxNameLength)
            {
                errors["name"] = [$"Program name must be at most {Program.MaxNameLength} characters long."];
            }
        }

        var courses = new List<(string Name, int Fee)>();
        if (request.Courses is null || request.Courses.Count == 0)
        {
            errors["courses"] = ["At least one course is required."];
        }
        else
        {
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < request.Courses.Count; i++)
            {
                var course = request.Courses[i];
                var nameField = $"courses[{i}].name";
                var feeField = $"courses[{i}].fee";

                string? courseName = null;
                if (string.IsNullOrWhiteSpace(course.Name))
                {
                    errors[nameField] = ["Course name is required."];
                }
                else
                {
                    courseName = course.Name.Trim();
                    if (courseName.Length > Course.MaxNameLength)
                    {
                        errors[nameField] = [$"Course name must be at most {Course.MaxNameLength} characters long."];
                    }
                    else if (!seenNames.Add(courseName))
                    {
                        errors[nameField] = [$"Course names must be unique within a program: '{courseName}' appears more than once."];
                    }
                }

                if (course.Fee is null)
                {
                    errors[feeField] = ["Course fee is required."];
                }
                else if (course.Fee.Value < 0)
                {
                    errors[feeField] = ["Course fee must not be negative."];
                }
                else if (courseName is not null && !errors.ContainsKey(nameField))
                {
                    courses.Add((courseName, course.Fee.Value));
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return (name!, courses);
    }

    private static int ValidateFee(int? fee)
    {
        if (fee is null)
        {
            throw new ValidationException("fee", "Course fee is required.");
        }

        if (fee.Value < 0)
        {
            throw new ValidationException("fee", "Course fee must not be negative.");
        }

        return fee.Value;
    }
}
