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
    /// <summary>Business insights: capacity, targets, slow stock, and simple forecasts.</summary>
    public interface IBusinessInsightsService
    {
        Task<BusinessInsightsViewModel> GetAsync(InsightQuery query, bool forceRefresh = false);
        bool TryGetCached(InsightQuery query, out BusinessInsightsViewModel? model);
        void Invalidate(InsightQuery? query = null);
        void InvalidateAll();
        (DateTime start, DateTime end, string label) ResolveRange(InsightQuery query);
        Task<BusinessPlanSettings> GetPlanSettingsAsync();
        Task SavePlanSettingsAsync(BusinessPlanEditModel edit);
    }

    public class BusinessInsightsService : IBusinessInsightsService
    {
        private const int SlowParkedDays = 60;
        private const int InactiveMonths = 6;
        private const int TopN = 8;
        private const int SampleSold = 1500;
        private const int SampleDates = 8000;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(20);
        private static readonly SemaphoreSlim BuildLock = new(1, 1);
        private static int _planGeneration;
        private static readonly string[] PersianMonths =
        {
            "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
        };
        private static readonly string[] WeekdayFa =
        {
            "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنج‌شنبه", "جمعه", "شنبه"
        };

        private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
        private readonly IMemoryCache _cache;

        public BusinessInsightsService(
            IDbContextFactory<ApplicationDbContext> dbFactory,
            IMemoryCache cache)
        {
            _dbFactory = dbFactory;
            _cache = cache;
        }

        public void Invalidate(InsightQuery? query = null)
        {
            if (query == null)
            {
                InvalidateAll();
                return;
            }
            _cache.Remove(CacheKey(query));
        }

        public void InvalidateAll() => Interlocked.Increment(ref _planGeneration);

        private static string CacheKey(InsightQuery query)
            => $"{query.CacheKey}:g{Volatile.Read(ref _planGeneration)}";

        public bool TryGetCached(InsightQuery query, out BusinessInsightsViewModel? model)
            => _cache.TryGetValue(CacheKey(query), out model) && model != null;

        public async Task<BusinessInsightsViewModel> GetAsync(InsightQuery query, bool forceRefresh = false)
        {
            query ??= new InsightQuery();
            if (!forceRefresh && TryGetCached(query, out var cached) && cached != null)
                return cached;

            await BuildLock.WaitAsync();
            try
            {
                if (!forceRefresh && TryGetCached(query, out cached) && cached != null)
                    return cached;

                var model = await BuildAsync(query);
                _cache.Set(CacheKey(query), model, CacheDuration);
                return model;
            }
            finally
            {
                BuildLock.Release();
            }
        }

        public async Task<BusinessPlanSettings> GetPlanSettingsAsync()
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var row = await db.BusinessPlanSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
            if (row != null) return row;
            return new BusinessPlanSettings { Id = 1 };
        }

        public async Task SavePlanSettingsAsync(BusinessPlanEditModel edit)
        {
            var pc = new PersianCalendar();
            var now = DateTime.Now;
            await using var db = await _dbFactory.CreateDbContextAsync();
            var row = await db.BusinessPlanSettings.FirstOrDefaultAsync(x => x.Id == 1);
            if (row == null)
            {
                row = new BusinessPlanSettings { Id = 1 };
                db.BusinessPlanSettings.Add(row);
            }
            row.ParkingCapacity = Math.Max(0, edit.ParkingCapacity);
            row.TargetEntries = Math.Max(0, edit.TargetEntries);
            row.TargetExits = Math.Max(0, edit.TargetExits);
            row.TargetDocuments = Math.Max(0, edit.TargetDocuments);
            row.PersianYear = pc.GetYear(now);
            row.PersianMonth = pc.GetMonth(now);
            row.UpdatedAt = now;
            await db.SaveChangesAsync();
            InvalidateAll();
        }

        public (DateTime start, DateTime end, string label) ResolveRange(InsightQuery query)
        {
            var pc = new PersianCalendar();
            var now = DateTime.Now;
            query.Range = string.IsNullOrWhiteSpace(query.Range) ? "1" : query.Range.Trim();

            if (query.Range == "custom" &&
                !string.IsNullOrWhiteSpace(query.FromPersian) &&
                !string.IsNullOrWhiteSpace(query.ToPersian))
            {
                try
                {
                    var from = PersianDateHelper.ConvertToGregorian(query.FromPersian.Trim() + " 00:00:00");
                    var to = PersianDateHelper.ConvertToGregorian(query.ToPersian.Trim() + " 23:59:59");
                    if (to < from) (from, to) = (to, from);
                    return (from, to, $"از {query.FromPersian} تا {query.ToPersian}");
                }
                catch
                {
                    // fall through to default
                }
            }

            var months = query.Range switch
            {
                "3" => 3,
                "6" => 6,
                _ => 1
            };
            var (start, _) = GetPersianMonthBounds(pc, now, months - 1);
            var label = months switch
            {
                1 => "ماه جاری",
                3 => "۳ ماه اخیر",
                _ => "۶ ماه اخیر"
            };
            return (start, now, label + " (تقویم شمسی)");
        }

        private static readonly SemaphoreSlim QueryGate = new(PerformanceDefaults.DashboardMaxParallelQueries);

        private async Task<T> WithDb<T>(Func<ApplicationDbContext, Task<T>> work)
        {
            await QueryGate.WaitAsync();
            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                return await work(db);
            }
            finally
            {
                QueryGate.Release();
            }
        }

        private async Task<BusinessInsightsViewModel> BuildAsync(InsightQuery query)
        {
            var pc = new PersianCalendar();
            var now = DateTime.Now;
            var (rangeStart, rangeEnd, rangeLabel) = ResolveRange(query);
            var today = DateTime.Today;
            var slowBefore = today.AddDays(-SlowParkedDays);
            var inactiveBefore = today.AddMonths(-InactiveMonths);

            var monthsSpan = Math.Max(1, ((rangeEnd.Year - rangeStart.Year) * 12) + rangeEnd.Month - rangeStart.Month + 1);
            var monthPoints = Math.Clamp(monthsSpan, 1, 12);

            var model = new BusinessInsightsViewModel
            {
                GeneratedAt = now,
                Range = query.Range,
                FromPersian = query.FromPersian,
                ToPersian = query.ToPersian,
                RangeLabel = rangeLabel,
                RangeStart = rangeStart,
                RangeEnd = rangeEnd
            };

            // One parallel wave — avoid sequential phases and connection storms
            var enteredT = WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd));
            var parkedT = WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.CarPositionId == 1));
            var soldT = WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.SoldAt != null && c.SoldAt >= rangeStart && c.SoldAt <= rangeEnd));
            var documentedT = WithDb(db => db.Documents.AsNoTracking()
                .CountAsync(d => d.CreateAt != null && d.CreateAt >= rangeStart && d.CreateAt <= rangeEnd));
            var newCustT = WithDb(db => db.Customers.AsNoTracking()
                .CountAsync(c => c.CreateAt != null && c.CreateAt >= rangeStart && c.CreateAt <= rangeEnd));
            var sellersT = WithDb(db => db.Customers.AsNoTracking()
                .CountAsync(c => c.CreateAt != null && c.CreateAt >= rangeStart && c.CreateAt <= rangeEnd && c.Type == CustomerType.Seller));
            var buyersT = WithDb(db => db.Customers.AsNoTracking()
                .CountAsync(c => c.CreateAt != null && c.CreateAt >= rangeStart && c.CreateAt <= rangeEnd && c.Type == CustomerType.Buyer));
            var slowCountT = WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.CarPositionId == 1 && c.EntryDate != null && c.EntryDate < slowBefore));
            var repeatT = WithDb(CountRepeatCustomersAsync);

            var namesT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd && c.Name != "")
                .GroupBy(c => c.Name)
                .Select(g => new InsightNamedCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(TopN).ToListAsync());
            var modelsT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd && c.Model != null && c.Model != "")
                .GroupBy(c => c.Model!)
                .Select(g => new InsightNamedCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(TopN).ToListAsync());
            var colorsT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd && c.Color != null && c.Color != "")
                .GroupBy(c => c.Color!)
                .Select(g => new InsightNamedCount { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(TopN).ToListAsync());
            var attorneyT = WithDb(db =>
            {
                return (
                    from d in db.Documents.AsNoTracking()
                    where d.CreateAt != null && d.CreateAt >= rangeStart && d.CreateAt <= rangeEnd
                    join t in db.PowerOfAttorneyTypes.AsNoTracking() on d.PowerOfAttorneyTypeId equals t.Id into tj
                    from t in tj.DefaultIfEmpty()
                    group d by (t != null ? t.Name : "نامشخص") into g
                    select new InsightNamedCount { Name = g.Key!, Count = g.Count() }
                ).OrderByDescending(x => x.Count).Take(TopN).ToListAsync();
            });

            var agentsT = BuildAgentRowsAsync(rangeStart, rangeEnd);
            var docQualityT = FillDocumentQualityAsync(rangeStart, rangeEnd);
            var dwellT = FillDwellAndPlatesAsync(rangeStart, rangeEnd, today, slowBefore);
            var weekHeatT = FillWeekdaysAndHeatAsync(rangeStart, rangeEnd);
            var inactiveT = FillInactiveCustomersAsync(inactiveBefore);
            var monthlyT = BuildMonthlyAsync(pc, now, monthPoints, rangeStart, rangeEnd);

            await Task.WhenAll(
                enteredT, parkedT, soldT, documentedT, newCustT, sellersT, buyersT, slowCountT, repeatT,
                namesT, modelsT, colorsT, attorneyT,
                agentsT, docQualityT, dwellT, weekHeatT, inactiveT, monthlyT);

            model.FunnelEntered = enteredT.Result;
            model.FunnelParked = parkedT.Result;
            model.FunnelSold = soldT.Result;
            model.FunnelDocumented = documentedT.Result;
            model.NewCustomersInRange = newCustT.Result;
            model.SellerCustomersInRange = sellersT.Result;
            model.BuyerCustomersInRange = buyersT.Result;
            model.SlowParkedCount = slowCountT.Result;
            model.RepeatCustomers = repeatT.Result;
            model.SoldInRange = soldT.Result;

            model.TopCarNames = namesT.Result;
            model.TopModels = modelsT.Result;
            model.TopColors = colorsT.Result;
            model.DocsByAttorneyType = attorneyT.Result;
            model.TopAgents = agentsT.Result;
            model.AllAgentsForCompare = model.TopAgents.ToList();

            var (soldWithDoc, avgDelay, delaySample) = docQualityT.Result;
            if (soldWithDoc >= 0)
            {
                // Scale sample coverage to full sold count when sampled
                var sampleSize = Math.Min(SampleSold, model.SoldInRange);
                if (sampleSize > 0 && model.SoldInRange > sampleSize)
                    model.SoldWithDocument = (int)Math.Round(soldWithDoc * 1.0 / sampleSize * model.SoldInRange);
                else
                    model.SoldWithDocument = soldWithDoc;
                model.AvgDocDelayDays = avgDelay;
                model.DocsWithDelaySample = delaySample;
            }

            var dwell = dwellT.Result;
            model.AvgParkingDays = dwell.AvgDays;
            model.DwellByName = dwell.ByName;
            model.DwellByModel = dwell.ByModel;
            model.SlowCars = dwell.SlowCars;
            model.PlateProvinces = dwell.Provinces;

            var wh = weekHeatT.Result;
            model.Weekdays = wh.Weekdays;
            model.HeatAgents = wh.HeatAgents;
            model.HeatModels = wh.HeatModels;
            model.AgentModelHeat = wh.HeatCells;

            var inactive = inactiveT.Result;
            model.InactiveCustomersCount = inactive.Count;
            model.InactiveCustomers = inactive.Items;

            model.Monthly = monthlyT.Result;
            await FillPlanningAsync(model, pc, now);

            model.Alerts = BuildAlerts(model);
            return model;
        }

        private async Task FillPlanningAsync(BusinessInsightsViewModel model, PersianCalendar pc, DateTime now)
        {
            var plan = await GetPlanSettingsAsync();
            var (monthStart, monthEnd) = GetPersianMonthBounds(pc, now, 0);
            var year = pc.GetYear(now);
            var month = pc.GetMonth(now);
            model.GoalPersianYear = year;
            model.GoalPersianMonth = month;
            model.GoalMonthLabel = $"{PersianMonths[month - 1]} {year}";
            model.ParkingCapacity = plan.ParkingCapacity;
            model.PlanEdit = new BusinessPlanEditModel
            {
                ParkingCapacity = plan.ParkingCapacity,
                TargetEntries = plan.TargetEntries,
                TargetExits = plan.TargetExits,
                TargetDocuments = plan.TargetDocuments,
                Range = model.Range,
                From = model.FromPersian,
                To = model.ToPersian
            };

            // Current Persian month actuals (independent of selected range filter)
            model.CurrentMonthEntries = await WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.EntryDate != null && c.EntryDate >= monthStart && c.EntryDate < monthEnd));
            model.CurrentMonthExits = await WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.SoldAt != null && c.SoldAt >= monthStart && c.SoldAt < monthEnd));
            model.CurrentMonthDocuments = await WithDb(db => db.Documents.AsNoTracking()
                .CountAsync(d => d.CreateAt != null && d.CreateAt >= monthStart && d.CreateAt < monthEnd));

            model.Goals = new List<InsightGoalProgress>
            {
                new() { Label = "ورود", Target = plan.TargetEntries, Actual = model.CurrentMonthEntries },
                new() { Label = "خروج", Target = plan.TargetExits, Actual = model.CurrentMonthExits },
                new() { Label = "مدارک", Target = plan.TargetDocuments, Actual = model.CurrentMonthDocuments }
            };

            // Net change: prefer monthly series; fall back to current month
            double avgMonthlyNet;
            if (model.Monthly.Count > 0)
                avgMonthlyNet = model.Monthly.Average(m => (double)(m.Entries - m.Exits));
            else
                avgMonthlyNet = model.CurrentMonthEntries - model.CurrentMonthExits;

            model.AvgMonthlyNetChange = Math.Round(avgMonthlyNet, 1);
            var dailyNet = avgMonthlyNet / 30.0;
            model.AvgDailyNetChange = Math.Round(dailyNet, 2);

            // Seasonal factor by Persian month (Norooz / summer / winter)
            var season = SeasonalFactor(month);

            model.ForecastHorizons = new List<InsightForecastHorizon>();
            foreach (var days in new[] { 30, 60, 90 })
            {
                var months = days / 30.0;
                var realistic = Math.Max(0, model.FunnelParked + avgMonthlyNet * months * season);
                var optimistic = Math.Max(0, model.FunnelParked + avgMonthlyNet * months * season * 0.7); // more exits / less growth
                var pessimistic = Math.Max(0, model.FunnelParked + avgMonthlyNet * months * season * 1.35);
                // If net is negative, "optimistic" should be lower parked
                if (avgMonthlyNet < 0)
                {
                    optimistic = Math.Max(0, model.FunnelParked + avgMonthlyNet * months * season * 1.3);
                    pessimistic = Math.Max(0, model.FunnelParked + avgMonthlyNet * months * season * 0.65);
                }

                int? daysUntil = null;
                if (plan.ParkingCapacity > 0 && dailyNet > 0.05)
                {
                    var remain = plan.ParkingCapacity - model.FunnelParked;
                    if (remain > 0)
                        daysUntil = (int)Math.Ceiling(remain / (dailyNet * season));
                    else
                        daysUntil = 0;
                }

                var h = new InsightForecastHorizon
                {
                    Days = days,
                    Label = days switch { 30 => "۳۰ روز", 60 => "۶۰ روز", _ => "۹۰ روز" },
                    Realistic = Math.Round(realistic, 0),
                    Optimistic = Math.Round(optimistic, 0),
                    Pessimistic = Math.Round(pessimistic, 0),
                    OverCapacity = plan.ParkingCapacity > 0 && realistic > plan.ParkingCapacity,
                    DaysUntilCapacity = days == 30 ? daysUntil : null
                };
                model.ForecastHorizons.Add(h);
            }

            model.ForecastParkedIn30Days = model.ForecastHorizons[0].Realistic;
            model.ForecastParkedIn60Days = model.ForecastHorizons[1].Realistic;
            model.ForecastParkedIn90Days = model.ForecastHorizons[2].Realistic;
            model.DaysUntilCapacity = model.ForecastHorizons[0].DaysUntilCapacity;

            // What-if exit change scenarios
            model.WhatIfScenarios = new List<InsightWhatIfScenario>();
            foreach (var change in new[] { -20.0, 0.0, 20.0 })
            {
                // Approximate: adjust net by changing exits portion of monthly average
                var avgEntries = model.Monthly.Count > 0 ? model.Monthly.Average(m => (double)m.Entries) : model.CurrentMonthEntries;
                var avgExits = model.Monthly.Count > 0 ? model.Monthly.Average(m => (double)m.Exits) : model.CurrentMonthExits;
                var adjExits = avgExits * (1 + change / 100.0);
                var adjNet = (avgEntries - adjExits) * season;
                var s = new InsightWhatIfScenario
                {
                    ExitChangePct = change,
                    Label = change switch
                    {
                        < 0 => $"خروج {Math.Abs(change):0}٪ کمتر",
                        > 0 => $"خروج {change:0}٪ بیشتر",
                        _ => "وضعیت فعلی"
                    },
                    ParkedIn30 = Math.Max(0, Math.Round(model.FunnelParked + adjNet, 0)),
                    ParkedIn60 = Math.Max(0, Math.Round(model.FunnelParked + adjNet * 2, 0)),
                    ParkedIn90 = Math.Max(0, Math.Round(model.FunnelParked + adjNet * 3, 0))
                };
                s.OverCapacity30 = plan.ParkingCapacity > 0 && s.ParkedIn30 > plan.ParkingCapacity;
                model.WhatIfScenarios.Add(s);
            }

            // Model demand outlook (next month)
            var (prevStart, prevEnd) = GetPersianMonthBounds(pc, now, 1);
            var (curStart, curEnd) = (monthStart, monthEnd);
            var recentModels = await WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= prevStart && c.EntryDate < curEnd
                            && c.Model != null && c.Model != "")
                .GroupBy(c => c.Model!)
                .Select(g => new
                {
                    Model = g.Key,
                    Prev = g.Count(x => x.EntryDate >= prevStart && x.EntryDate < prevEnd),
                    Cur = g.Count(x => x.EntryDate >= curStart && x.EntryDate < curEnd)
                })
                .OrderByDescending(x => x.Cur + x.Prev)
                .Take(10)
                .ToListAsync());

            // Scale current month to full month for forecast
            var dayOfMonth = Math.Max(1, pc.GetDayOfMonth(now));
            var daysInMonth = pc.GetDaysInMonth(year, month);
            var monthProgress = Math.Clamp(dayOfMonth / (double)daysInMonth, 0.15, 1.0);

            model.ModelDemand = recentModels.Select(m =>
            {
                var projectedCur = (int)Math.Round(m.Cur / monthProgress);
                var trend = m.Prev <= 0 ? (projectedCur > 0 ? 100 : 0)
                    : Math.Round((projectedCur - m.Prev) * 100.0 / m.Prev, 1);
                // Next month ≈ blend of projected current and prior, with mild trend
                var forecast = (int)Math.Max(0, Math.Round(projectedCur * 0.55 + m.Prev * 0.45 + (projectedCur - m.Prev) * 0.25));
                return new InsightModelDemand
                {
                    Model = m.Model,
                    RecentEntries = m.Cur,
                    ForecastNextMonth = forecast,
                    TrendPct = trend
                };
            }).OrderByDescending(x => x.ForecastNextMonth).Take(8).ToList();

            // Document backlog: sold without document (sample-scaled estimate for parked-out)
            var soldNoDocSample = await WithDb(async db =>
            {
                var sold = await db.Cars.AsNoTracking()
                    .Where(c => c.SoldAt != null && c.SoldAt >= now.AddDays(-90))
                    .OrderByDescending(c => c.SoldAt)
                    .Select(c => c.ChassisNumber)
                    .Take(2000)
                    .ToListAsync();
                if (sold.Count == 0) return (0, 0);
                var withDoc = await db.Documents.AsNoTracking()
                    .Where(d => d.CarChassisNumber != null && sold.Contains(d.CarChassisNumber))
                    .Select(d => d.CarChassisNumber!)
                    .Distinct()
                    .CountAsync();
                return (sold.Count - withDoc, sold.Count);
            });

            var backlogRate = soldNoDocSample.Item2 <= 0 ? 0 : soldNoDocSample.Item1 * 1.0 / soldNoDocSample.Item2;
            var sold90 = await WithDb(db => db.Cars.AsNoTracking()
                .CountAsync(c => c.SoldAt != null && c.SoldAt >= now.AddDays(-90)));
            model.DocBacklogCount = (int)Math.Round(sold90 * backlogRate);
            // Growth: exits without matching docs coverage gap
            var coverageGap = Math.Max(0, 100 - model.DocumentCoveragePct) / 100.0;
            var monthlyExits = model.Monthly.Count > 0 ? model.Monthly.Average(m => m.Exits) : model.CurrentMonthExits;
            model.DocBacklogGrowthPerMonth = Math.Round(monthlyExits * coverageGap, 1);
            model.DocBacklogForecast30 = (int)Math.Max(0, Math.Round(model.DocBacklogCount + model.DocBacklogGrowthPerMonth));
        }

        /// <summary>Seasonal multiplier for Persian months (1=Farvardin … 12=Esfand).</summary>
        private static double SeasonalFactor(int persianMonth) => persianMonth switch
        {
            1 => 1.25,  // فروردین — peak
            2 => 1.15,
            3 => 1.05,
            4 or 5 or 6 => 0.95, // summer quieter
            7 or 8 or 9 => 1.05,
            10 or 11 => 1.1,
            12 => 1.2,  // اسفند — year-end
            _ => 1.0
        };

        private static async Task<int> CountRepeatCustomersAsync(ApplicationDbContext db)
        {
            // Faster than EF GroupBy→Count translation on large tables
            return await db.Database.SqlQueryRaw<int>(
                @"SELECT COUNT(*) AS [Value] FROM (
                    SELECT CustomerId FROM CustomerCars
                    GROUP BY CustomerId
                    HAVING COUNT(*) > 1
                  ) t").FirstOrDefaultAsync();
        }

        private static List<InsightAlertItem> BuildAlerts(BusinessInsightsViewModel model)
        {
            var alerts = new List<InsightAlertItem>();
            if (model.DocumentCoveragePct < 70 && model.SoldInRange > 0)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "danger",
                    Title = "پوشش مدارک پایین",
                    Detail = $"فقط {model.DocumentCoveragePct:0.#}٪ از فروش‌ها مدرک دارند (کمتر از ۷۰٪)."
                });
            }
            if (model.AvgParkingDays > 45)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "warn",
                    Title = "ماندگاری بالا در پارکینگ",
                    Detail = $"میانگین ماندگاری {model.AvgParkingDays:0.#} روز است (بیش از ۴۵ روز)."
                });
            }
            if (model.SlowParkedCount > 0)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "warn",
                    Title = "موجودی راکد",
                    Detail = $"{model.SlowParkedCount:N0} خودرو بیش از {SlowParkedDays} روز در پارکینگ مانده است."
                });
            }
            if (model.InactiveCustomersCount > 20)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "info",
                    Title = "مشتریان خاموش",
                    Detail = $"{model.InactiveCustomersCount:N0} مشتری در {InactiveMonths} ماه اخیر فعالیتی نداشته‌اند."
                });
            }
            if (model.ParkingCapacity > 0 && model.CapacityUtilizationPct >= 90)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "danger",
                    Title = "ظرفیت پارکینگ تقریباً پر",
                    Detail = $"اشغال فعلی {model.CapacityUtilizationPct:0.#}٪ ({model.FunnelParked:N0} از {model.ParkingCapacity:N0})."
                });
            }
            else if (model.DaysUntilCapacity is int d && d <= 45 && d >= 0 && model.AvgDailyNetChange > 0)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "warn",
                    Title = "هشدار ظرفیت",
                    Detail = d == 0
                        ? "پارکینگ از ظرفیت تعریف‌شده عبور کرده یا برابر است."
                        : $"با روند فعلی حدود {d} روز تا پر شدن ظرفیت پارکینگ فاصله دارید."
                });
            }
            foreach (var h in model.ForecastHorizons.Where(x => x.OverCapacity))
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "warn",
                    Title = $"پیش‌بینی تجاوز ظرفیت — {h.Label}",
                    Detail = $"پیش‌بینی واقع‌بینانه: {h.Realistic:N0} خودرو (ظرفیت {model.ParkingCapacity:N0})."
                });
                break; // one capacity forecast alert is enough
            }
            if (model.DocBacklogCount > 20)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "warn",
                    Title = "انباشت مدارک",
                    Detail = $"حدود {model.DocBacklogCount:N0} فروش بدون مدرک (۹۰ روز اخیر) — پیش‌بینی ۳۰روز: {model.DocBacklogForecast30:N0}."
                });
            }
            foreach (var g in model.Goals.Where(g => g.Target > 0 && g.Status == "low"))
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "info",
                    Title = $"هدف {g.Label} عقب است",
                    Detail = $"پیشرفت {g.Pct:0.#}٪ — {g.Actual:N0} از {g.Target:N0} در {model.GoalMonthLabel}."
                });
            }
            if (alerts.Count == 0)
            {
                alerts.Add(new InsightAlertItem
                {
                    Level = "info",
                    Title = "وضعیت مناسب",
                    Detail = "شاخص‌های اصلی در محدوده قابل قبول هستند."
                });
            }
            return alerts;
        }

        private async Task<List<InsightAgentRow>> BuildAgentRowsAsync(DateTime rangeStart, DateTime rangeEnd)
        {
            var entryGroupsT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.AgentId != null && c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd)
                .GroupBy(c => c.AgentId!.Value)
                .Select(g => new { AgentId = g.Key, Count = g.Count() })
                .ToListAsync());

            var exitGroupsT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.AgentId != null && c.SoldAt != null && c.SoldAt >= rangeStart && c.SoldAt <= rangeEnd)
                .GroupBy(c => c.AgentId!.Value)
                .Select(g => new { AgentId = g.Key, Count = g.Count() })
                .ToListAsync());

            var docGroupsT = WithDb(db => db.Documents.AsNoTracking()
                .Where(d => d.CreateAt != null && d.CreateAt >= rangeStart && d.CreateAt <= rangeEnd && d.CarChassisNumber != null)
                .Join(db.Cars.AsNoTracking().Where(c => c.AgentId != null),
                    d => d.CarChassisNumber, c => c.ChassisNumber, (d, c) => c.AgentId!.Value)
                .GroupBy(id => id)
                .Select(g => new { AgentId = g.Key, Count = g.Count() })
                .ToListAsync());

            await Task.WhenAll(entryGroupsT, exitGroupsT, docGroupsT);
            var entryGroups = entryGroupsT.Result;
            var exitGroups = exitGroupsT.Result;
            var docGroups = docGroupsT.Result;

            var agentIds = entryGroups.Select(x => x.AgentId)
                .Concat(exitGroups.Select(x => x.AgentId))
                .Concat(docGroups.Select(x => x.AgentId))
                .Distinct().ToList();
            if (agentIds.Count == 0) return new List<InsightAgentRow>();

            var names = await WithDb(db => db.Agents.AsNoTracking()
                .Where(a => agentIds.Contains(a.Id))
                .Select(a => new { a.Id, a.Name })
                .ToListAsync());
            var nameMap = names.ToDictionary(a => a.Id, a => a.Name);
            var entryMap = entryGroups.ToDictionary(x => x.AgentId, x => x.Count);
            var exitMap = exitGroups.ToDictionary(x => x.AgentId, x => x.Count);
            var docMap = docGroups.ToDictionary(x => x.AgentId, x => x.Count);

            return agentIds.Select(id => new InsightAgentRow
            {
                AgentId = id,
                AgentName = nameMap.TryGetValue(id, out var n) ? n : $"کارگزار #{id}",
                Entries = entryMap.GetValueOrDefault(id),
                Exits = exitMap.GetValueOrDefault(id),
                Documents = docMap.GetValueOrDefault(id)
            }).OrderByDescending(a => a.Total).Take(15).ToList();
        }

        private async Task<(int SoldWithDoc, double AvgDelay, int DelaySample)> FillDocumentQualityAsync(
            DateTime rangeStart, DateTime rangeEnd)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var soldSample = await db.Cars.AsNoTracking()
                .Where(c => c.SoldAt != null && c.SoldAt >= rangeStart && c.SoldAt <= rangeEnd)
                .OrderByDescending(c => c.SoldAt)
                .Select(c => new { c.ChassisNumber, c.SoldAt })
                .Take(SampleSold).ToListAsync();

            if (soldSample.Count == 0) return (0, 0, 0);

            var chassis = soldSample.Select(s => s.ChassisNumber).ToList();
            var docs = await db.Documents.AsNoTracking()
                .Where(d => d.CarChassisNumber != null && chassis.Contains(d.CarChassisNumber) && d.CreateAt != null)
                .Select(d => new { d.CarChassisNumber, d.CreateAt })
                .ToListAsync();

            var docByChassis = docs.GroupBy(d => d.CarChassisNumber!)
                .ToDictionary(g => g.Key, g => g.Min(x => x.CreateAt!.Value));

            var withDoc = soldSample.Count(s => docByChassis.ContainsKey(s.ChassisNumber));
            var delays = new List<int>();
            foreach (var s in soldSample)
            {
                if (!docByChassis.TryGetValue(s.ChassisNumber, out var docAt) || s.SoldAt == null) continue;
                var days = (int)(docAt.Date - s.SoldAt.Value.Date).TotalDays;
                if (days >= 0) delays.Add(days);
            }
            var avgDelay = delays.Count == 0 ? 0 : Math.Round(delays.Average(), 1);
            return (withDoc, avgDelay, delays.Count);
        }

        private async Task<(
            double AvgDays,
            List<InsightNamedCount> ByName,
            List<InsightNamedCount> ByModel,
            List<InsightSlowCar> SlowCars,
            List<InsightNamedCount> Provinces)> FillDwellAndPlatesAsync(
            DateTime rangeStart, DateTime rangeEnd, DateTime today, DateTime slowBefore)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var soldSample = await db.Cars.AsNoTracking()
                .Where(c => c.SoldAt != null && c.EntryDate != null && c.SoldAt >= rangeStart && c.SoldAt <= rangeEnd)
                .OrderByDescending(c => c.SoldAt)
                .Select(c => new { c.Name, c.Model, Days = EF.Functions.DateDiffDay(c.EntryDate!.Value, c.SoldAt!.Value) })
                .Take(SampleSold).ToListAsync();

            var avgDays = soldSample.Count == 0 ? 0 : Math.Round(soldSample.Average(x => (double)x.Days), 1);

            var byName = soldSample
                .GroupBy(x => x.Name)
                .Select(g => new InsightNamedCount { Name = g.Key, Count = g.Count(), Extra = Math.Round(g.Average(x => (double)x.Days), 1) })
                .OrderByDescending(x => x.Extra)
                .Take(TopN).ToList();

            var byModel = soldSample
                .Where(x => !string.IsNullOrEmpty(x.Model))
                .GroupBy(x => x.Model!)
                .Select(g => new InsightNamedCount { Name = g.Key, Count = g.Count(), Extra = Math.Round(g.Average(x => (double)x.Days), 1) })
                .OrderByDescending(x => x.Extra)
                .Take(TopN).ToList();

            var slowCars = await db.Cars.AsNoTracking()
                .Where(c => c.CarPositionId == 1 && c.EntryDate != null && c.EntryDate < slowBefore)
                .OrderBy(c => c.EntryDate)
                .Take(10)
                .Select(c => new InsightSlowCar
                {
                    ChassisNumber = c.ChassisNumber,
                    Name = c.Name,
                    Model = c.Model,
                    EntryDate = c.EntryDate,
                    DaysInParking = EF.Functions.DateDiffDay(c.EntryDate!.Value, today)
                }).ToListAsync();

            var plates = await db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd
                            && c.LicensePlate != null && c.LicensePlate != "")
                .OrderByDescending(c => c.EntryDate)
                .Select(c => c.LicensePlate!)
                .Take(SampleDates)
                .ToListAsync();

            var provinces = plates
                .Select(ExtractProvince)
                .Where(p => p != null)
                .GroupBy(p => p!)
                .Select(g => new InsightNamedCount { Name = "کد " + g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .Take(TopN)
                .ToList();

            return (avgDays, byName, byModel, slowCars, provinces);
        }

        private static string? ExtractProvince(string plate)
        {
            var parts = plate.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 5 && parts[4].Length == 2 && parts[4].All(char.IsDigit))
                return parts[4];
            return null;
        }

        private async Task<(
            List<InsightWeekdayCount> Weekdays,
            List<string> HeatAgents,
            List<string> HeatModels,
            List<InsightHeatCell> HeatCells)> FillWeekdaysAndHeatAsync(DateTime rangeStart, DateTime rangeEnd)
        {
            var entryDatesT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd)
                .OrderByDescending(c => c.EntryDate)
                .Select(c => c.EntryDate!.Value)
                .Take(SampleDates).ToListAsync());

            var exitDatesT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.SoldAt != null && c.SoldAt >= rangeStart && c.SoldAt <= rangeEnd)
                .OrderByDescending(c => c.SoldAt)
                .Select(c => c.SoldAt!.Value)
                .Take(SampleDates).ToListAsync());

            var heatRowsT = WithDb(db => db.Cars.AsNoTracking()
                .Where(c => c.AgentId != null && c.Model != null && c.Model != ""
                            && c.EntryDate != null && c.EntryDate >= rangeStart && c.EntryDate <= rangeEnd)
                .GroupBy(c => new { c.AgentId, c.Model })
                .Select(g => new { g.Key.AgentId, g.Key.Model, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .Take(60)
                .ToListAsync());

            await Task.WhenAll(entryDatesT, exitDatesT, heatRowsT);
            var entryDates = entryDatesT.Result;
            var exitDates = exitDatesT.Result;
            var heatRows = heatRowsT.Result;

            var weekdays = Enumerable.Range(0, 7).Select(i =>
            {
                var day = (DayOfWeek)i;
                return new InsightWeekdayCount
                {
                    DayName = WeekdayFa[i],
                    Entries = entryDates.Count(d => d.DayOfWeek == day),
                    Exits = exitDates.Count(d => d.DayOfWeek == day)
                };
            }).ToList();

            if (heatRows.Count == 0)
                return (weekdays, new List<string>(), new List<string>(), new List<InsightHeatCell>());

            var agentIds = heatRows.Select(x => x.AgentId!.Value).Distinct().Take(6).ToList();
            var models = heatRows.Where(x => agentIds.Contains(x.AgentId!.Value))
                .GroupBy(x => x.Model!)
                .OrderByDescending(g => g.Sum(x => x.Count))
                .Select(g => g.Key)
                .Take(6).ToList();

            var agents = await WithDb(db => db.Agents.AsNoTracking()
                .Where(a => agentIds.Contains(a.Id))
                .Select(a => new { a.Id, a.Name })
                .ToListAsync());
            var agentNames = agents.ToDictionary(a => a.Id, a => a.Name);

            var heatAgents = agentIds.Select(id => agentNames.GetValueOrDefault(id, $"#{id}")).ToList();
            var heatCells = heatRows
                .Where(x => agentIds.Contains(x.AgentId!.Value) && models.Contains(x.Model!))
                .Select(x => new InsightHeatCell
                {
                    AgentName = agentNames.GetValueOrDefault(x.AgentId!.Value, $"#{x.AgentId}"),
                    ModelName = x.Model!,
                    Count = x.Count
                }).ToList();

            return (weekdays, heatAgents, models, heatCells);
        }

        private async Task<(int Count, List<InsightInactiveCustomer> Items)> FillInactiveCustomersAsync(DateTime inactiveBefore)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            // NOT EXISTS — avoid loading huge CustomerId lists into memory
            var items = await db.Customers.AsNoTracking()
                .Where(c => (c.CreateAt == null || c.CreateAt < inactiveBefore)
                            && !db.CustomerCars.Any(cc =>
                                cc.CustomerId == c.Id && cc.AssignedAt != null && cc.AssignedAt >= inactiveBefore))
                .OrderBy(c => c.CreateAt)
                .Take(10)
                .Select(c => new InsightInactiveCustomer
                {
                    Id = c.Id,
                    FullName = c.FirstName + " " + c.LastName,
                    NationalCode = c.NationalCode,
                    TypeLabel = c.Type == CustomerType.Buyer ? "خریدار" : "فروشنده",
                    LastActivity = c.CreateAt
                }).ToListAsync();

            // Approximate count: old customers − recently active old customers (2 indexed counts)
            var oldCustomers = await db.Customers.AsNoTracking()
                .CountAsync(c => c.CreateAt == null || c.CreateAt < inactiveBefore);
            var activeOld = await (
                from cc in db.CustomerCars.AsNoTracking()
                where cc.AssignedAt != null && cc.AssignedAt >= inactiveBefore
                join c in db.Customers.AsNoTracking() on cc.CustomerId equals c.Id
                where c.CreateAt == null || c.CreateAt < inactiveBefore
                select cc.CustomerId
            ).Distinct().CountAsync();

            var count = Math.Max(items.Count, Math.Max(0, oldCustomers - activeOld));
            return (count, items);
        }

        private async Task<List<InsightMonthPair>> BuildMonthlyAsync(
            PersianCalendar pc, DateTime now, int monthPoints, DateTime rangeStart, DateTime rangeEnd)
        {
            var result = new InsightMonthPair[monthPoints];
            var gate = new SemaphoreSlim(3, 3);
            var tasks = new List<Task>();

            for (var ago = monthPoints - 1; ago >= 0; ago--)
            {
                var idx = monthPoints - 1 - ago;
                var (start, end) = GetPersianMonthBounds(pc, now, ago);
                if (end < rangeStart || start > rangeEnd)
                {
                    result[idx] = new InsightMonthPair { Label = MonthLabel(pc, start) };
                    continue;
                }

                var from = start < rangeStart ? rangeStart : start;
                var to = end > rangeEnd.AddDays(1) ? rangeEnd.AddDays(1) : end;
                var label = MonthLabel(pc, start);

                tasks.Add(Task.Run(async () =>
                {
                    await gate.WaitAsync();
                    try
                    {
                        var entries = await WithDb(db => db.Cars.AsNoTracking()
                            .CountAsync(c => c.EntryDate != null && c.EntryDate >= from && c.EntryDate < to));
                        var exits = await WithDb(db => db.Cars.AsNoTracking()
                            .CountAsync(c => c.SoldAt != null && c.SoldAt >= from && c.SoldAt < to));
                        var sellers = await WithDb(db => db.Customers.AsNoTracking()
                            .CountAsync(c => c.CreateAt != null && c.CreateAt >= from && c.CreateAt < to && c.Type == CustomerType.Seller));
                        var buyers = await WithDb(db => db.Customers.AsNoTracking()
                            .CountAsync(c => c.CreateAt != null && c.CreateAt >= from && c.CreateAt < to && c.Type == CustomerType.Buyer));
                        result[idx] = new InsightMonthPair
                        {
                            Label = label,
                            Entries = entries,
                            Exits = exits,
                            SellerCustomers = sellers,
                            BuyerCustomers = buyers
                        };
                    }
                    finally
                    {
                        gate.Release();
                    }
                }));
            }

            if (tasks.Count > 0)
                await Task.WhenAll(tasks);

            return result.Where(x => x != null).ToList()!;
        }

        private static (DateTime start, DateTime end) GetPersianMonthBounds(
            PersianCalendar pc, DateTime relativeTo, int monthsAgo)
        {
            var year = pc.GetYear(relativeTo);
            var month = pc.GetMonth(relativeTo) - monthsAgo;
            while (month < 1) { month += 12; year--; }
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
