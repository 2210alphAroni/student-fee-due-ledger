using StudentFeeLedger.Application.Common;
using StudentFeeLedger.Application.Students;

namespace StudentFeeLedger.Api.Endpoints;

/// <summary>
/// Payment-reversal endpoint (assignment API #10). Error mapping is
/// explicit and predictable: a missing or too-long reason → 400,
/// an unknown payment → 404, a payment that was already reversed
/// (or another operation for the same student already in progress)
/// → 409. Anything unexpected is left to the framework's default
/// 500 handling.
/// </summary>
public static class PaymentEndpoints
{
    public static WebApplication MapPaymentEndpoints(this WebApplication app)
    {
        var payments = app.MapGroup("/payments");

        payments.MapPost("/{paymentId:guid}/reversal", async (Guid paymentId, ReversePaymentRequest? request, StudentService service, CancellationToken ct) =>
        {
            try
            {
                var reversal = await service.ReversePaymentAsync(paymentId, request, ct);
                return Results.Created($"/payments/{paymentId}/reversal/{reversal.Id}", reversal);
            }
            catch (ValidationException ex)
            {
                return Results.ValidationProblem(ex.Errors);
            }
            catch (PaymentNotFoundException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
            catch (PaymentAlreadyReversedException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
            catch (StudentOperationInProgressException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        });

        return app;
    }
}
