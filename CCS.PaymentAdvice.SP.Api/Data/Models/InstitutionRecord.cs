namespace CCS.PaymentAdvice.SP.Api.Data.Models;

public class InstitutionRecord
{
    public string InstitutionId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
}
