using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IRoleService
{
    Task<List<RoleListItem>> GetAllRolesAsync(bool activeOnly = false);
    Task<RoleDetailViewModel?> GetRoleByIdAsync(int roleId);
    Task<List<FeatureItem>> GetAllFeaturesAsync(bool activeOnly = true);
    Task<(bool Success, string Message)> UpsertRoleAsync(RoleEditModel model, string performedBy);
    Task<List<UserFeatureItem>> GetUserFeaturesAsync(string username);
}
