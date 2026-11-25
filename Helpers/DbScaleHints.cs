using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Cheap approximate row counts from partition metadata (for cache TTL / mega-DB list totals).
    /// Avoids blocking list pages on exact COUNT(*) across multi-million tables.
    /// </summary>
    public static class DbScaleHints
    {
        private const string ApproxCarsKey = "scale:approx-cars";

        public static async Task<long> GetApproxCarCountAsync(
            DbContext db,
            IMemoryCache? cache = null,
            CancellationToken ct = default)
            => await GetApproxTableCountAsync(db, "Cars", cache, ApproxCarsKey, ct);

        public static async Task<long> GetApproxTableCountAsync(
            DbContext db,
            string tableName,
            IMemoryCache? cache = null,
            string? cacheKey = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return 0;

            // Only allow known tables — never interpolate arbitrary identifiers into SQL.
            var safeName = tableName switch
            {
                "Cars" => "Cars",
                "Customers" => "Customers",
                "Documents" => "Documents",
                "Notes" => "Notes",
                _ => null
            };
            if (safeName == null)
                return 0;

            var key = cacheKey ?? ("scale:approx:" + safeName.ToLowerInvariant());
            if (cache != null && cache.TryGetValue(key, out long cached))
                return cached;

            long n = 0;
            try
            {
                var conn = db.Database.GetDbConnection();
                if (conn.State != System.Data.ConnectionState.Open)
                    await db.Database.OpenConnectionAsync(ct);

                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $@"
SELECT SUM(p.rows)
FROM sys.partitions p
INNER JOIN sys.tables t ON p.object_id = t.object_id
WHERE t.name = N'{safeName}' AND p.index_id IN (0, 1);";
                cmd.CommandTimeout = 15;
                var result = await cmd.ExecuteScalarAsync(ct);
                if (result != null && result != DBNull.Value)
                    n = Convert.ToInt64(result);
            }
            catch
            {
                n = 0;
            }

            cache?.Set(key, n, TimeSpan.FromMinutes(10));
            if (safeName == "Cars")
                cache?.Set(ApproxCarsKey, n, TimeSpan.FromMinutes(10));
            return n;
        }

        public static void InvalidateApprox(IMemoryCache cache)
        {
            cache.Remove(ApproxCarsKey);
            cache.Remove("scale:approx:cars");
            cache.Remove("scale:approx:customers");
            cache.Remove("scale:approx:documents");
            cache.Remove("scale:approx:notes");
        }
    }
}
