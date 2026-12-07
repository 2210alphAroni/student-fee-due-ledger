using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Branch"/> to the <c>branches</c> table. Two uniqueness
/// rules are enforced by the database, not just by the application:
/// branch codes are unique (a code identifies the branch in receipt
/// numbers), and normalized names are unique (a branch name identifies
/// the branch to cashiers).
/// </summary>
public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branches");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Code)
            .IsRequired();
        builder.HasIndex(b => b.Code)
            .IsUnique();

        builder.Property(b => b.Name)
            .IsRequired()
            .HasMaxLength(Branch.MaxNameLength);

        builder.Property(b => b.NormalizedName)
            .IsRequired()
            .HasMaxLength(Branch.MaxNameLength);
        builder.HasIndex(b => b.NormalizedName)
            .IsUnique();

        builder.Property(b => b.CreatedAtUtc)
            .IsRequired();
    }
}
