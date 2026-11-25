using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
    /// <summary>Cached home-dashboard totals, month comparisons, and alerts.</summary>
    public interface IDashboardStatsService
    {
        Task<DashboardViewModel> GetAsync(bool forceRefresh = false);
        bool TryGetCached(out DashboardViewModel? model);
        void Invalidate();
    }

    public class DashboardStatsService : IDashboardStatsService
    {
        private const string CacheKey = "perf:dashboard-stats";
        private const int LongParkedDays = 45;
        private const int SoldWithoutDocDays = 90;
        private static readonly SemaphoreSlim BuildLock = new(1, 1);
        private static readonly string[] PersianMonths =
        {
            "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
        };

        private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
        private readonly IMemoryCache _cache;

        public DashboardStatsService(
            IDbContextFactory<ApplicationDbContext> dbFactory,
            IMemoryCache cache)
        {
            _dbFactory = dbFactory;
            _cache = cache;
        }

        public void Invalidate() => _cache.Remove(CacheKey);

        public bool TryGetCached(out DashboardViewModel? model)
            => _cache.TryGetValue(CacheKey, out model) && model != null;

        public async Task<DashboardViewModel> GetAsync(bool forceRefresh = false)
        {
            if (!forceRefresh && TryGetCached(out var cached) && cached != null)
                return cached;

            await BuildLock.WaitAsync();
            try
            {
                if (!forceRefresh && TryGetCached(out cached) && cached != null)
                    return cached;

                var model = await BuildAsync();
                var cacheFor = PerformanceDefaults.DashboardCacheDuration(model.TotalCars);
                var warmSeconds = PerformanceDefaults.ListCountCacheSeconds(model.TotalCars);
                _cache.Set(CacheKey, model, cacheFor);
                DbScaleHints.InvalidateApprox(_cache);
                _cache.Set("scale:approx-cars", (long)model.TotalCars, TimeSpan.FromMinutes(10));

                // Keep list-count keys warm for other pages (exact values from this build)
                var warm = TimeSpan.FromSeconds(warmSeconds);
                _cache.Set(ListCountKeys.CarsAll, model.TotalCars, warm);
                _cache.Set(ListCountKeys.CarsSoldReport, model.SoldCars, warm);
                _cache.Set(ListCountKeys.CustomersAll, model.TotalCustomers, warm);
                _cache.Set("count:customers:sellers", model.SellerCustomers, warm);
                _cache.Set("count:customers:buyers", model.BuyerCustomers, warm);
                _cache.Set(ListCountKeys.DocumentsAll, model.TotalDocuments, warm);
                _cache.Set(ListCountKeys.NotesToday, model.TodayNotesCount, warm);
                _cache.Set(ListCountKeys.CarsParked, model.ParkedCars, warm);
                _cache.Set("perf:parked-cars-count", model.ParkedCars, warm);

                return model;
            }
            finally
            {
                BuildLock.Release();
            }
        }

        private async Task<DashboardViewModel> BuildAsync()
        {
            var pc = new PersianCalendar();
            var now = DateTime.Now;
            var (thisStart, thisEnd) = GetPersianMonthBounds(pc, now, 0);
            var (lastStart, lastEnd) = GetPersianMonthBounds(pc, now, 1);
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var longParkedBefore = today.AddDays(-LongParkedDays);
            var soldDocSince = today.AddDays(-SoldWithoutDocDays);

            var monthBounds = new (DateTime Start, DateTime End, string Label)[6];
            for (var ago = 5; ago >= 0; ago--)
            {
                var (start, end) = GetPersianMonthBounds(pc, now, ago);
                monthBounds[5 - ago] = (start, end, MonthLabel(pc, start));
            }

            // On mega inventories prefer indexed COUNT/range seeks over one full-table CASE scan
            // (full scans pull ~30M rows into the buffer pool and thrash a 12GB host).
            var approxCars = await GetApproxRowsAsync("Cars");
            var useLean = approxCars >= PerformanceDefaults.HugeDbCarThreshold;

            CarAgg cars;
            CustAgg cust;
            DocsAgg docs;
            NotesAgg notes;

            if (useLean)
            {
                // Sequential to protect buffer pool / CPU on small developer machines.
                cars = await AggregateCarsLeanAsync(thisStart, thisEnd, lastStart, lastEnd, longParkedBefore, monthBounds);
                cust = await AggregateCustomersLeanAsync(thisStart, thisEnd, lastStart, lastEnd);
                docs = await AggregateDocumentsLeanAsync(thisStart, thisEnd, lastStart, lastEnd, monthBounds);
                notes = await AggregateNotesLeanAsync(today, tomorrow, now);
            }
            else
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var carsTask = AggregateCarsAsync(db, thisStart, thisEnd, lastStart, lastEnd, longParkedBefore, monthBounds);
                await using var dbCust = await _dbFactory.CreateDbContextAsync();
                var custTask = AggregateCustomersAsync(dbCust, thisStart, thisEnd, lastStart, lastEnd);
                await using var dbDocs = await _dbFactory.CreateDbContextAsync();
                var docsTask = AggregateDocumentsAsync(dbDocs, thisStart, thisEnd, lastStart, lastEnd, monthBounds);
                await using var dbNotes = await _dbFactory.CreateDbContextAsync();
                var notesTask = AggregateNotesAsync(dbNotes, today, tomorrow, now);

                await Task.WhenAll(carsTask, custTask, docsTask, notesTask);
                cars = carsTask.Result;
                cust = custTask.Result;
                docs = docsTask.Result;
                notes = notesTask.Result;
            }

            // Anti-join over millions of sold rows is too heavy for low-RAM hosts; skip on mega DBs.
            var soldWithoutDoc = useLean ? 0 : await CountSoldWithoutDocumentAsync(soldDocSince);

            var model = new DashboardViewModel
            {
                GeneratedAt = now,
                ThisMonthLabel = MonthLabel(pc, thisStart),
                LastMonthLabel = MonthLabel(pc, lastStart),
                TotalCars = cars.TotalCars,
                ParkedCars = cars.ParkedCars,
                SoldCars = cars.SoldCars,
                TotalCustomers = cust.TotalCustomers,
                SellerCustomers = cust.SellerCustomers,
                BuyerCustomers = cust.BuyerCustomers,
                TotalDocuments = docs.TotalDocuments,
                TodayNotesCount = notes.TodayNotes,
                CarsEnteredThisMonth = cars.EnteredThisMonth,
                CarsSoldThisMonth = cars.SoldThisMonth,
                DocumentsThisMonth = docs.DocsThisMonth,
                CustomersThisMonth = cust.CustomersThisMonth,
                CarsEnteredLastMonth = cars.EnteredLastMonth,
                CarsSoldLastMonth = cars.SoldLastMonth,
                DocumentsLastMonth = docs.DocsLastMonth,
                CustomersLastMonth = cust.CustomersLastMonth,
                OverdueNotesCount = notes.OverdueNotes,
                LongParkedCarsCount = cars.LongParked,
                SoldWithoutDocumentCount = soldWithoutDoc,
                MonthlyEntries = monthBounds.Select((m, i) => new DashboardMonthPoint
                {
                    Label = m.Label,
                    Count = cars.EntryMonths[i]
                }).ToList(),
                MonthlySold = monthBounds.Select((m, i) => new DashboardMonthPoint
                {
                    Label = m.Label,
                    Count = cars.SoldMonths[i]
                }).ToList(),
                MonthlyDocuments = monthBounds.Select((m, i) => new DashboardMonthPoint
                {
                    Label = m.Label,
                    Count = docs.DocMonths[i]
                }).ToList()
            };

            model.Alerts = BuildAlerts(model);
            model.RecentActivity = await BuildRecentActivityAsync();
            return model;
        }

        private async Task<long> GetApproxRowsAsync(string tableName)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open)
                await db.Database.OpenConnectionAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 30;
            cmd.CommandText = @"
