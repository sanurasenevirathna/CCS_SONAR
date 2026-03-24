using System.Text.Json.Serialization;

namespace CCS.PaymentAdvice.SP.Api.DTOs;

public class PaymentAdviceResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = null!;

    [JsonPropertyName("message")]
    public string Message { get; set; } = null!;

    [JsonPropertyName("ccs_ref")]
    public string CcsRef { get; set; } = null!;

    [JsonPropertyName("timestamp")]
    public string Timestamp { get; set; } = null!;
}
