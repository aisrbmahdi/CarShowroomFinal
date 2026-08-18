using System.Collections.Generic;

namespace CarShowroom.Models
{
    /// <summary>One Iranian radio/TV channel with optional stream URLs.</summary>
    public class IranMediaChannel
    {
        public const string TelewebionWebBase = "https://telewebion.ir";

        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string? Note { get; set; }
        public string WebUrl => $"{TelewebionWebBase}/live/{Slug}";
        public List<string> StreamUrls { get; set; } = new();
    }

    public class IranMediaGroup
    {
        public string Title { get; set; } = string.Empty;
        public string Icon { get; set; } = "bi-circle";
        public List<IranMediaChannel> Channels { get; set; } = new();
    }

    public class EntertainmentMediaViewModel
    {
        public string PageTitle { get; set; } = string.Empty;
        public string PageIcon { get; set; } = "bi-broadcast";
        public bool IsVideo { get; set; }
        public List<IranMediaGroup> Groups { get; set; } = new();
    }
}
