using CCS.PaymentAdvice.SP.Api.Data.Models;

namespace CCS.PaymentAdvice.SP.Api.Data;

public class InsertPaymentAdviceParams
{
    public string? InstitutionId { get; set; }
    public string PolicyNumber { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = null!;
    public string TxnRef { get; set; } = null!;
    public DateTime TxnDateUtc { get; set; }
    public string Status { get; set; } = null!;
    public string CcsRef { get; set; } = null!;
    public DateTime ReceivedAtUtc { get; set; }
}

public interface IPaymentAdviceRepository
{
    Task<PaymentAdviceRecord?> GetByTxnRefAsync(string txnRef, string? institutionId);
    Task<InstitutionRecord?> GetInstitutionAsync(string institutionId);
    Task<PolicyRecord?> GetPolicyAsync(string policyNumber);
    Task<int> InsertPaymentAdviceAsync(InsertPaymentAdviceParams p);
    Task UpdateSmsFieldsAsync(int id, string smsStatus, DateTime? attemptedAt, DateTime? sentAt, string? failureReason);
}

public static class SqlExceptionHelper
{
    public class DuplicateTxnRefException : Exception
    {
        public DuplicateTxnRefException(string message) : base(message) { }
    }
}
