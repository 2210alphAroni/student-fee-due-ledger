using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Programs;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Course"/> to the <c>courses</c> table. Course names
/// are unique inside their program (a name identifies the course to
/// cashiers on the enrolment screen), enforced by a unique index on
/// (ProgramId, NormalizedName). The fee is a whole-taka integer and is
/// never negative — the database does not allow a NULL fee, so a
/// missing fee can never slip through as 0.
/// </summary>
public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ProgramId)
            .IsRequired();

        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(Course.MaxNameLength);

        builder.Property(c => c.NormalizedName)
            .IsRequired()
            .HasMaxLength(Course.MaxNameLength);
        builder.HasIndex(c => new { c.ProgramId, c.NormalizedName })
            .IsUnique();

        builder.Property(c => c.Fee)
            .IsRequired();

        builder.Property(c => c.Position)
            .IsRequired();

        builder.Property(c => c.CreatedAtUtc)
            .IsRequired();
    }
}
