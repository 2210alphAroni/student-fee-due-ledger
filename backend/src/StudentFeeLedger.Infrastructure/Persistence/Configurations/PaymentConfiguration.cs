using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Payments;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Payment"/> to the <c>payments</c> table. The
/// receipt number is unique across the whole ledger (the number
/// itself identifies the branch, so uniqueness is global, not
/// per-branch). The student and branch foreign keys are delete
/// restricted: ledger data must never cascade away. The
/// (BranchId, ReceivedAtUtc) index serves the daily collection
/// report (M9), which reads one branch's payments for one day.
/// </summary>
public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.StudentId)
            .IsRequired();
        builder.HasIndex(p => p.StudentId);

        builder.Property(p => p.BranchId)
            .IsRequired();
        builder.HasIndex(p => new { p.BranchId, p.ReceivedAtUtc });

        builder.Property(p => p.ReceiptNumber)
            .IsRequired()
            .HasMaxLength(ReceiptNumber.Length);
        builder.HasIndex(p => p.ReceiptNumber)
            .IsUnique();

        builder.Property(p => p.Amount)
            .IsRequired();

        builder.Property(p => p.ReceivedAtUtc)
            .IsRequired();

        builder.Property(p => p.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<StudentFeeLedger.Domain.Students.Student>()
            .WithMany()
            .HasForeignKey(p => p.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<StudentFeeLedger.Domain.Branches.Branch>()
            .WithMany()
            .HasForeignKey(p => p.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
