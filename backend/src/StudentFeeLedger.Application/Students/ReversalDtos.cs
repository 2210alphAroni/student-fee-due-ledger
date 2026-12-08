namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Request body for POST /payments/{paymentId}/reversal: reverse a
/// payment. <see cref="Reason"/> is required — the brief says the
/// cashier must write a reason — and is trimmed by the service.
/// </summary>
public sealed record ReversePaymentRequest(string? Reason);

/// <summary>
/// Response body for a reversal (POST /payments/{id}/reversal).
/// <see cref="TotalPaid"/> and <see cref="Due"/> are the student's
/// totals after this reversal — the reversed amount stops counting
/// towards what was paid, so the due goes back up — and the UI can
/// show the updated account without another round trip.
/// <see cref="BranchId"/>/<see cref="BranchName"/> are the original
/// payment's branch: a reversal counts in that branch's daily
/// collection report, on the reversal day.
/// </summary>
public sealed record ReversalResponse(
    Guid Id,
    Guid PaymentId,
    Guid StudentId,
    Guid BranchId,
    string BranchName,
    string ReceiptNumber,
    int Amount,
    string Reason,
    DateTimeOffset ReversedAtUtc,
    int TotalPaid,
    int Due,
    DateTimeOffset CreatedAtUtc)
{
    public static ReversalResponse From(ReversalResult result) =>
        new(
            result.Reversal.Id,
            result.Reversal.PaymentId,
            result.StudentId,
            result.Reversal.BranchId,
            result.BranchName,
            result.Reversal.ReceiptNumber,
            result.Reversal.Amount,
            result.Reversal.Reason,
            result.Reversal.ReversedAtUtc,
            result.TotalPaid,
            result.Due,
            result.Reversal.CreatedAtUtc);
}
