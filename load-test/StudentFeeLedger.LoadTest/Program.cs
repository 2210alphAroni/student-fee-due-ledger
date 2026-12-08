// Deterministic load test for the Student Fee & Due Ledger API (M11).
//
// Two modes:
//   * Default: boots the REAL API in-process (WebApplicationFactory, the
//     same pattern as the API tests) against a FILE-based SQLite database.
//   * --base-url <url> (M12): hammers an already-running API over real
//     HTTP instead — e.g. the docker-compose stack (PostgreSQL + Redis)
//     or a locally started API. The seed, scenarios and correctness
//     checks are identical; only the transport and the database differ.
//     The numbers below are measured against the SQLite test double,
//     in-process (TestServer transport, no real network). Re-run with
//     --base-url against `docker compose up` for production numbers —
//     see README.md.
// Why SQLite, not PostgreSQL + Redis: this sandbox has no Docker and no
// PostgreSQL/Redis server, so the real stack cannot run here.
// The point is the CORRECTNESS under load, not just speed: no
// overpayment, no duplicate receipt numbers, no gaps in the receipt
// sequence.
//
// Usage (from the repo root):
//   ./load-test/run.sh [--workers 10] [--enrolments 50] [--payments 20] [--reads 200]
//   ./load-test/run.sh --base-url http://localhost:8080 --results load-test/results-real-stack.json
//
// Exit code 0 when every correctness check passes, 1 otherwise.

using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentFeeLedger.Infrastructure.Persistence;

