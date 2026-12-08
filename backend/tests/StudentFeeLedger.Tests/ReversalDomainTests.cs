using StudentFeeLedger.Domain.Payments;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for the <see cref="Reversal"/> domain rules (M8):
/// a reversal snapshots the payment's branch, receipt number and
/// amount, and needs a reason. Whether the payment was already
/// reversed is a live-data question, so it is covered by the
/// service and API tests, not here.
/// </summary>
public sealed class ReversalDomainTests
{
    private static Payment SamplePayment() => Payment.Create(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "0100000001",
        10000,
        new DateTimeOffset(2026, 12, 7, 10, 30, 0, TimeSpan.Zero),
        DateTimeOffset.UtcNow);

    [Fact]
    public void Create_CopiesPaymentFields_AndTrimsReason()
    {
        var payment = SamplePayment();
        var at = new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

        var reversal = Reversal.Create(payment, "  ভুল স্টুডেন্ট  ", at);

        Assert.NotEqual(Guid.Empty, reversal.Id);
        Assert.Equal(payment.Id, reversal.PaymentId);
        Assert.Equal(payment.BranchId, reversal.BranchId);
        Assert.Equal("0100000001", reversal.ReceiptNumber);
        Assert.Equal(10000, reversal.Amount);
        Assert.Equal("ভুল স্টুডেন্ট", reversal.Reason);
        Assert.Equal(at, reversal.ReversedAtUtc);
        Assert.Equal(at, reversal.CreatedAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_ThrowsArgumentException_WhenReasonMissingOrBlank(string? reason)
    {
        var ex = Assert.Throws<ArgumentException>(() => Reversal.Create(SamplePayment(), reason!, DateTimeOffset.UtcNow));
        Assert.Equal("reason", ex.ParamName);
    }

    [Fact]
    public void Create_ThrowsArgumentException_WhenReasonTooLong()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            Reversal.Create(SamplePayment(), new string('ক', Reversal.MaxReasonLength + 1), DateTimeOffset.UtcNow));
        Assert.Equal("reason", ex.ParamName);
    }

    [Fact]
    public void Create_AcceptsReason_ExactlyMaxLength()
    {
        var reversal = Reversal.Create(SamplePayment(), new string('ক', Reversal.MaxReasonLength), DateTimeOffset.UtcNow);

        Assert.Equal(Reversal.MaxReasonLength, reversal.Reason.Length);
    }

    [Fact]
    public void Create_ThrowsArgumentNullException_WhenPaymentNull()
    {
        Assert.Throws<ArgumentNullException>(() => Reversal.Create(null!, "wrong student", DateTimeOffset.UtcNow));
    }
}
