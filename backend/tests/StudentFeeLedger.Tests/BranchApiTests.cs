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
/// End-to-end tests for POST /branches and GET /branches, running the
/// real API in memory (WebApplicationFactory) against a SQLite
/// in-memory database. No PostgreSQL is available in this sandbox, so
/// SQLite is the test double for the database — the HTTP layer, the
/// service and the repository are all exercised for real. The repository
/// SQL is provider-agnostic (no raw SQL), and the migration itself is
/// verified separately in <see cref="MigrationTests"/>.
/// </summary>
public sealed class BranchApiTests
{
    [Fact]
    public async Task CreateBranch_Returns201_WithCode1()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("code").GetInt32());
        Assert.Equal("Dhanmondi", body.GetProperty("name").GetString());
        Assert.NotEqual(Guid.Empty, body.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task CreateBranch_SecondBranch_GetsCode2()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });
        var response = await client.PostAsJsonAsync("/branches", new { name = "Chattogram" });

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, body.GetProperty("code").GetInt32());
    }

    [Fact]
    public async Task CreateBranch_DuplicateName_Returns409()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });
        var response = await client.PostAsJsonAsync("/branches", new { name = "  dhanmondi " });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateBranch_BlankName_Returns400(string name)
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/branches", new { name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateBranch_MissingName_Returns400()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/branches", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateBranch_NameTooLong_Returns400()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.PostAsJsonAsync("/branches", new { name = new string('a', 101) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ListBranches_ReturnsCreatedBranches_OrderedByCode()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        await client.PostAsJsonAsync("/branches", new { name = "Dhanmondi" });
        await client.PostAsJsonAsync("/branches", new { name = "Chattogram" });

        var response = await client.GetAsync("/branches");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetArrayLength());
        Assert.Equal("Dhanmondi", body[0].GetProperty("name").GetString());
        Assert.Equal("Chattogram", body[1].GetProperty("name").GetString());
    }

    [Fact]
    public async Task ListBranches_Empty_ReturnsEmptyArray()
    {
        await using var factory = new BranchApiFactory();
        using var client = factory.CreateClient();
        await factory.ResetAsync();

        var response = await client.GetAsync("/branches");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, body.GetArrayLength());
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
    private sealed class BranchApiFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public BranchApiFactory()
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

        /// <summary>Creates the schema (if needed) and empties the branches table.</summary>
        public async Task ResetAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
            await db.Database.EnsureCreatedAsync();
            await db.Branches.ExecuteDeleteAsync();
        }

        protected override void Dispose(bool disposing)
        {
            _connection.Dispose();
            base.Dispose(disposing);
        }
    }
}
