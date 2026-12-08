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
/// End-to-end tests for POST /payments/{paymentId}/reversal (M8),
/// running the real API in memory (WebApplicationFactory) against a
/// SQLite in-memory database. The HTTP layer, the service and the
/// real repository (serializable transaction, already-reversed
/// check, totals that exclude reversed payments) are all exercised
/// for real. No Redis runs in this sandbox, so these tests also
/// prove the lock fallback: the Redis lock reports StoreUnavailable
/// and the reversal still goes through on the database transaction
/// alone. True multi-instance concurrency (two app instances + real
/// PostgreSQL + Redis) can only be proven in M12; the parallel
/// reversal property is covered at the service level in
/// <see cref="StudentServiceTests"/>.
/// </summary>
public sealed class ReversalApiTests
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

    private static async Task<Guid> EnrollStudentAsync(HttpClient client, Seed seed)
    {
        var response = await client.PostAsJsonAsync("/students", new
        {
            name = "Rahim Uddin",
            mobile = "01712345678",
            branchId = seed.BranchId,
            programId = seed.ProgramId,
            courseIds = seed.CourseIds,
            discountPercent = 15m,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> TakePaymentAsync(HttpClient client, Guid studentId, Guid branchId, int amount = 10000)
    {
        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount,
            branchId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task ReversePayment_Returns201_WithReversalAndRestoredTotals()
    {
        await using var factory = new ReversalApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var payment = await TakePaymentAsync(client, studentId, seed.BranchId);

        var response = await client.PostAsJsonAsync($"/payments/{payment.GetProperty("id").GetGuid()}/reversal", new
        {
            reason = "wrong student",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, body.GetProperty("id").GetGuid());
        Assert.Equal(payment.GetProperty("id").GetGuid(), body.GetProperty("paymentId").GetGuid());
        Assert.Equal(studentId, body.GetProperty("studentId").GetGuid());
        Assert.Equal(seed.BranchId, body.GetProperty("branchId").GetGuid());
        Assert.Equal("Dhanmondi", body.GetProperty("branchName").GetString());
        Assert.Equal("0100000001", body.GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, body.GetProperty("amount").GetInt32());
        Assert.Equal("wrong student", body.GetProperty("reason").GetString());
        // The reversed amount stops counting: the due is whole again.
        Assert.Equal(0, body.GetProperty("totalPaid").GetInt32());
        Assert.Equal(29750, body.GetProperty("due").GetInt32());
    }

    [Fact]
    public async Task ReversePayment_SecondReversal_Returns409()
    {
        await using var factory = new ReversalApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var payment = await TakePaymentAsync(client, studentId, seed.BranchId);
        var paymentId = payment.GetProperty("id").GetGuid();

        var first = await client.PostAsJsonAsync($"/payments/{paymentId}/reversal", new { reason = "wrong student" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync($"/payments/{paymentId}/reversal", new { reason = "wrong amount" });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        // The totals were restored exactly once.
        var detailsResponse = await client.GetAsync($"/students/{studentId}");
        var details = await detailsResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, details.GetProperty("totalPaid").GetInt32());
        Assert.Equal(29750, details.GetProperty("due").GetInt32());
        Assert.Equal(1, details.GetProperty("reversals").GetArrayLength());
    }

    [Fact]
    public async Task ReversePayment_UnknownPayment_Returns404()
    {
        await using var factory = new ReversalApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync($"/payments/{Guid.NewGuid()}/reversal", new
        {
            reason = "wrong student",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReversePayment_MissingOrBlankReason_Returns400(string? reason)
    {
        await using var factory = new ReversalApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var payment = await TakePaymentAsync(client, studentId, seed.BranchId);

        var response = await client.PostAsJsonAsync($"/payments/{payment.GetProperty("id").GetGuid()}/reversal", new
        {
            reason,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReversePayment_ReceiptNumberNeverReused()
    {
        await using var factory = new ReversalApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var first = await TakePaymentAsync(client, studentId, seed.BranchId, 5000);

        var reversal = await client.PostAsJsonAsync($"/payments/{first.GetProperty("id").GetGuid()}/reversal", new
        {
            reason = "wrong amount",
        });
        Assert.Equal(HttpStatusCode.Created, reversal.StatusCode);

        // The reversed receipt number 0100000001 is never handed
        // out again: the next payment takes the next sequence
        // number, and only its amount counts towards the total.
        var second = await TakePaymentAsync(client, studentId, seed.BranchId, 5000);
        Assert.Equal("0100000002", second.GetProperty("receiptNumber").GetString());
        Assert.Equal(5000, second.GetProperty("totalPaid").GetInt32());
        Assert.Equal(24750, second.GetProperty("due").GetInt32());
    }

    [Fact]
    public async Task ReversePayment_AppearsInStudentDetails()
    {
        await using var factory = new ReversalApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);
        var first = await TakePaymentAsync(client, studentId, seed.BranchId, 10000);
        await TakePaymentAsync(client, studentId, seed.BranchId, 5000);

        var reversal = await client.PostAsJsonAsync($"/payments/{first.GetProperty("id").GetGuid()}/reversal", new
        {
            reason = "wrong student",
        });
        Assert.Equal(HttpStatusCode.Created, reversal.StatusCode);

        var detailsResponse = await client.GetAsync($"/students/{studentId}");
        var details = await detailsResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(5000, details.GetProperty("totalPaid").GetInt32());
        Assert.Equal(24750, details.GetProperty("due").GetInt32());
        // Both payments still appear — a reversed payment happened,
        // it is never deleted — but only the live one counts.
        Assert.Equal(2, details.GetProperty("payments").GetArrayLength());
        var reversals = details.GetProperty("reversals");
        Assert.Equal(1, reversals.GetArrayLength());
        Assert.Equal(first.GetProperty("id").GetGuid(), reversals[0].GetProperty("paymentId").GetGuid());
        Assert.Equal("0100000001", reversals[0].GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, reversals[0].GetProperty("amount").GetInt32());
        Assert.Equal("wrong student", reversals[0].GetProperty("reason").GetString());

        var listResponse = await client.GetAsync("/students");
        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var row = list[0];
        Assert.Equal(5000, row.GetProperty("totalPaid").GetInt32());
        Assert.Equal(24750, row.GetProperty("due").GetInt32());
    }

    private sealed class ReversalApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public ReversalApiFactory()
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
