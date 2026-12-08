namespace StudentFeeLedger.Domain.Payments;

/// <summary>
/// The receipt-number counter for one branch. One row per branch,
/// holding the last sequence number handed out for that branch.
/// The row is read and updated inside the same database transaction
/// as the payment insert, so the counter and the payment commit or
/// roll back together: a failed payment never consumes a number
/// (no gaps), and two concurrent payments can never receive the
/// same number (the transaction serializes them; a unique index on
/// the receipt number is the backstop). The counter starts at 0,
/// so the first receipt for a branch ends in 00000001.
/// </summary>
public sealed class ReceiptCounter
{
    // EF Core needs a parameterless constructor.
    private ReceiptCounter()
    {
    }

    public ReceiptCounter(Guid branchId)
    {
        BranchId = branchId;
        LastSequence = 0;
    }

    /// <summary>The branch this counter belongs to (primary key).</summary>
    public Guid BranchId { get; private set; }

    /// <summary>The last sequence number handed out for this branch.</summary>
    public int LastSequence { get; private set; }

    /// <summary>
    /// Hands out the next sequence number for the branch. Throws
    /// <see cref="InvalidOperationException"/> when the 8-digit
    /// sequence space is exhausted (practically unreachable — it
    /// would take 99,999,999 payments at one branch).
    /// </summary>
    public int AllocateNext()
    {
        if (LastSequence >= ReceiptNumber.MaxSequence)
        {
            throw new InvalidOperationException(
                $"Receipt sequence exhausted for branch '{BranchId}'.");
        }

        LastSequence++;
        return LastSequence;
    }
}
