using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IAdminCredentialService
{
    Task<(bool Success, string Message)> SendInviteAsync(int userId, string portalBaseUrl, string actor, string? ipAddress = null, string? userAgent = null);
    Task<(bool Success, string Message)> RequestPasswordResetAsync(string loginId, string portalBaseUrl, string actor = "SELF", string? ipAddress = null, string? userAgent = null);
    Task<(bool Success, string Message)> UnlockAsync(int userId, string actor);
    Task<ResetTokenValidationResult> ValidateResetTokenAsync(string token);
    Task<(bool Success, string Message)> ResetPasswordAsync(string token, string passwordHash, string actor = "SELF");
}
