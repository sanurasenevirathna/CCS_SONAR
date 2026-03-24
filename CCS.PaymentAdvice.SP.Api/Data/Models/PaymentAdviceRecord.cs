namespace CCS.PaymentAdvice.SP.Api.Data.Models;

public class PaymentAdviceRecord
{
    public int Id { get; set; }
    public string? InstitutionId { get; set; }
    public string PolicyNumber { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = null!;
    public string TxnRef { get; set; } = null!;
    public DateTime TxnDateUtc { get; set; }
    public string Status { get; set; } = null!;
    public string CcsRef { get; set; } = null!;
    public DateTime ReceivedAtUtc { get; set; }

    // SMS tracking
    public string? SmsStatus { get; set; }
    public DateTime? SmsAttemptedAtUtc { get; set; }
    public DateTime? SmsSentAtUtc { get; set; }
    public string? SmsFailureReason { get; set; }
}
