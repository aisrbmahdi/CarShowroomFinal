using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
    /// <summary>Short-lived cache for COUNT(*) on list screens.</summary>
    public interface IListCountCache
    {
        Task<int> GetOrCreateAsync(string key, Func<Task<int>> factory, int seconds = 45);
        bool TryGet(string key, out int count);
        (int? Precomputed, Task<int>? CountTask) ResolveForSeek(
            string key,
            Func<Task<int>> factory,
            string? after,
            string? before,
            int seconds = 45);
        void InvalidatePrefix(string prefix);
        void Invalidate(string key);
    }

    /// <summary>
    /// Short-lived cache for expensive COUNT(*) on large list screens.
    /// Tracks keys so <see cref="InvalidatePrefix"/> can clear search/report variants.
    /// </summary>
    public class ListCountCache : IListCountCache
    {
        private readonly IMemoryCache _cache;
        private static readonly ConcurrentDictionary<string, byte> KnownKeys = new(StringComparer.Ordinal);

        public ListCountCache(IMemoryCache cache)
        {
            _cache = cache;
        }

        public async Task<int> GetOrCreateAsync(string key, Func<Task<int>> factory, int seconds = 45)
        {
            KnownKeys.TryAdd(key, 0);
            return await _cache.GetOrCreateAsync(key, async entry =>
            {
                // Callers may pass 45; on huge DBs stretch TTL without changing COUNT semantics.
                var ttl = seconds;
                if (_cache.TryGetValue("scale:approx-cars", out long approx) && approx >= PerformanceDefaults.LargeDbCarThreshold)
                    ttl = Math.Max(seconds, PerformanceDefaults.ListCountCacheSeconds(approx));
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(ttl);
                return await factory();
            });
        }

        public bool TryGet(string key, out int count)
        {
            if (_cache.TryGetValue(key, out int cached))
            {
                count = cached;
                return true;
            }

            count = 0;
            return false;
        }

        /// <summary>
        /// Page 1 / jumps: warm COUNT via cache. Next/prev with cursors: use cache only —
        /// never block seek navigation on a cold COUNT(*) scan.
        /// </summary>
        public (int? Precomputed, Task<int>? CountTask) ResolveForSeek(
            string key,
            Func<Task<int>> factory,
            string? after,
            string? before,
            int seconds = 45)
        {
            if (TryGet(key, out var cached))
                return (cached, null);

            var hasCursor = !string.IsNullOrEmpty(after) || !string.IsNullOrEmpty(before);
            if (hasCursor)
                return (null, null);

            return (null, GetOrCreateAsync(key, factory, seconds));
        }

        public void Invalidate(string key)
        {
            _cache.Remove(key);
            KnownKeys.TryRemove(key, out _);
        }

        public void InvalidatePrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return;

            // Exact key (e.g. count:customers:all)
            _cache.Remove(prefix);
            KnownKeys.TryRemove(prefix, out _);

            // Prefixed variants (e.g. count:cars:search:abc)
            foreach (var key in KnownKeys.Keys)
            {
                if (!key.StartsWith(prefix, StringComparison.Ordinal))
                    continue;
                _cache.Remove(key);
                KnownKeys.TryRemove(key, out _);
            }
        }
    }

    public static class ListCountKeys
    {
        public const string CustomersAll = "count:customers:all";
        public const string DocumentsAll = "count:documents:all";
        public const string NotesAll = "count:notes:all";
        public const string NotesToday = "count:notes:today";
        public const string NotesFuture = "count:notes:future";
        public const string NotesPast = "count:notes:past";
        public const string CarsParked = "count:cars:parked";
        public const string CarsAll = "count:cars:all";
        public const string CarsSoldReport = "count:cars:sold-report";
        public const string CarsSearchPrefix = "count:cars:search:";
        public const string CustomersSearchPrefix = "count:customers:search:";
        public const string DocumentsSearchPrefix = "count:documents:search:";
        public const string ReportsSalesPrefix = "count:reports:sales:";
        public const string ReportsCarsPrefix = "count:reports:cars:";
        public const string ReportsCustomersPrefix = "count:reports:customers:";
        public const string ReportsSoldPrefix = "count:reports:sold:";
        public const string DrilldownPrefix = "count:drilldown:";
    }
}