// Top-level statements would generate a `Program` class that conflicts
// with the Api's entry point (also a global `Program`), so the driver
// is a normal Main method instead.
internal static class LoadTestProgram
{
    public static async Task<int> Main(string[] args)
    {
        var originalWorkingDirectory = Environment.CurrentDirectory;

// WebApplicationFactory finds the Api project from the
// MvcTestingAppManifest.json the SDK generates into the output
// directory, so run with the working directory set to it.
Directory.SetCurrentDirectory(AppContext.BaseDirectory);

var options = LoadTestOptions.Parse(args);
var resultsPath = Path.IsPathRooted(options.ResultsPath)
    ? options.ResultsPath
    : Path.Combine(originalWorkingDirectory, options.ResultsPath);

// --base-url mode (M12): target an already-running API over real HTTP
// instead of booting one in-process. The seed, scenarios and checks
// are identical; only the transport and the database differ.
var useRealStack = options.BaseUrl is not null;

var dbPath = Path.Combine(Path.GetTempPath(), "student-fee-ledger-loadtest.db");
foreach (var suffix in new[] { "", "-wal", "-shm" })
{
    var file = dbPath + suffix;
    if (File.Exists(file))
    {
        File.Delete(file);
    }
}

Console.WriteLine("Student Fee & Due Ledger — load test (M11)");
Console.WriteLine($"  workers={options.Workers} enrolments={options.Enrolments} " +
    $"payments={options.Payments} reads={options.Reads}");
if (useRealStack)
{
    Console.WriteLine($"  target: running API at {options.BaseUrl} (real HTTP, PostgreSQL + Redis)");
}
else
{
    Console.WriteLine($"  database: SQLite file {dbPath} (WAL, busy_timeout 30s)");
    Console.WriteLine("  transport: in-process TestServer (no real network)");
}
Console.WriteLine();

var report = new LoadTestReport
{
    Workers = options.Workers,
    Database = useRealStack
        ? "PostgreSQL 16 + Redis 7 (real stack, --base-url)"
        : "SQLite file (WAL, busy_timeout 30s), WebApplicationFactory in-process",
    Transport = useRealStack
        ? $"HTTP over network ({options.BaseUrl})"
        : "TestServer (in-process, no real network)",
};

var failedChecks = new List<string>();

await using var factory = useRealStack ? null : new LoadTestFactory(dbPath);
using var client = useRealStack
    ? new HttpClient { BaseAddress = new Uri(options.BaseUrl!) }
    : factory!.CreateClient();

// Schema + WAL mode, once, before any load (in-process mode only: the
// real-stack API owns its own database, already migrated).
if (!useRealStack)
{
    await using (var scope = factory!.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
    }
}

// In --base-url mode the seed names carry a timestamp suffix so the
// driver can run twice against the same database (branch and program
// names are unique). In-process mode keeps the fixed names.
var seedSuffix = useRealStack ? $"-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}" : "";

// ---- Seed: one branch, one program (two courses, 6000 + 4000 = 10000) ----
var branchResponse = await client.PostAsJsonAsync("/branches", new { name = $"LoadTest Branch{seedSuffix}" });
var branchBody = await branchResponse.Content.ReadFromJsonAsync<JsonElement>();
var branchId = branchBody.GetProperty("id").GetGuid();
var branchCode = branchBody.GetProperty("code").GetInt32();

var programResponse = await client.PostAsJsonAsync("/programs", new
{
    name = $"LoadTest Program{seedSuffix}",
    courses = new[]
    {
        new { name = "Course A", fee = 6000 },
        new { name = "Course B", fee = 4000 },
    },
});
var programBody = await programResponse.Content.ReadFromJsonAsync<JsonElement>();
var programId = programBody.GetProperty("id").GetGuid();
var courseIds = programBody.GetProperty("courses")
    .EnumerateArray()
    .Select(c => c.GetProperty("id").GetGuid())
    .ToList();

Console.WriteLine($"Seeded branch {branchId} (code {branchCode:D2}), program {programId}.");

// ---- Scenario A: concurrent enrolments ----
var enrolmentLatencies = new List<double>();
var enrolmentFailures = 0;
var enrolmentPayableWrong = 0;
var enrolmentStopwatch = Stopwatch.StartNew();
await Parallel.ForEachAsync(
    Enumerable.Range(0, options.Enrolments),
    new ParallelOptions { MaxDegreeOfParallelism = options.Workers },
    async (i, ct) =>
    {
        var sw = Stopwatch.StartNew();
        var response = await client.PostAsJsonAsync("/students", new
        {
            name = $"Load Student {i}",
            mobile = $"0171000{i:D4}",
            branchId,
            programId,
            courseIds,
            discountPercent = 0m,
        }, ct);
        sw.Stop();
        lock (enrolmentLatencies)
        {
            enrolmentLatencies.Add(sw.Elapsed.TotalMilliseconds);
        }

        if (response.StatusCode != HttpStatusCode.Created)
        {
            Interlocked.Increment(ref enrolmentFailures);
            return;
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (body.GetProperty("totalPayable").GetInt32() != 10000)
        {
            Interlocked.Increment(ref enrolmentPayableWrong);
        }
    });
enrolmentStopwatch.Stop();
report.Enrolments = ScenarioStats.From("Concurrent enrolments", enrolmentLatencies, enrolmentStopwatch.Elapsed);
report.Enrolments.Failures = enrolmentFailures;
if (enrolmentFailures > 0)
{
    failedChecks.Add($"Scenario A: {enrolmentFailures} enrolment requests did not return 201.");
}
if (enrolmentPayableWrong > 0)
{
    failedChecks.Add($"Scenario A: {enrolmentPayableWrong} enrolments had totalPayable != 10000.");
}
Console.WriteLine(report.Enrolments.ToMarkdown());

// ---- Scenario B: concurrent payments on ONE student ----
var paymentStudentResponse = await client.PostAsJsonAsync("/students", new
{
    name = "Load Payment Student",
    mobile = "01719999999",
    branchId,
    programId,
    courseIds,
    discountPercent = 0m,
});
var paymentStudentBody = await paymentStudentResponse.Content.ReadFromJsonAsync<JsonElement>();
var paymentStudentId = paymentStudentBody.GetProperty("id").GetGuid();

var paymentLatencies = new List<double>();
var paymentReceipts = new List<string>();
var paymentSucceeded = 0;
var paymentOverdueRejected = 0;
var paymentOther = 0;
var paymentStopwatch = Stopwatch.StartNew();
await Parallel.ForEachAsync(
    Enumerable.Range(0, options.Payments),
    new ParallelOptions { MaxDegreeOfParallelism = options.Workers },
    async (_, ct) =>
    {
        var sw = Stopwatch.StartNew();
        var response = await client.PostAsJsonAsync($"/students/{paymentStudentId}/payments", new
        {
            amount = 1000,
            branchId,
        }, ct);
        sw.Stop();
        lock (paymentLatencies)
        {
            paymentLatencies.Add(sw.Elapsed.TotalMilliseconds);
        }

        if (response.StatusCode == HttpStatusCode.Created)
        {
            Interlocked.Increment(ref paymentSucceeded);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            lock (paymentReceipts)
            {
                paymentReceipts.Add(body.GetProperty("receiptNumber").GetString()!);
            }
        }
        else if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            Interlocked.Increment(ref paymentOverdueRejected);
        }
        else
        {
            Interlocked.Increment(ref paymentOther);
        }
    });
paymentStopwatch.Stop();
report.Payments = ScenarioStats.From("Concurrent payments, one student", paymentLatencies, paymentStopwatch.Elapsed);
report.Payments.Failures = paymentOther;

// The student owes exactly 10000, each payment is 1000: exactly 10
// must succeed and the other 10 must be rejected with 422.
var expectedSuccesses = 10000 / 1000;
if (paymentSucceeded != expectedSuccesses)
{
    failedChecks.Add($"Scenario B: {paymentSucceeded} payments succeeded, expected {expectedSuccesses}.");
}
if (paymentOverdueRejected != options.Payments - expectedSuccesses)
{
    failedChecks.Add($"Scenario B: {paymentOverdueRejected} payments got 422, expected {options.Payments - expectedSuccesses}.");
}
if (paymentOther > 0)
{
    failedChecks.Add($"Scenario B: {paymentOther} payments got an unexpected status (not 201 or 422).");
}

// Receipts: exactly the branch sequence 1..10, no gaps, no duplicates.
var expectedReceipts = Enumerable.Range(1, expectedSuccesses)
    .Select(n => $"{branchCode:D2}{n:D8}")
    .OrderBy(r => r)
    .ToList();
var actualReceipts = paymentReceipts.OrderBy(r => r).ToList();
if (!actualReceipts.SequenceEqual(expectedReceipts))
{
    failedChecks.Add($"Scenario B: receipts are not the exact sequence {expectedReceipts.First()}..{expectedReceipts.Last()} " +
        $"(got {string.Join(", ", actualReceipts)}).");
}

// Final account: fully paid, due zero.
var detailsResponse = await client.GetAsync($"/students/{paymentStudentId}");
var detailsBody = await detailsResponse.Content.ReadFromJsonAsync<JsonElement>();
var totalPaid = detailsBody.GetProperty("totalPaid").GetInt32();
var due = detailsBody.GetProperty("due").GetInt32();
if (totalPaid != 10000 || due != 0)
{
    failedChecks.Add($"Scenario B: final account is totalPaid={totalPaid}, due={due}; expected 10000 and 0.");
}
Console.WriteLine(report.Payments.ToMarkdown());
Console.WriteLine($"  payments succeeded: {paymentSucceeded}, rejected with 422: {paymentOverdueRejected}, other: {paymentOther}");
Console.WriteLine($"  receipts: {string.Join(", ", actualReceipts)}");
Console.WriteLine($"  final account: totalPaid={totalPaid}, due={due}");
Console.WriteLine();

// ---- Scenario C: mixed reads ----
var dhaka = TimeZoneInfo.FindSystemTimeZoneById("Asia/Dhaka");
var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, dhaka)).ToString("yyyy-MM-dd");
var readPaths = new[]
{
    "/students",
    $"/branches/{branchId}/collections?date={today}",
    $"/branches/{branchId}/due",
};
var readLatencies = new List<double>();
var readFailures = 0;
var readStopwatch = Stopwatch.StartNew();
await Parallel.ForEachAsync(
    Enumerable.Range(0, options.Reads),
    new ParallelOptions { MaxDegreeOfParallelism = options.Workers },
    async (i, ct) =>
    {
        var sw = Stopwatch.StartNew();
        var response = await client.GetAsync(readPaths[i % readPaths.Length], ct);
        sw.Stop();
        lock (readLatencies)
        {
            readLatencies.Add(sw.Elapsed.TotalMilliseconds);
        }
        if (response.StatusCode != HttpStatusCode.OK)
        {
            Interlocked.Increment(ref readFailures);
        }
    });
