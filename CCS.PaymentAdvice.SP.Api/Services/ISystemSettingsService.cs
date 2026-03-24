using CCS.PaymentAdvice.SP.Api.Settings;

namespace CCS.PaymentAdvice.SP.Api.Services;

public interface ISystemSettingsService
{
    Task<ApiGatewaySettings> GetGatewayConfigAsync();
    Task<bool> IsSecurityEnabledAsync();
    void InvalidateCache();
}
