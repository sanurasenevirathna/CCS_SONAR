namespace CCS.PaymentAdvice.SP.Api.Services;

/// <summary>
/// Abstraction for sending SMS messages via an external gateway.
/// </summary>
public interface ISmsSender
{
    /// <summary>
    /// Send an SMS to <paramref name="phoneNumber"/> with the given <paramref name="message"/>.
    /// Returns a tuple: <c>Success</c> = true on success; <c>FailureReason</c> describes the error on failure.
    /// Implementations must NEVER throw — failures are returned via the tuple.
    /// </summary>
    Task<(bool Success, string? FailureReason)> SendAsync(string phoneNumber, string message);
}
