using System.Text.Json.Serialization;

namespace CCS.PaymentAdvice.SP.Api.DTOs;

public class PaymentAdviceDetailResponse
{
    [JsonPropertyName("txn_ref")]
    public string TxnRef { get; set; } = null!;

    [JsonPropertyName("status")]
    public string Status { get; set; } = null!;

    [JsonPropertyName("received_at")]
    public string ReceivedAt { get; set; } = null!;

    [JsonPropertyName("ccs_ref")]
    public string CcsRef { get; set; } = null!;

    [JsonPropertyName("data")]
    public PaymentAdviceData Data { get; set; } = null!;

    /// <summary>SMS delivery status (NOT_REQUIRED, SENT, FAILED, SKIPPED_INVALID_NUMBER). Null for records created before SMS feature.</summary>
    [JsonPropertyName("sms_status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SmsStatus { get; set; }

    /// <summary>UTC timestamp when SMS was successfully delivered. Null when SMS was not sent.</summary>
    [JsonPropertyName("sms_sent_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SmsSentAt { get; set; }
}

public class PaymentAdviceData
{
    [JsonPropertyName("institution_id")]
    public string? InstitutionId { get; set; }

    [JsonPropertyName("policy_number")]
    public string PolicyNumber { get; set; } = null!;

    [JsonPropertyName("amount")]
    public string Amount { get; set; } = null!;

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = null!;
}
