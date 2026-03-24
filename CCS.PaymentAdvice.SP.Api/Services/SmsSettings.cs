namespace CCS.PaymentAdvice.SP.Api.Services;

/// <summary>
/// Configuration for the SMS gateway (bound from appsettings "SmsSettings" section).
/// </summary>
public class SmsSettings
{
    public const string SectionName = "SmsSettings";

    /// <summary>Base URL of the SMS gateway API (e.g., https://sms-gateway.example.com).</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>API key or token for authentication with the SMS gateway.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Sender ID / originator shown on the recipient's device.</summary>
    public string SenderId { get; set; } = "CCS";

    /// <summary>Request timeout in seconds for outbound SMS HTTP calls.</summary>
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>
    /// Message template with placeholders:
    ///   {PolicyNumber}, {Amount}, {Currency}, {CcsRef}, {TxnRef}, {TxnDate}
    /// </summary>
    public string CustomerAcknowledgementMessage { get; set; } = string.Empty;
}
