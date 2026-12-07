namespace StudentFeeLedger.Application.Programs;

/// <summary>
/// Thrown when a program name is already in use (case-insensitive).
/// Mapped to 409 Conflict by the Api layer.
/// </summary>
public sealed class DuplicateProgramNameException : Exception
{
    public DuplicateProgramNameException(string name)
        : base($"A program named '{name.Trim()}' already exists.")
    {
        Name = name.Trim();
    }

    public string Name { get; }
}

/// <summary>
/// Thrown when a course name is already in use inside its program
/// (case-insensitive). Mapped to 409 Conflict by the Api layer.
/// </summary>
public sealed class DuplicateCourseNameException : Exception
{
    public DuplicateCourseNameException(string name)
        : base($"A course named '{name.Trim()}' already exists in this program.")
    {
        Name = name.Trim();
    }

    public string Name { get; }
}

/// <summary>
/// Thrown when a course id does not exist. Mapped to 404 Not Found by
/// the Api layer.
/// </summary>
public sealed class CourseNotFoundException : Exception
{
    public CourseNotFoundException(Guid courseId)
        : base($"No course exists with id '{courseId}'.")
    {
        CourseId = courseId;
    }

    public Guid CourseId { get; }
}
