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
    }

    public class BackupFileItem
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
        public string SizeDisplay { get; set; } = string.Empty;
    }

    public class BackupSettingsDto
    {
        public string FolderPath { get; set; } = @"D:\CarShowroomBackups";
    }
}
