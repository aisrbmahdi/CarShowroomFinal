using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CarShowroom.Models;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>Loads proverbs/culture JSON from App_Data/entertainment.</summary>
    public static class EntertainmentCultureLibrary
    {
        private static string? _contentRoot;
        private static CultureBundle? _cache;

        public static void Initialize(string contentRoot) => _contentRoot = contentRoot;

        public static IReadOnlyList<EntertainmentProverbItem> Proverbs => Load().Proverbs;
        public static IReadOnlyList<EntertainmentPoemItem> Poems => Load().Poems;
        public static IReadOnlyList<EntertainmentRiddleItem> Riddles => Load().Riddles;
        public static IReadOnlyList<EntertainmentStoryItem> Stories => Load().Stories;

        private static CultureBundle Load()
        {
            if (_cache != null) return _cache;

            var root = _contentRoot ?? Directory.GetCurrentDirectory();
            var path = Path.Combine(root, "App_Data", "entertainment", "culture.json");
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                _cache = JsonSerializer.Deserialize<CultureBundle>(json, JsonOptions) ?? EntertainmentCultureDefaults.Bundle;
            }
            else
                _cache = EntertainmentCultureDefaults.Bundle;

            return _cache;
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };
    }

    internal sealed class CultureBundle
    {
        public List<EntertainmentProverbItem> Proverbs { get; set; } = new();
        public List<EntertainmentPoemItem> Poems { get; set; } = new();
        public List<EntertainmentRiddleItem> Riddles { get; set; } = new();
        public List<EntertainmentStoryItem> Stories { get; set; } = new();
    }
}