SELECT ISNULL(SUM(p.rows), 0)
FROM sys.partitions p
INNER JOIN sys.tables t ON p.object_id = t.object_id
WHERE t.name = @name AND p.index_id IN (0, 1);";
            var p = cmd.CreateParameter();
            p.ParameterName = "@name";
            p.Value = tableName;
            cmd.Parameters.Add(p);
            var result = await cmd.ExecuteScalarAsync();
            return result == null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
        }

        private async Task<int> CountIntAsync(string sql, params SqlParameter[] parameters)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var row = await db.Database.SqlQueryRaw<IntCountRow>(sql, parameters).FirstAsync();
            return row.Value;
        }

        /// <summary>
        /// Mega-DB path: totals from partition metadata + narrow indexed COUNTs (no full Cars scan).
        /// </summary>
        private async Task<CarAgg> AggregateCarsLeanAsync(
            DateTime thisStart,
            DateTime thisEnd,
            DateTime lastStart,
            DateTime lastEnd,
            DateTime longParkedBefore,
            (DateTime Start, DateTime End, string Label)[] months)
        {
            var total = (int)Math.Min(int.MaxValue, await GetApproxRowsAsync("Cars"));
            var parked = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE CarPositionId = 1");
            var sold = Math.Max(0, total - parked);

            var enteredThis = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE EntryDate >= @s AND EntryDate < @e",
                new SqlParameter("@s", thisStart), new SqlParameter("@e", thisEnd));
            var enteredLast = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE EntryDate >= @s AND EntryDate < @e",
                new SqlParameter("@s", lastStart), new SqlParameter("@e", lastEnd));
            var soldThis = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE SoldAt IS NOT NULL AND SoldAt >= @s AND SoldAt < @e",
                new SqlParameter("@s", thisStart), new SqlParameter("@e", thisEnd));
            var soldLast = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE SoldAt IS NOT NULL AND SoldAt >= @s AND SoldAt < @e",
                new SqlParameter("@s", lastStart), new SqlParameter("@e", lastEnd));
            var longParked = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE CarPositionId = 1 AND EntryDate IS NOT NULL AND EntryDate < @d",
                new SqlParameter("@d", longParkedBefore));

            var entryMonths = new int[6];
            var soldMonths = new int[6];
            for (var i = 0; i < 6; i++)
            {
                entryMonths[i] = await CountIntAsync(
                    "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE EntryDate >= @s AND EntryDate < @e",
                    new SqlParameter("@s", months[i].Start), new SqlParameter("@e", months[i].End));
                soldMonths[i] = await CountIntAsync(
                    "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Cars WHERE SoldAt IS NOT NULL AND SoldAt >= @s AND SoldAt < @e",
                    new SqlParameter("@s", months[i].Start), new SqlParameter("@e", months[i].End));
            }

            return new CarAgg
            {
                TotalCars = total,
                ParkedCars = parked,
                SoldCars = sold,
                EnteredThisMonth = enteredThis,
                SoldThisMonth = soldThis,
                EnteredLastMonth = enteredLast,
                SoldLastMonth = soldLast,
                LongParked = longParked,
                EntryMonths = entryMonths,
                SoldMonths = soldMonths
            };
        }

        private async Task<CustAgg> AggregateCustomersLeanAsync(
            DateTime thisStart, DateTime thisEnd, DateTime lastStart, DateTime lastEnd)
        {
            var total = (int)Math.Min(int.MaxValue, await GetApproxRowsAsync("Customers"));
            var sellers = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Customers WHERE [Type] = 1");
            var buyers = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Customers WHERE [Type] = 2");
            var thisMonth = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Customers WHERE CreateAt >= @s AND CreateAt < @e",
                new SqlParameter("@s", thisStart), new SqlParameter("@e", thisEnd));
            var lastMonth = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Customers WHERE CreateAt >= @s AND CreateAt < @e",
                new SqlParameter("@s", lastStart), new SqlParameter("@e", lastEnd));

            return new CustAgg
            {
                TotalCustomers = total,
                SellerCustomers = sellers,
                BuyerCustomers = buyers,
                CustomersThisMonth = thisMonth,
                CustomersLastMonth = lastMonth
            };
        }

        private async Task<DocsAgg> AggregateDocumentsLeanAsync(
            DateTime thisStart, DateTime thisEnd, DateTime lastStart, DateTime lastEnd,
            (DateTime Start, DateTime End, string Label)[] months)
        {
            var total = (int)Math.Min(int.MaxValue, await GetApproxRowsAsync("Documents"));
            var thisMonth = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Documents WHERE CreateAt >= @s AND CreateAt < @e",
                new SqlParameter("@s", thisStart), new SqlParameter("@e", thisEnd));
            var lastMonth = await CountIntAsync(
                "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Documents WHERE CreateAt >= @s AND CreateAt < @e",
                new SqlParameter("@s", lastStart), new SqlParameter("@e", lastEnd));

            var docMonths = new int[6];
            for (var i = 0; i < 6; i++)
            {
                docMonths[i] = await CountIntAsync(
                    "SELECT CAST(COUNT_BIG(*) AS int) AS [Value] FROM Documents WHERE CreateAt >= @s AND CreateAt < @e",
                    new SqlParameter("@s", months[i].Start), new SqlParameter("@e", months[i].End));
            }

            return new DocsAgg
            {
                TotalDocuments = total,
                DocsThisMonth = thisMonth,
                DocsLastMonth = lastMonth,
                DocMonths = docMonths
            };
        }

        private async Task<NotesAgg> AggregateNotesLeanAsync(DateTime today, DateTime tomorrow, DateTime now)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            return await AggregateNotesAsync(db, today, tomorrow, now);
        }

        private static async Task<CarAgg> AggregateCarsAsync(
            ApplicationDbContext db,
            DateTime thisStart,
            DateTime thisEnd,
            DateTime lastStart,
            DateTime lastEnd,
            DateTime longParkedBefore,
            (DateTime Start, DateTime End, string Label)[] months)
        {
            // One clustered/index scan of Cars covers KPI + month compare + 6-month charts.
            var sql = @"
SELECT
  CAST(COUNT_BIG(*) AS int) AS TotalCars,
  CAST(ISNULL(SUM(CASE WHEN CarPositionId = 1 THEN 1 ELSE 0 END), 0) AS int) AS ParkedCars,
  CAST(ISNULL(SUM(CASE WHEN CarPositionId = 2 THEN 1 ELSE 0 END), 0) AS int) AS SoldCars,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @thisStart AND EntryDate < @thisEnd THEN 1 ELSE 0 END), 0) AS int) AS EnteredThisMonth,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @thisStart AND SoldAt < @thisEnd THEN 1 ELSE 0 END), 0) AS int) AS SoldThisMonth,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @lastStart AND EntryDate < @lastEnd THEN 1 ELSE 0 END), 0) AS int) AS EnteredLastMonth,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @lastStart AND SoldAt < @lastEnd THEN 1 ELSE 0 END), 0) AS int) AS SoldLastMonth,
  CAST(ISNULL(SUM(CASE WHEN CarPositionId = 1 AND EntryDate IS NOT NULL AND EntryDate < @longParkedBefore THEN 1 ELSE 0 END), 0) AS int) AS LongParked,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @m0s AND EntryDate < @m0e THEN 1 ELSE 0 END), 0) AS int) AS EntryM0,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @m1s AND EntryDate < @m1e THEN 1 ELSE 0 END), 0) AS int) AS EntryM1,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @m2s AND EntryDate < @m2e THEN 1 ELSE 0 END), 0) AS int) AS EntryM2,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @m3s AND EntryDate < @m3e THEN 1 ELSE 0 END), 0) AS int) AS EntryM3,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @m4s AND EntryDate < @m4e THEN 1 ELSE 0 END), 0) AS int) AS EntryM4,
  CAST(ISNULL(SUM(CASE WHEN EntryDate IS NOT NULL AND EntryDate >= @m5s AND EntryDate < @m5e THEN 1 ELSE 0 END), 0) AS int) AS EntryM5,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @m0s AND SoldAt < @m0e THEN 1 ELSE 0 END), 0) AS int) AS SoldM0,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @m1s AND SoldAt < @m1e THEN 1 ELSE 0 END), 0) AS int) AS SoldM1,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @m2s AND SoldAt < @m2e THEN 1 ELSE 0 END), 0) AS int) AS SoldM2,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @m3s AND SoldAt < @m3e THEN 1 ELSE 0 END), 0) AS int) AS SoldM3,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @m4s AND SoldAt < @m4e THEN 1 ELSE 0 END), 0) AS int) AS SoldM4,
  CAST(ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL AND SoldAt >= @m5s AND SoldAt < @m5e THEN 1 ELSE 0 END), 0) AS int) AS SoldM5
