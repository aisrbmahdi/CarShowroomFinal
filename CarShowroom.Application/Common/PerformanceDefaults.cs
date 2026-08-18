using System.Text.RegularExpressions;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Shared performance constants and search helpers for large datasets.
    /// </summary>
    public static class PerformanceDefaults
    {
        public const int ExcelExportMaxRows = 50_000;
        public const int QuickSearchTake = 30;
        public const int SuggestionCacheMinutes = 15;
        public const int ParkedCountCacheSeconds = 90;
        public const int DueNotesBatch = 30;
    }

    public static class SearchPatterns
    {
        private static readonly Regex DigitsOnly = new(@"^\d+$", RegexOptions.Compiled);

        public static string Normalize(string? term) => (term ?? string.Empty).Trim();

        public static bool LooksLikeNationalCode(string term)
            => DigitsOnly.IsMatch(term) && term.Length >= 8;

        public static bool LooksLikeChassis(string term)
            => term.Length >= 4 && !term.Contains(' ');

        public static bool LooksLikePhone(string term)
            => DigitsOnly.IsMatch(term) && term.Length >= 7;
    }
}
