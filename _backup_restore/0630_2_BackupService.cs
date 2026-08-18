PATH: D:\14050421\CarShowroomFinal\CarShowroom\Helpers\BackupService.cs

using System;
using System.Collections.Generic;
using System.Data;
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
        string GetFolderPath();
        string GetDatabaseName();
        Task SaveFolderPathAsync(string folderPath, CancellationToken ct = default);
        Task<(bool Ok, string Message, string? FilePath)> CreateBackupAsync(CancellationToken ct = default);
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

            // Normalize and ensure we can create the folder (app identity)
            folderPath = Path.GetFullPath(folderPath);
            Directory.CreateDirectory(folderPath);

            var dto = new BackupSettingsDto { FolderPath = folderPath };
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var json = System.Text.Json.JsonSerializer.Serialize(dto, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true
            });

            await File.WriteAllTextAsync(_settingsPath, json, ct);
        }

        public async Task<(bool Ok, string Message, string? FilePath)> CreateBackupAsync(CancellationToken ct = default)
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
            var fileName = $"CarShowroom_{dbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
            var fullPath = Path.Combine(folder, fileName);

            var cs = _config.GetConnectionString("DefaultConnection")!;
            try
            {
                await using var conn = new SqlConnection(cs);
                await conn.OpenAsync(ct);

                // SQL Server service account must be able to write to this path.
                var sql = $@"
BACKUP DATABASE [{EscapeIdent(dbName)}]
TO DISK = N'{EscapeLiteral(fullPath)}'
WITH COPY_ONLY, CHECKSUM, STATS = 10;";

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                cmd.CommandType = CommandType.Text;
                cmd.CommandTimeout = 0; // large DBs

                await cmd.ExecuteNonQueryAsync(ct);

                if (!File.Exists(fullPath))
                    return (false, "دستور پشتیبان اجرا شد ولی فایل روی دیسک پیدا نشد. دسترسی سرویس SQL Server به مسیر را بررسی کنید.", null);

                _logger.LogInformation("Database backup created at {Path}", fullPath);
                return (true, "پشتیبان با موفقیت ساخته شد.", fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Backup failed for {Path}", fullPath);
                var hint = " اگر مسیر روی همین سیستم است، به سرویس SQL Server اجازه نوشتن در آن پوشه بدهید.";
                return (false, "خطا در پشتیبان‌گیری: " + ex.Message + hint, null);
            }
        }

        public List<BackupFileItem> ListBackups()
        {
            try
            {
                var folder = GetFolderPath();
                if (!Directory.Exists(folder))
                    return new List<BackupFileItem>();

                return Directory.EnumerateFiles(folder, "*.bak", SearchOption.TopDirectoryOnly)
                    .Select(p =>
                    {
                        var info = new FileInfo(p);
                        return new BackupFileItem
                        {
                            FileName = info.Name,
                            FullPath = info.FullName,
                            SizeBytes = info.Length,
                            CreatedAt = info.CreationTime,
                            SizeDisplay = FormatSize(info.Length)
                        };
                    })
                    .OrderByDescending(x => x.CreatedAt)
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

            fileName = Path.GetFileName(fileName); // prevent path traversal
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

        private BackupSettingsDto LoadSettings()
        {
            lock (_gate)
            {
                try
                {
                    if (File.Exists(_settingsPath))
                    {
                        var json = File.ReadAllText(_settingsPath);
                        return System.Text.Json.JsonSerializer.Deserialize<BackupSettingsDto>(json)
                               ?? new BackupSettingsDto();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not read backup settings");
                }

                return new BackupSettingsDto
                {
                    FolderPath = _config["Backup:FolderPath"]
                                 ?? Path.Combine(_env.ContentRootPath, "App_Data", "backups")
                };
            }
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
