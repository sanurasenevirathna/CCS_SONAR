using CCS.PaymentAdvice.SP.Api.Logging;

namespace CCS.PaymentAdvice.SP.Api.Tests;

public class TraceLoggerTests
{
    // ── Policy number masking ──

    [Theory]
    [InlineData("POL-88899900", "POL-*****900")]
    [InlineData("POL-11122233", "POL-*****233")]
    [InlineData("POL-123", "POL***")]              // short policy: dashIdx+4 >= length, fallback to first 3 + ***
    [InlineData("", "***")]
    [InlineData(null, "***")]
    public void MaskPolicyNumber_ProducesExpectedOutput(string? input, string expected)
    {
        var result = PaymentAdviceTraceLogger.MaskPolicyNumber(input!);
        Assert.Equal(expected, result);
    }

    // ── Phone number masking ──

    [Theory]
    [InlineData("+94771234567", "+947*****567")]
    [InlineData("+1234567890", "+123****890")]
    [InlineData("12345", "***")]                  // too short (< 8)
    [InlineData("", "***")]
    [InlineData(null, "***")]
    public void MaskPhoneNumber_ProducesExpectedOutput(string? input, string expected)
    {
        var result = PaymentAdviceTraceLogger.MaskPhoneNumber(input!);
        Assert.Equal(expected, result);
    }
}
