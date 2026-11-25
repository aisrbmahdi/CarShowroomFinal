using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace CarShowroom.Helpers
{
    public interface IMlPredictionService
    {
        bool IsReady { get; }
        bool IsTraining { get; }
        DateTime? TrainedAt { get; }
        bool TryGetCachedDashboard(out MlPredictionsViewModel? model);
        Task<MlPredictionsViewModel> GetDashboardAsync(CancellationToken ct = default);
        Task TrainAsync(bool force = false, CancellationToken ct = default);
        Task<MlWhatIfResult?> PredictWhatIfAsync(MlWhatIfForm form, CancellationToken ct = default);
    }

    /// <summary>
    /// Hybrid predictor: empirical averages (always) + FastTree only when it beats the baseline.
    /// Daily forecasts use weekday-seasonal averages (reliable) instead of fragile persisted SSA.
    /// </summary>
    public class MlPredictionService : IMlPredictionService
    {
        private const int MaxTrainRows = 40_000;
        private const int SeriesLookbackDays = 180;
        private const int ForecastHorizon = 30;
        private const string CacheKey = "perf:ml-predictions-dashboard-v6";
        private const string StatsCacheKey = "perf:ml-predictions-leaderboards-v2";
        private static readonly SemaphoreSlim TrainLock = new(1, 1);
        private static readonly PersianCalendar Pc = new();

        private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
        private readonly IMemoryCache _cache;
        private readonly ILogger<MlPredictionService> _logger;
        private readonly string _modelDir;

        private MLContext _ml = new(seed: 42);
        private ITransformer? _dwellModel;
        private PredictionEngine<CarMlRow, DwellPrediction>? _dwellEngine;
        private bool _useMlDwell;
        private double _globalMeanDwell = 20;
        private double _baselineMae = 0;
        private double? _dwellMae;
        private double? _mlMae;
        private double _saleRate30;
        private Dictionary<string, EmpStat> _byModel = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, EmpStat> _byNameModel = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, EmpStat> _byName = new(StringComparer.OrdinalIgnoreCase);
        private int _trainSampleSize;
        private DateTime? _trainedAt;
        private volatile bool _isTraining;
        private string _methodNote = "آموزش نشده";

        public bool IsReady => _trainedAt.HasValue && _trainSampleSize > 0;
        public bool IsTraining => _isTraining;
        public DateTime? TrainedAt => _trainedAt;

        public bool TryGetCachedDashboard(out MlPredictionsViewModel? model)
            => _cache.TryGetValue(CacheKey, out model) && model != null;

        public MlPredictionService(
            IDbContextFactory<ApplicationDbContext> dbFactory,
            IMemoryCache cache,
            IHostEnvironment env,
            ILogger<MlPredictionService> logger)
        {
            _dbFactory = dbFactory;
            _cache = cache;
            _logger = logger;
            _modelDir = Path.Combine(env.ContentRootPath, "App_Data", "ml");
            Directory.CreateDirectory(_modelDir);
            TryLoadMeta();
        }

        public async Task<MlPredictionsViewModel> GetDashboardAsync(CancellationToken ct = default)
        {
            if (TryGetCachedDashboard(out var cached) && cached != null)
                return cached!;

            var vm = new MlPredictionsViewModel
            {
                IsReady = IsReady,
                IsTraining = IsTraining,
                TrainedAt = _trainedAt,
                TrainSampleSize = _trainSampleSize,
                SeriesDays = SeriesLookbackDays,
                DwellMaeDays = _dwellMae,
                SaleAuc = null,
                SaleAccuracy = Math.Round(_saleRate30, 3),
                StatusMessage = BuildStatusMessage()
            };

            await using var db = await _dbFactory.CreateDbContextAsync(ct);
            if (_cache.TryGetValue("perf:parked-cars-count", out int parkedCached))
                vm.CurrentParked = parkedCached;
            else
                vm.CurrentParked = await db.Cars.AsNoTracking().CountAsync(c => c.CarPositionId == 1, ct);

            var agents = await db.Agents.AsNoTracking()
                .OrderBy(a => a.Name)
                .Select(a => new { a.Id, a.Name })
                .ToListAsync(ct);
            vm.WhatIf.Agents = agents
                .Select(a => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(a.Name, a.Id.ToString()))
                .ToList();
            vm.WhatIf.Agents.Insert(0, new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem("— انتخاب کارگزار —", ""));

            await FillLeaderboardsAsync(db, vm, ct);

            if (!IsReady)
            {
                _cache.Set(CacheKey, vm, TimeSpan.FromMinutes(3));
                return vm;
            }

            var (entries, exits) = await BuildDailySeriesAsync(db, SeriesLookbackDays, ct);
            vm.HistoryEntries = entries.TakeLast(45).Select(ToHistoryPoint).ToList();
            vm.HistoryExits = exits.TakeLast(45).Select(ToHistoryPoint).ToList();

            // Reliable forecast: weekday seasonal average (same weekday over history)
            vm.EntryForecast = WeekdaySeasonalForecast(entries, ForecastHorizon);
            vm.ExitForecast = WeekdaySeasonalForecast(exits, ForecastHorizon);
            vm.ForecastEntriesNext30 = Math.Round(vm.EntryForecast.Sum(x => x.Value), 0);
            vm.ForecastExitsNext30 = Math.Round(vm.ExitForecast.Sum(x => x.Value), 0);
            vm.ForecastNetParkedDelta30 = vm.ForecastEntriesNext30 - vm.ForecastExitsNext30;
            vm.ForecastParkedIn30 = Math.Max(0, Math.Round(vm.CurrentParked + vm.ForecastNetParkedDelta30, 0));

            var parked = await db.Cars.AsNoTracking()
                .Where(c => c.CarPositionId == 1 && c.EntryDate != null)
                .OrderBy(c => c.EntryDate)
                .Take(500)
                .Select(c => new { c.ChassisNumber, c.Name, c.Model, c.Color, c.AgentId, c.EntryDate })
                .ToListAsync(ct);

            var today = DateTime.Today;
            vm.HighRiskParked = parked.Select(c =>
            {
                var pred = PredictDwell(c.Name, c.Model, c.Color, c.AgentId, c.EntryDate!.Value);
                var already = Math.Max(0, (int)(today - c.EntryDate.Value.Date).TotalDays);
                var saleProb = PredictSaleProb30(c.Name, c.Model, already, pred);
                return new MlParkedRiskItem
                {
                    ChassisNumber = c.ChassisNumber,
                    Name = c.Name,
                    Model = c.Model,
                    Color = c.Color,
                    DaysAlreadyParked = already,
                    PredictedTotalDwellDays = pred,
                    PredictedRemainingDays = Math.Max(0, pred - already),
                    SaleProb30Days = saleProb
                };
            })
            .OrderBy(r => r.SaleProb30Days)
            .ThenByDescending(r => r.DaysAlreadyParked)
            .Take(12)
            .ToList();

            _cache.Set(CacheKey, vm, TimeSpan.FromMinutes(8));
            return vm;
        }

        public Task<MlWhatIfResult?> PredictWhatIfAsync(MlWhatIfForm form, CancellationToken ct = default)
        {
            if (!IsReady)
                return Task.FromResult<MlWhatIfResult?>(null);

            var dwell = PredictDwell(form.Name, form.Model, form.Color, form.AgentId, DateTime.Today);
            var sale = PredictSaleProb30(form.Name, form.Model, 0, dwell);
            var risk = sale < 0.35f ? "احتمالاً بیش از یک ماه در پارکینگ می‌ماند"
                : sale < 0.55f ? "ممکن است تا یک ماه بماند — پیگیری کنید"
                : "احتمال خروج در یک ماه خوب است";
            var dwellText = dwell <= 30
                ? $"حدود {dwell:0.#} روز در پارکینگ"
                : $"حدود {dwell:0.#} روز — ماندگاری بالا";

            return Task.FromResult<MlWhatIfResult?>(new MlWhatIfResult
            {
                PredictedDwellDays = Math.Max(1, dwell),
                SaleProb30Days = sale,
                Summary = $"{dwellText}. {risk}."
            });
        }

        public async Task TrainAsync(bool force = false, CancellationToken ct = default)
        {
            if (IsReady && !force && _trainedAt.HasValue && (DateTime.Now - _trainedAt.Value).TotalHours < 6)
                return;

            await TrainLock.WaitAsync(ct);
            try
            {
                if (IsReady && !force && _trainedAt.HasValue && (DateTime.Now - _trainedAt.Value).TotalHours < 6)
                    return;

                _isTraining = true;
                _cache.Remove(CacheKey);
                _cache.Remove(StatsCacheKey);
                _logger.LogInformation("Hybrid ML/stats training started");

                await using var db = await _dbFactory.CreateDbContextAsync(ct);

                var sold = await db.Cars.AsNoTracking()
                    .Where(c => c.SoldAt != null && c.EntryDate != null && c.SoldAt > c.EntryDate
                                && EF.Functions.DateDiffDay(c.EntryDate!.Value, c.SoldAt!.Value) >= 1
                                && EF.Functions.DateDiffDay(c.EntryDate!.Value, c.SoldAt!.Value) <= 365)
                    .OrderByDescending(c => c.SoldAt)
                    .Select(c => new
                    {
                        c.Name,
                        c.Model,
                        c.Color,
                        c.AgentId,
                        c.EntryDate,
                        Days = EF.Functions.DateDiffDay(c.EntryDate!.Value, c.SoldAt!.Value)
                    })
                    .Take(MaxTrainRows)
                    .ToListAsync(ct);

                if (sold.Count < 50)
                    throw new InvalidOperationException("داده فروش کافی نیست (حداقل ۵۰ نمونه).");

                _trainSampleSize = sold.Count;
                _globalMeanDwell = sold.Average(x => (double)x.Days);
                _saleRate30 = sold.Count(x => x.Days <= 30) * 1.0 / sold.Count;

                _byModel = sold
                    .GroupBy(x => Norm(x.Model))
                    .ToDictionary(g => g.Key, g => EmpStat.From(g.Select(x => (double)x.Days)), StringComparer.OrdinalIgnoreCase);
                _byName = sold
                    .GroupBy(x => Norm(x.Name))
                    .ToDictionary(g => g.Key, g => EmpStat.From(g.Select(x => (double)x.Days)), StringComparer.OrdinalIgnoreCase);
                _byNameModel = sold
                    .GroupBy(x => Key(x.Name, x.Model))
                    .ToDictionary(g => g.Key, g => EmpStat.From(g.Select(x => (double)x.Days)), StringComparer.OrdinalIgnoreCase);

                // Baseline MAE = mean abs error of empirical name+model predictor on held-out 20%
                var rnd = new Random(42);
                var shuffled = sold.OrderBy(_ => rnd.Next()).ToList();
                var testCount = Math.Max(20, shuffled.Count / 5);
                var test = shuffled.Take(testCount).ToList();
                var train = shuffled.Skip(testCount).ToList();

                var trainByNm = train.GroupBy(x => Key(x.Name, x.Model))
                    .ToDictionary(g => g.Key, g => EmpStat.From(g.Select(x => (double)x.Days)), StringComparer.OrdinalIgnoreCase);
                var trainByModel = train.GroupBy(x => Norm(x.Model))
                    .ToDictionary(g => g.Key, g => EmpStat.From(g.Select(x => (double)x.Days)), StringComparer.OrdinalIgnoreCase);
                var trainMean = train.Average(x => (double)x.Days);

                _baselineMae = test.Average(x =>
                {
                    var pred = PredictEmpirical(x.Name, x.Model, trainByNm, trainByModel, trainMean);
                    return Math.Abs(pred - x.Days);
                });

                // Train FastTree and keep only if clearly better than baseline
                var rows = train.Select(c =>
                {
                    var row = ToFeatureRow(c.Name, c.Model, c.Color, c.AgentId, c.EntryDate!.Value);
                    row.DwellDays = c.Days;
                    return row;
                }).ToList();

                _ml = new MLContext(seed: 42);
                var data = _ml.Data.LoadFromEnumerable(rows);
                var pipeline = _ml.Transforms.Conversion.MapValueToKey("NameKey", nameof(CarMlRow.Name))
                    .Append(_ml.Transforms.Conversion.MapValueToKey("ModelKey", nameof(CarMlRow.Model)))
                    .Append(_ml.Transforms.Conversion.MapValueToKey("ColorKey", nameof(CarMlRow.Color)))
                    .Append(_ml.Transforms.Categorical.OneHotEncoding(
                        new[]
                        {
                            new InputOutputColumnPair("NameEnc", "NameKey"),
                            new InputOutputColumnPair("ModelEnc", "ModelKey"),
                            new InputOutputColumnPair("ColorEnc", "ColorKey")
                        }))
                    .Append(_ml.Transforms.Concatenate("Features",
                        "NameEnc", "ModelEnc", "ColorEnc",
                        nameof(CarMlRow.AgentId), nameof(CarMlRow.EntryMonth),
                        nameof(CarMlRow.EntryDow), nameof(CarMlRow.PersianMonth)))
                    .Append(_ml.Transforms.NormalizeMinMax("Features"))
                    .Append(_ml.Regression.Trainers.FastTree(
                        labelColumnName: nameof(CarMlRow.DwellDays),
                        featureColumnName: "Features",
                        numberOfLeaves: 40,
                        numberOfTrees: 120,
                        minimumExampleCountPerLeaf: 20,
                        learningRate: 0.15));

                _dwellModel = pipeline.Fit(data);
                _dwellEngine = _ml.Model.CreatePredictionEngine<CarMlRow, DwellPrediction>(_dwellModel);

                _mlMae = test.Average(x =>
                {
                    var row = ToFeatureRow(x.Name, x.Model, x.Color, x.AgentId, x.EntryDate!.Value);
                    var pred = _dwellEngine.Predict(row).Score;
                    if (float.IsNaN(pred) || pred < 1) pred = (float)trainMean;
                    return Math.Abs(pred - x.Days);
                });

                // Use ML only if it beats baseline by at least 5%
                _useMlDwell = _mlMae < _baselineMae * 0.95;
                _dwellMae = Math.Round(_useMlDwell ? _mlMae.Value : _baselineMae, 2);
                _methodNote = _useMlDwell
                    ? $"ترکیب ML+آمار (MAE مدل {_mlMae:0.#} بهتر از پایه {_baselineMae:0.#})"
                    : $"میانگین تجربی (ML کمکی نبود: MAE مدل {_mlMae:0.#} ≈ پایه {_baselineMae:0.#})";

                if (_useMlDwell && _dwellModel != null)
                {
                    try { _ml.Model.Save(_dwellModel, null, Path.Combine(_modelDir, "dwell-v2.zip")); }
                    catch (Exception ex) { _logger.LogWarning(ex, "Could not save dwell model"); }
                }
                else
                {
                    try { File.Delete(Path.Combine(_modelDir, "dwell-v2.zip")); } catch { /* ignore */ }
                    _dwellModel = null;
                    _dwellEngine = null;
                }

                SaveMeta();
                _trainedAt = DateTime.Now;
                _cache.Remove(CacheKey);
                _logger.LogInformation(
                    "Training done. Samples={N}, BaselineMAE={B:0.##}, MlMAE={M:0.##}, UseMl={U}",
                    _trainSampleSize, _baselineMae, _mlMae, _useMlDwell);
            }
            finally
            {
                _isTraining = false;
                TrainLock.Release();
            }
        }

        private float PredictDwell(string? name, string? model, string? color, int? agentId, DateTime entry)
        {
            var emp = PredictEmpirical(name, model, _byNameModel, _byModel, _globalMeanDwell);
            if (!_useMlDwell || _dwellEngine == null)
                return (float)Math.Clamp(emp, 1, 365);

            var row = ToFeatureRow(name, model, color, agentId, entry);
            var ml = _dwellEngine.Predict(row).Score;
            if (float.IsNaN(ml) || ml < 1 || ml > 400)
                return (float)Math.Clamp(emp, 1, 365);

            // Shrinkage blend: trust empirical more when group has many samples
            var key = Key(name, model);
            var n = _byNameModel.TryGetValue(key, out var s) ? s.Count : 0;
            var wEmp = Math.Clamp(n / 40.0, 0.35, 0.85);
            return (float)Math.Clamp(wEmp * emp + (1 - wEmp) * ml, 1, 365);
        }

        private float PredictSaleProb30(string? name, string? model, int daysAlreadyParked, float predictedDwell)
        {
            // Survival-style: if already parked past predicted dwell → low remaining chance
            if (daysAlreadyParked >= 30)
                return 0.08f;

            var remainingTo30 = 30 - daysAlreadyParked;
            // Empirical rate for this segment
            var key = Key(name, model);
            double rate = _saleRate30;
            if (_byNameModel.TryGetValue(key, out var nm) && nm.Count >= 8)
                rate = nm.RateWithin30;
            else if (_byModel.TryGetValue(Norm(model), out var m) && m.Count >= 15)
                rate = m.RateWithin30;

            // Adjust: longer predicted dwell → lower 30-day sale chance
            var dwellFactor = predictedDwell <= 30
                ? 1.0
                : Math.Clamp(30.0 / predictedDwell, 0.15, 1.0);
            // Already long-parked → harder to sell within remaining window
            var ageFactor = Math.Clamp(remainingTo30 / 30.0, 0.2, 1.0);
            return (float)Math.Clamp(rate * dwellFactor * ageFactor, 0.02, 0.95);
        }

        private static double PredictEmpirical(
            string? name,
            string? model,
            Dictionary<string, EmpStat> byNm,
            Dictionary<string, EmpStat> byModel,
            double globalMean)
        {
            var key = Key(name, model);
            if (byNm.TryGetValue(key, out var nm) && nm.Count >= 5)
                return Shrink(nm.Mean, globalMean, nm.Count);
            if (byModel.TryGetValue(Norm(model), out var m) && m.Count >= 10)
                return Shrink(m.Mean, globalMean, m.Count);
            return globalMean;
        }

        private static double Shrink(double mean, double global, int n)
        {
            // Bayesian-ish shrink toward global when few samples
            var w = n / (n + 15.0);
            return w * mean + (1 - w) * global;
        }

        private static List<MlDailyForecastPoint> WeekdaySeasonalForecast(
            List<(DateTime Date, float Value)> history, int horizon)
        {
            var result = new List<MlDailyForecastPoint>();
            if (history.Count == 0) return result;

            // Average by DayOfWeek from last 12 weeks
            var recent = history.TakeLast(Math.Min(history.Count, 84)).ToList();
            var byDow = recent
                .GroupBy(x => x.Date.DayOfWeek)
                .ToDictionary(g => g.Key, g => g.Average(x => x.Value));
            var overall = recent.Average(x => x.Value);

            var start = history.Last().Date.Date.AddDays(1);
            for (var i = 0; i < horizon; i++)
            {
                var d = start.AddDays(i);
                var avg = byDow.TryGetValue(d.DayOfWeek, out var v) ? v : overall;
                // Mild trend from last 14 vs previous 14 days
                var trend = 1.0;
                if (history.Count >= 28)
                {
                    var last14 = history.TakeLast(14).Average(x => x.Value);
                    var prev14 = history.Skip(Math.Max(0, history.Count - 28)).Take(14).Average(x => x.Value);
                    if (prev14 > 0.5)
                        trend = Math.Clamp(last14 / prev14, 0.7, 1.35);
                }

                var forecast = (float)Math.Max(0, Math.Round(avg * trend, 1));
                result.Add(new MlDailyForecastPoint
                {
                    Date = d,
                    Label = ShortPersian(d),
                    Value = forecast,
                    Lower = (float)Math.Max(0, forecast * 0.75),
                    Upper = forecast * 1.25f
                });
            }
            return result;
        }

        private async Task<(List<(DateTime Date, float Value)> Entries, List<(DateTime Date, float Value)> Exits)>
            BuildDailySeriesAsync(ApplicationDbContext db, int days, CancellationToken ct)
        {
            var end = DateTime.Today;
            var start = end.AddDays(-days + 1);

            var entryGroups = await db.Cars.AsNoTracking()
                .Where(c => c.EntryDate != null && c.EntryDate >= start && c.EntryDate < end.AddDays(1))
                .GroupBy(c => c.EntryDate!.Value.Date)
                .Select(g => new { Day = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            var exitGroups = await db.Cars.AsNoTracking()
                .Where(c => c.SoldAt != null && c.SoldAt >= start && c.SoldAt < end.AddDays(1))
                .GroupBy(c => c.SoldAt!.Value.Date)
                .Select(g => new { Day = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            var entryMap = entryGroups.ToDictionary(x => x.Day, x => (float)x.Count);
            var exitMap = exitGroups.ToDictionary(x => x.Day, x => (float)x.Count);
            var entries = new List<(DateTime, float)>();
            var exits = new List<(DateTime, float)>();
            for (var d = start; d <= end; d = d.AddDays(1))
            {
                entries.Add((d.Date, entryMap.GetValueOrDefault(d.Date)));
                exits.Add((d.Date, exitMap.GetValueOrDefault(d.Date)));
            }
            return (entries, exits);
        }

        private async Task FillLeaderboardsAsync(ApplicationDbContext db, MlPredictionsViewModel vm, CancellationToken ct)
        {
            if (_cache.TryGetValue(StatsCacheKey, out LeaderboardCache? lb) && lb != null)
            {
                vm.TopAgentsAtPeak = lb.TopAgentsPeak;
                vm.TopAgentsByCars = lb.TopAgents;
                vm.TopOwnersAtPeak = lb.TopOwnersPeak;
                vm.TopOwnersByCars = lb.TopOwners;
                vm.TopSellingCars = lb.TopSelling;
                vm.LeastSellingCars = lb.LeastSelling;
                return;
            }

            await FillTopAgentsAsync(db, vm, ct);
            await FillTopOwnersAsync(db, vm, ct);
            await FillCarSalesStatsAsync(db, vm, ct);

            _cache.Set(StatsCacheKey, new LeaderboardCache
            {
                TopAgentsPeak = vm.TopAgentsAtPeak,
                TopAgents = vm.TopAgentsByCars,
                TopOwnersPeak = vm.TopOwnersAtPeak,
                TopOwners = vm.TopOwnersByCars,
                TopSelling = vm.TopSellingCars,
                LeastSelling = vm.LeastSellingCars
            }, TimeSpan.FromMinutes(10));
        }

        private sealed class LeaderboardCache
        {
            public List<MlAgentStatItem> TopAgentsPeak { get; set; } = new();
            public List<MlAgentStatItem> TopAgents { get; set; } = new();
            public List<MlOwnerStatItem> TopOwnersPeak { get; set; } = new();
            public List<MlOwnerStatItem> TopOwners { get; set; } = new();
            public List<MlCarSalesStatItem> TopSelling { get; set; } = new();
            public List<MlCarSalesStatItem> LeastSelling { get; set; } = new();
        }

        /// <summary>حداقل N رتبه — اگر رتبهٔ N مساوی بود، همهٔ مساوی‌ها را هم برگردان.</summary>
        private static List<T> TakeTopWithTies<T>(IReadOnlyList<T> sorted, Func<T, int> score, int minSlots = 5, bool ascending = false)
        {
            if (sorted.Count == 0) return new List<T>();
            if (sorted.Count <= minSlots) return sorted.ToList();
            var cutoff = score(sorted[minSlots - 1]);
            return ascending
                ? sorted.Where(x => score(x) <= cutoff).ToList()
                : sorted.Where(x => score(x) >= cutoff).ToList();
        }

        private async Task FillTopAgentsAsync(ApplicationDbContext db, MlPredictionsViewModel vm, CancellationToken ct)
        {
            var grouped = await db.Cars.AsNoTracking()
                .Where(c => c.AgentId != null)
                .GroupBy(c => c.AgentId!.Value)
                .Select(g => new
                {
                    AgentId = g.Key,
                    Total = g.Count(),
                    Parked = g.Count(c => c.CarPositionId == 1)
                })
                .ToListAsync(ct);

            if (grouped.Count == 0) return;

            var sorted = grouped
                .OrderByDescending(x => x.Total)
                .ThenByDescending(x => x.Parked)
                .ThenBy(x => x.AgentId)
                .ToList();

            var maxTotal = sorted[0].Total;
            var peak = sorted.Where(x => x.Total == maxTotal).ToList();
            var top = TakeTopWithTies(sorted, x => x.Total, 5);

            var ids = peak.Concat(top).Select(x => x.AgentId).Distinct().ToList();
            var names = await db.Agents.AsNoTracking()
                .Where(a => ids.Contains(a.Id))
                .Select(a => new { a.Id, a.Name })
                .ToListAsync(ct);
            var nameMap = names.ToDictionary(a => a.Id, a => a.Name);

            vm.TopAgentsAtPeak = peak.Select(g => new MlAgentStatItem
            {
                AgentId = g.AgentId,
                AgentName = nameMap.TryGetValue(g.AgentId, out var n) ? n : $"کارگزار #{g.AgentId}",
                TotalCars = g.Total,
                CurrentlyParked = g.Parked
            }).ToList();

            vm.TopAgentsByCars = top.Select(g => new MlAgentStatItem
            {
                AgentId = g.AgentId,
                AgentName = nameMap.TryGetValue(g.AgentId, out var n) ? n : $"کارگزار #{g.AgentId}",
                TotalCars = g.Total,
                CurrentlyParked = g.Parked
            }).ToList();
        }

        private async Task FillTopOwnersAsync(ApplicationDbContext db, MlPredictionsViewModel vm, CancellationToken ct)
        {
            var grouped = await db.Cars.AsNoTracking()
                .Where(c => c.Owner != null && c.Owner.Trim() != "")
                .GroupBy(c => c.Owner!.Trim())
                .Select(g => new
                {
                    Owner = g.Key,
                    Total = g.Count(),
                    Parked = g.Count(c => c.CarPositionId == 1)
                })
                .ToListAsync(ct);

            if (grouped.Count == 0) return;

            var sorted = grouped
                .OrderByDescending(x => x.Total)
                .ThenByDescending(x => x.Parked)
                .ThenBy(x => x.Owner, StringComparer.Ordinal)
                .ToList();

            var maxTotal = sorted[0].Total;
            var peak = sorted.Where(x => x.Total == maxTotal).ToList();
            var top = TakeTopWithTies(sorted, x => x.Total, 5);

            vm.TopOwnersAtPeak = peak.Select(g => new MlOwnerStatItem
            {
                OwnerName = g.Owner,
                TotalCars = g.Total,
                CurrentlyParked = g.Parked
            }).ToList();

            vm.TopOwnersByCars = top.Select(g => new MlOwnerStatItem
            {
                OwnerName = g.Owner,
                TotalCars = g.Total,
                CurrentlyParked = g.Parked
            }).ToList();
        }

        private async Task FillCarSalesStatsAsync(ApplicationDbContext db, MlPredictionsViewModel vm, CancellationToken ct)
        {
            const int minEntriesForLeast = 3;
            const int topN = 5;

            var grouped = await db.Cars.AsNoTracking()
                .Where(c => c.Name != "")
                .GroupBy(c => c.Name)
                .Select(g => new
                {
                    Name = g.Key,
                    Entries = g.Count(),
                    Sales = g.Count(c => c.SoldAt != null)
                })
                .ToListAsync(ct);

            if (grouped.Count == 0) return;

            vm.TopSellingCars = TakeTopWithTies(
                grouped
                    .OrderByDescending(x => x.Sales)
                    .ThenByDescending(x => x.Entries)
                    .ThenBy(x => x.Name, StringComparer.Ordinal)
                    .ToList(),
                x => x.Sales,
                topN)
                .Select(x => new MlCarSalesStatItem
                {
                    Name = x.Name,
                    SalesCount = x.Sales,
                    EntryCount = x.Entries
                })
                .ToList();

            var leastPool = grouped.Where(x => x.Entries >= minEntriesForLeast).ToList();
            if (leastPool.Count == 0)
                leastPool = grouped.Where(x => x.Entries >= 2).ToList();
            if (leastPool.Count == 0)
                leastPool = grouped;

            var leastSorted = leastPool
                .OrderBy(x => x.Sales)
                .ThenByDescending(x => x.Entries)
                .ThenBy(x => x.Name, StringComparer.Ordinal)
                .ToList();

            vm.LeastSellingCars = TakeTopWithTies(leastSorted, x => x.Sales, topN, ascending: true)
                .Select(x => new MlCarSalesStatItem
                {
                    Name = x.Name,
                    SalesCount = x.Sales,
                    EntryCount = x.Entries
                })
                .ToList();
        }

        private string BuildStatusMessage()
        {
            if (IsTraining) return "در حال محاسبه پیش‌بینی…";
            if (!IsReady) return "هنوز پیش‌بینی آماده نیست — مدیر یک‌بار «به‌روزرسانی» را بزند";
            if (_useMlDwell)
                return "پیش‌بینی بر اساس تاریخچه فروش شما (محاسبه هوشمند)";
            return "پیش‌بینی بر اساس میانگین فروش‌های قبلی شما";
        }

        private static CarMlRow ToFeatureRow(string? name, string? model, string? color, int? agentId, DateTime entry)
            => new()
            {
                Name = Norm(name),
                Model = Norm(model),
                Color = Norm(color),
                AgentId = agentId ?? 0,
                EntryMonth = entry.Month,
                EntryDow = (float)entry.DayOfWeek,
                PersianMonth = Pc.GetMonth(entry)
            };

        private static string Norm(string? s)
            => string.IsNullOrWhiteSpace(s) ? "نامشخص" : s.Trim();

        private static string Key(string? name, string? model)
            => Norm(name) + "|" + Norm(model);

        private static MlDailyForecastPoint ToHistoryPoint((DateTime Date, float Value) x)
            => new() { Date = x.Date, Label = ShortPersian(x.Date), Value = x.Value };

        private static string ShortPersian(DateTime d)
            => $"{Pc.GetMonth(d)}/{Pc.GetDayOfMonth(d):D2}";

        private void SaveMeta()
        {
            try
            {
                var lines = new List<string>
                {
                    $"trained={_trainedAt:o}",
                    $"samples={_trainSampleSize}",
                    $"globalMean={_globalMeanDwell.ToString(CultureInfo.InvariantCulture)}",
                    $"saleRate30={_saleRate30.ToString(CultureInfo.InvariantCulture)}",
                    $"baselineMae={_baselineMae.ToString(CultureInfo.InvariantCulture)}",
                    $"mlMae={(_mlMae ?? 0).ToString(CultureInfo.InvariantCulture)}",
                    $"useMl={_useMlDwell}",
                    $"dwellMae={(_dwellMae ?? 0).ToString(CultureInfo.InvariantCulture)}",
                    $"method={_methodNote}"
                };
                foreach (var kv in _byModel)
                    lines.Add($"m|{kv.Key}|{kv.Value.Serialize()}");
                foreach (var kv in _byName)
                    lines.Add($"n|{kv.Key}|{kv.Value.Serialize()}");
                foreach (var kv in _byNameModel)
                    lines.Add($"nm|{kv.Key}|{kv.Value.Serialize()}");
                File.WriteAllLines(Path.Combine(_modelDir, "stats-v2.txt"), lines);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not save stats meta");
            }
        }

        private void TryLoadMeta()
        {
            try
            {
                var path = Path.Combine(_modelDir, "stats-v2.txt");
                if (!File.Exists(path)) return;
                var byModel = new Dictionary<string, EmpStat>(StringComparer.OrdinalIgnoreCase);
                var byName = new Dictionary<string, EmpStat>(StringComparer.OrdinalIgnoreCase);
                var byNm = new Dictionary<string, EmpStat>(StringComparer.OrdinalIgnoreCase);

                foreach (var line in File.ReadAllLines(path))
                {
                    if (line.StartsWith("trained=") && DateTime.TryParse(line[8..], null, DateTimeStyles.RoundtripKind, out var at))
                        _trainedAt = at;
                    else if (line.StartsWith("samples=") && int.TryParse(line[8..], out var n))
                        _trainSampleSize = n;
                    else if (line.StartsWith("globalMean=") && double.TryParse(line[11..], NumberStyles.Any, CultureInfo.InvariantCulture, out var gm))
                        _globalMeanDwell = gm;
                    else if (line.StartsWith("saleRate30=") && double.TryParse(line[11..], NumberStyles.Any, CultureInfo.InvariantCulture, out var sr))
                        _saleRate30 = sr;
                    else if (line.StartsWith("baselineMae=") && double.TryParse(line[12..], NumberStyles.Any, CultureInfo.InvariantCulture, out var bm))
                        _baselineMae = bm;
                    else if (line.StartsWith("mlMae=") && double.TryParse(line[6..], NumberStyles.Any, CultureInfo.InvariantCulture, out var mm))
                        _mlMae = mm;
                    else if (line.StartsWith("useMl=") && bool.TryParse(line[6..], out var um))
                        _useMlDwell = um;
                    else if (line.StartsWith("dwellMae=") && double.TryParse(line[9..], NumberStyles.Any, CultureInfo.InvariantCulture, out var dm))
                        _dwellMae = dm;
                    else if (line.StartsWith("method="))
                        _methodNote = line[7..];
                    else if (line.StartsWith("m|"))
                    {
                        var p = line.Split('|', 3);
                        if (p.Length == 3) byModel[p[1]] = EmpStat.Parse(p[2]);
                    }
                    else if (line.StartsWith("n|"))
                    {
                        var p = line.Split('|', 3);
                        if (p.Length == 3) byName[p[1]] = EmpStat.Parse(p[2]);
                    }
                    else if (line.StartsWith("nm|"))
                    {
                        var p = line.Split('|', 3);
                        if (p.Length == 3) byNm[p[1]] = EmpStat.Parse(p[2]);
                    }
                }

                _byModel = byModel;
                _byName = byName;
                _byNameModel = byNm;

                var dwellZip = Path.Combine(_modelDir, "dwell-v2.zip");
                if (_useMlDwell && File.Exists(dwellZip))
                {
                    _dwellModel = _ml.Model.Load(dwellZip, out _);
                    _dwellEngine = _ml.Model.CreatePredictionEngine<CarMlRow, DwellPrediction>(_dwellModel);
                }
                else
                {
                    _useMlDwell = false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load stats meta");
            }
        }

        private sealed class EmpStat
        {
            public double Mean { get; init; }
            public int Count { get; init; }
            public double RateWithin30 { get; init; }

            public static EmpStat From(IEnumerable<double> days)
            {
                var list = days.ToList();
                return new EmpStat
                {
                    Mean = list.Average(),
                    Count = list.Count,
                    RateWithin30 = list.Count(d => d <= 30) * 1.0 / list.Count
                };
            }

            public string Serialize()
                => $"{Mean.ToString(CultureInfo.InvariantCulture)};{Count};{RateWithin30.ToString(CultureInfo.InvariantCulture)}";

            public static EmpStat Parse(string s)
            {
                var p = s.Split(';');
                return new EmpStat
                {
                    Mean = double.Parse(p[0], CultureInfo.InvariantCulture),
                    Count = int.Parse(p[1]),
                    RateWithin30 = p.Length > 2 ? double.Parse(p[2], CultureInfo.InvariantCulture) : 0.5
                };
            }
        }

        private sealed class CarMlRow
        {
            public string Name { get; set; } = "";
            public string Model { get; set; } = "";
            public string Color { get; set; } = "";
            public float AgentId { get; set; }
            public float EntryMonth { get; set; }
            public float EntryDow { get; set; }
            public float PersianMonth { get; set; }
            public float DwellDays { get; set; }
        }

        private sealed class DwellPrediction
        {
            [ColumnName("Score")]
            public float Score { get; set; }
        }
    }
}
