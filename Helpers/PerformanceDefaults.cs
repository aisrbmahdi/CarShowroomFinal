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
        /// <summary>Max parallel SQL contexts for dashboard cold builds (keep low on 12GB hosts).</summary>
        public const int DashboardMaxParallelQueries = 2;
        /// <summary>Cache dashboard longer on ~10M+ inventories so login/home stay hot.</summary>
        public const int MegaDbCarThreshold = 5_000_000;
        /// <summary>Cars shown per customer on the customers list page (preview only; badge uses exact count).</summary>
        public const int CustomerListCarsCap = 2;
        /// <summary>Browser reminder polling interval (ms).</summary>
        public const int DueNotesPollMs = 90_000;

        /// <summary>Above this car count, list COUNT cache lives longer (same numbers, fewer full scans).</summary>
        public const int LargeDbCarThreshold = 100_000;
        public const int HugeDbCarThreshold = 1_000_000;

        public static int ListCountCacheSeconds(long approxCars)
            => approxCars >= MegaDbCarThreshold ? 600
                : approxCars >= HugeDbCarThreshold ? 300
                : approxCars >= LargeDbCarThreshold ? 120
                : 45;

        public static int ParkedCacheSeconds(long approxCars)
            => approxCars >= MegaDbCarThreshold ? 600
                : approxCars >= HugeDbCarThreshold ? 300
                : approxCars >= LargeDbCarThreshold ? 180
                : ParkedCountCacheSeconds;

        public static TimeSpan DashboardCacheDuration(long approxCars)
            => approxCars >= MegaDbCarThreshold ? TimeSpan.FromMinutes(60)
                : approxCars >= HugeDbCarThreshold ? TimeSpan.FromMinutes(30)
                : approxCars >= LargeDbCarThreshold ? TimeSpan.FromMinutes(15)
                : TimeSpan.FromMinutes(5);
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
