using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Domain.Payments;

namespace StudentFeeLedger.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps <see cref="ReceiptCounter"/> to the
/// <c>receipt_counters</c> table: one row per branch, keyed by the
/// branch id, holding the last receipt sequence handed out for
/// that branch. The row is read and updated inside the same
/// transaction as the payment insert, so the counter and the
/// payment commit or roll back together.
/// </summary>
public sealed class ReceiptCounterConfiguration : IEntityTypeConfiguration<ReceiptCounter>
{
    public void Configure(EntityTypeBuilder<ReceiptCounter> builder)
    {
        builder.ToTable("receipt_counters");

        builder.HasKey(c => c.BranchId);

        builder.Property(c => c.LastSequence)
            .IsRequired();

        builder.HasOne<StudentFeeLedger.Domain.Branches.Branch>()
            .WithMany()
            .HasForeignKey(c => c.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
