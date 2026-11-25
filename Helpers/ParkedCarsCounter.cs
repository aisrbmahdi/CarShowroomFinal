using System.Threading;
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
            if (_cache.TryGetValue(CacheKey, out int cached))
                return cached;

            // Prefer dashboard-warmed list count when present (same number).
            if (_cache.TryGetValue(ListCountKeys.CarsParked, out int parkedFromDash))
            {
                var approxHit = await DbScaleHints.GetApproxCarCountAsync(_context, _cache);
                _cache.Set(CacheKey, parkedFromDash,
                    TimeSpan.FromSeconds(PerformanceDefaults.ParkedCacheSeconds(approxHit)));
                return parkedFromDash;
            }

            return await _cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                var approx = await DbScaleHints.GetApproxCarCountAsync(_context, _cache);
                entry.AbsoluteExpirationRelativeToNow =
                    TimeSpan.FromSeconds(PerformanceDefaults.ParkedCacheSeconds(approx));

                // Mega-DB cold start: don't block Cars/Index on a full parked COUNT while
                // the buffer pool is empty — refine when dashboard warm fills CarsParked.
                if (approx >= PerformanceDefaults.HugeDbCarThreshold)
                {
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                        return await _context.Cars
                            .AsNoTracking()
                            .CountAsync(c => c.CarPositionId == 1, cts.Token);
                    }
                    catch
                    {
                        return 0;
                    }
                }

                return await _context.Cars
                    .AsNoTracking()
                    .CountAsync(c => c.CarPositionId == 1);
            });
        }

        public void Invalidate() => _cache.Remove(CacheKey);
    }
}
