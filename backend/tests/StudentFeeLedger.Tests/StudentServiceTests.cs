using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Students;
using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for <see cref="StudentService"/> against an in-memory
/// fake repository. The service owns input validation and the
/// enrolment orchestration; the money math itself is covered by
/// <see cref="StudentTests"/> and the persistence by
/// <see cref="StudentApiTests"/>.
/// </summary>
public sealed class StudentServiceTests
{
    private static EnrollStudentRequest ValidRequest(Guid branchId, Guid programId, List<Guid> courseIds) => new(
        "Rahim Uddin",
        "01712345678",
        branchId,
        programId,
        courseIds,
        15m);

    private static FakeStudentRepository SeededRepository()
    {
        var repo = new FakeStudentRepository();
        repo.SeedBranch(Branch.Create(1, "Dhanmondi", DateTimeOffset.UtcNow));
        repo.SeedProgram(Domain.Programs.Program.Create(
            "Web Development — Spring 2027",
            [("Frontend", 15000), ("Backend", 20000)],
            DateTimeOffset.UtcNow));
        return repo;
    }

    [Fact]
    public async Task EnrollStudent_ReturnsResponse_WithSnapshotAndTotals()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var created = await service.EnrollStudentAsync(ValidRequest(
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList()));

        Assert.Equal("Rahim Uddin", created.Name);
        Assert.Equal("01712345678", created.Mobile);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(15m, created.DiscountPercent);
        Assert.Equal(35000, created.TotalFee);
        Assert.Equal(5250, created.TotalDiscount);
        Assert.Equal(29750, created.TotalPayable);
        Assert.Equal(0, created.TotalPaid);
        Assert.Equal(29750, created.Due);
        Assert.Equal(2, created.Courses.Count);
        Assert.Equal("Frontend", created.Courses[0].CourseName);
        Assert.Equal(15000, created.Courses[0].Fee);
        Assert.Equal(2250, created.Courses[0].Discount);
        Assert.Equal(12750, created.Courses[0].Payable);
        Assert.Equal("Backend", created.Courses[1].CourseName);
        Assert.Equal(20000, created.Courses[1].Fee);
        Assert.Equal(3000, created.Courses[1].Discount);
        Assert.Equal(17000, created.Courses[1].Payable);
    }

    [Fact]
    public async Task EnrollStudent_TrimsName_AndNormalizesMobile()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var created = await service.EnrollStudentAsync(new(
            "  Rahim Uddin  ",
            "0171 234-5678",
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList(),
            null));

        Assert.Equal("Rahim Uddin", created.Name);
        Assert.Equal("01712345678", created.Mobile);
        Assert.Equal(0m, created.DiscountPercent);
        Assert.Equal(35000, created.TotalPayable);
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenRequestNull()
    {
        var service = new StudentService(SeededRepository());

        await Assert.ThrowsAsync<ValidationException>(() => service.EnrollStudentAsync(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EnrollStudent_ThrowsValidationException_WhenNameMissingOrBlank(string? name)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                name,
                "01712345678",
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenNameTooLong()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                new string('a', 101),
                "01712345678",
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("name"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("01712abc678")]
    public async Task EnrollStudent_ThrowsValidationException_WhenMobileMissingOrInvalid(string? mobile)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                mobile,
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("mobile"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenBranchMissing()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                null,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
        Assert.True(ex.Errors.ContainsKey("branchId"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsBranchNotFound_WhenBranchUnknown()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        await Assert.ThrowsAsync<BranchNotFoundException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                Guid.NewGuid(),
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                null)));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenProgramMissing()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                null,
                [Guid.NewGuid()],
                null)));
        Assert.True(ex.Errors.ContainsKey("programId"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsProgramNotFound_WhenProgramUnknown()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);

        await Assert.ThrowsAsync<ProgramNotFoundException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                Guid.NewGuid(),
                [Guid.NewGuid()],
                null)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnrollStudent_ThrowsValidationException_WhenCoursesMissingOrEmpty(bool nullCourses)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program!.Id,
                nullCourses ? null : [],
                null)));
        Assert.True(ex.Errors.ContainsKey("courses"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenCourseChosenTwice()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        var courseId = program!.Courses[0].Id;

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program.Id,
                [courseId, courseId],
                null)));
        Assert.True(ex.Errors.ContainsKey("courses[1]"));
    }

    [Fact]
    public async Task EnrollStudent_ThrowsValidationException_WhenCourseNotInProgram()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program!.Id,
                [Guid.NewGuid()],
                null)));
        Assert.True(ex.Errors.ContainsKey("courses[0]"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public async Task EnrollStudent_ThrowsValidationException_WhenDiscountInvalid(decimal percent)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new(
                "Rahim",
                "01712345678",
                repo.BranchId,
                program!.Id,
                program.Courses.Select(c => c.Id).ToList(),
                percent)));
        Assert.True(ex.Errors.ContainsKey("discountPercent"));
    }

    [Fact]
    public async Task EnrollStudent_CollectsAllErrors_AtOnce()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            service.EnrollStudentAsync(new("", "123", null, null, null, 150m)));
        Assert.True(ex.Errors.ContainsKey("name"));
        Assert.True(ex.Errors.ContainsKey("mobile"));
        Assert.True(ex.Errors.ContainsKey("branchId"));
        Assert.True(ex.Errors.ContainsKey("programId"));
        Assert.True(ex.Errors.ContainsKey("courses"));
        Assert.True(ex.Errors.ContainsKey("discountPercent"));
    }

    private static async Task EnrollViaServiceAsync(StudentService service, FakeStudentRepository repo, string name, string mobile, decimal? discountPercent)
    {
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        await service.EnrollStudentAsync(new(
            name,
            mobile,
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList(),
            discountPercent));
    }

    [Fact]
    public async Task ListStudents_ReturnsAll_WithNamesTotalsAndDue()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);
        await EnrollViaServiceAsync(service, repo, "Karim Ali", "01898765432", null);

        var list = await service.ListStudentsAsync(null);

        Assert.Equal(2, list.Count);
        // Ordered by name: Karim before Rahim.
        Assert.Equal("Karim Ali", list[0].Name);
        Assert.Equal("01898765432", list[0].Mobile);
        Assert.Equal("Dhanmondi", list[0].BranchName);
        Assert.Equal("Web Development — Spring 2027", list[0].ProgramName);
        Assert.Equal(35000, list[0].TotalFee);
        Assert.Equal(0, list[0].TotalDiscount);
        Assert.Equal(35000, list[0].TotalPayable);
        Assert.Equal(0, list[0].TotalPaid);
        Assert.Equal(35000, list[0].Due);
        Assert.Equal("Rahim Uddin", list[1].Name);
        Assert.Equal(35000, list[1].TotalFee);
        Assert.Equal(5250, list[1].TotalDiscount);
        Assert.Equal(29750, list[1].TotalPayable);
        Assert.Equal(29750, list[1].Due);
    }

    [Theory]
    [InlineData("rah")]
    [InlineData("RAHIM")]
    [InlineData("Uddin")]
    public async Task ListStudents_SearchByName_IsPartialAndCaseInsensitive(string search)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);
        await EnrollViaServiceAsync(service, repo, "Karim Ali", "01898765432", null);

        var list = await service.ListStudentsAsync(search);

        Assert.Single(list);
        Assert.Equal("Rahim Uddin", list[0].Name);
    }

    [Theory]
    [InlineData("0171234")]
    [InlineData("0171 234")]
    [InlineData("0171-234")]
    public async Task ListStudents_SearchByMobile_IsPartialAndIgnoresSpacesAndHyphens(string search)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);
        await EnrollViaServiceAsync(service, repo, "Karim Ali", "01898765432", null);

        var list = await service.ListStudentsAsync(search);

        Assert.Single(list);
        Assert.Equal("Rahim Uddin", list[0].Name);
    }

    [Fact]
    public async Task ListStudents_SearchNoMatch_ReturnsEmpty()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        await EnrollViaServiceAsync(service, repo, "Rahim Uddin", "01712345678", 15m);

        var list = await service.ListStudentsAsync("Zubair");

        Assert.Empty(list);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ListStudents_BlankSearch_PassesNullToRepository(string? search)
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);

        await service.ListStudentsAsync(search);

        Assert.Null(repo.LastSearch);
    }

    [Fact]
    public async Task ListStudents_TrimsSearch_BeforeRepository()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);

        await service.ListStudentsAsync("  rahim  ");

        Assert.Equal("rahim", repo.LastSearch);
    }

    [Fact]
    public async Task GetStudentDetails_ReturnsSnapshotBreakdownTotalsAndNames()
    {
        var repo = SeededRepository();
        var service = new StudentService(repo);
        var program = await repo.GetProgramByNameAsync("Web Development — Spring 2027");
        var created = await service.EnrollStudentAsync(ValidRequest(
            repo.BranchId,
            program!.Id,
            program.Courses.Select(c => c.Id).ToList()));

        var details = await service.GetStudentDetailsAsync(created.Id);

        Assert.Equal(created.Id, details.Id);
        Assert.Equal("Rahim Uddin", details.Name);
        Assert.Equal("01712345678", details.Mobile);
        Assert.Equal(repo.BranchId, details.BranchId);
        Assert.Equal("Dhanmondi", details.BranchName);
        Assert.Equal(program.Id, details.ProgramId);
        Assert.Equal("Web Development — Spring 2027", details.ProgramName);
        Assert.Equal(15m, details.DiscountPercent);
        Assert.Equal(35000, details.TotalFee);
        Assert.Equal(5250, details.TotalDiscount);
        Assert.Equal(29750, details.TotalPayable);
        Assert.Equal(0, details.TotalPaid);
        Assert.Equal(29750, details.Due);
        Assert.Equal(2, details.Courses.Count);
        Assert.Equal("Frontend", details.Courses[0].CourseName);
        Assert.Equal(15000, details.Courses[0].Fee);
        Assert.Equal(2250, details.Courses[0].Discount);
        Assert.Equal(12750, details.Courses[0].Payable);
        Assert.Equal("Backend", details.Courses[1].CourseName);
        Assert.Equal(20000, details.Courses[1].Fee);
        Assert.Equal(3000, details.Courses[1].Discount);
        Assert.Equal(17000, details.Courses[1].Payable);
        // No payments or reversals exist yet (M7/M8).
        Assert.Empty(details.Payments);
        Assert.Empty(details.Reversals);
    }

    [Fact]
    public async Task GetStudentDetails_ThrowsStudentNotFoundException_WhenUnknownId()
    {
        var service = new StudentService(SeededRepository());

        var ex = await Assert.ThrowsAsync<StudentNotFoundException>(() =>
            service.GetStudentDetailsAsync(Guid.NewGuid()));
        Assert.Contains("No student exists", ex.Message);
    }

    /// <summary>
    /// In-memory stand-in for the EF Core repository. The domain
    /// types are fully qualified here because the bare name
    /// <c>Program</c> would resolve to the API's global entry-point
    /// class inside this nested class, not to the domain entity
    /// (same trap as in <c>ProgramServiceTests</c>).
    /// </summary>
    private sealed class FakeStudentRepository : IStudentRepository
    {
        private readonly List<Branch> _branches = [];
        private readonly List<Domain.Programs.Program> _programs = [];
        private readonly List<Student> _students = [];

        public Guid BranchId => _branches[0].Id;

        public void SeedBranch(Branch branch) => _branches.Add(branch);

        public void SeedProgram(Domain.Programs.Program program) => _programs.Add(program);

        public Task<Domain.Programs.Program?> GetProgramByNameAsync(string name) =>
            Task.FromResult(_programs.FirstOrDefault(p => p.Name == name));

        public Task<Branch?> GetBranchAsync(Guid branchId, CancellationToken cancellationToken) =>
            Task.FromResult(_branches.FirstOrDefault(b => b.Id == branchId));

        public Task<Domain.Programs.Program?> GetProgramAsync(Guid programId, CancellationToken cancellationToken) =>
            Task.FromResult(_programs.FirstOrDefault(p => p.Id == programId));

        public Task<Student> CreateAsync(Student student, CancellationToken cancellationToken)
        {
            _students.Add(student);
            return Task.FromResult(student);
        }

        public Task<Student?> GetByIdAsync(Guid studentId, CancellationToken cancellationToken) =>
            Task.FromResult(_students.FirstOrDefault(s => s.Id == studentId));

        /// <summary>The search term the service last passed in, so tests can assert its normalization.</summary>
        public string? LastSearch { get; private set; }

        /// <summary>
        /// In-memory mirror of the real list query: name match is
        /// case-insensitive and partial, mobile match ignores spaces
        /// and hyphens in the term; ordered by name, then id.
        /// </summary>
        public Task<IReadOnlyList<StudentListRow>> ListAsync(string? search, CancellationToken cancellationToken)
        {
            LastSearch = search;
            IEnumerable<Student> students = _students;
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                var upperTerm = term.ToUpperInvariant();
                var mobileTerm = term.Replace(" ", string.Empty).Replace("-", string.Empty);
                students = students.Where(s =>
                    s.Name.ToUpperInvariant().Contains(upperTerm) ||
                    (mobileTerm.Length > 0 && s.Mobile.Contains(mobileTerm)));
            }

            var rows = students
                .OrderBy(s => s.Name)
                .ThenBy(s => s.Id)
                .Select(s => new StudentListRow(
                    s,
                    _branches.First(b => b.Id == s.BranchId).Name,
                    _programs.First(p => p.Id == s.ProgramId).Name))
                .ToList();
            return Task.FromResult<IReadOnlyList<StudentListRow>>(rows);
        }
    }
}
