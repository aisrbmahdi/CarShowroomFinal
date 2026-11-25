using Microsoft.Data.SqlClient;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Caps SQL Server buffer-pool memory on small developer PCs so the OS,
    /// browser, and IDE are not starved (default SQL max memory is unlimited).
    /// </summary>
    public static class SqlServerHostTuning
    {
        /// <summary>Target max server memory on machines with ≤16 GB RAM.</summary>
        public const int LowRamMaxMb = 2048;

        public static async Task ApplyAsync(string? connectionString, ILogger? logger = null)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                return;

            try
            {
                var totalMb = GetTotalPhysicalMemoryMb();
                if (totalMb <= 0 || totalMb > 16_384)
                    return;

                await using var conn = new SqlConnection(connectionString);
                await conn.OpenAsync();

                await using (var read = conn.CreateCommand())
                {
                    read.CommandText = "SELECT CAST(value_in_use AS bigint) FROM sys.configurations WHERE name = N'max server memory (MB)';";
                    read.CommandTimeout = 15;
                    var current = Convert.ToInt64(await read.ExecuteScalarAsync() ?? 0L);
                    if (current > 0 && current <= LowRamMaxMb)
                        return;
                }

                await using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandTimeout = 30;
                    cmd.CommandText = @"
EXEC sp_configure N'show advanced options', 1;
RECONFIGURE;
EXEC sp_configure N'max server memory (MB)', @mb;
RECONFIGURE;";
                    cmd.Parameters.AddWithValue("@mb", LowRamMaxMb);
                    await cmd.ExecuteNonQueryAsync();
                }

                logger?.LogInformation(
                    "SQL Server max memory capped to {Mb} MB (host RAM ≈ {HostMb} MB).",
                    LowRamMaxMb, totalMb);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not tune SQL Server max memory (needs ALTER SETTINGS).");
            }
        }

        private static long GetTotalPhysicalMemoryMb()
        {
            try
            {
                return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024);
            }
            catch
            {
                return 0;
            }
        }
    }
}
