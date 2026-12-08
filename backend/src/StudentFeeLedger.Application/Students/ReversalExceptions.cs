namespace StudentFeeLedger.Application.Students;

/// <summary>
/// Thrown when the payment a reversal names does not exist. Mapped
/// to 404 Not Found by the Api layer.
/// </summary>
public sealed class PaymentNotFoundException : Exception
{
    public PaymentNotFoundException(Guid paymentId)
        : base($"No payment exists with id '{paymentId}'.")
    {
        PaymentId = paymentId;
    }

    public Guid PaymentId { get; }
}

/// <summary>
/// Thrown when a payment has already been reversed. A payment is
/// reversed at most once — the second attempt is a 409 Conflict by
/// the Api layer, not a second reversal.
/// </summary>
public sealed class PaymentAlreadyReversedException : Exception
{
    public PaymentAlreadyReversedException(Guid paymentId, string receiptNumber)
        : base($"Payment {receiptNumber} has already been reversed.")
    {
        PaymentId = paymentId;
        ReceiptNumber = receiptNumber;
    }

    public Guid PaymentId { get; }

    public string ReceiptNumber { get; }
}
