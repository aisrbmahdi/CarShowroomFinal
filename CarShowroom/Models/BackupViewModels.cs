namespace CarShowroom.Models
{
    /// <summary>
    /// Admin backup page: folder, daily schedule, and existing .bak files.
    /// </summary>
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

    /// <summary>One SQL Server backup file listed on the admin page.</summary>
    public class BackupFileItem
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
        public string SizeDisplay { get; set; } = string.Empty;
    }
}
