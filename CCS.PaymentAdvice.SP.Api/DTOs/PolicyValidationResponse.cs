namespace CCS.PaymentAdvice.SP.Api.DTOs;

public class PolicyValidationResponse
{
    public string PolicyNumber { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public bool IsActive { get; set; }
    public string Message { get; set; } = string.Empty;
}
