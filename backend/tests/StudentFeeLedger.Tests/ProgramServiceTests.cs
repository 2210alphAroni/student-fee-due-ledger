using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Programs;
using StudentFeeLedger.Domain.Programs;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for <see cref="ProgramService"/> against an in-memory
/// fake repository. The service owns input validation; uniqueness
/// belongs to the repository and is covered by the fake's contract
/// (duplicate program name →
/// <see cref="DuplicateProgramNameException"/>).
/// </summary>
public sealed class ProgramServiceTests
{
    private static CreateProgramRequest ValidRequest() => new(
        "Web Development — Spring 2027",
        [new("Frontend", 15000), new("Backend", 20000)]);

    [Fact]
    public async Task CreateProgram_ReturnsResponse_WithCoursesAndFees()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var created = await service.CreateProgramAsync(ValidRequest());

        Assert.Equal("Web Development — Spring 2027", created.Name);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(2, created.Courses.Count);
        Assert.Equal("Frontend", created.Courses[0].Name);
        Assert.Equal(15000, created.Courses[0].Fee);
        Assert.Equal("Backend", created.Courses[1].Name);
        Assert.Equal(20000, created.Courses[1].Fee);
    }

    [Fact]
    public async Task CreateProgram_TrimsNames_BeforeSaving()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var created = await service.CreateProgramAsync(new(
            "  Web Development  ",
            [new("  Frontend  ", 15000)]));

        Assert.Equal("Web Development", created.Name);
        Assert.Equal("Frontend", created.Courses[0].Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateProgram_ThrowsValidationException_WhenNameMissingOrBlank(string? name)
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new(name, [new("Frontend", 1000)])));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task CreateProgram_ThrowsValidationException_WhenNameTooLong()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new(new string('a', 101), [new("Frontend", 1000)])));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task CreateProgram_ThrowsValidationException_WhenRequestNull()
    {
        var service = new ProgramService(new FakeProgramRepository());

        await Assert.ThrowsAsync<ValidationException>(() => service.CreateProgramAsync(null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateProgram_ThrowsValidationException_WhenCoursesMissingOrEmpty(bool nullCourses)
    {
        var service = new ProgramService(new FakeProgramRepository());
        var request = new CreateProgramRequest(
            "Web Development",
            nullCourses ? null : []);

        var ex = await Assert.ThrowsAsync<ValidationException>(() => service.CreateProgramAsync(request));
        Assert.True(ex.Errors.ContainsKey("courses"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateProgram_ThrowsValidationException_WhenCourseNameMissingOrBlank(string? courseName)
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new("Web Development", [new(courseName, 1000)])));
        Assert.True(ex.Errors.ContainsKey("courses[0].name"));
    }

    [Fact]
    public async Task CreateProgram_ThrowsValidationException_WhenCourseNameTooLong()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new("Web Development", [new(new string('a', 101), 1000)])));
        Assert.True(ex.Errors.ContainsKey("courses[0].name"));
    }

    [Fact]
    public async Task CreateProgram_ThrowsValidationException_WhenCourseFeeMissing()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new("Web Development", [new("Frontend", null)])));
        Assert.True(ex.Errors.ContainsKey("courses[0].fee"));
    }

    [Fact]
    public async Task CreateProgram_ThrowsValidationException_WhenCourseFeeNegative()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new("Web Development", [new("Frontend", -1)])));
        Assert.True(ex.Errors.ContainsKey("courses[0].fee"));
    }

    [Fact]
    public async Task CreateProgram_ThrowsValidationException_WhenCourseNamesDuplicated()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new("Web Development",
                [new("Frontend", 1000), new("  FRONTEND ", 2000)])));
        Assert.True(ex.Errors.ContainsKey("courses[1].name"));
    }

    [Fact]
    public async Task CreateProgram_CollectsAllErrors_AtOnce()
    {
        var service = new ProgramService(new FakeProgramRepository());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateProgramAsync(new("",
                [new("", null), new("Backend", -5)])));
        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("courses[0].name"));
        Assert.True(ex.Errors.ContainsKey("courses[0].fee"));
        Assert.True(ex.Errors.ContainsKey("courses[1].fee"));
    }

    [Fact]
    public async Task CreateProgram_PropagatesDuplicateName_AsDuplicateProgramNameException()
    {
        var service = new ProgramService(new FakeProgramRepository());
        await service.CreateProgramAsync(ValidRequest());

        await Assert.ThrowsAsync<DuplicateProgramNameException>(() =>
            service.CreateProgramAsync(new("  web development — spring 2027  ", [new("Database", 5000)])));
    }

    [Fact]
    public async Task ListPrograms_ReturnsAll_InNameOrder_WithCourses()
    {
        var service = new ProgramService(new FakeProgramRepository());
        await service.CreateProgramAsync(ValidRequest());
        await service.CreateProgramAsync(new("Data Science — Spring 2027", [new("Python", 12000)]));

        var list = await service.ListProgramsAsync();

        Assert.Equal(2, list.Count);
        Assert.Equal("Data Science — Spring 2027", list[0].Name);
        Assert.Equal(1, list[0].Courses.Count);
        Assert.Equal("Web Development — Spring 2027", list[1].Name);
        Assert.Equal(2, list[1].Courses.Count);
    }

    [Fact]
    public async Task ChangeCourseFee_ReturnsUpdatedCourse()
    {
        var service = new ProgramService(new FakeProgramRepository());
        var created = await service.CreateProgramAsync(ValidRequest());
        var courseId = created.Courses[0].Id;

        var updated = await service.ChangeCourseFeeAsync(courseId, new(18000));

        Assert.Equal(courseId, updated.Id);
        Assert.Equal("Frontend", updated.Name);
        Assert.Equal(18000, updated.Fee);
    }

    [Fact]
    public async Task ChangeCourseFee_ThrowsCourseNotFound_WhenIdUnknown()
    {
        var service = new ProgramService(new FakeProgramRepository());

        await Assert.ThrowsAsync<CourseNotFoundException>(() =>
            service.ChangeCourseFeeAsync(Guid.NewGuid(), new(18000)));
    }

    [Fact]
    public async Task ChangeCourseFee_ThrowsValidationException_WhenFeeMissing()
    {
        var service = new ProgramService(new FakeProgramRepository());
        var created = await service.CreateProgramAsync(ValidRequest());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ChangeCourseFeeAsync(created.Courses[0].Id, new(null)));
        Assert.True(ex.Errors.ContainsKey("fee"));
    }

    [Fact]
    public async Task ChangeCourseFee_ThrowsValidationException_WhenFeeNegative()
    {
        var service = new ProgramService(new FakeProgramRepository());
        var created = await service.CreateProgramAsync(ValidRequest());

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ChangeCourseFeeAsync(created.Courses[0].Id, new(-1)));
        Assert.True(ex.Errors.ContainsKey("fee"));
    }

    /// <summary>
    /// In-memory stand-in for the EF Core repository.
    /// The domain type is fully qualified here because the bare name
    /// <c>Program</c> would resolve to the API's global entry-point
    /// class (<c>Program</c> in the global namespace) inside this
    /// nested class, not to the domain entity.
    /// </summary>
    private sealed class FakeProgramRepository : IProgramRepository
    {
        private readonly List<Domain.Programs.Program> _programs = [];

        public Task<Domain.Programs.Program> CreateAsync(Domain.Programs.Program program, CancellationToken cancellationToken)
        {
            if (_programs.Any(p => p.NormalizedName == program.NormalizedName))
            {
                throw new DuplicateProgramNameException(program.Name);
            }

            _programs.Add(program);
            return Task.FromResult(program);
        }

        public Task<IReadOnlyList<Domain.Programs.Program>> ListAsync(CancellationToken cancellationToken)
        {
            var ordered = _programs
                .OrderBy(p => p.Name)
                .ToList();
            return Task.FromResult<IReadOnlyList<Domain.Programs.Program>>(ordered);
        }

        public Task<Course> ChangeCourseFeeAsync(Guid courseId, int newFee, CancellationToken cancellationToken)
        {
            var course = _programs
                .SelectMany(p => p.Courses)
                .FirstOrDefault(c => c.Id == courseId);

            if (course is null)
            {
                throw new CourseNotFoundException(courseId);
            }

            course.ChangeFee(newFee);
            return Task.FromResult(course);
        }
    }
}
