using CCS.PaymentAdvice.SP.Api.Services;

namespace CCS.PaymentAdvice.SP.Api.Tests.Fakes;

/// <summary>
/// Configurable fake SMS sender for unit tests.
/// By default, returns success. Can be configured to fail.
/// </summary>
public class FakeSmsSender : ISmsSender
{
    public bool ShouldSucceed { get; set; } = true;
    public string? FailureReason { get; set; }
    public string? LastPhoneNumber { get; private set; }
    public string? LastMessage { get; private set; }
    public int CallCount { get; private set; }

    public Task<(bool Success, string? FailureReason)> SendAsync(string phoneNumber, string message)
    {
        LastPhoneNumber = phoneNumber;
        LastMessage = message;
        CallCount++;

        return Task.FromResult(ShouldSucceed
            ? (true, (string?)null)
            : (false, FailureReason ?? "Simulated failure"));
    }
}
