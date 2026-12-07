using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Tests;

/// <summary>
/// End-to-end tests for POST /programs, GET /programs and
/// PATCH /courses/{courseId}, running the real API in memory
/// (WebApplicationFactory) against a SQLite in-memory database. No
/// PostgreSQL is available in this sandbox, so SQLite is the test
/// double for the database — the HTTP layer, the service and the
/// repository are all exercised for real. The repository SQL is
/// provider-agnostic (no raw SQL), and the migration itself is
/// verified separately in <see cref="MigrationTests"/>.
/// </summary>
public sealed class ProgramApiTests
{
    private static object ValidProgramBody() => new
    {
        name = "Web Development — Spring 2027",
        courses = new[]
        {
            new { name = "Frontend", fee = 15000 },
            new { name = "Backend", fee = 20000 },
        },
    };

    [Fact]
    public async Task CreateProgram_Returns201_WithCoursesAndFees()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", ValidProgramBody());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, body.GetProperty("id").GetGuid());
        Assert.Equal("Web Development — Spring 2027", body.GetProperty("name").GetString());
        var courses = body.GetProperty("courses");
        Assert.Equal(2, courses.GetArrayLength());
        Assert.Equal("Frontend", courses[0].GetProperty("name").GetString());
        Assert.Equal(15000, courses[0].GetProperty("fee").GetInt32());
        Assert.Equal("Backend", courses[1].GetProperty("name").GetString());
        Assert.Equal(20000, courses[1].GetProperty("fee").GetInt32());
    }

    [Fact]
    public async Task CreateProgram_DuplicateName_Returns409()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        await client.PostAsJsonAsync("/programs", ValidProgramBody());
        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "  WEB DEVELOPMENT — SPRING 2027  ",
            courses = new[] { new { name = "Database", fee = 5000 } },
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateProgram_BlankName_Returns400(string name)
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name,
            courses = new[] { new { name = "Frontend", fee = 15000 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_MissingName_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            courses = new[] { new { name = "Frontend", fee = 15000 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_NameTooLong_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = new string('a', 101),
            courses = new[] { new { name = "Frontend", fee = 15000 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_NoCourses_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development",
            courses = Array.Empty<object>(),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_MissingCourses_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_CourseMissingFee_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development",
            courses = new[] { new { name = "Frontend" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_CourseNegativeFee_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development",
            courses = new[] { new { name = "Frontend", fee = -1 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_CourseBlankName_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development",
            courses = new[] { new { name = "   ", fee = 15000 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateProgram_DuplicateCourseNames_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development",
            courses = new[]
            {
                new { name = "Frontend", fee = 15000 },
                new { name = "  FRONTEND ", fee = 20000 },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListPrograms_ReturnsCreatedPrograms_WithCoursesAndFees()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        await client.PostAsJsonAsync("/programs", ValidProgramBody());
        await client.PostAsJsonAsync("/programs", new
        {
            name = "Data Science — Spring 2027",
            courses = new[] { new { name = "Python", fee = 12000 } },
        });

        var response = await client.GetAsync("/programs");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetArrayLength());
        // Programs are listed alphabetically by name.
        Assert.Equal("Data Science — Spring 2027", body[0].GetProperty("name").GetString());
        Assert.Equal(1, body[0].GetProperty("courses").GetArrayLength());
        Assert.Equal("Web Development — Spring 2027", body[1].GetProperty("name").GetString());
        Assert.Equal(2, body[1].GetProperty("courses").GetArrayLength());
        Assert.Equal(20000, body[1].GetProperty("courses")[1].GetProperty("fee").GetInt32());
    }

    [Fact]
    public async Task ListPrograms_Empty_ReturnsEmptyArray()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.GetAsync("/programs");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, body.GetArrayLength());
    }

    [Fact]
    public async Task ChangeCourseFee_Returns200_AndPersistsInList()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var created = await client.PostAsJsonAsync("/programs", ValidProgramBody());
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var courseId = createdBody.GetProperty("courses")[0].GetProperty("id").GetGuid();

        var response = await client.PatchAsJsonAsync($"/courses/{courseId}", new { fee = 18000 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(courseId, body.GetProperty("id").GetGuid());
        Assert.Equal("Frontend", body.GetProperty("name").GetString());
        Assert.Equal(18000, body.GetProperty("fee").GetInt32());

        var list = await (await client.GetAsync("/programs")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(18000, list[0].GetProperty("courses")[0].GetProperty("fee").GetInt32());
        // The other course is untouched.
        Assert.Equal(20000, list[0].GetProperty("courses")[1].GetProperty("fee").GetInt32());
    }

    [Fact]
    public async Task ChangeCourseFee_UnknownId_Returns404()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PatchAsJsonAsync($"/courses/{Guid.NewGuid()}", new { fee = 18000 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeCourseFee_NegativeFee_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var created = await client.PostAsJsonAsync("/programs", ValidProgramBody());
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var courseId = createdBody.GetProperty("courses")[0].GetProperty("id").GetGuid();

        var response = await client.PatchAsJsonAsync($"/courses/{courseId}", new { fee = -1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeCourseFee_MissingFee_Returns400()
    {
        await using var factory = new ProgramApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var created = await client.PostAsJsonAsync("/programs", ValidProgramBody());
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var courseId = createdBody.GetProperty("courses")[0].GetProperty("id").GetGuid();

        var response = await client.PatchAsJsonAsync($"/courses/{courseId}", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
    private sealed class ProgramApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public ProgramApiFactory()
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

        /// <summary>Creates the schema (if needed) and empties the programs and courses tables.</summary>
        public async Task ResetAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
            await db.Database.EnsureCreatedAsync();
            await db.Courses.ExecuteDeleteAsync();
            await db.Programs.ExecuteDeleteAsync();
        }

        protected override void Dispose(bool disposing)
        {
            _connection.Dispose();
            base.Dispose(disposing);
        }
    }
}
