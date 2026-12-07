using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Programs;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Program"/> to the <c>programs</c> table. Program
/// names are unique ignoring case (a name identifies the program to
/// admins and cashiers), enforced by a unique index on the normalized
/// name. Courses are owned by the program aggregate: the collection is
/// mapped through its backing field, and deleting a program deletes
/// its courses.
/// </summary>
public sealed class ProgramConfiguration : IEntityTypeConfiguration<Program>
{
    public void Configure(EntityTypeBuilder<Program> builder)
    {
        builder.ToTable("programs");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(Program.MaxNameLength);

        builder.Property(p => p.NormalizedName)
            .IsRequired()
            .HasMaxLength(Program.MaxNameLength);
        builder.HasIndex(p => p.NormalizedName)
            .IsUnique();

        builder.Property(p => p.CreatedAtUtc)
            .IsRequired();

        builder.HasMany(p => p.Courses)
            .WithOne(c => c.Program)
            .HasForeignKey(c => c.ProgramId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(p => p.Courses)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
