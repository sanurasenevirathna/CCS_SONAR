namespace CCS.PaymentAdvice.SP.Admin.Models;

public class PaymentAdviceAdminRecord
{
    public int Id { get; set; }
    public string InstitutionId { get; set; } = string.Empty;
    public string PolicyNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string TxnRef { get; set; } = string.Empty;
    public DateTime TxnDateUtc { get; set; }
    public string Status { get; set; } = string.Empty;
    public string CcsRef { get; set; } = string.Empty;
    public DateTime ReceivedAtUtc { get; set; }
    public string? SmsStatus { get; set; }
    public DateTime? SmsAttemptedAtUtc { get; set; }
    public DateTime? SmsSentAtUtc { get; set; }
    public string? SmsFailureReason { get; set; }
    
    // For pagination mapping when pulling from sp_GetPaymentAdvicesPaged
    public int TotalCount { get; set; }
}

public class PaymentAdviceSearchViewModel
{
    public string? InstitutionId { get; set; }
    public string? PolicyNumber { get; set; }
    public string? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    public List<PaymentAdviceAdminRecord> Results { get; set; } = new();
    public int TotalPages => TotalRecords == 0 ? 1 : (int)Math.Ceiling((double)TotalRecords / PageSize);
    public int TotalRecords { get; set; }
}
