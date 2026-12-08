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
/// End-to-end tests for GET /branches/{branchId}/due (M10 —
/// bonus, brief §1.6), running the real API in memory
/// (WebApplicationFactory) against a SQLite in-memory database.
/// The HTTP layer, the service (unknown branch → 404) and the
/// real repository (grouping by program, due from the enrolment
/// snapshots minus non-reversed payments) are all exercised for
/// real. No Redis runs in this sandbox, so these tests also prove
/// the lock fallback end to end.
/// </summary>
public sealed class DueReportApiTests
{
    private sealed record Seed(Guid BranchId, Guid OtherBranchId, Guid WebProgramId, Guid DataProgramId, List<Guid> WebCourseIds, List<Guid> DataCourseIds);

    private static async Task<Seed> SeedBranchesAndProgramsAsync(HttpClient client)
    {
        var branchResponse = await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });
        var branchBody = await branchResponse.Content.ReadFromJsonAsync<JsonElement>();
        var branchId = branchBody.GetProperty("id").GetGuid();

        var otherResponse = await client.PostAsJsonAsync("/branches", new { name = "Mirpur" });
        var otherBody = await otherResponse.Content.ReadFromJsonAsync<JsonElement>();
        var otherBranchId = otherBody.GetProperty("id").GetGuid();

        var webResponse = await client.PostAsJsonAsync("/programs", new
        {
            name = "Web Development — Spring 2027",
            courses = new[]
            {
                new { name = "Frontend", fee = 15000 },
                new { name = "Backend", fee = 20000 },
            },
        });
        var webBody = await webResponse.Content.ReadFromJsonAsync<JsonElement>();
        var webProgramId = webBody.GetProperty("id").GetGuid();
        var webCourseIds = webBody.GetProperty("courses")
            .EnumerateArray()
            .Select(c => c.GetProperty("id").GetGuid())
            .ToList();

        var dataResponse = await client.PostAsJsonAsync("/programs", new
        {
            name = "Data Science — Spring 2027",
            courses = new[]
            {
                new { name = "Python", fee = 10000 },
                new { name = "Statistics", fee = 5000 },
            },
        });
        var dataBody = await dataResponse.Content.ReadFromJsonAsync<JsonElement>();
        var dataProgramId = dataBody.GetProperty("id").GetGuid();
        var dataCourseIds = dataBody.GetProperty("courses")
            .EnumerateArray()
            .Select(c => c.GetProperty("id").GetGuid())
            .ToList();

        return new Seed(branchId, otherBranchId, webProgramId, dataProgramId, webCourseIds, dataCourseIds);
    }

    private static async Task<Guid> EnrollStudentAsync(
        HttpClient client, Guid branchId, Guid programId, List<Guid> courseIds,
        string name, string mobile, decimal? discountPercent)
    {
        var response = await client.PostAsJsonAsync("/students", new
        {
            name,
            mobile,
            branchId,
            programId,
            courseIds,
            discountPercent,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> TakePaymentAsync(
        HttpClient client, Guid studentId, Guid branchId, int amount = 10000)
    {
        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount,
            receivedAt = (DateTimeOffset?)null,
            branchId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ReversePaymentAsync(HttpClient client, Guid paymentId)
    {
        var response = await client.PostAsJsonAsync($"/payments/{paymentId}/reversal", new
        {
            reason = "wrong student",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<JsonElement> GetReportAsync(HttpClient client, Guid branchId)
    {
        var response = await client.GetAsync($"/branches/{branchId}/due");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Report_GroupsByProgram_WithTotals()
    {
        await using var factory = new DueReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchesAndProgramsAsync(client);

        // Web Development (15% discount → payable 29,750 each):
        // Rahim pays 10,000, Karim pays nothing.
        var rahimId = await EnrollStudentAsync(client, seed.BranchId, seed.WebProgramId, seed.WebCourseIds,
            "Rahim Uddin", "01712345678", 15m);
        await EnrollStudentAsync(client, seed.BranchId, seed.WebProgramId, seed.WebCourseIds,
            "Karim Rahman", "01798765432", 15m);
        await TakePaymentAsync(client, rahimId, seed.BranchId, 10000);

        // Data Science (no discount → payable 15,000): Ayesha pays
        // 5,000 and then reverses it — the due is back in full.
        var ayeshaId = await EnrollStudentAsync(client, seed.BranchId, seed.DataProgramId, seed.DataCourseIds,
            "Ayesha Siddika", "01755555555", null);
        var ayeshaPayment = await TakePaymentAsync(client, ayeshaId, seed.BranchId, 5000);
        await ReversePaymentAsync(client, ayeshaPayment.GetProperty("id").GetGuid());

        var report = await GetReportAsync(client, seed.BranchId);

        Assert.Equal(seed.BranchId, report.GetProperty("branchId").GetGuid());
        Assert.Equal("Dhanmondi", report.GetProperty("branchName").GetString());
        Assert.Equal(3, report.GetProperty("studentCount").GetInt32());
        Assert.Equal(74500, report.GetProperty("totalPayable").GetInt32());
        Assert.Equal(10000, report.GetProperty("totalPaid").GetInt32());
        Assert.Equal(64500, report.GetProperty("totalDue").GetInt32());
        var programs = report.GetProperty("programs");
        Assert.Equal(2, programs.GetArrayLength());
        // Programs ordered alphabetically by name.
        var dataScience = programs[0];
        Assert.Equal(seed.DataProgramId, dataScience.GetProperty("programId").GetGuid());
        Assert.Equal("Data Science — Spring 2027", dataScience.GetProperty("programName").GetString());
        Assert.Equal(1, dataScience.GetProperty("studentCount").GetInt32());
        Assert.Equal(15000, dataScience.GetProperty("totalPayable").GetInt32());
        Assert.Equal(0, dataScience.GetProperty("totalPaid").GetInt32());
        Assert.Equal(15000, dataScience.GetProperty("totalDue").GetInt32());
        var webDevelopment = programs[1];
        Assert.Equal(seed.WebProgramId, webDevelopment.GetProperty("programId").GetGuid());
        Assert.Equal("Web Development — Spring 2027", webDevelopment.GetProperty("programName").GetString());
        Assert.Equal(2, webDevelopment.GetProperty("studentCount").GetInt32());
        Assert.Equal(59500, webDevelopment.GetProperty("totalPayable").GetInt32());
        Assert.Equal(10000, webDevelopment.GetProperty("totalPaid").GetInt32());
        Assert.Equal(49500, webDevelopment.GetProperty("totalDue").GetInt32());
    }

    [Fact]
    public async Task Report_PaymentAtOtherBranch_StillCounts()
    {
        await using var factory = new DueReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchesAndProgramsAsync(client);

        // Enrolled at Dhanmondi, but paid at the Mirpur counter:
        // the due belongs to the enrolment, so the Dhanmondi
        // report still shows the money as paid.
        var studentId = await EnrollStudentAsync(client, seed.BranchId, seed.WebProgramId, seed.WebCourseIds,
            "Rahim Uddin", "01712345678", 15m);
        await TakePaymentAsync(client, studentId, seed.OtherBranchId, 10000);

        var report = await GetReportAsync(client, seed.BranchId);
        Assert.Equal(1, report.GetProperty("studentCount").GetInt32());
        Assert.Equal(29750, report.GetProperty("totalPayable").GetInt32());
        Assert.Equal(10000, report.GetProperty("totalPaid").GetInt32());
        Assert.Equal(19750, report.GetProperty("totalDue").GetInt32());
        Assert.Equal(1, report.GetProperty("programs").GetArrayLength());

        // Mirpur has no enrolments of its own, so its report is empty.
        var other = await GetReportAsync(client, seed.OtherBranchId);
        Assert.Equal(0, other.GetProperty("studentCount").GetInt32());
        Assert.Equal(0, other.GetProperty("totalPayable").GetInt32());
        Assert.Equal(0, other.GetProperty("totalPaid").GetInt32());
        Assert.Equal(0, other.GetProperty("totalDue").GetInt32());
        Assert.Equal(0, other.GetProperty("programs").GetArrayLength());
    }

    [Fact]
    public async Task Report_EmptyBranch_ReturnsZeroTotals()
    {
        await using var factory = new DueReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchesAndProgramsAsync(client);

        var report = await GetReportAsync(client, seed.BranchId);

        Assert.Equal(seed.BranchId, report.GetProperty("branchId").GetGuid());
        Assert.Equal("Dhanmondi", report.GetProperty("branchName").GetString());
        Assert.Equal(0, report.GetProperty("studentCount").GetInt32());
        Assert.Equal(0, report.GetProperty("totalPayable").GetInt32());
        Assert.Equal(0, report.GetProperty("totalPaid").GetInt32());
        Assert.Equal(0, report.GetProperty("totalDue").GetInt32());
        Assert.Equal(0, report.GetProperty("programs").GetArrayLength());
    }

    [Fact]
    public async Task Report_UnknownBranch_Returns404()
    {
        await using var factory = new DueReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.GetAsync($"/branches/{Guid.NewGuid()}/due");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed class DueReportApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public DueReportApiFactory()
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
            await db.Reversals.ExecuteDeleteAsync();
            await db.Payments.ExecuteDeleteAsync();
            await db.ReceiptCounters.ExecuteDeleteAsync();
            await db.StudentCourses.ExecuteDeleteAsync();
            await db.Students.ExecuteDeleteAsync();
            await db.Courses.ExecuteDeleteAsync();
            await db.Programs.ExecuteDeleteAsync();
            await db.Branches.ExecuteDeleteAsync();
        }

        protected override void Dispose(bool disposing)
        {
            _connection.Dispose();
            base.Dispose(disposing);
        }
    }
}
