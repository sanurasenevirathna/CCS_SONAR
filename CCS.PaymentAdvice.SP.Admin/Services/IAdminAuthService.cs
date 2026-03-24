namespace CCS.PaymentAdvice.SP.Admin.Services;

public record AdminAuthResult(
    bool IsValid,
    int UserId,
    int? RoleId,
    string Role,
    bool IsActive,
    string Status,
    string Message,
    bool MustChangePassword);

public interface IAdminAuthService
{
    Task<AdminAuthResult> ValidateUserAsync(string username, string password, string? ipAddress = null, string? userAgent = null);
    Task UpdateLastLoginAsync(string username, string? ipAddress = null, string? userAgent = null);
}
