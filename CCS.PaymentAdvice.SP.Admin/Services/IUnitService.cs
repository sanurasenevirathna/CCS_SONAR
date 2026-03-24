using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IUnitService
{
    Task<List<UnitOptionItem>> GetAllAsync(bool activeOnly = true);
    Task<List<UnitRecord>> GetAllForManagementAsync();
    Task<UnitRecord?> GetByIdAsync(int unitId);
    Task<(bool Success, string Message)> UpsertAsync(UnitEditModel model, string performedBy);
    Task<(bool Success, string Message)> ToggleActiveAsync(int unitId, string performedBy);
}
