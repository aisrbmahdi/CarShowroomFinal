using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Cheap approximate row counts from partition metadata (for cache TTL only).
    /// Displayed business totals still use exact COUNT(*) when refreshed.
    /// </summary>
    public static class DbScaleHints
    {
        private const string ApproxCarsKey = "scale:approx-cars";

        public static async Task<long> GetApproxCarCountAsync(
            DbContext db,
            IMemoryCache? cache = null,
            CancellationToken ct = default)
        {
            if (cache != null && cache.TryGetValue(ApproxCarsKey, out long cached))
                return cached;

            long n = 0;
            try
            {
                var conn = db.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open)
                    await db.Database.OpenConnectionAsync(ct);

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
SELECT SUM(p.rows)
FROM sys.partitions p
INNER JOIN sys.tables t ON p.object_id = t.object_id
WHERE t.name = N'Cars' AND p.index_id IN (0, 1);";
                cmd.CommandTimeout = 30;
                var result = await cmd.ExecuteScalarAsync(ct);
                if (result != null && result != DBNull.Value)
                    n = Convert.ToInt64(result);
            }
            catch
            {
                n = 0;
            }

            cache?.Set(ApproxCarsKey, n, TimeSpan.FromMinutes(10));
            return n;
        }

        public static void InvalidateApprox(IMemoryCache cache)
            => cache.Remove(ApproxCarsKey);
    }
}
