using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Payments;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="Reversal"/> to the <c>reversals</c> table. One
/// payment is reversed at most once, so <c>PaymentId</c> is unique.
/// The payment and branch foreign keys are delete restricted:
/// ledger data must never cascade away. The (BranchId,
/// ReversedAtUtc) index serves the daily collection report (M9),
/// which reads one branch's reversals for one reversal day.
/// </summary>
public sealed class ReversalConfiguration : IEntityTypeConfiguration<Reversal>
{
    public void Configure(EntityTypeBuilder<Reversal> builder)
    {
        builder.ToTable("reversals");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PaymentId)
            .IsRequired();
        builder.HasIndex(r => r.PaymentId)
            .IsUnique();

        builder.Property(r => r.BranchId)
            .IsRequired();
        builder.HasIndex(r => new { r.BranchId, r.ReversedAtUtc });

        builder.Property(r => r.ReceiptNumber)
            .IsRequired()
            .HasMaxLength(ReceiptNumber.Length);

        builder.Property(r => r.Amount)
            .IsRequired();

        builder.Property(r => r.Reason)
            .IsRequired()
            .HasMaxLength(Reversal.MaxReasonLength);

        builder.Property(r => r.ReversedAtUtc)
            .IsRequired();

        builder.Property(r => r.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<StudentFeeLedger.Domain.Payments.Payment>()
            .WithMany()
            .HasForeignKey(r => r.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<StudentFeeLedger.Domain.Branches.Branch>()
            .WithMany()
            .HasForeignKey(r => r.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
