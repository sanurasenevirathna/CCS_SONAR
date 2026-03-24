namespace CCS.PaymentAdvice.SP.Api.Data.Models;

public class PolicyRecord
{
    public string PolicyNumber { get; set; } = null!;
    public bool IsActive { get; set; }
    public string? ContactNumber { get; set; }
}
