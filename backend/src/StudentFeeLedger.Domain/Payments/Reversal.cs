namespace StudentFeeLedger.Domain.Payments;

/// <summary>
/// One reversal: a wrong payment was undone, with the reason the
/// cashier gave. A payment is never edited or deleted — it is
/// reversed, at most once (the unique index on
/// <see cref="PaymentId"/> is the backstop, and the repository
/// checks first). The reversal records the original payment's
/// branch, receipt number and amount as a snapshot, so the daily
/// collection report (M9) can count it on its reversal day in the
/// original payment's branch — even if the payment row itself never
/// changes, which it must not. A later reversal therefore never
/// changes an earlier day's report, and the reversed receipt number
/// is never handed out again (receipt numbers only ever come from
/// the per-branch counter, which a reversal never touches).
/// </summary>
public sealed class Reversal
{
    /// <summary>Maximum length of the reversal reason, in characters.</summary>
    public const int MaxReasonLength = 500;

    // EF Core needs a parameterless constructor.
    private Reversal()
    {
    }

    private Reversal(Guid id, Guid paymentId, Guid branchId, string receiptNumber, int amount, string reason, DateTimeOffset reversedAtUtc, DateTimeOffset createdAtUtc)
    {
        Id = id;
        PaymentId = paymentId;
        BranchId = branchId;
        ReceiptNumber = receiptNumber;
        Amount = amount;
        Reason = reason;
        ReversedAtUtc = reversedAtUtc;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    /// <summary>The payment that was reversed. Unique: one payment is reversed at most once.</summary>
    public Guid PaymentId { get; private set; }

    /// <summary>The branch counter where the original payment was taken. A reversal counts in this branch's report, not in the cashier's current branch.</summary>
    public Guid BranchId { get; private set; }

    /// <summary>The reversed payment's 10-digit receipt number. It is never reused.</summary>
    public string ReceiptNumber { get; private set; } = string.Empty;

    /// <summary>The reversed amount, in whole taka. Always the payment's full amount: a payment is reversed in full, never in part.</summary>
    public int Amount { get; private set; }

    /// <summary>Why the cashier reversed the payment. Required, trimmed, at most 500 characters.</summary>
    public string Reason { get; private set; } = string.Empty;

    /// <summary>When the reversal happened (UTC). The collection report counts it on this moment's Asia/Dhaka day.</summary>
    public DateTimeOffset ReversedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// Creates a reversal of a payment, enforcing its invariants.
    /// The reason is required and trimmed. Whether the payment was
    /// already reversed is a live-data question, so it is checked in
    /// the repository transaction that calls this factory, not here.
    /// </summary>
    public static Reversal Create(Payment payment, string reason, DateTimeOffset reversedAtUtc)
    {
        if (payment is null)
        {
            throw new ArgumentNullException(nameof(payment));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("A reason is required to reverse a payment.", nameof(reason));
        }

        var trimmed = reason.Trim();
        if (trimmed.Length > MaxReasonLength)
        {
            throw new ArgumentException($"Reason must be at most {MaxReasonLength} characters long.", nameof(reason));
        }

        return new Reversal(
            Guid.NewGuid(),
            payment.Id,
            payment.BranchId,
            payment.ReceiptNumber,
            payment.Amount,
            trimmed,
            reversedAtUtc,
            reversedAtUtc);
    }
}
