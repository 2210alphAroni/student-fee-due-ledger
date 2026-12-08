namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Thrown when a payment is larger than the student's remaining
/// due. Mapped to 422 Unprocessable Entity by the Api layer.
/// </summary>
public sealed class PaymentExceedsDueException : Exception
{
    public PaymentExceedsDueException(int amount, int due)
        : base($"Payment of {amount} taka is more than the remaining due of {due} taka.")
    {
        Amount = amount;
        Due = due;
    }

    public int Amount { get; }

    public int Due { get; }
}

/// <summary>
/// Thrown when another payment or reversal for the same student is
/// already in progress and the per-student lock could not be
/// acquired in time. Mapped to 409 Conflict by the Api layer —
/// the cashier should try again, not pay twice.
/// </summary>
public sealed class StudentOperationInProgressException : Exception
{
    public StudentOperationInProgressException(Guid studentId)
        : base("Another payment or reversal for this student is already in progress. Please try again.")
    {
        StudentId = studentId;
    }

    public Guid StudentId { get; }
}

/// <summary>
/// Thrown when a branch has used up its 8-digit receipt sequence
/// (99,999,999 payments). Practically unreachable, but the rule is
/// explicit rather than silently overflowing the receipt scheme.
/// Mapped to 409 Conflict by the Api layer.
/// </summary>
public sealed class ReceiptSequenceExhaustedException : Exception
{
    public ReceiptSequenceExhaustedException(Guid branchId)
        : base($"No receipt numbers are left for this branch.")
    {
        BranchId = branchId;
    }

    public Guid BranchId { get; }
}
