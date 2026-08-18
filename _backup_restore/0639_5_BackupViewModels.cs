PATH: D:\14050421\CarShowroomFinal\CarShowroom\Models\BackupViewModels.cs

namespace CarShowroom.Models
{
    public class BackupPageViewModel
    {
        public string FolderPath { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public List<BackupFileItem> Files { get; set; } = new();
        public string? StatusMessage { get; set; }
        public bool StatusOk { get; set; }

        public bool AutoDailyEnabled { get; set; }
        public string DailyTime { get; set; } = "23:00";
        public string DailyFileName { get; set; } = string.Empty;
        public string? LastDailyBackupAt { get; set; }
        public string? LastDailyBackupMessage { get; set; }
        public bool LastDailyBackupOk { get; set; }
    }

    public class BackupFileItem
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
        public string SizeDisplay { get; set; } = string.Empty;
        public bool IsDaily { get; set; }
    }

    public class BackupSettingsDto
    {
        public string FolderPath { get; set; } = @"D:\CarShowroomBackups";
        public bool AutoDailyEnabled { get; set; } = true;
        /// <summary>Local time HH:mm</summary>
        public string DailyTime { get; set; } = "23:00";
        public string? LastDailyRunDate { get; set; }
        public string? LastDailyBackupAt { get; set; }
        public string? LastDailyBackupMessage { get; set; }
        public bool LastDailyBackupOk { get; set; }
    }
}
