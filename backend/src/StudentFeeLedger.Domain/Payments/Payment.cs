namespace StudentFeeLedger.Domain.Payments;

/// <summary>
/// One payment: a cashier took money from a student at a branch
/// counter. A payment is never edited or deleted — a wrong payment
/// is reversed (M8). The receipt number identifies the branch and
/// is sequential per branch (see <see cref="ReceiptNumber"/>).
/// The payment is taken at a branch chosen by the cashier, which
/// need not be the branch the student enrolled at: the brief says
/// a student pays at any branch counter, and the receipt number
/// and the daily collection report both follow the payment's
/// branch, not the enrolment branch.
/// </summary>
public sealed class Payment
{
    // EF Core needs a parameterless constructor.
    private Payment()
    {
    }

    private Payment(Guid id, Guid studentId, Guid branchId, string receiptNumber, int amount, DateTimeOffset receivedAtUtc, DateTimeOffset createdAtUtc)
    {
        Id = id;
        StudentId = studentId;
        BranchId = branchId;
        ReceiptNumber = receiptNumber;
        Amount = amount;
        ReceivedAtUtc = receivedAtUtc;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    /// <summary>The enrolment this payment belongs to.</summary>
    public Guid StudentId { get; private set; }

    /// <summary>The branch counter where the money was taken.</summary>
    public Guid BranchId { get; private set; }

    /// <summary>10-digit receipt number, branch-identifiable and sequential per branch.</summary>
    public string ReceiptNumber { get; private set; } = string.Empty;

    /// <summary>Amount taken, in whole taka. Always greater than zero.</summary>
    public int Amount { get; private set; }

    /// <summary>When the cashier took the money (UTC). Never in the future.</summary>
    public DateTimeOffset ReceivedAtUtc { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// Creates a payment, enforcing its invariants. The receipt
    /// number must already have been allocated (see
    /// <see cref="ReceiptCounter"/>); the due check (amount must
    /// not exceed the remaining due) needs live data, so it runs in
    /// the repository transaction that calls this factory.
    /// </summary>
    public static Payment Create(
        Guid studentId,
        Guid branchId,
        string receiptNumber,
        int amount,
        DateTimeOffset receivedAtUtc,
        DateTimeOffset createdAtUtc)
    {
        if (studentId == Guid.Empty)
        {
            throw new ArgumentException("Student id is required.", nameof(studentId));
        }

        if (branchId == Guid.Empty)
        {
            throw new ArgumentException("Branch id is required.", nameof(branchId));
        }

        // Fully qualified: inside this class the name ReceiptNumber
        // would otherwise resolve to the instance property above,
        // not to the static ReceiptNumber rules class.
        if (!Domain.Payments.ReceiptNumber.IsValid(receiptNumber))
        {
            throw new ArgumentException("Receipt number must be exactly 10 digits.", nameof(receiptNumber));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Payment amount must be greater than zero.");
        }

        return new Payment(Guid.NewGuid(), studentId, branchId, receiptNumber, amount, receivedAtUtc, createdAtUtc);
    }
}