readStopwatch.Stop();
report.Reads = ScenarioStats.From("Mixed reads", readLatencies, readStopwatch.Elapsed);
report.Reads.Failures = readFailures;
if (readFailures > 0)
{
    failedChecks.Add($"Scenario C: {readFailures} read requests did not return 200.");
}
Console.WriteLine(report.Reads.ToMarkdown());

// ---- Report ----
report.ChecksPassed = failedChecks.Count == 0;
report.Failures = failedChecks;
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
await File.WriteAllTextAsync(resultsPath, json);
Console.WriteLine($"Results written to {resultsPath}");
Console.WriteLine();

if (report.ChecksPassed)
{
    Console.WriteLine("LOAD TEST PASSED — all correctness checks hold under load.");
    return 0;
}

Console.WriteLine("LOAD TEST FAILED:");
foreach (var failure in failedChecks)
{
    Console.WriteLine($"  - {failure}");
}
return 1;
    }
}

// ---------------------------------------------------------------------------
// Supporting types (kept in this one file: the driver is a throwaway tool,
// not product code, and must stay small and readable).
// ---------------------------------------------------------------------------

internal sealed record LoadTestOptions(
    int Workers,
    int Enrolments,
    int Payments,
    int Reads,
    string ResultsPath,
    string? BaseUrl)
{
    public static LoadTestOptions Parse(string[] args)
    {
        var workers = 10;
        var enrolments = 50;
        var payments = 20;
        var reads = 200;
        var results = Path.Combine("load-test", "results.json");
        string? baseUrl = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--workers" when i + 1 < args.Length:
                    workers = int.Parse(args[++i]);
                    break;
                case "--enrolments" when i + 1 < args.Length:
                    enrolments = int.Parse(args[++i]);
                    break;
                case "--payments" when i + 1 < args.Length:
                    payments = int.Parse(args[++i]);
                    break;
                case "--reads" when i + 1 < args.Length:
                    reads = int.Parse(args[++i]);
                    break;
                case "--results" when i + 1 < args.Length:
                    results = args[++i];
                    break;
                case "--base-url" when i + 1 < args.Length:
                    baseUrl = args[++i];
                    break;
            }
        }

        return new LoadTestOptions(workers, enrolments, payments, reads, results, baseUrl);
    }
}

