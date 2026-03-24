using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IDesignationService
{
    Task<List<DesignationOptionItem>> GetAllAsync(bool activeOnly = true);
    Task<List<DesignationRecord>> GetAllForManagementAsync();
    Task<DesignationRecord?> GetByIdAsync(int designationId);
    Task<(bool Success, string Message)> UpsertAsync(DesignationEditModel model, string performedBy);
    Task<(bool Success, string Message)> ToggleActiveAsync(int designationId, string performedBy);
}
