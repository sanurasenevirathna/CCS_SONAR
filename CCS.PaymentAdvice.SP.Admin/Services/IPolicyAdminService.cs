using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IPolicyAdminService
{
    Task<PolicySearchViewModel> SearchAsync(PolicySearchViewModel query);
    Task<PolicyAdminRecord?> GetByIdAsync(string policyNumber);
    Task<(bool Success, string Message)> CreateAsync(CreatePolicyViewModel model, string performedBy);
    Task<(bool Success, string Message)> UpdateAsync(EditPolicyViewModel model, string performedBy);
}