FROM Cars";

            var p = new[]
            {
                new SqlParameter("@thisStart", thisStart),
                new SqlParameter("@thisEnd", thisEnd),
                new SqlParameter("@lastStart", lastStart),
                new SqlParameter("@lastEnd", lastEnd),
                new SqlParameter("@longParkedBefore", longParkedBefore),
                new SqlParameter("@m0s", months[0].Start),
                new SqlParameter("@m0e", months[0].End),
                new SqlParameter("@m1s", months[1].Start),
                new SqlParameter("@m1e", months[1].End),
                new SqlParameter("@m2s", months[2].Start),
                new SqlParameter("@m2e", months[2].End),
                new SqlParameter("@m3s", months[3].Start),
                new SqlParameter("@m3e", months[3].End),
                new SqlParameter("@m4s", months[4].Start),
                new SqlParameter("@m4e", months[4].End),
                new SqlParameter("@m5s", months[5].Start),
                new SqlParameter("@m5e", months[5].End),
            };

            var row = await db.Database.SqlQueryRaw<CarAggRow>(sql, p).FirstAsync();
            return new CarAgg
            {
                TotalCars = row.TotalCars,
                ParkedCars = row.ParkedCars,
                SoldCars = row.SoldCars,
                EnteredThisMonth = row.EnteredThisMonth,
                SoldThisMonth = row.SoldThisMonth,
                EnteredLastMonth = row.EnteredLastMonth,
                SoldLastMonth = row.SoldLastMonth,
                LongParked = row.LongParked,
                EntryMonths = new[] { row.EntryM0, row.EntryM1, row.EntryM2, row.EntryM3, row.EntryM4, row.EntryM5 },
                SoldMonths = new[] { row.SoldM0, row.SoldM1, row.SoldM2, row.SoldM3, row.SoldM4, row.SoldM5 }
            };
        }

        private static async Task<CustAgg> AggregateCustomersAsync(
            ApplicationDbContext db,
            DateTime thisStart,
            DateTime thisEnd,
            DateTime lastStart,
            DateTime lastEnd)
        {
            var sql = @"
SELECT
  CAST(COUNT_BIG(*) AS int) AS TotalCustomers,
  CAST(ISNULL(SUM(CASE WHEN [Type] = 1 THEN 1 ELSE 0 END), 0) AS int) AS SellerCustomers,
  CAST(ISNULL(SUM(CASE WHEN [Type] = 2 THEN 1 ELSE 0 END), 0) AS int) AS BuyerCustomers,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @thisStart AND CreateAt < @thisEnd THEN 1 ELSE 0 END), 0) AS int) AS CustomersThisMonth,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @lastStart AND CreateAt < @lastEnd THEN 1 ELSE 0 END), 0) AS int) AS CustomersLastMonth
