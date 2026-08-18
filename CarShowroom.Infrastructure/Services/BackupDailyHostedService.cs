
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Background worker: once per day at Backup:DailyTime, overwrite CarShowroom-daily.bak.
    /// </summary>
    public class BackupDailyHostedService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly IConfiguration _config;
        private readonly ILogger<BackupDailyHostedService> _logger;
        private DateTime _lastRunDate = DateTime.MinValue;

        public BackupDailyHostedService(
            IServiceScopeFactory scopes,
            IConfiguration config,
            ILogger<BackupDailyHostedService> logger)
        {
            _scopes = scopes;
            _config = config;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                    if (!_config.GetValue("Backup:AutoDaily", true))
                        continue;

                    var timeText = _config["Backup:DailyTime"] ?? "23:00";
                    if (!TimeSpan.TryParse(timeText, out var due))
                        due = new TimeSpan(23, 0, 0);

                    var now = DateTime.Now;
                    if (now.Date == _lastRunDate.Date)
                        continue;
                    if (now.TimeOfDay < due)
                        continue;

                    using var scope = _scopes.CreateScope();
                    var backup = scope.ServiceProvider.GetRequiredService<IBackupService>();
                    var result = await backup.RunDailyBackupAsync();
                    _lastRunDate = now;
                    if (result.Ok)
                        _logger.LogInformation("Daily backup: {Message}", result.Message);
                    else
                        _logger.LogWarning("Daily backup failed: {Message}", result.Message);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Daily backup worker error");
                }
            }
        }
    }
}
