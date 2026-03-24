namespace CCS.PaymentAdvice.SP.Admin.Models;

public class DashboardViewModel
{
    public int TotalInstitutions { get; set; }
    public int ActiveInstitutions { get; set; }
    public int TodayPaymentAdvicesCount { get; set; }
    public decimal TodayPaymentAdvicesAmount { get; set; }

    public List<PaymentAdviceAdminRecord> RecentAdvices { get; set; } = new();
    public List<PaymentAdviceAdminRecord> FailedSmsList { get; set; } = new();
}