FROM Customers";

            var row = await db.Database.SqlQueryRaw<CustAggRow>(sql,
                new SqlParameter("@thisStart", thisStart),
                new SqlParameter("@thisEnd", thisEnd),
                new SqlParameter("@lastStart", lastStart),
                new SqlParameter("@lastEnd", lastEnd)).FirstAsync();

            return new CustAgg
            {
                TotalCustomers = row.TotalCustomers,
                SellerCustomers = row.SellerCustomers,
                BuyerCustomers = row.BuyerCustomers,
                CustomersThisMonth = row.CustomersThisMonth,
                CustomersLastMonth = row.CustomersLastMonth
            };
        }

        private static async Task<DocsAgg> AggregateDocumentsAsync(
            ApplicationDbContext db,
            DateTime thisStart,
            DateTime thisEnd,
            DateTime lastStart,
            DateTime lastEnd,
            (DateTime Start, DateTime End, string Label)[] months)
        {
            var sql = @"
SELECT
  CAST(COUNT_BIG(*) AS int) AS TotalDocuments,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @thisStart AND CreateAt < @thisEnd THEN 1 ELSE 0 END), 0) AS int) AS DocsThisMonth,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @lastStart AND CreateAt < @lastEnd THEN 1 ELSE 0 END), 0) AS int) AS DocsLastMonth,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @m0s AND CreateAt < @m0e THEN 1 ELSE 0 END), 0) AS int) AS DocM0,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @m1s AND CreateAt < @m1e THEN 1 ELSE 0 END), 0) AS int) AS DocM1,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @m2s AND CreateAt < @m2e THEN 1 ELSE 0 END), 0) AS int) AS DocM2,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @m3s AND CreateAt < @m3e THEN 1 ELSE 0 END), 0) AS int) AS DocM3,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @m4s AND CreateAt < @m4e THEN 1 ELSE 0 END), 0) AS int) AS DocM4,
  CAST(ISNULL(SUM(CASE WHEN CreateAt IS NOT NULL AND CreateAt >= @m5s AND CreateAt < @m5e THEN 1 ELSE 0 END), 0) AS int) AS DocM5
