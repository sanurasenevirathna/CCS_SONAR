using Microsoft.Extensions.Options;

namespace CCS.PaymentAdvice.SP.Admin.Services;

public class EmailDispatcherBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IOptionsMonitor<EmailSettings> _settingsMonitor;
    private readonly ILogger<EmailDispatcherBackgroundService> _logger;

    public EmailDispatcherBackgroundService(
        IServiceProvider serviceProvider,
        IOptionsMonitor<EmailSettings> settingsMonitor,
        ILogger<EmailDispatcherBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _settingsMonitor = settingsMonitor;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var settings = _settingsMonitor.CurrentValue;
            var delaySeconds = Math.Max(10, settings.PollIntervalSeconds);

            try
            {
                if (settings.Enabled && settings.ProcessQueue)
                {
                    using var scope = _serviceProvider.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<IEmailModuleService>();
                    var result = await service.ProcessPendingEmailsAsync("EMAIL_DISPATCHER", settings.MaxBatchSize, stoppingToken);

                    if (result.ProcessedCount > 0 || result.FailedCount > 0)
                    {
                        _logger.LogInformation(
                            "Email dispatcher cycle finished. Processed={ProcessedCount}, Failed={FailedCount}",
                            result.ProcessedCount,
                            result.FailedCount);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Email dispatcher cycle failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
        }
    }
}
