using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardStatsAsync();
}
