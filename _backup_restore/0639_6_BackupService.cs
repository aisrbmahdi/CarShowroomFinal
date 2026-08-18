PATH: D:\14050421\CarShowroomFinal\CarShowroom\Helpers\BackupService.cs

using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarShowroom.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CarShowroom.Helpers
{
    public interface IBackupService
    {
        BackupSettingsDto GetSettings();
        string GetFolderPath();
        string GetDatabaseName();
        string GetDailyFileName();
        Task SaveFolderPathAsync(string folderPath, CancellationToken ct = default);
        Task SaveAutoSettingsAsync(bool enabled, string dailyTime, CancellationToken ct = default);
        Task<(bool Ok, string Message, string? FilePath)> CreateBackupAsync(bool overwriteDaily = false, CancellationToken ct = default);
        Task<(bool Ok, string Message)> TryRunDailyBackupIfDueAsync(CancellationToken ct = default);
        List<BackupFileItem> ListBackups();
        string? ResolveBackupFile(string fileName);
    }

    public class BackupService : IBackupService
    {
        private readonly IConfiguration _config;
        private readonly IHostEnvironment _env;
        private readonly ILogger<BackupService> _logger;
        private readonly string _settingsPath;
        private readonly object _gate = new();

        public BackupService(IConfiguration config, IHostEnvironment env, ILogger<BackupService> logger)
        {
            _config = config;
            _env = env;
            _logger = logger;
            _settingsPath = Path.Combine(env.ContentRootPath, "App_Data", "backup-settings.json");
        }

        public string GetDatabaseName()
        {
            var cs = _config.GetConnectionString("DefaultConnection")
                     ?? throw new InvalidOperationException("Connection string یافت نشد.");
            var builder = new SqlConnectionStringBuilder(cs);
            if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
                throw new InvalidOperationException("نام دیتابیس در Connection String مشخص نیست.");
            return builder.InitialCatalog;
        }

        public string GetDailyFileName()
        {
            try { return $"CarShowroom_{GetDatabaseName()}_daily.bak"; }
            catch { return "CarShowroom_daily.bak"; }
        }

        public BackupSettingsDto GetSettings() => LoadSettings();

        public string GetFolderPath()
        {
            var settings = LoadSettings();
            if (!string.IsNullOrWhiteSpace(settings.FolderPath))
                return settings.FolderPath.Trim();

            var fromConfig = _config["Backup:FolderPath"];
            if (!string.IsNullOrWhiteSpace(fromConfig))
                return fromConfig.Trim();

            return Path.Combine(_env.ContentRootPath, "App_Data", "backups");
        }

        public async Task SaveFolderPathAsync(string folderPath, CancellationToken ct = default)
        {
            folderPath = (folderPath ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(folderPath))
                throw new ArgumentException("مسیر پوشه خالی است.");

            if (!Path.IsPathRooted(folderPath))
                throw new ArgumentException("مسیر باید مطلق باشد؛ مثلاً D:\\CarShowroomBackups");

            folderPath = Path.GetFullPath(folderPath);
            Directory.CreateDirectory(folderPath);

            var dto = LoadSettings();
            dto.FolderPath = folderPath;
            await PersistSettingsAsync(dto, ct);
        }

        public async Task SaveAutoSettingsAsync(bool enabled, string dailyTime, CancellationToken ct = default)
        {
            dailyTime = (dailyTime ?? "23:00").Trim();
            if (!TimeSpan.TryParseExact(dailyTime, @"hh\:mm", CultureInfo.InvariantCulture, out _)
                && !TimeSpan.TryParseExact(dailyTime, @"h\:mm", CultureInfo.InvariantCulture, out _))
            {
                throw new ArgumentException("ساعت باید به صورت HH:mm باشد؛ مثلاً 23:00");
            }

            // Normalize to HH:mm
            var parts = dailyTime.Split(':');
            dailyTime = $"{int.Parse(parts[0]):00}:{int.Parse(parts[1]):00}";

            var dto = LoadSettings();
            dto.AutoDailyEnabled = enabled;
            dto.DailyTime = dailyTime;
            await PersistSettingsAsync(dto, ct);
        }

        public async Task<(bool Ok, string Message, string? FilePath)> CreateBackupAsync(
            bool overwriteDaily = false,
            CancellationToken ct = default)
        {
            string folder;
            try
            {
                folder = GetFolderPath();
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                return (false, "ساخت پوشه پشتیبان ممکن نشد: " + ex.Message, null);
            }

            var dbName = GetDatabaseName();
            var fileName = overwriteDaily
                ? GetDailyFileName()
                : $"CarShowroom_{dbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
            var fullPath = Path.Combine(folder, fileName);

            var cs = _config.GetConnectionString("DefaultConnection")!;
            try
            {
                await using var conn = new SqlConnection(cs);
                await conn.OpenAsync(ct);

                // INIT overwrites the existing .bak media set (daily overwrite).
                var withClause = overwriteDaily
                    ? "WITH COPY_ONLY, INIT, CHECKSUM, STATS = 10"
                    : "WITH COPY_ONLY, CHECKSUM, STATS = 10";

                var sql = $@"
BACKUP DATABASE [{EscapeIdent(dbName)}]
TO DISK = N'{EscapeLiteral(fullPath)}'
{withClause};";

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.CommandType = CommandType.Text;
                cmd.CommandTimeout = 0;

                await cmd.ExecuteNonQueryAsync(ct);

                if (!File.Exists(fullPath))
                    return (false, "دستور پشتیبان اجرا شد ولی فایل روی دیسک پیدا نشد. دسترسی سرویس SQL Server به مسیر را بررسی کنید.", null);

                _logger.LogInformation("Database backup created at {Path} (daily={Daily})", fullPath, overwriteDaily);
                var msg = overwriteDaily
                    ? "پشتیبان روزانه با موفقیت روی فایل قبلی بازنویسی شد."
                    : "پشتیبان با موفقیت ساخته شد.";
                return (true, msg, fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Backup failed for {Path}", fullPath);
                var hint = " اگر مسیر روی همین سیستم است، به سرویس SQL Server اجازه نوشتن در آن پوشه بدهید.";
                return (false, "خطا در پشتیبان‌گیری: " + ex.Message + hint, null);
            }
        }

        public async Task<(bool Ok, string Message)> TryRunDailyBackupIfDueAsync(CancellationToken ct = default)
        {
            var settings = LoadSettings();
            if (!settings.AutoDailyEnabled)
                return (false, "غیرفعال");

            if (!TryParseDailyTime(settings.DailyTime, out var target))
                target = new TimeSpan(23, 0, 0);

            var now = DateTime.Now;
            var today = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            // Already ran today
            if (string.Equals(settings.LastDailyRunDate, today, StringComparison.Ordinal))
                return (false, "امروز انجام شده");

            // Not yet time
            if (now.TimeOfDay < target)
                return (false, "هنوز به ساعت نرسیده");

            var (ok, message, _) = await CreateBackupAsync(overwriteDaily: true, ct);
            settings = LoadSettings();
            settings.LastDailyRunDate = today;
            settings.LastDailyBackupAt = now.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
            settings.LastDailyBackupMessage = message;
            settings.LastDailyBackupOk = ok;
            await PersistSettingsAsync(settings, ct);

            return (ok, message);
        }

        public List<BackupFileItem> ListBackups()
        {
            try
            {
                var folder = GetFolderPath();
                if (!Directory.Exists(folder))
                    return new List<BackupFileItem>();

                var dailyName = GetDailyFileName();
                return Directory.EnumerateFiles(folder, "*.bak", SearchOption.TopDirectoryOnly)
                    .Select(p =>
                    {
                        var info = new FileInfo(p);
                        return new BackupFileItem
                        {
                            FileName = info.Name,
                            FullPath = info.FullName,
                            SizeBytes = info.Length,
                            CreatedAt = info.LastWriteTime,
                            SizeDisplay = FormatSize(info.Length),
                            IsDaily = string.Equals(info.Name, dailyName, StringComparison.OrdinalIgnoreCase)
                        };
                    })
                    .OrderByDescending(x => x.IsDaily)
                    .ThenByDescending(x => x.CreatedAt)
                    .Take(50)
                    .ToList();
            }
            catch
            {
                return new List<BackupFileItem>();
            }
        }

        public string? ResolveBackupFile(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            fileName = Path.GetFileName(fileName);
            if (!fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                return null;

            var full = Path.GetFullPath(Path.Combine(GetFolderPath(), fileName));
            var root = Path.GetFullPath(GetFolderPath())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return null;

            return File.Exists(full) ? full : null;
        }

        private async Task PersistSettingsAsync(BackupSettingsDto dto, CancellationToken ct)
        {
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var json = System.Text.Json.JsonSerializer.Serialize(dto, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true
            });

            // Serialize writes under lock so hosted + UI don't corrupt file
            string path = _settingsPath;
            await Task.Run(() =>
            {
                lock (_gate)
                {
                    File.WriteAllText(path, json);
                }
            }, ct);
        }

        private BackupSettingsDto LoadSettings()
        {
            lock (_gate)
            {
                try
                {
                    if (File.Exists(_settingsPath))
                    {
                        var json = File.ReadAllText(_settingsPath);
                        var dto = System.Text.Json.JsonSerializer.Deserialize<BackupSettingsDto>(json)
                                  ?? new BackupSettingsDto();
                        ApplyConfigDefaults(dto);
                        return dto;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not read backup settings");
                }

                var fresh = new BackupSettingsDto();
                ApplyConfigDefaults(fresh);
                return fresh;
            }
        }

        private void ApplyConfigDefaults(BackupSettingsDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.FolderPath))
            {
                dto.FolderPath = _config["Backup:FolderPath"]
                                 ?? Path.Combine(_env.ContentRootPath, "App_Data", "backups");
            }

            if (string.IsNullOrWhiteSpace(dto.DailyTime))
                dto.DailyTime = _config["Backup:DailyTime"] ?? "23:00";

            // If settings file is brand new and config says enabled
            if (!File.Exists(_settingsPath) && bool.TryParse(_config["Backup:AutoDaily"], out var auto))
                dto.AutoDailyEnabled = auto;
        }

        private static bool TryParseDailyTime(string? value, out TimeSpan time)
        {
            time = default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            return TimeSpan.TryParseExact(value.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out time)
                   || TimeSpan.TryParseExact(value.Trim(), @"h\:mm", CultureInfo.InvariantCulture, out time);
        }

        private static string EscapeIdent(string name) => name.Replace("]", "]]");
        private static string EscapeLiteral(string value) => value.Replace("'", "''");

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0.#") + " MB";
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.##") + " GB";
        }
    }
}
