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
/// End-to-end tests for GET /branches/{branchId}/collections
/// (M9), running the real API in memory (WebApplicationFactory)
/// against a SQLite in-memory database. The HTTP layer, the
/// service (date validation, Asia/Dhaka day window) and the real
/// repository (payments by receivedAt day, reversals by reversal
/// day in the original payment's branch) are all exercised for
/// real. No Redis runs in this sandbox, so these tests also prove
/// the lock fallback end to end. The "today" used for reversals
/// is computed from the real clock in Asia/Dhaka, so the tests
/// stay correct whenever they run.
/// </summary>
public sealed class CollectionReportApiTests
{
    private static readonly TimeZoneInfo DhakaZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");

    /// <summary>Today's date in Asia/Dhaka, as the report's ?date= value.</summary>
    private static string TodayDhaka() =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DhakaZone).ToString("yyyy-MM-dd");

    private sealed record Seed(Guid BranchId, Guid OtherBranchId, Guid ProgramId, List<Guid> CourseIds);

    private static async Task<Seed> SeedBranchAndProgramAsync(HttpClient client)
    {
        var branchResponse = await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });
        var branchBody = await branchResponse.Content.ReadFromJsonAsync<JsonElement>();
        var branchId = branchBody.GetProperty("id").GetGuid();

        var otherResponse = await client.PostAsJsonAsync("/branches", new { name = "Mirpur" });
        var otherBody = await otherResponse.Content.ReadFromJsonAsync<JsonElement>();
        var otherBranchId = otherBody.GetProperty("id").GetGuid();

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

        return new Seed(branchId, otherBranchId, programId, courseIds);
    }

    private static async Task<Guid> EnrollStudentAsync(HttpClient client, Seed seed, string name = "Rahim Uddin", string mobile = "01712345678")
    {
        var response = await client.PostAsJsonAsync("/students", new
        {
            name,
            mobile,
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = 15m,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> TakePaymentAsync(
        HttpClient client, Guid studentId, Guid branchId, int amount = 10000, DateTimeOffset? receivedAt = null)
    {
        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount,
            receivedAt,
            branchId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> ReversePaymentAsync(HttpClient client, Guid paymentId)
    {
        var response = await client.PostAsJsonAsync($"/payments/{paymentId}/reversal", new
        {
            reason = "wrong student",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> GetReportAsync(HttpClient client, Guid branchId, string date)
    {
        var response = await client.GetAsync($"/branches/{branchId}/collections?date={date}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Report_ReturnsTotalsAndBreakdown()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var rahimId = await EnrollStudentAsync(client, seed);
        var karimId = await EnrollStudentAsync(client, seed, "Karim Rahman", "01798765432");

        await TakePaymentAsync(client, rahimId, seed.BranchId, 10000,
            new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(6)));
        await TakePaymentAsync(client, karimId, seed.BranchId, 5000,
            new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(6)));
        await TakePaymentAsync(client, rahimId, seed.OtherBranchId, 7000,
            new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.FromHours(6)));

        var report = await GetReportAsync(client, seed.BranchId, "2026-12-01");

        Assert.Equal(seed.BranchId, report.GetProperty("branchId").GetGuid());
        Assert.Equal("Dhanmondi", report.GetProperty("branchName").GetString());
        Assert.Equal("2026-12-01", report.GetProperty("date").GetString());
        Assert.Equal(15000, report.GetProperty("totalCollected").GetInt32());
        Assert.Equal(0, report.GetProperty("totalReversed").GetInt32());
        Assert.Equal(15000, report.GetProperty("netCollected").GetInt32());
        var payments = report.GetProperty("payments");
        Assert.Equal(2, payments.GetArrayLength());
        Assert.Equal("Rahim Uddin", payments[0].GetProperty("studentName").GetString());
        Assert.Equal("0100000001", payments[0].GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, payments[0].GetProperty("amount").GetInt32());
        Assert.Equal("Karim Rahman", payments[1].GetProperty("studentName").GetString());
        Assert.Equal("0100000002", payments[1].GetProperty("receiptNumber").GetString());
        Assert.Equal(5000, payments[1].GetProperty("amount").GetInt32());
        Assert.Equal(0, report.GetProperty("reversals").GetArrayLength());

        // The other branch sees only its own payment.
        var other = await GetReportAsync(client, seed.OtherBranchId, "2026-12-01");
        Assert.Equal(7000, other.GetProperty("totalCollected").GetInt32());
        Assert.Equal(0, other.GetProperty("totalReversed").GetInt32());
        Assert.Equal(1, other.GetProperty("payments").GetArrayLength());
        Assert.Equal("0200000001", other.GetProperty("payments")[0].GetProperty("receiptNumber").GetString());
    }

    [Fact]
    public async Task Report_Today_IncludesPaymentAndItsReversal()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var payment = await TakePaymentAsync(client, studentId, seed.BranchId, 10000);
        await ReversePaymentAsync(client, payment.GetProperty("id").GetGuid());

        var report = await GetReportAsync(client, seed.BranchId, TodayDhaka());

        // The payment and its reversal fall on the same day: the
        // money came in and went back out, net zero.
        Assert.Equal(10000, report.GetProperty("totalCollected").GetInt32());
        Assert.Equal(10000, report.GetProperty("totalReversed").GetInt32());
        Assert.Equal(0, report.GetProperty("netCollected").GetInt32());
        Assert.Equal(1, report.GetProperty("payments").GetArrayLength());
        var reversal = report.GetProperty("reversals")[0];
        Assert.Equal("0100000001", reversal.GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, reversal.GetProperty("amount").GetInt32());
        Assert.Equal("wrong student", reversal.GetProperty("reason").GetString());
        Assert.Equal("Rahim Uddin", reversal.GetProperty("studentName").GetString());
    }

    [Fact]
    public async Task Report_LaterReversal_DoesNotChangeEarlierDay()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var payment = await TakePaymentAsync(client, studentId, seed.BranchId, 10000,
            new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(6)));
        await ReversePaymentAsync(client, payment.GetProperty("id").GetGuid());

        // The payment's day still shows the money as collected —
        // the reversal happened later, on today.
        var paymentDay = await GetReportAsync(client, seed.BranchId, "2026-12-01");
        Assert.Equal(10000, paymentDay.GetProperty("totalCollected").GetInt32());
        Assert.Equal(0, paymentDay.GetProperty("totalReversed").GetInt32());
        Assert.Equal(10000, paymentDay.GetProperty("netCollected").GetInt32());
        Assert.Equal(1, paymentDay.GetProperty("payments").GetArrayLength());
        Assert.Equal(0, paymentDay.GetProperty("reversals").GetArrayLength());

        // Today shows only the reversal: net negative.
        var today = await GetReportAsync(client, seed.BranchId, TodayDhaka());
        Assert.Equal(0, today.GetProperty("totalCollected").GetInt32());
        Assert.Equal(10000, today.GetProperty("totalReversed").GetInt32());
        Assert.Equal(-10000, today.GetProperty("netCollected").GetInt32());
        Assert.Equal(0, today.GetProperty("payments").GetArrayLength());
        Assert.Equal(1, today.GetProperty("reversals").GetArrayLength());
    }

    [Fact]
    public async Task Report_DayBoundary_FollowsDhakaDay()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        // 23:30 Dhaka on 2026-12-01 and 00:30 Dhaka on 2026-12-02
        // are both 2026-12-01 in UTC — the report must split them
        // by the Dhaka day, not the UTC day.
        await TakePaymentAsync(client, studentId, seed.BranchId, 5000,
            new DateTimeOffset(2026, 12, 1, 23, 30, 0, TimeSpan.FromHours(6)));
        await TakePaymentAsync(client, studentId, seed.BranchId, 6000,
            new DateTimeOffset(2026, 12, 2, 0, 30, 0, TimeSpan.FromHours(6)));

        var firstDay = await GetReportAsync(client, seed.BranchId, "2026-12-01");
        Assert.Equal(5000, firstDay.GetProperty("totalCollected").GetInt32());
        Assert.Equal(1, firstDay.GetProperty("payments").GetArrayLength());

        var secondDay = await GetReportAsync(client, seed.BranchId, "2026-12-02");
        Assert.Equal(6000, secondDay.GetProperty("totalCollected").GetInt32());
        Assert.Equal(1, secondDay.GetProperty("payments").GetArrayLength());
    }

    [Fact]
    public async Task Report_ReversalCountsInOriginalPaymentBranch()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        // Enrolled at Dhanmondi, but paid at the Mirpur counter.
        var studentId = await EnrollStudentAsync(client, seed);
        var payment = await TakePaymentAsync(client, studentId, seed.OtherBranchId, 10000);
        await ReversePaymentAsync(client, payment.GetProperty("id").GetGuid());

        var enrolledBranch = await GetReportAsync(client, seed.BranchId, TodayDhaka());
        Assert.Equal(0, enrolledBranch.GetProperty("totalCollected").GetInt32());
        Assert.Equal(0, enrolledBranch.GetProperty("totalReversed").GetInt32());

        var paymentBranch = await GetReportAsync(client, seed.OtherBranchId, TodayDhaka());
        Assert.Equal(10000, paymentBranch.GetProperty("totalCollected").GetInt32());
        Assert.Equal(10000, paymentBranch.GetProperty("totalReversed").GetInt32());
        Assert.Equal(1, paymentBranch.GetProperty("reversals").GetArrayLength());
    }

    [Fact]
    public async Task Report_EmptyDay_ReturnsZeroTotals()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        await EnrollStudentAsync(client, seed);

        var report = await GetReportAsync(client, seed.BranchId, "2026-12-01");

        Assert.Equal(0, report.GetProperty("totalCollected").GetInt32());
        Assert.Equal(0, report.GetProperty("totalReversed").GetInt32());
        Assert.Equal(0, report.GetProperty("netCollected").GetInt32());
        Assert.Equal(0, report.GetProperty("payments").GetArrayLength());
        Assert.Equal(0, report.GetProperty("reversals").GetArrayLength());
    }

    [Fact]
    public async Task Report_UnknownBranch_Returns404()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.GetAsync($"/branches/{Guid.NewGuid()}/collections?date=2026-12-01");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("2026-13-01")]
    [InlineData("2026-12-01T00:00:00")]
    [InlineData("01-12-2026")]
    [InlineData("2026/12/01")]
    public async Task Report_InvalidDate_Returns400(string date)
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.GetAsync($"/branches/{seed.BranchId}/collections?date={Uri.EscapeDataString(date)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Report_MissingDate_Returns400()
    {
        await using var factory = new CollectionReportApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.GetAsync($"/branches/{seed.BranchId}/collections");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class CollectionReportApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public CollectionReportApiFactory()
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
