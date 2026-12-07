using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Domain.Branches;
using StudentFeeLedger.Domain.Programs;
using StudentFeeLedger.Infrastructure.Persistence.Configurations;

namespace StudentFeeLedger.Infrastructure.Persistence;

/// <summary>
/// The application's EF Core context. PostgreSQL is the only source of
/// truth for money and ledger data; Redis (added in M7) is coordination
/// only and never holds data the database does not.
/// </summary>
public sealed class LedgerDbContext : DbContext
{
    public LedgerDbContext(DbContextOptions<LedgerDbContext> options)
        : base(options)
    {
    }

    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<Program> Programs => Set<Program>();

    public DbSet<Course> Courses => Set<Course>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new BranchConfiguration());
        modelBuilder.ApplyConfiguration(new ProgramConfiguration());
        modelBuilder.ApplyConfiguration(new CourseConfiguration());
        base.OnModelCreating(modelBuilder);
    }
}
