using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using CCS.PaymentAdvice.SP.Api.Logging;

namespace CCS.PaymentAdvice.SP.Api.Health;

/// <summary>
/// Readiness health check that verifies the trace log base folder exists and is writeable.
/// </summary>
public class TraceLogFolderHealthCheck : IHealthCheck
{
    private readonly TraceLogSettings _settings;

    public TraceLogFolderHealthCheck(IOptions<TraceLogSettings> settings)
    {
        _settings = settings.Value;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!_settings.EnablePerTransactionFiles)
            {
                return Task.FromResult(HealthCheckResult.Healthy("Per-transaction trace files are disabled."));
            }

            var folder = _settings.BaseFolder;

            if (!Directory.Exists(folder))
            {
                // Try to create it
                Directory.CreateDirectory(folder);
            }

            // Verify writeability by creating and deleting a temp file
            var testFile = Path.Combine(folder, $".health-check-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(testFile, "health-check");
            File.Delete(testFile);

            return Task.FromResult(HealthCheckResult.Healthy($"Trace log folder '{folder}' is writeable."));
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"Trace log folder check failed: {ex.Message}",
                exception: ex));
        }
    }
}
