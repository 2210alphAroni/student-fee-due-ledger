using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Students;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Student"/> to the <c>students</c> table. The
/// branch and program are foreign keys with delete restricted: ledger
/// data must never cascade away when a branch or program is removed
/// (no delete endpoint exists, but the database is the backstop).
/// The mobile is indexed (not unique — one person may enrol more
/// than once) because the student list in M5 searches by mobile.
/// The snapshot rows are mapped through the backing field, like the
/// program's courses.
/// </summary>
public sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("students");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Name)
            .IsRequired()
            .HasMaxLength(Student.MaxNameLength);

        builder.Property(s => s.Mobile)
            .IsRequired()
            .HasMaxLength(Student.MaxMobileLength);
        builder.HasIndex(s => s.Mobile);

        builder.Property(s => s.BranchId)
            .IsRequired();
        builder.HasIndex(s => s.BranchId);

        builder.Property(s => s.ProgramId)
            .IsRequired();
        builder.HasIndex(s => s.ProgramId);

        builder.Property(s => s.DiscountPercent)
            .IsRequired()
            .HasColumnType("numeric(5,2)");

        builder.Property(s => s.TotalFee)
            .IsRequired();

        builder.Property(s => s.TotalDiscount)
            .IsRequired();

        builder.Property(s => s.TotalPayable)
            .IsRequired();

        builder.Property(s => s.CreatedAtUtc)
            .IsRequired();

        builder.HasMany(s => s.Courses)
            .WithOne(c => c.Student)
            .HasForeignKey(c => c.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(s => s.Courses)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
