using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentFeeLedger.Application.Students;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Tests;

/// <summary>
/// End-to-end tests for POST /students, running the real API in
/// memory (WebApplicationFactory) against a SQLite in-memory
/// database. No PostgreSQL is available in this sandbox, so SQLite is
/// the test double for the database — the HTTP layer, the service and
/// the repository are all exercised for real. The repository SQL is
/// provider-agnostic (no raw SQL), and the migration itself is
/// verified separately in <see cref="MigrationTests"/>.
/// </summary>
public sealed class StudentApiTests
{
    private sealed record Seed(Guid BranchId, Guid ProgramId, List<Guid> CourseIds);

    private static async Task<Seed> SeedBranchAndProgramAsync(HttpClient client)
    {
        var branchResponse = await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });
        var branchBody = await branchResponse.Content.ReadFromJsonAsync<JsonElement>();
        var branchId = branchBody.GetProperty("id").GetGuid();

        var programResponse = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development — Spring 2027",
            courses = new[]
            {
                new { name = "Frontend", fee = 15000 },
                new { name = "Backend", fee = 20000 },
            },
        });
        var programBody = await programResponse.Content.ReadFromJsonAsync<JsonElement>();
        var programId = programBody.GetProperty("id").GetGuid();
        var courseIds = programBody.GetProperty("courses")
            .EnumerateArray()
            .Select(c => c.GetProperty("id").GetGuid())
            .ToList();

        return new Seed(branchId, programId, courseIds);
    }

    private static object ValidBody(Seed seed, decimal? discountPercent = 15m) => new
    {
        name = "Rahim Uddin",
        mobile = "01712345678",
        branchId = seed.BranchId,
        programId = seed.ProgramId,
        courseIds = seed.CourseIds,
        discountPercent,
    };

    [Fact]
    public async Task EnrollStudent_Returns201_WithSnapshotAndTotals()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", ValidBody(seed));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, body.GetProperty("id").GetGuid());
        Assert.Equal("Rahim Uddin", body.GetProperty("name").GetString());
        Assert.Equal("01712345678", body.GetProperty("mobile").GetString());
        Assert.Equal(seed.BranchId, body.GetProperty("branchId").GetGuid());
        Assert.Equal(seed.ProgramId, body.GetProperty("programId").GetGuid());
        Assert.Equal(15m, body.GetProperty("discountPercent").GetDecimal());
        Assert.Equal(35000, body.GetProperty("totalFee").GetInt32());
        Assert.Equal(5250, body.GetProperty("totalDiscount").GetInt32());
        Assert.Equal(29750, body.GetProperty("totalPayable").GetInt32());
        Assert.Equal(0, body.GetProperty("totalPaid").GetInt32());
        Assert.Equal(29750, body.GetProperty("due").GetInt32());
        var courses = body.GetProperty("courses");
        Assert.Equal(2, courses.GetArrayLength());
        Assert.Equal("Frontend", courses[0].GetProperty("courseName").GetString());
        Assert.Equal(15000, courses[0].GetProperty("fee").GetInt32());
        Assert.Equal(2250, courses[0].GetProperty("discount").GetInt32());
        Assert.Equal(12750, courses[0].GetProperty("payable").GetInt32());
        Assert.Equal("Backend", courses[1].GetProperty("courseName").GetString());
        Assert.Equal(20000, courses[1].GetProperty("fee").GetInt32());
        Assert.Equal(3000, courses[1].GetProperty("discount").GetInt32());
        Assert.Equal(17000, courses[1].GetProperty("payable").GetInt32());
    }

    [Fact]
    public async Task EnrollStudent_WithoutDiscount_PayableEqualsFee()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", ValidBody(seed, discountPercent: null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0m, body.GetProperty("discountPercent").GetDecimal());
        Assert.Equal(0, body.GetProperty("totalDiscount").GetInt32());
        Assert.Equal(35000, body.GetProperty("totalPayable").GetInt32());
    }

    [Fact]
    public async Task EnrollStudent_NormalizesMobile()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "0171 234-5678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("01712345678", body.GetProperty("mobile").GetString());
    }

    [Fact]
    public async Task EnrollStudent_SingleCourse_Works()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = new[] { seed.CourseIds[0] },
            discountPercent = 50m,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(15000, body.GetProperty("totalFee").GetInt32());
        Assert.Equal(7500, body.GetProperty("totalDiscount").GetInt32());
        Assert.Equal(7500, body.GetProperty("totalPayable").GetInt32());
        Assert.Equal(1, body.GetProperty("courses").GetArrayLength());
    }

    [Fact]
    public async Task EnrollStudent_FeeChangeAfterEnrollment_LeavesSnapshotUnchanged()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var enrolled = await client.PostAsJsonAsync("/students", ValidBody(seed));
        var enrolledBody = await enrolled.Content.ReadFromJsonAsync<JsonElement>();
        var studentId = enrolledBody.GetProperty("id").GetGuid();

        // The admin changes the live course fee afterwards.
        var patch = await client.PatchAsJsonAsync($"/courses/{seed.CourseIds[0]}", new { fee = 99999 });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        // The enrolled student's snapshot must be untouched, and the
        // program's current fee must show the new value. (Snapshot
        // rows have no guaranteed database order, so read them in
        // program order.)
        var student = await factory.GetStudentAsync(studentId);
        Assert.NotNull(student);
        var snapshot = student!.Courses.OrderBy(c => c.Position).ToList();
        Assert.Equal(15000, snapshot[0].Fee);
        Assert.Equal(2250, snapshot[0].Discount);
        Assert.Equal(12750, snapshot[0].Payable);
        Assert.Equal(35000, student.TotalFee);
        Assert.Equal(29750, student.TotalPayable);

        var programs = await (await client.GetAsync("/programs")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(99999, programs[0].GetProperty("courses")[0].GetProperty("fee").GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EnrollStudent_BlankName_Returns400(string name)
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name,
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_MissingName_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_NameTooLong_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = new string('a', 101),
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("01712abc678")]
    public async Task EnrollStudent_InvalidMobile_Returns400(string mobile)
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile,
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_MissingBranch_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_UnknownBranch_Returns404()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = Guid.NewGuid(),
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_MissingProgram_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_UnknownProgram_Returns404()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = Guid.NewGuid(),
            courseIds = seed.CourseIds,
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_NoCourses_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = Array.Empty<Guid>(),
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_DuplicateCourse_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = new[] { seed.CourseIds[0], seed.CourseIds[0] },
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_CourseNotInProgram_Returns400()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        // A second program's course is not part of the chosen program.
        var otherProgram = await client.PostAsJsonAsync("/programs", new
        {
            name = "Data Science — Spring 2027",
            courses = new[] { new { name = "Python", fee = 12000 } },
        });
        var otherBody = await otherProgram.Content.ReadFromJsonAsync<JsonElement>();
        var foreignCourseId = otherBody.GetProperty("courses")[0].GetProperty("id").GetGuid();

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = new[] { foreignCourseId },
            discountPercent = (decimal?)null,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public async Task EnrollStudent_InvalidDiscount_Returns400(decimal percent)
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = percent,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<JsonElement> EnrollAsync(HttpClient client, Seed seed, string name, string mobile, decimal? discountPercent = null)
    {
        var response = await client.PostAsJsonAsync("/students", new
        {
            name,
            mobile,
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> ListAsync(HttpClient client, string? search = null)
    {
        var url = search is null ? "/students" : "/students?search=" + Uri.EscapeDataString(search);
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task ListStudents_ReturnsAll_WithNamesTotalsAndDue()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);
        await EnrollAsync(client, seed, "Karim Ali", "01898765432");

        var list = await ListAsync(client);

        Assert.Equal(2, list.GetArrayLength());
        // Ordered by name: Karim before Rahim.
        var first = list[0];
        Assert.Equal("Karim Ali", first.GetProperty("name").GetString());
        Assert.Equal("01898765432", first.GetProperty("mobile").GetString());
        Assert.Equal("Dhanmondi", first.GetProperty("branchName").GetString());
        Assert.Equal("Web Development — Spring 2027", first.GetProperty("programName").GetString());
        Assert.Equal(35000, first.GetProperty("totalFee").GetInt32());
        Assert.Equal(0, first.GetProperty("totalDiscount").GetInt32());
        Assert.Equal(35000, first.GetProperty("totalPayable").GetInt32());
        Assert.Equal(0, first.GetProperty("totalPaid").GetInt32());
        Assert.Equal(35000, first.GetProperty("due").GetInt32());
        var second = list[1];
        Assert.Equal("Rahim Uddin", second.GetProperty("name").GetString());
        Assert.Equal(35000, second.GetProperty("totalFee").GetInt32());
        Assert.Equal(5250, second.GetProperty("totalDiscount").GetInt32());
        Assert.Equal(29750, second.GetProperty("totalPayable").GetInt32());
        Assert.Equal(29750, second.GetProperty("due").GetInt32());
    }

    [Theory]
    [InlineData("rah")]
    [InlineData("RAHIM")]
    [InlineData("Uddin")]
    public async Task ListStudents_SearchByName_IsPartialAndCaseInsensitive(string search)
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);
        await EnrollAsync(client, seed, "Karim Ali", "01898765432");

        var list = await ListAsync(client, search);

        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal("Rahim Uddin", list[0].GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("0171234")]
    [InlineData("0171 234")]
    [InlineData("0171-234")]
    public async Task ListStudents_SearchByMobile_IsPartialAndIgnoresSpacesAndHyphens(string search)
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);
        await EnrollAsync(client, seed, "Karim Ali", "01898765432");

        var list = await ListAsync(client, search);

        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal("Rahim Uddin", list[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task ListStudents_SearchNoMatch_ReturnsEmptyArray()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);

        var list = await ListAsync(client, "Zubair");

        Assert.Equal(0, list.GetArrayLength());
    }

    [Fact]
    public async Task ListStudents_Empty_ReturnsEmptyArray()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var list = await ListAsync(client);

        Assert.Equal(0, list.GetArrayLength());
    }

    [Fact]
    public async Task ListStudents_BlankSearch_ReturnsAll()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);
        await EnrollAsync(client, seed, "Karim Ali", "01898765432");

        var list = await ListAsync(client, "   ");

        Assert.Equal(2, list.GetArrayLength());
    }

    [Fact]
    public async Task GetStudentDetails_Returns200_WithSnapshotBreakdownTotalsAndNames()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var enrolled = await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);
        var studentId = enrolled.GetProperty("id").GetGuid();

        var response = await client.GetAsync($"/students/{studentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(studentId, body.GetProperty("id").GetGuid());
        Assert.Equal("Rahim Uddin", body.GetProperty("name").GetString());
        Assert.Equal("01712345678", body.GetProperty("mobile").GetString());
        Assert.Equal(seed.BranchId, body.GetProperty("branchId").GetGuid());
        Assert.Equal("Dhanmondi", body.GetProperty("branchName").GetString());
        Assert.Equal(seed.ProgramId, body.GetProperty("programId").GetGuid());
        Assert.Equal("Web Development — Spring 2027", body.GetProperty("programName").GetString());
        Assert.Equal(15m, body.GetProperty("discountPercent").GetDecimal());
        Assert.Equal(35000, body.GetProperty("totalFee").GetInt32());
        Assert.Equal(5250, body.GetProperty("totalDiscount").GetInt32());
        Assert.Equal(29750, body.GetProperty("totalPayable").GetInt32());
        Assert.Equal(0, body.GetProperty("totalPaid").GetInt32());
        Assert.Equal(29750, body.GetProperty("due").GetInt32());
        var courses = body.GetProperty("courses");
        Assert.Equal(2, courses.GetArrayLength());
        Assert.Equal("Frontend", courses[0].GetProperty("courseName").GetString());
        Assert.Equal(15000, courses[0].GetProperty("fee").GetInt32());
        Assert.Equal(2250, courses[0].GetProperty("discount").GetInt32());
        Assert.Equal(12750, courses[0].GetProperty("payable").GetInt32());
        Assert.Equal("Backend", courses[1].GetProperty("courseName").GetString());
        Assert.Equal(20000, courses[1].GetProperty("fee").GetInt32());
        Assert.Equal(3000, courses[1].GetProperty("discount").GetInt32());
        Assert.Equal(17000, courses[1].GetProperty("payable").GetInt32());
        // No payments or reversals exist yet (M7/M8).
        Assert.Equal(0, body.GetProperty("payments").GetArrayLength());
        Assert.Equal(0, body.GetProperty("reversals").GetArrayLength());
    }

    [Fact]
    public async Task GetStudentDetails_UnknownId_Returns404()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.GetAsync($"/students/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetStudentDetails_AfterFeeChange_ShowsSnapshotFees()
    {
        await using var factory = new StudentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var enrolled = await EnrollAsync(client, seed, "Rahim Uddin", "01712345678", 15m);
        var studentId = enrolled.GetProperty("id").GetGuid();

        // The admin changes the live course fee afterwards.
        var patch = await client.PatchAsJsonAsync($"/courses/{seed.CourseIds[0]}", new { fee = 99999 });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var response = await client.GetAsync($"/students/{studentId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        // The details read the enrolment snapshot, not the live course.
        Assert.Equal(35000, body.GetProperty("totalFee").GetInt32());
        Assert.Equal(29750, body.GetProperty("totalPayable").GetInt32());
        var courses = body.GetProperty("courses");
        Assert.Equal(15000, courses[0].GetProperty("fee").GetInt32());
        Assert.Equal(12750, courses[0].GetProperty("payable").GetInt32());
    }

    /// <summary>
    /// Boots the real API but swaps the PostgreSQL DbContext for a
    /// SQLite in-memory one, so the endpoints run end to end without a
    /// database server. One shared open connection keeps the in-memory
    /// database alive for the factory's lifetime.
    ///
    /// Content root: the factory finds the Api project from the
    /// MvcTestingAppManifest.json file the SDK generates into the
    /// test output directory. Under <c>dotnet test</c> that is
    /// automatic; a runner outside the tree must run with its working
    /// directory set to the output directory containing that file.
    /// </summary>
    private sealed class StudentApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public StudentApiFactory()
        {
            _connection.Open();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var descriptor = services.Single(d =>
                    d.ServiceType == typeof(DbContextOptions<LedgerDbContext>));
                services.Remove(descriptor);
                services.AddDbContext<LedgerDbContext>(options => options.UseSqlite(_connection));
            });
        }

        /// <summary>Creates the schema (if needed) and empties every table (children first, because of the foreign keys).</summary>
        public async Task ResetAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
            await db.Database.EnsureCreatedAsync();
            await db.Payments.ExecuteDeleteAsync();
            await db.ReceiptCounters.ExecuteDeleteAsync();
            await db.StudentCourses.ExecuteDeleteAsync();
            await db.Students.ExecuteDeleteAsync();
            await db.Courses.ExecuteDeleteAsync();
            await db.Programs.ExecuteDeleteAsync();
            await db.Branches.ExecuteDeleteAsync();
        }

        /// <summary>Reads a student back through the real repository, with its snapshot rows.</summary>
        public async Task<Domain.Students.Student?> GetStudentAsync(Guid studentId)
        {
            await using var scope = Services.CreateAsyncScope();
            var students = scope.ServiceProvider.GetRequiredService<IStudentRepository>();
            return await students.GetByIdAsync(studentId, CancellationToken.None);
        }

        protected override void Dispose(bool disposing)
        {
            _connection.Dispose();
            base.Dispose(disposing);
        }
    }
}
