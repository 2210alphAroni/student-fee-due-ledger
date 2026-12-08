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
/// End-to-end tests for POST /students/{id}/payments (M7), running
/// the real API in memory (WebApplicationFactory) against a SQLite
/// in-memory database. The HTTP layer, the service and the real
/// repository (serializable transaction, receipt counter, due check)
/// are all exercised for real. No Redis runs in this sandbox, so
/// these tests also prove the lock fallback: the Redis lock reports
/// StoreUnavailable and the payment still goes through on the
/// database transaction alone. True multi-instance concurrency
/// (two app instances + real PostgreSQL + Redis) can only be proven
/// in M12; the parallel-payment property is covered at the service
/// level in <see cref="StudentServiceTests"/>.
/// </summary>
public sealed class PaymentApiTests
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

    [Fact]
    public async Task TakePayment_Returns201_WithReceiptNumberAndUpdatedTotals()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 10000,
            branchId = seed.BranchId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, body.GetProperty("id").GetGuid());
        Assert.Equal(studentId, body.GetProperty("studentId").GetGuid());
        Assert.Equal(seed.BranchId, body.GetProperty("branchId").GetGuid());
        Assert.Equal("Dhanmondi", body.GetProperty("branchName").GetString());
        Assert.Equal("0100000001", body.GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, body.GetProperty("amount").GetInt32());
        Assert.Equal(10000, body.GetProperty("totalPaid").GetInt32());
        Assert.Equal(19750, body.GetProperty("due").GetInt32());
    }

    [Fact]
    public async Task TakePayment_SecondPayment_ReceiptNumberIsSequential()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var first = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            branchId = seed.BranchId,
        });
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();

        var second = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            branchId = seed.BranchId,
        });
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("0100000001", firstBody.GetProperty("receiptNumber").GetString());
        Assert.Equal("0100000002", secondBody.GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, secondBody.GetProperty("totalPaid").GetInt32());
        Assert.Equal(19750, secondBody.GetProperty("due").GetInt32());
    }

    [Fact]
    public async Task TakePayment_AtDifferentBranch_UsesThatBranchCode()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var mirpurResponse = await client.PostAsJsonAsync("/branches", new { name = "Mirpur" });
        var mirpurBody = await mirpurResponse.Content.ReadFromJsonAsync<JsonElement>();
        var mirpurId = mirpurBody.GetProperty("id").GetGuid();

        // Mirpur is the second branch created, so its code is 02.
        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            branchId = mirpurId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("0200000001", body.GetProperty("receiptNumber").GetString());
        Assert.Equal("Mirpur", body.GetProperty("branchName").GetString());
    }

    [Fact]
    public async Task TakePayment_AboveDue_Returns422_WithDueInBody()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 29751,
            branchId = seed.BranchId,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(29751, body.GetProperty("amount").GetInt32());
        Assert.Equal(29750, body.GetProperty("due").GetInt32());

        // The failed payment consumed no receipt number.
        var retry = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            branchId = seed.BranchId,
        });
        var retryBody = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("0100000001", retryBody.GetProperty("receiptNumber").GetString());
    }

    [Fact]
    public async Task TakePayment_ExactlyDue_Succeeds_ThenNextPaymentIs422()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var full = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 29750,
            branchId = seed.BranchId,
        });
        Assert.Equal(HttpStatusCode.Created, full.StatusCode);
        var fullBody = await full.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, fullBody.GetProperty("due").GetInt32());

        var extra = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 1,
            branchId = seed.BranchId,
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, extra.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public async Task TakePayment_InvalidAmount_Returns400(int amount)
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount,
            branchId = seed.BranchId,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TakePayment_FutureReceivedAt_Returns400()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            receivedAt = DateTimeOffset.UtcNow.AddHours(1),
            branchId = seed.BranchId,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task TakePayment_WithPastReceivedAt_Succeeds()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var receivedAt = new DateTimeOffset(2026, 12, 7, 10, 30, 0, TimeSpan.FromHours(6));
        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            receivedAt,
            branchId = seed.BranchId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(receivedAt, body.GetProperty("receivedAtUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task TakePayment_UnknownStudent_Returns404()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);

        var response = await client.PostAsJsonAsync($"/students/{Guid.NewGuid()}/payments", new
        {
            amount = 5000,
            branchId = seed.BranchId,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TakePayment_UnknownBranch_Returns404()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var response = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 5000,
            branchId = Guid.NewGuid(),
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StudentDetails_AndList_ShowUpdatedTotalsAfterPayment()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();
        var seed = await SeedBranchAndProgramAsync(client);
        var studentId = await EnrollStudentAsync(client, seed);

        var payment = await client.PostAsJsonAsync($"/students/{studentId}/payments", new
        {
            amount = 10000,
            branchId = seed.BranchId,
        });
        Assert.Equal(HttpStatusCode.Created, payment.StatusCode);

        var detailsResponse = await client.GetAsync($"/students/{studentId}");
        var details = await detailsResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(10000, details.GetProperty("totalPaid").GetInt32());
        Assert.Equal(19750, details.GetProperty("due").GetInt32());
        var payments = details.GetProperty("payments");
        Assert.Equal(1, payments.GetArrayLength());
        Assert.Equal("0100000001", payments[0].GetProperty("receiptNumber").GetString());
        Assert.Equal(10000, payments[0].GetProperty("amount").GetInt32());

        var listResponse = await client.GetAsync("/students");
        var list = await listResponse.Content.ReadFromJsonAsync<JsonElement>();
        var row = list[0];
        Assert.Equal(10000, row.GetProperty("totalPaid").GetInt32());
        Assert.Equal(19750, row.GetProperty("due").GetInt32());
    }

    private sealed class PaymentApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public PaymentApiFactory()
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

        protected override void Dispose(bool disposing)
        {
            _connection.Dispose();
            base.Dispose(disposing);
        }
    }
}
