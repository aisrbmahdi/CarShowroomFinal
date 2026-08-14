using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
    /// <summary>Short-lived cache for COUNT(*) on list screens.</summary>
    public interface IListCountCache
    {
        Task<int> GetOrCreateAsync(string key, Func<Task<int>> factory, int seconds = 45);
        void InvalidatePrefix(string prefix);
    }

    /// <summary>
    /// Short-lived cache for expensive COUNT(*) on large list screens.
    /// </summary>
    public class ListCountCache : IListCountCache
    {
        private readonly IMemoryCache _cache;

        public ListCountCache(IMemoryCache cache)
        {
            _cache = cache;
        }

        public async Task<int> GetOrCreateAsync(string key, Func<Task<int>> factory, int seconds = 45)
        {
            return await _cache.GetOrCreateAsync(key, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(seconds);
                return await factory();
            });
        }

        public void InvalidatePrefix(string prefix)
        {
            // IMemoryCache has no key enumeration; callers invalidate known keys.
            _cache.Remove(prefix);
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
    }
}
