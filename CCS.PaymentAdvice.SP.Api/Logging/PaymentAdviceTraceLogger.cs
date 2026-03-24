using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Api.Logging;

/// <summary>
/// Writes a per-transaction trace file under:
///   {BaseFolder}/{yyyy-MM-dd}/{txn_ref}__{masked_policy}.txt
/// Thread-safe via ConcurrentDictionary of per-file locks.
/// </summary>
public class PaymentAdviceTraceLogger : IPaymentAdviceTraceLogger
{
    private readonly TraceLogSettings _settings;
    private readonly ILogger<PaymentAdviceTraceLogger> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    // Per-file lock objects to avoid contention across different txn_refs
    private static readonly ConcurrentDictionary<string, object> FileLocks = new();

    private string? _filePath;
    private string _correlationId = string.Empty;

    public PaymentAdviceTraceLogger(
        IOptions<TraceLogSettings> settings,
        ILogger<PaymentAdviceTraceLogger> logger,
        IHttpContextAccessor httpContextAccessor)
    {
        _settings = settings.Value;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
    }

    public void Begin(string txnRef, string policyNumber, string institutionId)
    {
        if (!_settings.EnablePerTransactionFiles)
            return;

        // Use the gateway/middleware-provided correlation ID if available, else generate one
        _correlationId = _httpContextAccessor.HttpContext?.Items["CorrelationId"]?.ToString()
            ?? Guid.NewGuid().ToString("N")[..12];

        try
        {
            var dateFolder = _settings.UseUtcDateFolders
                ? DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "current";

            var maskedPolicy = MaskPolicyNumber(policyNumber);
            var safeRef = SanitizeFileName(txnRef);
            var safePolicy = SanitizeFileName(maskedPolicy);
            var fileName = $"{safeRef}__{safePolicy}.txt";

            var folder = Path.Combine(_settings.BaseFolder, dateFolder);
            Directory.CreateDirectory(folder);

            _filePath = Path.Combine(folder, fileName);

            AppendLine($"═══════════════════════════════════════════════════════════════");
            AppendLine($"  PAYMENT ADVICE TRACE — {txnRef}");
            AppendLine($"  Correlation: {_correlationId}");
            AppendLine($"  Started:     {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} UTC");
            AppendLine($"═══════════════════════════════════════════════════════════════");
            AppendLine($"");
            AppendLine($"[REQUEST_RECEIVED] txn_ref={txnRef}, institution_id={institutionId}, policy={maskedPolicy}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to initialize trace file for txn_ref '{TxnRef}'", txnRef);
        }
    }

    public void Write(string stepName, string message)
    {
        if (_filePath == null) return;

        try
        {
            AppendLine($"[{stepName}] {message}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write trace step '{Step}'", stepName);
        }
    }

    public void End(string status, string? ccsRef, long durationMs)
    {
        if (_filePath == null) return;

        try
        {
            AppendLine($"");
            AppendLine($"[RESPONSE] status={status}, ccs_ref={ccsRef ?? "N/A"}, duration={durationMs}ms");
            AppendLine($"═══════════════════════════════════════════════════════════════");
            AppendLine($"  COMPLETED — {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} UTC");
            AppendLine($"═══════════════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to finalize trace file");
        }
    }

    public void Error(Exception exception, string safeMessage)
    {
        if (_filePath == null) return;

        try
        {
            AppendLine($"[ERROR] {safeMessage}");
            AppendLine($"  Exception: {exception.GetType().Name}: {exception.Message}");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write error to trace file");
        }
    }

    private void AppendLine(string line)
    {
        if (_filePath == null) return;

        var timestamped = $"{DateTime.UtcNow:HH:mm:ss.fff}  {line}";
        var lockObj = FileLocks.GetOrAdd(_filePath, _ => new object());

        lock (lockObj)
        {
            File.AppendAllText(_filePath, timestamped + Environment.NewLine, Encoding.UTF8);
        }
    }

    /// <summary>
    /// POL-88899900 → POL-*****900
    /// Keeps prefix (up to 4 chars including dash) and last 3 chars, masks the rest.
    /// </summary>
    internal static string MaskPolicyNumber(string policyNumber)
    {
        if (string.IsNullOrEmpty(policyNumber))
            return "***";

        // Find the dash after prefix (e.g., "POL-")
        var dashIdx = policyNumber.IndexOf('-');
        if (dashIdx < 0 || policyNumber.Length <= dashIdx + 4)
            return policyNumber[..Math.Min(3, policyNumber.Length)] + "***";

        var prefix = policyNumber[..(dashIdx + 1)]; // "POL-"
        var suffix = policyNumber[^3..];             // last 3 chars
        var maskLen = policyNumber.Length - prefix.Length - 3;
        if (maskLen <= 0) return policyNumber;

        return prefix + new string('*', maskLen) + suffix;
    }

    /// <summary>
    /// Mask phone: +94771234567 → +9477****567
    /// Keeps country code + first 2 digits after it, last 3 digits.
    /// </summary>
    internal static string MaskPhoneNumber(string phone)
    {
        if (string.IsNullOrEmpty(phone) || phone.Length < 8)
            return "***";

        // Find how many leading chars to keep: + sign + country code digits + 2 more
        // Simpler: keep first 4 chars and last 3 chars
        var prefix = phone[..4];
        var suffix = phone[^3..];
        var maskLen = phone.Length - 4 - 3;
        if (maskLen <= 0) return phone;

        return prefix + new string('*', maskLen) + suffix;
    }

    private static string SanitizeFileName(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(input.Length);
        foreach (var c in input)
            sb.Append(invalid.Contains(c) ? '_' : c);
        return sb.ToString();
    }
}