FROM Documents";

            var row = await db.Database.SqlQueryRaw<DocsAggRow>(sql,
                new SqlParameter("@thisStart", thisStart),
                new SqlParameter("@thisEnd", thisEnd),
                new SqlParameter("@lastStart", lastStart),
                new SqlParameter("@lastEnd", lastEnd),
                new SqlParameter("@m0s", months[0].Start),
                new SqlParameter("@m0e", months[0].End),
                new SqlParameter("@m1s", months[1].Start),
                new SqlParameter("@m1e", months[1].End),
                new SqlParameter("@m2s", months[2].Start),
                new SqlParameter("@m2e", months[2].End),
                new SqlParameter("@m3s", months[3].Start),
                new SqlParameter("@m3e", months[3].End),
                new SqlParameter("@m4s", months[4].Start),
                new SqlParameter("@m4e", months[4].End),
                new SqlParameter("@m5s", months[5].Start),
                new SqlParameter("@m5e", months[5].End)).FirstAsync();

            return new DocsAgg
            {
                TotalDocuments = row.TotalDocuments,
                DocsThisMonth = row.DocsThisMonth,
                DocsLastMonth = row.DocsLastMonth,
                DocMonths = new[] { row.DocM0, row.DocM1, row.DocM2, row.DocM3, row.DocM4, row.DocM5 }
            };
        }

        private static async Task<NotesAgg> AggregateNotesAsync(
            ApplicationDbContext db,
            DateTime today,
            DateTime tomorrow,
            DateTime now)
        {
            var sql = @"
SELECT
  CAST(ISNULL(SUM(CASE WHEN DueDateTime >= @today AND DueDateTime < @tomorrow THEN 1 ELSE 0 END), 0) AS int) AS TodayNotes,
  CAST(ISNULL(SUM(CASE WHEN IsCompleted = 0 AND DueDateTime < @now THEN 1 ELSE 0 END), 0) AS int) AS OverdueNotes
FROM Notes";

            var row = await db.Database.SqlQueryRaw<NotesAggRow>(sql,
                new SqlParameter("@today", today),
                new SqlParameter("@tomorrow", tomorrow),
                new SqlParameter("@now", now)).FirstAsync();

            return new NotesAgg { TodayNotes = row.TodayNotes, OverdueNotes = row.OverdueNotes };
        }

        private async Task<int> CountSoldWithoutDocumentAsync(DateTime soldDocSince)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            // Restrict to recent sold rows first (index on SoldAt), then anti-join Documents by chassis.
            // No OPTION hint: SqlQuery wraps this as a subquery, and SQL Server rejects OPTION inside subqueries.
            return await db.Database.SqlQuery<int>($"""
                SELECT CAST(COUNT_BIG(*) AS int) AS [Value]
                FROM Cars c
                WHERE c.CarPositionId = 2
                  AND c.SoldAt IS NOT NULL
                  AND c.SoldAt >= {soldDocSince}
                  AND NOT EXISTS (
                      SELECT 1 FROM Documents d WHERE d.CarChassisNumber = c.ChassisNumber
                  )
                """).FirstAsync();
        }

        private static List<DashboardAlertItem> BuildAlerts(DashboardViewModel model)
        {
            var alerts = new List<DashboardAlertItem>();

            if (model.OverdueNotesCount > 0)
            {
                alerts.Add(new DashboardAlertItem
                {
                    Level = "danger",
                    Icon = "bi-journal-x",
                    Title = "یادداشت سررسید گذشته",
                    Detail = $"{model.OverdueNotesCount:N0} یادداشت نیاز به پیگیری دارد",
                    Count = model.OverdueNotesCount,
                    Url = "/Notes?past=true"
                });
            }

            if (model.LongParkedCarsCount > 0)
            {
                alerts.Add(new DashboardAlertItem
                {
                    Level = "warn",
                    Icon = "bi-hourglass-split",
                    Title = "خودروهای طولانی‌مدت در پارکینگ",
                    Detail = $"{model.LongParkedCarsCount:N0} خودرو بیش از {LongParkedDays} روز در پارکینگ است",
                    Count = model.LongParkedCarsCount,
                    Url = "/Home/Drilldown?type=longParked"
                });
            }

            if (model.SoldWithoutDocumentCount > 0)
            {
                alerts.Add(new DashboardAlertItem
                {
                    Level = "warn",
                    Icon = "bi-file-earmark-excel",
                    Title = "فروش بدون مدرک",
                    Detail = $"{model.SoldWithoutDocumentCount:N0} خروج ۹۰ روز اخیر بدون سند",
                    Count = model.SoldWithoutDocumentCount,
                    Url = "/Home/Drilldown?type=soldWithoutDoc"
                });
            }

            if (alerts.Count == 0)
            {
                alerts.Add(new DashboardAlertItem
                {
                    Level = "info",
                    Icon = "bi-check-circle",
                    Title = "وضعیت پایدار",
                    Detail = "هشدار فوری برای پیگیری وجود ندارد",
                    Count = 0
                });
            }

            return alerts;
        }

        private async Task<List<DashboardActivityItem>> BuildRecentActivityAsync()
        {
            async Task<List<DashboardActivityItem>> CarsAsync()
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                // Sort by CreateAt only so IX_Cars_*_CreateAt can be used (COALESCE blocks seeks).
                var recentCars = await db.Cars.AsNoTracking()
                    .Where(c => c.CreateAt != null)
                    .OrderByDescending(c => c.CreateAt)
                    .Take(5)
                    .Select(c => new { c.ChassisNumber, c.Name, At = c.CreateAt })
                    .ToListAsync();
                return recentCars.Where(x => x.At.HasValue).Select(c => new DashboardActivityItem
                {
                    Kind = "car",
                    Title = $"ورود خودرو: {c.Name}",
                    Subtitle = c.ChassisNumber,
                    At = c.At!.Value,
                    Url = $"/Cars/Details/{Uri.EscapeDataString(c.ChassisNumber)}"
                }).ToList();
            }

            async Task<List<DashboardActivityItem>> SoldAsync()
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var recentSold = await db.Cars.AsNoTracking()
                    .Where(c => c.SoldAt != null)
                    .OrderByDescending(c => c.SoldAt)
                    .Take(5)
                    .Select(c => new { c.ChassisNumber, c.Name, c.SoldAt })
                    .ToListAsync();
                return recentSold.Select(c => new DashboardActivityItem
                {
                    Kind = "sold",
                    Title = $"خروج خودرو: {c.Name}",
                    Subtitle = c.ChassisNumber,
                    At = c.SoldAt!.Value,
                    Url = $"/Cars/Details/{Uri.EscapeDataString(c.ChassisNumber)}"
                }).ToList();
            }

            async Task<List<DashboardActivityItem>> DocsAsync()
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var recentDocs = await db.Documents.AsNoTracking()
                    .Where(d => d.CreateAt != null)
                    .OrderByDescending(d => d.CreateAt)
                    .Take(5)
                    .Select(d => new
                    {
                        d.Id,
                        d.CreateAt,
                        d.CarChassisNumber,
                        CustomerName = d.Customer != null ? d.Customer.FirstName + " " + d.Customer.LastName : ""
                    })
                    .ToListAsync();
                return recentDocs.Where(x => x.CreateAt.HasValue).Select(d => new DashboardActivityItem
                {
                    Kind = "document",
                    Title = "ثبت مدرک",
                    Subtitle = string.IsNullOrWhiteSpace(d.CustomerName)
                        ? (d.CarChassisNumber ?? "—")
                        : $"{d.CustomerName} · {d.CarChassisNumber}",
                    At = d.CreateAt!.Value,
                    Url = $"/Documents/Details/{d.Id}"
                }).ToList();
            }

            async Task<List<DashboardActivityItem>> CustomersAsync()
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var recentCustomers = await db.Customers.AsNoTracking()
                    .Where(c => c.CreateAt != null)
                    .OrderByDescending(c => c.CreateAt)
                    .Take(5)
                    .Select(c => new { c.Id, c.FirstName, c.LastName, c.NationalCode, c.CreateAt })
                    .ToListAsync();
                return recentCustomers.Where(x => x.CreateAt.HasValue).Select(c => new DashboardActivityItem
                {
                    Kind = "customer",
                    Title = $"مشتری جدید: {c.FirstName} {c.LastName}",
                    Subtitle = c.NationalCode,
                    At = c.CreateAt!.Value,
                    Url = $"/Customers/Details/{c.Id}"
                }).ToList();
            }

            async Task<List<DashboardActivityItem>> NotesAsync()
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var recentNotes = await db.Notes.AsNoTracking()
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(5)
                    .Select(n => new { n.Id, n.Title, n.CreatedAt })
                    .ToListAsync();
                return recentNotes.Select(n => new DashboardActivityItem
                {
                    Kind = "note",
                    Title = $"یادداشت: {n.Title}",
                    Subtitle = "یادداشت",
                    At = n.CreatedAt,
                    Url = $"/Notes/Edit/{n.Id}"
                }).ToList();
            }

            using var gate = new SemaphoreSlim(PerformanceDefaults.DashboardMaxParallelQueries);
            async Task<List<DashboardActivityItem>> Run(Func<Task<List<DashboardActivityItem>>> factory)
            {
                await gate.WaitAsync();
                try { return await factory(); }
                finally { gate.Release(); }
            }

            var batches = await Task.WhenAll(
                Run(CarsAsync), Run(SoldAsync), Run(DocsAsync), Run(CustomersAsync), Run(NotesAsync));

            return batches.SelectMany(x => x).OrderByDescending(i => i.At).Take(12).ToList();
        }

        private static (DateTime start, DateTime end) GetPersianMonthBounds(
            PersianCalendar pc, DateTime relativeTo, int monthsAgo)
        {
            var year = pc.GetYear(relativeTo);
            var month = pc.GetMonth(relativeTo) - monthsAgo;
            while (month < 1)
            {
                month += 12;
                year--;
            }

            var start = pc.ToDateTime(year, month, 1, 0, 0, 0, 0);
            var end = month == 12
                ? pc.ToDateTime(year + 1, 1, 1, 0, 0, 0, 0)
                : pc.ToDateTime(year, month + 1, 1, 0, 0, 0, 0);
            return (start, end);
        }

        private static string MonthLabel(PersianCalendar pc, DateTime start)
        {
            var month = pc.GetMonth(start);
            var year = pc.GetYear(start);
            return $"{PersianMonths[month - 1]} {year}";
        }

        private sealed class IntCountRow
        {
            public int Value { get; set; }
        }

        private sealed class CarAggRow
        {
            public int TotalCars { get; set; }
            public int ParkedCars { get; set; }
            public int SoldCars { get; set; }
            public int EnteredThisMonth { get; set; }
            public int SoldThisMonth { get; set; }
            public int EnteredLastMonth { get; set; }
            public int SoldLastMonth { get; set; }
            public int LongParked { get; set; }
            public int EntryM0 { get; set; }
            public int EntryM1 { get; set; }
            public int EntryM2 { get; set; }
            public int EntryM3 { get; set; }
            public int EntryM4 { get; set; }
            public int EntryM5 { get; set; }
            public int SoldM0 { get; set; }
            public int SoldM1 { get; set; }
            public int SoldM2 { get; set; }
            public int SoldM3 { get; set; }
            public int SoldM4 { get; set; }
            public int SoldM5 { get; set; }
        }

        private sealed class CustAggRow
        {
            public int TotalCustomers { get; set; }
            public int SellerCustomers { get; set; }
            public int BuyerCustomers { get; set; }
            public int CustomersThisMonth { get; set; }
            public int CustomersLastMonth { get; set; }
        }

        private sealed class DocsAggRow
        {
            public int TotalDocuments { get; set; }
            public int DocsThisMonth { get; set; }
            public int DocsLastMonth { get; set; }
            public int DocM0 { get; set; }
            public int DocM1 { get; set; }
            public int DocM2 { get; set; }
            public int DocM3 { get; set; }
            public int DocM4 { get; set; }
            public int DocM5 { get; set; }
        }

        private sealed class NotesAggRow
        {
            public int TodayNotes { get; set; }
            public int OverdueNotes { get; set; }
        }

        private sealed class CarAgg
        {
            public int TotalCars { get; set; }
            public int ParkedCars { get; set; }
            public int SoldCars { get; set; }
            public int EnteredThisMonth { get; set; }
            public int SoldThisMonth { get; set; }
            public int EnteredLastMonth { get; set; }
            public int SoldLastMonth { get; set; }
            public int LongParked { get; set; }
            public int[] EntryMonths { get; set; } = Array.Empty<int>();
            public int[] SoldMonths { get; set; } = Array.Empty<int>();
        }

        private sealed class CustAgg
        {
            public int TotalCustomers { get; set; }
            public int SellerCustomers { get; set; }
            public int BuyerCustomers { get; set; }
            public int CustomersThisMonth { get; set; }
            public int CustomersLastMonth { get; set; }
        }

        private sealed class DocsAgg
        {
            public int TotalDocuments { get; set; }
            public int DocsThisMonth { get; set; }
            public int DocsLastMonth { get; set; }
            public int[] DocMonths { get; set; } = Array.Empty<int>();
        }

        private sealed class NotesAgg
        {
            public int TodayNotes { get; set; }
            public int OverdueNotes { get; set; }
        }
    }
}
