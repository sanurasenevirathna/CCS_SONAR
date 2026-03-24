using CCS.PaymentAdvice.SP.Api.DTOs;

namespace CCS.PaymentAdvice.SP.Api.Services;

public interface IPaymentAdviceService
{
    Task<(PaymentAdviceResponse? Success, ErrorResponse? Error)> CreateAsync(CreatePaymentAdviceRequest request);
    Task<(PaymentAdviceDetailResponse? Success, ErrorResponse? Error)> GetByTxnRefAsync(string txnRef, string? institutionId);
    Task<PolicyValidationResponse> ValidatePolicyAsync(string policyNumber);
}
