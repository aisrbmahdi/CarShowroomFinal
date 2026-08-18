using System.Data;
using CarShowroom.Models;
using Microsoft.Data.SqlClient;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>SQL Server full backup of the showroom database (manual and daily).</summary>
    public interface IBackupService
    {
        BackupPageViewModel GetPage(string? statusMessage = null, bool statusOk = false);
        Task<(bool Ok, string Message)> CreateManualBackupAsync();
        Task<(bool Ok, string Message)> RunDailyBackupAsync();
        (bool Ok, string Message) SaveFolderPath(string folderPath);
        (bool Ok, string Message) SaveAutoDaily(bool enabled, string dailyTime);
        (bool Ok, string FullPath, string FileName) ResolveDownload(string fileName);
    }

    /// <summary>Options bound from the Backup section in appsettings.json.</summary>
    public class BackupOptions
    {
        public string FolderPath { get; set; } = @"D:\CarShowroomBackups";
        public bool AutoDaily { get; set; } = true;
        public string DailyTime { get; set; } = "23:00";
    }

    /// <summary>
    /// Runs <c>BACKUP DATABASE</c> to a folder the SQL Server service can write to.
    /// Daily backups overwrite <c>CarShowroom-daily.bak</c> so the disk does not fill up.
    /// </summary>
    public class BackupService : IBackupService
    {
        public const string DailyFileName = "CarShowroom-daily.bak";

        private readonly string _connectionString;
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<BackupService> _logger;
        private static readonly object StatusGate = new();
        private static string? _lastDailyAt;
        private static string? _lastDailyMessage;
        private static bool _lastDailyOk;

        public BackupService(
            IConfiguration config,
            IWebHostEnvironment env,
            ILogger<BackupService> logger)
        {
            _config = config;
            _env = env;
            _logger = logger;
            _connectionString = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("DefaultConnection is missing.");
        }

        public BackupPageViewModel GetPage(string? statusMessage = null, bool statusOk = false)
        {
            var folder = GetFolderPath();
            var files = new List<BackupFileItem>();
            if (Directory.Exists(folder))
            {
                files = Directory.GetFiles(folder, "*.bak")
                    .Select(path =>
                    {
                        var info = new FileInfo(path);
                        return new BackupFileItem
                        {
                            FileName = info.Name,
                            FullPath = info.FullName,
                            SizeBytes = info.Length,
                            CreatedAt = info.LastWriteTime,
                            SizeDisplay = FormatSize(info.Length)
                        };
                    })
                    .OrderByDescending(f => f.CreatedAt)
                    .ToList();
            }

            lock (StatusGate)
            {
                return new BackupPageViewModel
                {
                    FolderPath = folder,
                    DatabaseName = GetDatabaseName(),
                    Files = files,
                    StatusMessage = statusMessage,
                    StatusOk = statusOk,
                    AutoDailyEnabled = _config.GetValue("Backup:AutoDaily", true),
                    DailyTime = _config["Backup:DailyTime"] ?? "23:00",
                    DailyFileName = DailyFileName,
                    LastDailyBackupAt = _lastDailyAt,
                    LastDailyBackupMessage = _lastDailyMessage,
                    LastDailyBackupOk = _lastDailyOk
                };
            }
        }

        public async Task<(bool Ok, string Message)> CreateManualBackupAsync()
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var fileName = $"CarShowroom-{stamp}.bak";
            return await RunBackupAsync(fileName, overwrite: false);
        }

        public async Task<(bool Ok, string Message)> RunDailyBackupAsync()
        {
            var result = await RunBackupAsync(DailyFileName, overwrite: true);
            lock (StatusGate)
            {
                _lastDailyAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
                _lastDailyMessage = result.Message;
                _lastDailyOk = result.Ok;
            }
            return result;
        }

        public (bool Ok, string Message) SaveFolderPath(string folderPath)
        {
            folderPath = (folderPath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(folderPath))
                return (false, "مسیر پوشه را وارد کنید.");

            try
            {
                Directory.CreateDirectory(folderPath);
                WriteAppSetting("Backup:FolderPath", folderPath);
                return (true, "مسیر پشتیبان ذخیره شد.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not save backup folder");
                return (false, "ذخیره مسیر ناموفق بود: " + ex.Message);
            }
        }

        public (bool Ok, string Message) SaveAutoDaily(bool enabled, string dailyTime)
        {
            dailyTime = string.IsNullOrWhiteSpace(dailyTime) ? "23:00" : dailyTime.Trim();
            if (!TimeSpan.TryParse(dailyTime, out _))
                return (false, "ساعت روزانه معتبر نیست (مثال: 23:00).");

            WriteAppSetting("Backup:AutoDaily", enabled ? "true" : "false");
            WriteAppSetting("Backup:DailyTime", dailyTime);
            return (true, enabled
                ? $"پشتیبان روزانه ساعت {dailyTime} فعال شد."
                : "پشتیبان روزانه خاموش شد.");
        }

        public (bool Ok, string FullPath, string FileName) ResolveDownload(string fileName)
        {
            fileName = Path.GetFileName(fileName ?? string.Empty);
            if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                return (false, string.Empty, string.Empty);

            var full = Path.Combine(GetFolderPath(), fileName);
            if (!File.Exists(full))
                return (false, string.Empty, string.Empty);

            return (true, full, fileName);
        }

        private async Task<(bool Ok, string Message)> RunBackupAsync(string fileName, bool overwrite)
        {
            var folder = GetFolderPath();
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                return (false, "ایجاد پوشه پشتیبان ناموفق بود: " + ex.Message);
            }

            var fullPath = Path.Combine(folder, fileName);
            var db = GetDatabaseName();
            // INIT replaces the file; COPY_ONLY does not break the SQL Server backup chain.
            var sql = $@"
