PATH: D:\14050421\CarShowroomFinal\CarShowroom\Helpers\BackupDailyHostedService.cs

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Runs while the web app is running; triggers daily overwrite backup at the configured local time.
    /// </summary>
    public class BackupDailyHostedService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<BackupDailyHostedService> _logger;

        public BackupDailyHostedService(IServiceScopeFactory scopeFactory, ILogger<BackupDailyHostedService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Small delay so the app finishes starting
            try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var backup = scope.ServiceProvider.GetRequiredService<IBackupService>();
                    var (ok, message) = await backup.TryRunDailyBackupIfDueAsync(stoppingToken);
                    if (ok)
                        _logger.LogInformation("Daily backup succeeded: {Message}", message);
                    else if (message is not ("غیرفعال" or "امروز انجام شده" or "هنوز به ساعت نرسیده"))
                        _logger.LogWarning("Daily backup skipped/failed: {Message}", message);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Daily backup worker error");
                }

                try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
}
