namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Request body for POST /students/{studentId}/payments: take a
/// payment from a student. <see cref="Amount"/> is required and
/// must be a whole number of taka greater than zero.
/// <see cref="ReceivedAt"/> is optional — when it is missing the
/// payment is recorded at the current time; when it is given it
/// must not be in the future. <see cref="BranchId"/> is the branch
/// counter where the cashier took the money (the branch picked in
/// the dropdown at the top of the page); it need not be the branch
/// the student enrolled at.
/// </summary>
public sealed record TakePaymentRequest(
    int? Amount,
    DateTimeOffset? ReceivedAt,
    Guid? BranchId);

/// <summary>
/// Response body for a payment (POST /students/{id}/payments).
/// <see cref="TotalPaid"/> and <see cref="Due"/> are the
/// student's totals after this payment, so the UI can show the
/// updated account without another round trip.
/// </summary>
public sealed record PaymentResponse(
    Guid Id,
    Guid StudentId,
    Guid BranchId,
    string BranchName,
    string ReceiptNumber,
    int Amount,
    DateTimeOffset ReceivedAtUtc,
    int TotalPaid,
    int Due,
    DateTimeOffset CreatedAtUtc)
{
    public static PaymentResponse From(PaymentResult result) =>
        new(
            result.Payment.Id,
            result.Payment.StudentId,
            result.Payment.BranchId,
            result.BranchName,
            result.Payment.ReceiptNumber,
            result.Payment.Amount,
            result.Payment.ReceivedAtUtc,
            result.TotalPaid,
            result.Due,
            result.Payment.CreatedAtUtc);
}
