using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CCS.PaymentAdvice.SP.Api.DTOs;

public class CreatePaymentAdviceRequest
{
    /// <example>INT-001</example>
    [Required(ErrorMessage = "institution_id is required.")]
    [RegularExpression(@"^INT-\d{3}$", ErrorMessage = "institution_id must match format INT-XXX (e.g., INT-001).")]
    [JsonPropertyName("institution_id")]
    public string InstitutionId { get; set; } = null!;

    /// <example>POL-88899900</example>
    [Required(ErrorMessage = "policy_number is required.")]
    [JsonPropertyName("policy_number")]
    public string PolicyNumber { get; set; } = null!;

    /// <example>12500.00</example>
    [Required(ErrorMessage = "amount is required.")]
    [Range(0.01, (double)decimal.MaxValue, ErrorMessage = "amount must be a valid decimal number greater than 0.")]
    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    /// <example>LKR</example>
    [Required(ErrorMessage = "currency is required.")]
    [RegularExpression(@"^[A-Z]{3}$", ErrorMessage = "currency must be a 3-letter uppercase code (e.g., LKR).")]
    [JsonPropertyName("currency")]
    public string Currency { get; set; } = null!;

    /// <example>REF-123456789</example>
    [Required(ErrorMessage = "txn_ref is required.")]
    [MaxLength(50, ErrorMessage = "txn_ref must not exceed 50 characters.")]
    [JsonPropertyName("txn_ref")]
    public string TxnRef { get; set; } = null!;

    /// <example>2025-02-03T10:00:00Z</example>
    [Required(ErrorMessage = "txn_date is required.")]
    [JsonPropertyName("txn_date")]
    public DateTimeOffset TxnDate { get; set; }
}
