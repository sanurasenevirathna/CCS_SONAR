using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IAuditLogService
{
    Task<AuditLogSearchViewModel> SearchAsync(AuditLogSearchViewModel query);
    Task<List<AuditTrailRecord>> GetAsync(AuditLogSearchViewModel query);
}
