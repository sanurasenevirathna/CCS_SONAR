using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Api.Services;

/// <summary>
/// HTTP-based SMS sender that POSTs to an external SMS gateway.
/// All exceptions are caught internally — the caller always receives a success/failure result.
/// </summary>
public class SmsSender : ISmsSender
{
    private readonly HttpClient _http;
    private readonly SmsSettings _settings;
    private readonly ILogger<SmsSender> _logger;

    public SmsSender(HttpClient http, IOptions<SmsSettings> settings, ILogger<SmsSender> logger)
    {
        _http = http;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<(bool Success, string? FailureReason)> SendAsync(string phoneNumber, string message)
    {
        try
        {
            var maskedPhone = MaskPhoneNumber(phoneNumber);
            _logger.LogInformation("Sending SMS to {MaskedPhone} via {BaseUrl}", maskedPhone, _settings.BaseUrl);

            var payload = new
            {
                sender_id = _settings.SenderId,
                to = phoneNumber,
                message
            };

            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/sms/send")
            {
                Content = content
            };
            request.Headers.Add("X-API-Key", _settings.ApiKey);

            using var response = await _http.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("SMS sent successfully to {MaskedPhone}", maskedPhone);
                return (true, null);
            }

            var body = await response.Content.ReadAsStringAsync();
            var reason = $"HTTP {(int)response.StatusCode}: {body}";
            _logger.LogWarning("SMS gateway returned non-success for {MaskedPhone}: {Reason}", maskedPhone, reason);
            return (false, reason.Length > 500 ? reason[..500] : reason);
        }
        catch (TaskCanceledException)
        {
            var reason = $"SMS request timed out after {_settings.TimeoutSeconds}s";
            _logger.LogWarning(reason);
            return (false, reason);
        }
        catch (HttpRequestException ex)
        {
            var reason = $"SMS gateway unreachable: {ex.Message}";
            _logger.LogWarning(ex, "SMS gateway HTTP error for phone ending {Last4}", GetLast4(phoneNumber));
            return (false, reason.Length > 500 ? reason[..500] : reason);
        }
        catch (Exception ex)
        {
            var reason = $"Unexpected SMS error: {ex.Message}";
            _logger.LogError(ex, "Unexpected error sending SMS");
            return (false, reason.Length > 500 ? reason[..500] : reason);
        }
    }

    /// <summary>Mask phone number for logging: +94771234567 → +94****4567</summary>
    private static string MaskPhoneNumber(string phone)
    {
        if (string.IsNullOrEmpty(phone) || phone.Length < 6)
            return "***";

        // Keep first 3 and last 4 characters, mask the rest
        var prefix = phone[..3];
        var suffix = phone[^4..];
        var masked = new string('*', phone.Length - 7);
        return $"{prefix}{masked}{suffix}";
    }

    private static string GetLast4(string phone)
        => phone.Length >= 4 ? phone[^4..] : "****";
}
