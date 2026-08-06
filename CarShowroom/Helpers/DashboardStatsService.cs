using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace CarShowroom.Helpers
{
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
        private const int SoldWithoutDocSample = 500;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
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
                _cache.Set(CacheKey, model, CacheDuration);

                // Keep list-count keys warm for other pages
                _cache.Set("count:cars:all", model.TotalCars, TimeSpan.FromSeconds(90));
                _cache.Set("count:cars:sold", model.SoldCars, TimeSpan.FromSeconds(90));
                _cache.Set(ListCountKeys.CustomersAll, model.TotalCustomers, TimeSpan.FromSeconds(90));
                _cache.Set("count:customers:sellers", model.SellerCustomers, TimeSpan.FromSeconds(90));
                _cache.Set("count:customers:buyers", model.BuyerCustomers, TimeSpan.FromSeconds(90));
                _cache.Set(ListCountKeys.DocumentsAll, model.TotalDocuments, TimeSpan.FromSeconds(90));
                _cache.Set(ListCountKeys.NotesToday, model.TodayNotesCount, TimeSpan.FromSeconds(90));
                _cache.Set("perf:parked-cars-count", model.ParkedCars, TimeSpan.FromSeconds(90));

                return model;
            }
            finally
            {
                BuildLock.Release();
            }
        }

        private async Task<int> Q(Func<ApplicationDbContext, Task<int>> query)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            return await query(db);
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

            // Parallel-safe: each query uses its own DbContext
            var totalCarsT = Q(db => db.Cars.AsNoTracking().CountAsync());
            var parkedT = Q(db => db.Cars.AsNoTracking().CountAsync(c => c.CarPositionId == 1));
            var soldT = Q(db => db.Cars.AsNoTracking().CountAsync(c => c.CarPositionId == 2));
            var customersT = Q(db => db.Customers.AsNoTracking().CountAsync());
            var sellersT = Q(db => db.Customers.AsNoTracking().CountAsync(c => c.Type == CustomerType.Seller));
            var buyersT = Q(db => db.Customers.AsNoTracking().CountAsync(c => c.Type == CustomerType.Buyer));
            var documentsT = Q(db => db.Documents.AsNoTracking().CountAsync());
            var notesTodayT = Q(db => db.Notes.AsNoTracking()
                .CountAsync(n => n.DueDateTime >= today && n.DueDateTime < tomorrow));
            var enteredThisT = Q(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.EntryDate != null && c.EntryDate >= thisStart && c.EntryDate < thisEnd));
            var soldThisT = Q(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.SoldAt != null && c.SoldAt >= thisStart && c.SoldAt < thisEnd));
            var docsThisT = Q(db => db.Documents.AsNoTracking()
                .CountAsync(d => d.CreateAt != null && d.CreateAt >= thisStart && d.CreateAt < thisEnd));
            var custThisT = Q(db => db.Customers.AsNoTracking()
                .CountAsync(c => c.CreateAt != null && c.CreateAt >= thisStart && c.CreateAt < thisEnd));
            var enteredLastT = Q(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.EntryDate != null && c.EntryDate >= lastStart && c.EntryDate < lastEnd));
            var soldLastT = Q(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.SoldAt != null && c.SoldAt >= lastStart && c.SoldAt < lastEnd));
            var docsLastT = Q(db => db.Documents.AsNoTracking()
                .CountAsync(d => d.CreateAt != null && d.CreateAt >= lastStart && d.CreateAt < lastEnd));
            var custLastT = Q(db => db.Customers.AsNoTracking()
                .CountAsync(c => c.CreateAt != null && c.CreateAt >= lastStart && c.CreateAt < lastEnd));
            var overdueT = Q(db => db.Notes.AsNoTracking()
                .CountAsync(n => !n.IsCompleted && n.DueDateTime < now));
            var longParkedT = Q(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.CarPositionId == 1 && c.EntryDate != null && c.EntryDate < longParkedBefore));

            await Task.WhenAll(
                totalCarsT, parkedT, soldT, customersT, sellersT, buyersT, documentsT, notesTodayT,
                enteredThisT, soldThisT, docsThisT, custThisT,
                enteredLastT, soldLastT, docsLastT, custLastT,
                overdueT, longParkedT);

            var soldWithoutDoc = await CountSoldWithoutDocumentSampleAsync(soldDocSince);

            var model = new DashboardViewModel
            {
                GeneratedAt = now,
                ThisMonthLabel = MonthLabel(pc, thisStart),
                LastMonthLabel = MonthLabel(pc, lastStart),
                TotalCars = totalCarsT.Result,
                ParkedCars = parkedT.Result,
                SoldCars = soldT.Result,
                TotalCustomers = customersT.Result,
                SellerCustomers = sellersT.Result,
                BuyerCustomers = buyersT.Result,
                TotalDocuments = documentsT.Result,
                TodayNotesCount = notesTodayT.Result,
                CarsEnteredThisMonth = enteredThisT.Result,
                CarsSoldThisMonth = soldThisT.Result,
                DocumentsThisMonth = docsThisT.Result,
                CustomersThisMonth = custThisT.Result,
                CarsEnteredLastMonth = enteredLastT.Result,
                CarsSoldLastMonth = soldLastT.Result,
                DocumentsLastMonth = docsLastT.Result,
                CustomersLastMonth = custLastT.Result,
                OverdueNotesCount = overdueT.Result,
                LongParkedCarsCount = longParkedT.Result,
                SoldWithoutDocumentCount = soldWithoutDoc
            };

            // Monthly series — 6 months × 3 metrics in parallel batches
            var entries = new DashboardMonthPoint[6];
            var soldPts = new DashboardMonthPoint[6];
            var docsPts = new DashboardMonthPoint[6];
            var monthTasks = new List<Task>();

            for (var ago = 5; ago >= 0; ago--)
            {
                var idx = 5 - ago;
                var (start, end) = GetPersianMonthBounds(pc, now, ago);
                var label = MonthLabel(pc, start);

                monthTasks.Add(Task.Run(async () =>
                {
                    var e = await Q(db => db.Cars.AsNoTracking()
                        .CountAsync(c => c.EntryDate != null && c.EntryDate >= start && c.EntryDate < end));
                    var s = await Q(db => db.Cars.AsNoTracking()
                        .CountAsync(c => c.SoldAt != null && c.SoldAt >= start && c.SoldAt < end));
                    var d = await Q(db => db.Documents.AsNoTracking()
                        .CountAsync(x => x.CreateAt != null && x.CreateAt >= start && x.CreateAt < end));
                    entries[idx] = new DashboardMonthPoint { Label = label, Count = e };
                    soldPts[idx] = new DashboardMonthPoint { Label = label, Count = s };
                    docsPts[idx] = new DashboardMonthPoint { Label = label, Count = d };
                }));
            }

            await Task.WhenAll(monthTasks);

            model.MonthlyEntries = entries.ToList();
            model.MonthlySold = soldPts.ToList();
            model.MonthlyDocuments = docsPts.ToList();
            model.Alerts = BuildAlerts(model);
            model.RecentActivity = await BuildRecentActivityAsync();
            return model;
        }

        private async Task<int> CountSoldWithoutDocumentSampleAsync(DateTime soldDocSince)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var sample = await db.Cars.AsNoTracking()
                .Where(c => c.CarPositionId == 2 && c.SoldAt != null && c.SoldAt >= soldDocSince)
                .OrderByDescending(c => c.SoldAt)
                .Select(c => c.ChassisNumber)
                .Take(SoldWithoutDocSample)
                .ToListAsync();

            if (sample.Count == 0)
                return 0;

            var withDoc = await db.Documents.AsNoTracking()
                .Where(d => d.CarChassisNumber != null && sample.Contains(d.CarChassisNumber))
                .Select(d => d.CarChassisNumber!)
                .Distinct()
                .CountAsync();

            return Math.Max(0, sample.Count - withDoc);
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
                    Url = "/Cars"
                });
            }

            if (model.SoldWithoutDocumentCount > 0)
            {
                alerts.Add(new DashboardAlertItem
                {
                    Level = "warn",
                    Icon = "bi-file-earmark-excel",
                    Title = "فروش بدون مدرک",
                    Detail = $"{model.SoldWithoutDocumentCount:N0} مورد در نمونه خروج‌های اخیر بدون سند",
                    Count = model.SoldWithoutDocumentCount,
                    Url = "/Documents"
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
            await using var db = await _dbFactory.CreateDbContextAsync();
            var items = new List<DashboardActivityItem>();

            var recentCars = await db.Cars.AsNoTracking()
                .OrderByDescending(c => c.CreateAt ?? c.EntryDate)
                .Take(5)
                .Select(c => new { c.ChassisNumber, c.Name, At = c.CreateAt ?? c.EntryDate })
                .ToListAsync();
            foreach (var c in recentCars.Where(x => x.At.HasValue))
            {
                items.Add(new DashboardActivityItem
                {
                    Kind = "car",
                    Title = $"ورود خودرو: {c.Name}",
                    Subtitle = c.ChassisNumber,
                    At = c.At!.Value,
                    Url = $"/Cars/Details/{Uri.EscapeDataString(c.ChassisNumber)}"
                });
            }

            var recentSold = await db.Cars.AsNoTracking()
                .Where(c => c.SoldAt != null)
                .OrderByDescending(c => c.SoldAt)
                .Take(5)
                .Select(c => new { c.ChassisNumber, c.Name, c.SoldAt })
                .ToListAsync();
            foreach (var c in recentSold)
            {
                items.Add(new DashboardActivityItem
                {
                    Kind = "sold",
                    Title = $"خروج خودرو: {c.Name}",
                    Subtitle = c.ChassisNumber,
                    At = c.SoldAt!.Value,
                    Url = $"/Cars/Details/{Uri.EscapeDataString(c.ChassisNumber)}"
                });
            }

            var recentDocs = await db.Documents.AsNoTracking()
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
            foreach (var d in recentDocs.Where(x => x.CreateAt.HasValue))
            {
                items.Add(new DashboardActivityItem
                {
                    Kind = "document",
                    Title = "ثبت مدرک",
                    Subtitle = string.IsNullOrWhiteSpace(d.CustomerName)
                        ? (d.CarChassisNumber ?? "—")
                        : $"{d.CustomerName} · {d.CarChassisNumber}",
                    At = d.CreateAt!.Value,
                    Url = $"/Documents/Details/{d.Id}"
                });
            }

            var recentCustomers = await db.Customers.AsNoTracking()
                .OrderByDescending(c => c.CreateAt)
                .Take(5)
                .Select(c => new { c.Id, c.FirstName, c.LastName, c.NationalCode, c.CreateAt })
                .ToListAsync();
            foreach (var c in recentCustomers.Where(x => x.CreateAt.HasValue))
            {
                items.Add(new DashboardActivityItem
                {
                    Kind = "customer",
                    Title = $"مشتری جدید: {c.FirstName} {c.LastName}",
                    Subtitle = c.NationalCode,
                    At = c.CreateAt!.Value,
                    Url = $"/Customers/Details/{c.Id}"
                });
            }

            var recentNotes = await db.Notes.AsNoTracking()
                .OrderByDescending(n => n.CreatedAt)
                .Take(5)
                .Select(n => new { n.Id, n.Title, n.CreatedAt })
                .ToListAsync();
            foreach (var n in recentNotes)
            {
                items.Add(new DashboardActivityItem
                {
                    Kind = "note",
                    Title = $"یادداشت: {n.Title}",
                    Subtitle = "یادداشت",
                    At = n.CreatedAt,
                    Url = $"/Notes/Edit/{n.Id}"
                });
            }

            return items.OrderByDescending(i => i.At).Take(12).ToList();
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
    }
}
