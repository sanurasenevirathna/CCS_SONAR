using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IAdminUserService
{
    Task<AdminUserSearchViewModel> SearchAsync(AdminUserSearchViewModel query);
    Task<(bool Success, string Message, int UserId)> CreateAsync(CreateAdminUserViewModel model, string performedBy);
    Task<EditAdminUserViewModel?> GetForEditAsync(int id);
    Task<(bool Success, string Message)> UpdateAsync(EditAdminUserViewModel model, string performedBy);
}
