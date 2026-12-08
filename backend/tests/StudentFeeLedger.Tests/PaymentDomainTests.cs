using StudentFeeLedger.Domain.Payments;

namespace StudentFeeLedger.Tests;

/// <summary>
/// Unit tests for the payment domain rules (M7): the 10-digit
/// receipt-number format, the per-branch counter, and the payment
/// invariants. The due check needs live data, so it lives in the
/// repository transaction and is covered by the service and API
/// tests instead.
/// </summary>
public sealed class PaymentDomainTests
{
    [Theory]
    [InlineData(1, 1, "0100000001")]
    [InlineData(1, 2, "0100000002")]
    [InlineData(99, 99999999, "9999999999")]
    [InlineData(7, 12345, "0700012345")]
    public void ReceiptNumber_Format_BuildsTenDigitBranchIdentifiableNumber(int branchCode, int sequence, string expected)
    {
        Assert.Equal(expected, ReceiptNumber.Format(branchCode, sequence));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 100000000)]
    public void ReceiptNumber_Format_RejectsOutOfRangeParts(int branchCode, int sequence)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ReceiptNumber.Format(branchCode, sequence));
    }

    [Theory]
    [InlineData("0100000001", true)]
    [InlineData("9999999999", true)]
    [InlineData("100000001", false)]
    [InlineData("01000000001", false)]
    [InlineData("010000000A", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ReceiptNumber_IsValid_AcceptsOnlyExactlyTenDigits(string? value, bool expected)
    {
        Assert.Equal(expected, ReceiptNumber.IsValid(value));
    }

    [Fact]
    public void ReceiptCounter_StartsAtZero_AndAllocatesSequentially()
    {
        var branchId = Guid.NewGuid();
        var counter = new ReceiptCounter(branchId);

        Assert.Equal(0, counter.LastSequence);
        Assert.Equal(1, counter.AllocateNext());
        Assert.Equal(2, counter.AllocateNext());
        Assert.Equal(3, counter.AllocateNext());
        Assert.Equal(3, counter.LastSequence);
    }

    [Fact]
    public void Payment_Create_StoresFields()
    {
        var studentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var receivedAt = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        var createdAt = new DateTimeOffset(2026, 12, 8, 10, 0, 5, TimeSpan.Zero);

        var payment = Payment.Create(studentId, branchId, "0100000001", 5000, receivedAt, createdAt);

        Assert.NotEqual(Guid.Empty, payment.Id);
        Assert.Equal(studentId, payment.StudentId);
        Assert.Equal(branchId, payment.BranchId);
        Assert.Equal("0100000001", payment.ReceiptNumber);
        Assert.Equal(5000, payment.Amount);
        Assert.Equal(receivedAt, payment.ReceivedAtUtc);
        Assert.Equal(createdAt, payment.CreatedAtUtc);
    }

    [Theory]
    [InlineData("100000001")]
    [InlineData("010000000A")]
    [InlineData("")]
    public void Payment_Create_RejectsInvalidReceiptNumber(string receiptNumber)
    {
        Assert.Throws<ArgumentException>(() =>
            Payment.Create(Guid.NewGuid(), Guid.NewGuid(), receiptNumber, 5000, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Payment_Create_RejectsNonPositiveAmount(int amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Payment.Create(Guid.NewGuid(), Guid.NewGuid(), "0100000001", amount, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Payment_Create_RejectsEmptyIds()
    {
        Assert.Throws<ArgumentException>(() =>
            Payment.Create(Guid.Empty, Guid.NewGuid(), "0100000001", 5000, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() =>
            Payment.Create(Guid.NewGuid(), Guid.Empty, "0100000001", 5000, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
    }
}
