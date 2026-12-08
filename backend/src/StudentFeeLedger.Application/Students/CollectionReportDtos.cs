namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Response body for the daily collection report
/// (GET /branches/{branchId}/collections?date=YYYY-MM-DD, M9).
/// One branch, one Asia/Dhaka calendar day. Payments count on
/// their <c>receivedAt</c> day, reversals on their reversal day
/// in the original payment's branch — so a later reversal never
/// changes an earlier day's report. <see cref="TotalCollected"/>
/// is the day's payments, <see cref="TotalReversed"/> the day's
/// reversals, <see cref="NetCollected"/> the difference (it can
/// be negative: a day with only reversals gave money back).
/// </summary>
public sealed record DailyCollectionReportResponse(
    Guid BranchId,
    string BranchName,
    string Date,
    int TotalCollected,
    int TotalReversed,
    int NetCollected,
    IReadOnlyList<CollectionPaymentItemResponse> Payments,
    IReadOnlyList<CollectionReversalItemResponse> Reversals)
{
    public static DailyCollectionReportResponse From(
        Guid branchId,
        string branchName,
        DateOnly date,
        DailyCollections collections)
    {
        var payments = collections.Payments
            .Select(CollectionPaymentItemResponse.From)
            .ToList();
        var reversals = collections.Reversals
            .Select(CollectionReversalItemResponse.From)
            .ToList();
        var collected = payments.Sum(p => p.Amount);
        var reversed = reversals.Sum(r => r.Amount);
        return new DailyCollectionReportResponse(
            branchId,
            branchName,
            date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            collected,
            reversed,
            collected - reversed,
            payments,
            reversals);
    }
}

/// <summary>One payment inside a daily collection report: who paid, which receipt, how much, when (UTC — the UI shows it in Asia/Dhaka).</summary>
public sealed record CollectionPaymentItemResponse(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string ReceiptNumber,
    int Amount,
    DateTimeOffset ReceivedAtUtc)
{
    public static CollectionPaymentItemResponse From(CollectionPaymentRow row) =>
        new(row.PaymentId, row.StudentId, row.StudentName, row.ReceiptNumber, row.Amount, row.ReceivedAtUtc);
}

/// <summary>One reversal inside a daily collection report: which payment was reversed, how much, why, when (UTC — the UI shows it in Asia/Dhaka).</summary>
public sealed record CollectionReversalItemResponse(
    Guid Id,
    Guid PaymentId,
    Guid StudentId,
    string StudentName,
    string ReceiptNumber,
    int Amount,
    string Reason,
    DateTimeOffset ReversedAtUtc)
{
    public static CollectionReversalItemResponse From(CollectionReversalRow row) =>
        new(row.ReversalId, row.PaymentId, row.StudentId, row.StudentName, row.ReceiptNumber, row.Amount, row.Reason, row.ReversedAtUtc);
}
