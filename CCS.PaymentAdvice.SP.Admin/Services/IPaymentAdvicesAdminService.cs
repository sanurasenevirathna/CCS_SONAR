using CCS.PaymentAdvice.SP.Admin.Models;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public interface IPaymentAdvicesAdminService
{
    Task<PaymentAdviceSearchViewModel> SearchAsync(PaymentAdviceSearchViewModel query);
    Task<PaymentAdviceAdminRecord?> GetDetailAsync(string txnRef);
}
