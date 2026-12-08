using StudentFeeLedger.Domain.Branches;

namespace StudentFeeLedger.Domain.Payments;

/// <summary>
/// Receipt-number rules (brief §1.5). A receipt number is exactly
/// 10 digits: the first two are the branch code (01–99) so the
/// number identifies its branch, and the remaining eight are the
/// per-branch sequence, starting at 1. The sequence is allocated
/// from a counter row in the same database transaction as the
/// payment insert (see <see cref="ReceiptCounter"/>), so a payment
/// that fails or rolls back never consumes a number — no gaps, no
/// duplicates, even under concurrency or failures.
/// </summary>
public static class ReceiptNumber
{
    /// <summary>Every receipt number is exactly this many digits.</summary>
    public const int Length = 10;

    /// <summary>Largest sequence that fits in the eight sequence digits.</summary>
    public const int MaxSequence = 99_999_999;

    /// <summary>
    /// Formats a receipt number from a branch code and a per-branch
    /// sequence number. Throws when either part is out of range.
    /// </summary>
    public static string Format(int branchCode, int sequence)
    {
        if (branchCode < Branch.MinCode || branchCode > Branch.MaxCode)
        {
            throw new ArgumentOutOfRangeException(
                nameof(branchCode), branchCode, $"Branch code must be between {Branch.MinCode} and {Branch.MaxCode}.");
        }

        if (sequence < 1 || sequence > MaxSequence)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sequence), sequence, $"Receipt sequence must be between 1 and {MaxSequence}.");
        }

        return $"{branchCode:D2}{sequence:D8}";
    }

    /// <summary>True when the value is exactly 10 decimal digits.</summary>
    public static bool IsValid(string? value) =>
        value is not null && value.Length == Length && value.All(char.IsDigit);
}