/// <summary>
/// SQLite file database, many writers: every connection gets a 30-second
/// busy timeout so concurrent writers serialize at the database instead
/// of failing immediately with SQLITE_BUSY. WAL mode is set once at
/// startup (see Main), so readers do not block writers either.
/// </summary>
internal sealed class SqliteBusyTimeoutInterceptor : DbConnectionInterceptor
{
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA busy_timeout = 30000;";
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA busy_timeout = 30000;";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

internal sealed class LoadTestFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public LoadTestFactory(string dbPath) => _connectionString = $"Data Source={dbPath};Cache=Shared";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Keep the report readable: EF Core logs every SQL statement at
        // Information level, which would drown the load-test numbers.
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
        builder.ConfigureServices(services =>
        {
            var descriptor = services.Single(d =>
                d.ServiceType == typeof(DbContextOptions<LedgerDbContext>));
            services.Remove(descriptor);
            services.AddDbContext<LedgerDbContext>(options => options
                .UseSqlite(_connectionString)
                .AddInterceptors(new SqliteBusyTimeoutInterceptor()));
        });
    }
}

internal sealed class ScenarioStats
{
    public required string Name { get; init; }
    public required int Requests { get; init; }
    public int Failures { get; set; }
    public required double WallSeconds { get; init; }
    public required double RequestsPerSecond { get; init; }
    public required double MeanMs { get; init; }
    public required double MinMs { get; init; }
    public required double MaxMs { get; init; }
    public required double P50Ms { get; init; }
    public required double P95Ms { get; init; }
    public required double P99Ms { get; init; }

    public static ScenarioStats From(string name, List<double> latenciesMs, TimeSpan wall)
    {
        var sorted = latenciesMs.OrderBy(x => x).ToArray();
        double Percentile(double p) => sorted.Length == 0
            ? 0
            : sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(p / 100 * sorted.Length) - 1)];
        return new ScenarioStats
        {
            Name = name,
            Requests = sorted.Length,
            WallSeconds = wall.TotalSeconds,
            RequestsPerSecond = wall.TotalSeconds > 0 ? sorted.Length / wall.TotalSeconds : 0,
            MeanMs = sorted.Length == 0 ? 0 : sorted.Average(),
            MinMs = sorted.Length == 0 ? 0 : sorted.First(),
            MaxMs = sorted.Length == 0 ? 0 : sorted.Last(),
            P50Ms = Percentile(50),
            P95Ms = Percentile(95),
            P99Ms = Percentile(99),
        };
    }

    public string ToMarkdown() =>
        $"## {Name}\n" +
        $"  requests: {Requests}, failures: {Failures}, wall: {WallSeconds:F2}s, " +
        $"throughput: {RequestsPerSecond:F1} req/s\n" +
        $"  latency ms — mean: {MeanMs:F1}, min: {MinMs:F1}, p50: {P50Ms:F1}, " +
        $"p95: {P95Ms:F1}, p99: {P99Ms:F1}, max: {MaxMs:F1}\n";
}

internal sealed class LoadTestReport
{
    public required int Workers { get; init; }
    public required string Database { get; init; }
    public required string Transport { get; init; }
    public ScenarioStats? Enrolments { get; set; }
    public ScenarioStats? Payments { get; set; }
    public ScenarioStats? Reads { get; set; }
    public bool ChecksPassed { get; set; }
    public List<string> Failures { get; set; } = new();
}
