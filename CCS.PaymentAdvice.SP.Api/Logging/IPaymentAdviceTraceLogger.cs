namespace CCS.PaymentAdvice.SP.Api.Logging;

/// <summary>
/// Per-transaction trace logger that writes a dedicated file for each txn_ref,
/// capturing the full lifecycle of processing a payment advice.
/// </summary>
public interface IPaymentAdviceTraceLogger
{
    void Begin(string txnRef, string policyNumber, string institutionId);
    void Write(string stepName, string message);
    void End(string status, string? ccsRef, long durationMs);
    void Error(Exception exception, string safeMessage);
}
