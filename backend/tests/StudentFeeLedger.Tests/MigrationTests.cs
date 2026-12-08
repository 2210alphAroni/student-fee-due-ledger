using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Infrastructure.Persistence;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Verifies the hand-written migrations apply cleanly: the tables are
/// created and the migrations are recorded in the EF Core history
/// table. Runs against SQLite in-memory (no PostgreSQL server in this
/// sandbox); the migrations contain no PostgreSQL-only constructs —
/// plain CreateTable with column types and unique indexes — so
/// applying them here proves the migration code is correct.
/// </summary>
public sealed class MigrationTests
{
    [Fact]
    public async Task AddBranchesMigration_Applies_AndCreatesBranchesTable()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new LedgerDbContext(options);
        await db.Database.MigrateAsync();

        var historyCount = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM \"__EFMigrationsHistory\"")
            .SingleAsync();
        Assert.Equal(5, historyCount);

        // The table exists and is usable through the context.
        Assert.False(await db.Branches.AnyAsync());
    }

    [Fact]
    public async Task AddProgramsMigration_Applies_AndCreatesProgramsAndCoursesTables()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new LedgerDbContext(options);
        await db.Database.MigrateAsync();

        var historyCount = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM \"__EFMigrationsHistory\"")
            .SingleAsync();
        Assert.Equal(5, historyCount);

        // The tables exist and are usable through the context.
        Assert.False(await db.Programs.AnyAsync());
        Assert.False(await db.Courses.AnyAsync());
    }

    [Fact]
    public async Task AddStudentsMigration_Applies_AndCreatesStudentsAndStudentCoursesTables()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new LedgerDbContext(options);
        await db.Database.MigrateAsync();

        var historyCount = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM \"__EFMigrationsHistory\"")
            .SingleAsync();
        Assert.Equal(5, historyCount);

        // The tables exist and are usable through the context.
        Assert.False(await db.Students.AnyAsync());
        Assert.False(await db.StudentCourses.AnyAsync());
    }

    [Fact]
    public async Task AddPaymentsMigration_Applies_AndCreatesPaymentsAndReceiptCountersTables()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new LedgerDbContext(options);
        await db.Database.MigrateAsync();

        var historyCount = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM \"__EFMigrationsHistory\"")
            .SingleAsync();
        Assert.Equal(5, historyCount);

        // The tables exist and are usable through the context.
        Assert.False(await db.Payments.AnyAsync());
        Assert.False(await db.ReceiptCounters.AnyAsync());
    }

    [Fact]
    public async Task AddReversalsMigration_Applies_AndCreatesReversalsTable()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new LedgerDbContext(options);
        await db.Database.MigrateAsync();

        var historyCount = await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM \"__EFMigrationsHistory\"")
            .SingleAsync();
        Assert.Equal(5, historyCount);

        // The table exists and is usable through the context.
        Assert.False(await db.Reversals.AnyAsync());
    }
}
