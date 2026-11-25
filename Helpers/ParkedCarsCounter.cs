using CarShowroom.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
    /// <summary>Cached count of cars with CarPositionId = 1 (پارکینگ).</summary>
    public interface IParkedCarsCounter
    {
        Task<int> GetCountAsync();
        void Invalidate();
    }

    public class ParkedCarsCounter : IParkedCarsCounter
    {
        private const string CacheKey = "perf:parked-cars-count";
        private readonly ApplicationDbContext _context;
        private readonly IMemoryCache _cache;

        public ParkedCarsCounter(ApplicationDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<int> GetCountAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                var approx = await DbScaleHints.GetApproxCarCountAsync(_context, _cache);
                entry.AbsoluteExpirationRelativeToNow =
                    TimeSpan.FromSeconds(PerformanceDefaults.ParkedCacheSeconds(approx));
                return await _context.Cars
                    .AsNoTracking()
                    .CountAsync(c => c.CarPositionId == 1);
            });
        }

        public void Invalidate() => _cache.Remove(CacheKey);
    }
}