BACKUP DATABASE [{db.Replace("]", "]]")}]
TO DISK = @path
WITH COPY_ONLY, {(overwrite ? "INIT" : "NOINIT")}, STATS = 10;";

            try
            {
                await using var conn = new SqlConnection(_connectionString);
                await conn.OpenAsync();
                await using var cmd = new SqlCommand(sql, conn);
                cmd.CommandTimeout = 0;
                cmd.Parameters.Add(new SqlParameter("@path", SqlDbType.NVarChar, 500) { Value = fullPath });
                await cmd.ExecuteNonQueryAsync();
                _logger.LogInformation("Database backup written to {Path}", fullPath);
                return (true, "پشتیبان با موفقیت گرفته شد: " + fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "BACKUP DATABASE failed");
                return (false, "پشتیبان‌گیری ناموفق بود. SQL Server باید به این پوشه دسترسی نوشتن داشته باشد. " + ex.Message);
            }
        }

        private string GetFolderPath()
        {
            var path = _config["Backup:FolderPath"];
            return string.IsNullOrWhiteSpace(path) ? @"D:\CarShowroomBackups" : path.Trim();
        }

        private string GetDatabaseName()
        {
            var builder = new SqlConnectionStringBuilder(_connectionString);
            return string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "CarShowroomDB1" : builder.InitialCatalog;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
            return $"{bytes / (1024.0 * 1024.0):0.#} MB";
        }

        /// <summary>
        /// Persists a simple Backup:* key into appsettings.json so daily settings survive restart.
        /// </summary>
        private void WriteAppSetting(string key, string value)
        {
            var path = Path.Combine(_env.ContentRootPath, "appsettings.json");
            var json = File.ReadAllText(path);
            var root = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
            if (!root.ContainsKey("Backup") || root["Backup"] is not System.Text.Json.Nodes.JsonObject backup)
            {
                backup = new System.Text.Json.Nodes.JsonObject();
                root["Backup"] = backup;
            }

            var leaf = key.Contains(':') ? key.Split(':')[1] : key;
            backup[leaf] = value;
            File.WriteAllText(path, root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
