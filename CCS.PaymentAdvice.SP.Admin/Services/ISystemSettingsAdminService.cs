using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface ISystemSettingsAdminService
{
    Task<SecuritySettingsViewModel> GetSecuritySettingsAsync();
    Task<(bool Success, string Message)> SetSecurityEnabledAsync(bool enabled, string performedBy, string? sourceIP, string? reason);
}
