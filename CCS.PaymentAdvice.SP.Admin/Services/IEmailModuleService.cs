using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IEmailModuleService
{
    Task<EmailDashboardViewModel> GetDashboardAsync();
    Task<(bool Success, string Message)> QueueTestEmailAsync(EmailTestRequestViewModel model, string actor, CancellationToken cancellationToken = default);
    Task<(int ProcessedCount, int FailedCount)> ProcessPendingEmailsAsync(string actor, int? maxBatchSize = null, CancellationToken cancellationToken = default);
}
