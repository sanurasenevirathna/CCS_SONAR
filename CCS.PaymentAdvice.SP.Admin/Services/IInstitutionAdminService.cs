using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IInstitutionAdminService
{
    Task<InstitutionSearchViewModel> SearchAsync(InstitutionSearchViewModel query);
    Task<InstitutionAdminRecord?> GetByIdAsync(string institutionId);
    Task<(bool Success, string ApiKey, string Message)> CreateAsync(CreateInstitutionViewModel model, string performedBy);
    Task<(bool Success, string Message)> UpdateAsync(EditInstitutionViewModel model, string performedBy);
    Task<(bool Success, string NewApiKey, string Message)> RegenerateApiKeyAsync(string institutionId, string performedBy);
    Task<int> GetActiveRefreshTokenCountAsync(string institutionId);
    Task<(bool Success, string Message)> RevokeAllRefreshTokensAsync(string institutionId, string performedBy);
}
