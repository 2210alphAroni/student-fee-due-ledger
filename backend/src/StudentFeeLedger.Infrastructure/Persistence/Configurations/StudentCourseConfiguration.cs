using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="StudentCourse"/> to the <c>student_courses</c>
/// table. These are snapshot rows: the fee, discount and payable are
/// the values at enrolment time and are never updated. The
/// <c>CourseId</c> is stored for traceability only and has no foreign
/// key — the snapshot is the source of truth for the student's money,
/// never the live course row.
/// </summary>
public sealed class StudentCourseConfiguration : IEntityTypeConfiguration<StudentCourse>
{
    public void Configure(EntityTypeBuilder<StudentCourse> builder)
    {
        builder.ToTable("student_courses");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.StudentId)
            .IsRequired();
        builder.HasIndex(c => c.StudentId);

        builder.Property(c => c.CourseId)
            .IsRequired();

        builder.Property(c => c.CourseName)
            .IsRequired()
            .HasMaxLength(Student.MaxNameLength);

        builder.Property(c => c.Position)
            .IsRequired();

        builder.Property(c => c.Fee)
            .IsRequired();

        builder.Property(c => c.Discount)
            .IsRequired();

        builder.Property(c => c.Payable)
            .IsRequired();
    }
}
