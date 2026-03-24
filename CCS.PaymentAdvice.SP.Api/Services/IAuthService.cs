using CCS.PaymentAdvice.SP.Api.DTOs;

namespace CCS.PaymentAdvice.SP.Api.Services;

public interface IAuthService
{
    Task<(TokenResponse? Success, ErrorResponse? Error)> GenerateTokenAsync(TokenRequest request);
    Task<(TokenResponse? Success, ErrorResponse? Error)> RefreshTokenAsync(RefreshTokenRequest request);
}
