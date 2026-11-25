using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using Microsoft.Extensions.Logging;

namespace CarShowroom.Controllers
{
    /// <summary>Excel reports, business insights, and ML predictions.</summary>
    /// <summary>Excel reports, business insights, and ML predictions.</summary>
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ReportsController> _logger;
        private readonly IBusinessInsightsService _insights;
        private readonly IMlPredictionService _ml;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IListCountCache _countCache;

        public ReportsController(
            ApplicationDbContext context,
            ILogger<ReportsController> logger,
            IBusinessInsightsService insights,
            IMlPredictionService ml,
            IServiceScopeFactory scopeFactory,
            IListCountCache countCache)
        {
            _context = context;
            _logger = logger;
            _insights = insights;
            _ml = ml;
            _scopeFactory = scopeFactory;
            _countCache = countCache;
        }

        // ==================== صفحه اصلی گزارشات ====================
        /// <summary>Report hub (sales, cars, customers, sold, insights, predictions).</summary>
        [HttpGet]
        public IActionResult Index()
        {
            _logger.LogInformation("===== REPORTS INDEX ACTION CALLED =====");
            ViewBag.Message = "Reports Index page loaded successfully";
            return View();
        }

        // ==================== بینش کسب‌وکار ====================
        [HttpGet]
        public async Task<IActionResult> Insights(string range = "1", string? from = null, string? to = null, bool refresh = false)
        {
            var query = new InsightQuery { Range = range, FromPersian = from, ToPersian = to };
            ViewBag.InsightQuery = query;

            if (refresh)
            {
                var model = await _insights.GetAsync(query, forceRefresh: true);
                TempData["Success"] = "آمار بینش کسب‌وکار به‌روزرسانی شد";
                ViewBag.DeferredInsights = false;
                return View(model);
            }

            if (_insights.TryGetCached(query, out var cached) && cached != null)
            {
                ViewBag.DeferredInsights = false;
                return View(cached);
            }

            ViewBag.DeferredInsights = true;
            WarmInsightsInBackground(query);
            var (_, _, label) = _insights.ResolveRange(query);
            return View(new BusinessInsightsViewModel
            {
                GeneratedAt = DateTime.Now,
                Range = query.Range,
                FromPersian = from,
                ToPersian = to,
                RangeLabel = label
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> SaveBusinessPlan(BusinessPlanEditModel model)
        {
            if (model == null) model = new BusinessPlanEditModel();
            await _insights.SavePlanSettingsAsync(model);
            TempData["Success"] = "اهداف و ظرفیت کسب‌وکار ذخیره شد";
            return RedirectToAction(nameof(Insights), new
            {
                range = model.Range ?? "1",
                from = model.From,
                to = model.To,
                refresh = true
            });
        }

        // ==================== پیش‌بینی یادگیری ماشین ====================
        [HttpGet]
        public IActionResult Predictions()
        {
            if (_ml.TryGetCachedDashboard(out var cached) && cached != null)
            {
                ViewBag.DeferredPredictions = false;
                return View(cached);
            }

            ViewBag.DeferredPredictions = true;
            WarmPredictionsInBackground();
            return View(new MlPredictionsViewModel
            {
                IsReady = _ml.IsReady,
                IsTraining = _ml.IsTraining,
                TrainedAt = _ml.TrainedAt,
                StatusMessage = "در حال آماده‌سازی آمار پیش‌بینی…"
            });
        }

        [HttpGet]
        public IActionResult PredictionsData()
        {
            if (_ml.TryGetCachedDashboard(out _))
                return Json(new { ready = true });

            WarmPredictionsInBackground();
            return Json(new { ready = false });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        [RequestSizeLimit(10_000_000)]
        public async Task<IActionResult> TrainPredictions(bool force = true)
        {
            if (_ml.IsTraining)
            {
                TempData["Success"] = "محاسبه در حال انجام است — چند لحظه دیگر صفحه را تازه کنید";
                return RedirectToAction(nameof(Predictions), new { waiting = 1 });
            }

            try
            {
                // Wait until finished so one click = calculate + show (no manual refresh)
                await _ml.TrainAsync(force: force);
                TempData["Success"] = "محاسبه تمام شد — نتیجه زیر نمایش داده شده است";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ML training failed");
                TempData["Error"] = "محاسبه انجام نشد: " + ex.Message;
            }

            return RedirectToAction(nameof(Predictions));
        }

        [HttpGet]
        public IActionResult PredictionsStatus()
        {
            return Json(new
            {
                ready = _ml.IsReady,
                training = _ml.IsTraining,
                trainedAt = _ml.TrainedAt
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PredictWhatIf(MlWhatIfForm form)
        {
            if (!_ml.IsReady)
            {
                TempData["Error"] = "ابتدا مدل را آموزش دهید";
                return RedirectToAction(nameof(Predictions));
            }

            form ??= new MlWhatIfForm();
            var dash = await _ml.GetDashboardAsync();
            var agents = dash.WhatIf.Agents;
            dash.WhatIf = form;
            dash.WhatIf.Agents = agents;
            dash.WhatIfResult = await _ml.PredictWhatIfAsync(form);
            return View("Predictions", dash);
        }

        [HttpGet]
        public IActionResult InsightsData(string range = "1", string? from = null, string? to = null)
        {
            var query = new InsightQuery { Range = range, FromPersian = from, ToPersian = to };
            if (_insights.TryGetCached(query, out _))
                return Json(new { ready = true });

            WarmInsightsInBackground(query);
            return Json(new { ready = false });
        }

        [HttpGet]
        public async Task<IActionResult> ExportInsightsExcel(string range = "1", string? from = null, string? to = null)
        {
            var query = new InsightQuery { Range = range, FromPersian = from, ToPersian = to };
            var stats = await _insights.GetAsync(query);
            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("Insights");
            sheet.View.RightToLeft = true;

            sheet.Cells[1, 1].Value = "بینش کسب‌وکار — جهان خودرو";
            sheet.Cells[1, 1].Style.Font.Bold = true;
            sheet.Cells[2, 1].Value = "بازه";
            sheet.Cells[2, 2].Value = stats.RangeLabel;
            sheet.Cells[3, 1].Value = "زمان تولید";
            sheet.Cells[3, 2].Value = stats.GeneratedAt.ToString("yyyy/MM/dd HH:mm");

            var row = 5;
            void Add(string label, object value)
            {
                sheet.Cells[row, 1].Value = label;
                sheet.Cells[row, 2].Value = value;
                row++;
            }

            Add("ورود در بازه", stats.FunnelEntered);
            Add("در پارکینگ (فعلی)", stats.FunnelParked);
            Add("خروج در بازه", stats.FunnelSold);
            Add("مدارک در بازه", stats.FunnelDocumented);
            Add("پوشش مدارک %", stats.DocumentCoveragePct);
            Add("میانگین ماندگاری (روز)", stats.AvgParkingDays);
            Add("میانگین تاخیر سند (روز)", stats.AvgDocDelayDays);
            Add("پارکینگ طولانی‌مدت", stats.SlowParkedCount);
            Add("پیش‌بینی پارکینگ ۳۰ روز", stats.ForecastParkedIn30Days);
            Add("پیش‌بینی پارکینگ ۶۰ روز", stats.ForecastParkedIn60Days);
            Add("پیش‌بینی پارکینگ ۹۰ روز", stats.ForecastParkedIn90Days);
            Add("ظرفیت پارکینگ", stats.ParkingCapacity);
            Add("روز تا ظرفیت", stats.DaysUntilCapacity ?? 0);
            Add("انباشت مدارک", stats.DocBacklogCount);
            Add("انباشت مدارک ۳۰روز", stats.DocBacklogForecast30);
            Add("مشتری جدید", stats.NewCustomersInRange);
            Add("مشتری تکراری", stats.RepeatCustomers);
            Add("مشتری خاموش", stats.InactiveCustomersCount);
            Add("فروشنده در بازه", stats.SellerCustomersInRange);
            Add("خریدار در بازه", stats.BuyerCustomersInRange);

            row += 1;
            sheet.Cells[row, 1].Value = "کارگزاران";
            sheet.Cells[row, 1].Style.Font.Bold = true;
            row++;
            foreach (var a in stats.TopAgents)
            {
                sheet.Cells[row, 1].Value = a.AgentName;
                sheet.Cells[row, 2].Value = a.Entries;
                sheet.Cells[row, 3].Value = a.Exits;
                sheet.Cells[row, 4].Value = a.Documents;
                row++;
            }

            if (sheet.Dimension != null)
                sheet.Cells[sheet.Dimension.Address].AutoFitColumns();

            var bytes = package.GetAsByteArray();
            return File(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"insights-{DateTime.Now:yyyyMMdd-HHmm}.xlsx");
        }

        /// <summary>Drill-down list for insights clicks.</summary>
        [HttpGet]
        public async Task<IActionResult> InsightDrilldown(
            string? type,
            int? agentId,
            string? name,
            string? model,
            string? province,
            bool slow = false,
            string range = "1",
            string? from = null,
            string? to = null)
        {
            var query = new InsightQuery { Range = range, FromPersian = from, ToPersian = to };
            var (start, end, label) = _insights.ResolveRange(query);
            ViewBag.TitleText = "جزئیات بینش";
            ViewBag.RangeLabel = label;
            ViewBag.BackRange = range;
            ViewBag.BackFrom = from;
            ViewBag.BackTo = to;

            if (type == "inactive")
            {
                var inactiveBefore = DateTime.Today.AddMonths(-6);
                var recentIds = await _context.CustomerCars.AsNoTracking()
                    .Where(cc => cc.AssignedAt != null && cc.AssignedAt >= inactiveBefore)
                    .Select(cc => cc.CustomerId).Distinct().ToListAsync();
                var customers = await _context.Customers.AsNoTracking()
                    .Where(c => (c.CreateAt == null || c.CreateAt < inactiveBefore) && !recentIds.Contains(c.Id))
                    .OrderBy(c => c.CreateAt).Take(100).ToListAsync();
                ViewBag.TitleText = "مشتریان خاموش";
                return View("InsightDrilldownCustomers", customers);
            }

            var cars = _context.Cars.AsNoTracking().AsQueryable();
            if (slow)
            {
                var slowBefore = DateTime.Today.AddDays(-60);
                cars = cars.Where(c => c.CarPositionId == 1 && c.EntryDate != null && c.EntryDate < slowBefore);
                ViewBag.TitleText = "خودروهای راکد پارکینگ";
            }
            else
            {
                cars = cars.Where(c => c.EntryDate != null && c.EntryDate >= start && c.EntryDate <= end);
            }

            if (agentId.HasValue)
            {
                cars = cars.Where(c => c.AgentId == agentId);
                var agentName = await _context.Agents.AsNoTracking()
                    .Where(a => a.Id == agentId).Select(a => a.Name).FirstOrDefaultAsync();
                ViewBag.TitleText = $"خودروهای کارگزار: {agentName}";
            }
            if (!string.IsNullOrWhiteSpace(name))
            {
                cars = cars.Where(c => c.Name == name);
                ViewBag.TitleText = $"خودروها با نام: {name}";
            }
            if (!string.IsNullOrWhiteSpace(model))
            {
                cars = cars.Where(c => c.Model == model);
                ViewBag.TitleText = $"خودروها با مدل: {model}";
            }
            if (!string.IsNullOrWhiteSpace(province))
            {
                var code = province.Replace("کد ", "").Trim();
                cars = cars.Where(c => c.LicensePlate != null && c.LicensePlate.EndsWith(" " + code));
                ViewBag.TitleText = $"پلاک‌های استان {code}";
            }

            var ordered = cars.OrderByDescending(c => c.EntryDate);
            var keys = await ordered.Take(100).Select(c => c.ChassisNumber).ToListAsync();
            var list = keys.Count == 0
                ? new List<Car>()
                : await _context.Cars.AsNoTracking()
                    .Where(c => keys.Contains(c.ChassisNumber))
                    .Include(c => c.Agent)
                    .Include(c => c.CarPosition)
                    .AsSplitQuery()
                    .ToListAsync();
            var map = list.ToDictionary(c => c.ChassisNumber);
            var orderedList = keys.Where(map.ContainsKey).Select(k => map[k]).ToList();
            return View(orderedList);
        }

        private void WarmInsightsInBackground(InsightQuery query)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var svc = scope.ServiceProvider.GetRequiredService<IBusinessInsightsService>();
                    await svc.GetAsync(query);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Background insights warm-up failed");
                }
            });
        }

        private void WarmPredictionsInBackground()
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var ml = scope.ServiceProvider.GetRequiredService<IMlPredictionService>();
                    await ml.GetDashboardAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Background predictions warm-up failed");
                }
            });
        }

        // ==================== گزارش مدارک (با تاریخ شمسی) ====================
        [HttpGet]
        public async Task<IActionResult> SalesReport(
            string fromDate,
            string toDate,
            string searchCustomer,
            string searchCar,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            DateTime? gregorianFrom = null;
            DateTime? gregorianTo = null;

            if (!string.IsNullOrEmpty(fromDate))
            {
                gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (!gregorianFrom.HasValue)
                {
                    TempData["Error"] = "تاریخ شروع نامعتبر است. فرمت صحیح: 1404/01/15";
                    return RedirectToAction(nameof(Index));
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                gregorianTo = ConvertPersianToGregorian(toDate);
                if (!gregorianTo.HasValue)
                {
                    TempData["Error"] = "تاریخ پایان نامعتبر است. فرمت صحیح: 1404/01/15";
                    return RedirectToAction(nameof(Index));
                }
            }

            // Lean filter query first — Includes only for the current page keys.
            var filtered = _context.Documents.AsNoTracking().AsQueryable();

            if (gregorianFrom.HasValue && gregorianTo.HasValue)
            {
                filtered = filtered.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }
            else if (gregorianFrom.HasValue)
            {
                filtered = filtered.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value);
            }
            else if (gregorianTo.HasValue)
            {
                filtered = filtered.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }

            if (!string.IsNullOrEmpty(searchCustomer))
            {
                filtered = filtered.WhereCustomerNationalStartsWith(
                    _context.Customers.AsNoTracking(), searchCustomer);
            }

            if (!string.IsNullOrEmpty(searchCar))
            {
                filtered = filtered.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(searchCar));
            }

            var noFilter = string.IsNullOrEmpty(fromDate) && string.IsNullOrEmpty(toDate)
                && string.IsNullOrEmpty(searchCustomer) && string.IsNullOrEmpty(searchCar);
            var countKey = noFilter
                ? ListCountKeys.DocumentsAll
                : ListCountKeys.ReportsSalesPrefix
                    + (fromDate ?? "") + "|" + (toDate ?? "") + "|"
                    + (searchCustomer ?? "") + "|" + (searchCar ?? "");
            var (precomputedCount, countTask) = _countCache.ResolveForSeek(
                countKey,
                () => filtered.CountAsync(),
                after,
                before,
                seconds: noFilter ? 45 : 90);

            var result = await PaginatedList<Document>.CreateByKeySeekAsync(
                filtered,
                d => d.Id,
                id => id.ToString(),
                s => int.Parse(s),
                async ids => await _context.Documents
                    .AsNoTracking()
                    .Where(d => ids.Contains(d.Id))
                    .Select(d => new Document
                    {
                        Id = d.Id,
                        CarChassisNumber = d.CarChassisNumber,
                        DocumentSigningDate = d.DocumentSigningDate,
                        DocumentDeliveryDate = d.DocumentDeliveryDate,
                        RecipientName = d.RecipientName,
                        Customer = d.Customer == null
                            ? null
                            : new Customer
                            {
                                Id = d.Customer.Id,
                                NationalCode = d.Customer.NationalCode,
                                FirstName = d.Customer.FirstName,
                                LastName = d.Customer.LastName
                            },
                        Car = d.Car == null
                            ? null
                            : new Car { ChassisNumber = d.Car.ChassisNumber, Name = d.Car.Name },
                        PowerOfAttorneyType = d.PowerOfAttorneyType == null
                            ? null
                            : new PowerOfAttorneyType { Id = d.PowerOfAttorneyType.Id, Name = d.PowerOfAttorneyType.Name }
                    })
                    .ToListAsync(),
                page,
                20,
                precomputedCount,
                after,
                before,
                d => d.Id,
                countTask: countTask);

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.SearchCustomer = searchCustomer;
            ViewBag.SearchCar = searchCar;
            ViewBag.RecordCount = result.TotalCount;
            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportSalesReportExcel(string fromDate, string toDate, string searchCustomer, string searchCar)
        {
            DateTime? gregorianFrom = null;
            DateTime? gregorianTo = null;

            if (!string.IsNullOrEmpty(fromDate))
            {
                gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (!gregorianFrom.HasValue)
                {
                    TempData["Error"] = "تاریخ شروع نامعتبر است.";
                    return RedirectToAction(nameof(SalesReport));
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                gregorianTo = ConvertPersianToGregorian(toDate);
                if (!gregorianTo.HasValue)
                {
                    TempData["Error"] = "تاریخ پایان نامعتبر است.";
                    return RedirectToAction(nameof(SalesReport));
                }
            }

            var query = _context.Documents
                .AsNoTracking()
                .Include(d => d.Customer)
                .Include(d => d.Car)
                .Include(d => d.PowerOfAttorneyType)
                .AsQueryable();

            if (gregorianFrom.HasValue && gregorianTo.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }
            else if (gregorianFrom.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value);
            }
            else if (gregorianTo.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }

            if (!string.IsNullOrEmpty(searchCustomer))
            {
                query = query.WhereCustomerNationalStartsWith(
                    _context.Customers.AsNoTracking(), searchCustomer);
            }

            if (!string.IsNullOrEmpty(searchCar))
            {
                query = query.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(searchCar));
            }

            var documents = await query
                .OrderByDescending(d => d.CreateAt)
                .Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows)
                .ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش مدارک");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش مدارک";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkBlue);

                worksheet.Cells["A2"].Value = $"از تاریخ: {(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}";
                worksheet.Cells["B2"].Value = $"تا تاریخ: {(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}";
                worksheet.Cells["A3"].Value = $"تعداد کل: {documents.Count} مورد";
                worksheet.Cells["A3"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "شماره شاسی", "نام خودرو", "پلاک", "کد ملی مشتری",
                                     "نام مشتری", "تاریخ تنظیم سند (شمسی)", "تاریخ تحویل سند (شمسی)", "تاریخ ارسال مدارک (شمسی)",
                                     "نوع وکالت", "مدت وکالت", "تحویل گیرنده", "توضیحات" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[5, i + 1].Value = headers[i];
                    worksheet.Cells[5, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[5, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[5, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[5, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Navy);
                    worksheet.Cells[5, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    worksheet.Cells[5, i + 1].Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                }

                int row = 6;
                int index = 1;
                foreach (var doc in documents)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = doc.CarChassisNumber ?? "—";
                    worksheet.Cells[row, 3].Value = doc.Car?.Name ?? "—";
                    worksheet.Cells[row, 4].Value = doc.Car?.LicensePlate ?? "—";
                    worksheet.Cells[row, 5].Value = doc.Customer?.NationalCode ?? "—";
                    worksheet.Cells[row, 6].Value = doc.Customer != null ? $"{doc.Customer.FirstName} {doc.Customer.LastName}" : "—";
                    worksheet.Cells[row, 7].Value = ConvertToPersianDateTime(doc.DocumentSigningDate);
                    worksheet.Cells[row, 8].Value = ConvertToPersianDateTime(doc.DocumentDeliveryDate);
                    worksheet.Cells[row, 9].Value = ConvertToPersianDateTime(doc.DocumentsSendDate);
                    worksheet.Cells[row, 10].Value = doc.PowerOfAttorneyType?.Name ?? "—";
                    worksheet.Cells[row, 11].Value = doc.PowerOfAttorneyDuration ?? "—";
                    worksheet.Cells[row, 12].Value = doc.RecipientName ?? "—";
                    worksheet.Cells[row, 13].Value = doc.Description ?? "—";

                    for (int i = 1; i <= headers.Length; i++)
                    {
                        worksheet.Cells[row, i].Style.Border.Top.Style = ExcelBorderStyle.Thin;
                        worksheet.Cells[row, i].Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                        worksheet.Cells[row, i].Style.Border.Left.Style = ExcelBorderStyle.Thin;
                        worksheet.Cells[row, i].Style.Border.Right.Style = ExcelBorderStyle.Thin;
                    }
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(6, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                var fileName = $"گزارش_مدارک_{(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}_تا_{(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        // ==================== گزارش خودروهای وارد شده ====================
        [HttpGet]
        public async Task<IActionResult> CarsReport(
            string fromDate,
            string toDate,
            string searchChassis,
            string searchName,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            var filtered = _context.Cars.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFromDate = ConvertPersianToGregorian(fromDate);
                if (gregorianFromDate.HasValue)
                {
                    // Half-open range keeps IX_Cars_EntryDate / (CarPositionId, EntryDate) usable.
                    var from = gregorianFromDate.Value.Date;
                    filtered = filtered.Where(c => c.EntryDate.HasValue && c.EntryDate.Value >= from);
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianToDate = ConvertPersianToGregorian(toDate);
                if (gregorianToDate.HasValue)
                {
                    var toExclusive = gregorianToDate.Value.Date.AddDays(1);
                    filtered = filtered.Where(c => c.EntryDate.HasValue && c.EntryDate.Value < toExclusive);
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
                filtered = filtered.Where(c => c.ChassisNumber.StartsWith(searchChassis));

            if (!string.IsNullOrEmpty(searchName))
                filtered = filtered.Where(c => c.Name.StartsWith(searchName));

            var noFilter = string.IsNullOrEmpty(fromDate) && string.IsNullOrEmpty(toDate)
                && string.IsNullOrEmpty(searchChassis) && string.IsNullOrEmpty(searchName);
            var countKey = noFilter
                ? ListCountKeys.CarsAll
                : ListCountKeys.ReportsCarsPrefix
                    + (fromDate ?? "") + "|" + (toDate ?? "") + "|"
                    + (searchChassis ?? "") + "|" + (searchName ?? "");
            var (cachedCount, carsCountTask) = _countCache.ResolveForSeek(
                countKey,
                () => filtered.CountAsync(),
                after,
                before,
                seconds: noFilter ? 45 : 90);

            // Align seek sort with EntryDate filters / IX_Cars_EntryDate.
            var result = await PaginatedList<Car>.CreateByDateKeySeekAsync(
                filtered,
                c => c.EntryDate ?? c.CreateAt,
                c => c.ChassisNumber,
                k => k,
                s => s,
                async ids => await _context.Cars
                    .AsNoTracking()
                    .Where(c => ids.Contains(c.ChassisNumber))
                    .Select(c => new Car
                    {
                        ChassisNumber = c.ChassisNumber,
                        Name = c.Name,
                        LicensePlate = c.LicensePlate,
                        Model = c.Model,
                        Color = c.Color,
                        Owner = c.Owner,
                        EntryDate = c.EntryDate,
                        CreateAt = c.CreateAt,
                        SoldAt = c.SoldAt,
                        CarPositionId = c.CarPositionId,
                        AgentId = c.AgentId,
                        CustomerId = c.CustomerId,
                        Agent = c.Agent == null ? null : new Agent { Id = c.Agent.Id, Name = c.Agent.Name },
                        CarPosition = c.CarPosition == null
                            ? null
                            : new CarPosition { Id = c.CarPosition.Id, Name = c.CarPosition.Name }
                    })
                    .ToListAsync(),
                page,
                20,
                cachedCount,
                after,
                before,
                c => c.EntryDate ?? c.CreateAt,
                c => c.ChassisNumber,
                countTask: carsCountTask);

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.SearchChassis = searchChassis;
            ViewBag.SearchName = searchName;
            ViewBag.RecordCount = result.TotalCount;

            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportCarsReportExcel(string fromDate, string toDate, string searchChassis, string searchName)
        {
            var query = _context.Cars
                .AsNoTracking()
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .AsQueryable();

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFromDate = ConvertPersianToGregorian(fromDate);
                if (gregorianFromDate.HasValue)
                {
                    var from = gregorianFromDate.Value.Date;
                    query = query.Where(c => c.EntryDate.HasValue && c.EntryDate.Value >= from);
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianToDate = ConvertPersianToGregorian(toDate);
                if (gregorianToDate.HasValue)
                {
                    var toExclusive = gregorianToDate.Value.Date.AddDays(1);
                    query = query.Where(c => c.EntryDate.HasValue && c.EntryDate.Value < toExclusive);
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
            {
                query = query.Where(c => c.ChassisNumber.StartsWith(searchChassis));
            }

            if (!string.IsNullOrEmpty(searchName))
            {
                query = query.Where(c => c.Name.StartsWith(searchName));
            }

            var cars = await query.OrderByDescending(c => c.EntryDate ?? c.CreateAt).Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows).ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش خودروها");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش خودروهای وارد شده";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkGreen);

                worksheet.Cells["A2"].Value = $"از تاریخ: {(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}";
                worksheet.Cells["B2"].Value = $"تا تاریخ: {(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}";
                worksheet.Cells["A3"].Value = $"تعداد کل: {cars.Count} مورد";
                worksheet.Cells["A3"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "شماره شاسی", "نام خودرو", "پلاک", "مدل", "رنگ",
                                     "تاریخ ورود (شمسی)", "کارگزار", "موقعیت", "تاریخ آخرین تغییر وضعیت (شمسی)" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[5, i + 1].Value = headers[i];
                    worksheet.Cells[5, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[5, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[5, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[5, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.DarkGreen);
                    worksheet.Cells[5, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 6;
                int index = 1;
                foreach (var car in cars)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = car.ChassisNumber ?? "—";
                    worksheet.Cells[row, 3].Value = car.Name ?? "—";
                    worksheet.Cells[row, 4].Value = car.LicensePlate ?? "—";
                    worksheet.Cells[row, 5].Value = car.Model ?? "—";
                    worksheet.Cells[row, 6].Value = car.Color ?? "—";
                    worksheet.Cells[row, 7].Value = car.EntryDate.HasValue ? ConvertToPersianDate(car.EntryDate.Value) : "—";
                    worksheet.Cells[row, 8].Value = car.Agent?.Name ?? "—";
                    worksheet.Cells[row, 9].Value = car.CarPosition?.Name ?? "—";
                    worksheet.Cells[row, 10].Value = car.UpdateAt.HasValue ? ConvertToPersianDate(car.UpdateAt.Value) : "—";
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(6, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                var fileName = $"گزارش_خودروها_{(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}_تا_{(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        // ==================== گزارش مشتریان ====================
        [HttpGet]
        public async Task<IActionResult> CustomersReport(
            string searchNationalCode,
            string searchName,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            var filtered = _context.Customers.AsNoTracking().AsQueryable();

            if (!string.IsNullOrEmpty(searchNationalCode))
                filtered = filtered.Where(c => c.NationalCode.StartsWith(searchNationalCode));

            if (!string.IsNullOrEmpty(searchName))
                filtered = filtered.Where(c => c.FirstName.StartsWith(searchName) || c.LastName.StartsWith(searchName));

            var noFilter = string.IsNullOrEmpty(searchNationalCode) && string.IsNullOrEmpty(searchName);
            var countKey = noFilter
                ? ListCountKeys.CustomersAll
                : ListCountKeys.ReportsCustomersPrefix
                    + (searchNationalCode ?? "") + "|" + (searchName ?? "");
            var (cachedCount, customersCountTask) = _countCache.ResolveForSeek(
                countKey,
                () => filtered.CountAsync(),
                after,
                before,
                seconds: noFilter ? 45 : 90);

            var result = await PaginatedList<Customer>.CreateByDateKeySeekAsync(
                filtered,
                c => c.CreateAt,
                c => c.Id,
                id => id.ToString(),
                s => int.Parse(s),
                async ids => await _context.Customers
                    .AsNoTracking()
                    .Where(c => ids.Contains(c.Id))
                    .Select(c => new Customer
                    {
                        Id = c.Id,
                        NationalCode = c.NationalCode,
                        FirstName = c.FirstName,
                        LastName = c.LastName,
                        PhoneNumber = c.PhoneNumber,
                        LandlinePhone = c.LandlinePhone,
                        CreateAt = c.CreateAt,
                        CarChassisNumber = c.CarChassisNumber,
                        Car = c.Car == null
                            ? null
                            : new Car
                            {
                                ChassisNumber = c.Car.ChassisNumber,
                                Name = c.Car.Name
                            }
                    })
                    .ToListAsync(),
                page,
                20,
                cachedCount,
                after,
                before,
                c => c.CreateAt,
                c => c.Id,
                countTask: customersCountTask);

            ViewBag.SearchNationalCode = searchNationalCode;
            ViewBag.SearchName = searchName;
            ViewBag.RecordCount = result.TotalCount;
            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportCustomersReportExcel(string searchNationalCode, string searchName)
        {
            var query = _context.Customers
                .AsNoTracking()
                .Include(c => c.Car)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchNationalCode))
                query = query.Where(c => c.NationalCode.StartsWith(searchNationalCode));

            if (!string.IsNullOrEmpty(searchName))
                query = query.Where(c => c.FirstName.StartsWith(searchName) || c.LastName.StartsWith(searchName));

            var customers = await query.OrderByDescending(c => c.CreateAt).Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows).ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش مشتریان");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش مشتریان";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkCyan);

                worksheet.Cells["A2"].Value = $"تعداد کل: {customers.Count} مورد";
                worksheet.Cells["A2"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "کد ملی", "نام", "نام خانوادگی", "شماره همراه",
                                     "تلفن ثابت", "شماره شاسی خودرو", "نام خودرو", "تاریخ خرید (شمسی)" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[4, i + 1].Value = headers[i];
                    worksheet.Cells[4, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[4, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[4, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[4, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.DarkCyan);
                    worksheet.Cells[4, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 5;
                int index = 1;
                foreach (var customer in customers)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = customer.NationalCode ?? "—";
                    worksheet.Cells[row, 3].Value = customer.FirstName ?? "—";
                    worksheet.Cells[row, 4].Value = customer.LastName ?? "—";
                    worksheet.Cells[row, 5].Value = customer.PhoneNumber ?? "—";
                    worksheet.Cells[row, 6].Value = customer.LandlinePhone ?? "—";
                    worksheet.Cells[row, 7].Value = customer.Car?.ChassisNumber ?? "—";
                    worksheet.Cells[row, 8].Value = customer.Car != null ? $"{customer.Car.Name} ({customer.Car.LicensePlate})" : "بدون خودرو";
                    worksheet.Cells[row, 9].Value = customer.BuyAt.HasValue ? ConvertToPersianDate(customer.BuyAt.Value) : "—";
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(5, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "گزارش_مشتریان.xlsx");
            }
        }

        // ==================== گزارش خودروهای فروخته شده ====================
        [HttpGet]
        public async Task<IActionResult> SoldCarsReport(
            string fromDate,
            string toDate,
            string searchChassis,
            string searchName,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            // Position 2 only — matches dashboard and uses IX_Cars_CarPositionId_SoldAt.
            var filtered = _context.Cars.AsNoTracking()
                .Where(c => c.CarPositionId == 2);

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (gregorianFrom.HasValue)
                {
                    var from = gregorianFrom.Value.Date;
                    filtered = filtered.Where(c => c.SoldAt.HasValue && c.SoldAt.Value >= from);
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianTo = ConvertPersianToGregorian(toDate);
                if (gregorianTo.HasValue)
                {
                    var toExclusive = gregorianTo.Value.Date.AddDays(1);
                    filtered = filtered.Where(c => c.SoldAt.HasValue && c.SoldAt.Value < toExclusive);
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
                filtered = filtered.Where(c => c.ChassisNumber.StartsWith(searchChassis));

            if (!string.IsNullOrEmpty(searchName))
                filtered = filtered.Where(c => c.Name.StartsWith(searchName));

            var noFilter = string.IsNullOrEmpty(fromDate) && string.IsNullOrEmpty(toDate)
                && string.IsNullOrEmpty(searchChassis) && string.IsNullOrEmpty(searchName);
            var countKey = noFilter
                ? ListCountKeys.CarsSoldReport
                : ListCountKeys.ReportsSoldPrefix
                    + (fromDate ?? "") + "|" + (toDate ?? "") + "|"
                    + (searchChassis ?? "") + "|" + (searchName ?? "");
            var (cachedCount, soldCountTask) = _countCache.ResolveForSeek(
                countKey,
                () => filtered.CountAsync(),
                after,
                before,
                seconds: noFilter ? 45 : 90);

            // Seek on SoldAt for index-friendly ORDER BY; lean projection + one buyer lookup.
            var result = await PaginatedList<Car>.CreateByDateKeySeekAsync(
                filtered,
                c => c.SoldAt,
                c => c.ChassisNumber,
                k => k,
                s => s,
                async ids =>
                {
                    var cars = await _context.Cars
                        .AsNoTracking()
                        .Where(c => ids.Contains(c.ChassisNumber))
                        .Select(c => new Car
                        {
                            ChassisNumber = c.ChassisNumber,
                            Name = c.Name,
                            LicensePlate = c.LicensePlate,
                            Model = c.Model,
                            Color = c.Color,
                            EntryDate = c.EntryDate,
                            CreateAt = c.CreateAt,
                            UpdateAt = c.UpdateAt,
                            SoldAt = c.SoldAt,
                            CarPositionId = c.CarPositionId,
                            AgentId = c.AgentId,
                            CustomerId = c.CustomerId,
                            Agent = c.Agent == null
                                ? null
                                : new Agent { Id = c.Agent.Id, Name = c.Agent.Name },
                            Customer = c.Customer == null
                                ? null
                                : new Customer
                                {
                                    Id = c.Customer.Id,
                                    FirstName = c.Customer.FirstName,
                                    LastName = c.Customer.LastName,
                                    Type = c.Customer.Type
                                }
                        })
                        .ToListAsync();

                    if (ids.Count == 0)
                        return cars;

                    var buyers = await _context.CustomerCars
                        .AsNoTracking()
                        .Where(cc => ids.Contains(cc.CarChassisNumber) && cc.RelationType == "Buyer")
                        .OrderByDescending(cc => cc.Id)
                        .Select(cc => new
                        {
                            cc.Id,
                            cc.CarChassisNumber,
                            Customer = new Customer
                            {
                                Id = cc.Customer.Id,
                                FirstName = cc.Customer.FirstName,
                                LastName = cc.Customer.LastName,
                                Type = cc.Customer.Type
                            }
                        })
                        .ToListAsync();

                    var buyerByChassis = new Dictionary<string, (int Id, Customer Customer)>(StringComparer.Ordinal);
                    foreach (var b in buyers)
                    {
                        if (!buyerByChassis.ContainsKey(b.CarChassisNumber))
                            buyerByChassis[b.CarChassisNumber] = (b.Id, b.Customer);
                    }

                    foreach (var car in cars)
                    {
                        if (!buyerByChassis.TryGetValue(car.ChassisNumber, out var buyer))
                            continue;
                        car.CustomerCars = new List<CustomerCar>
                        {
                            new CustomerCar
                            {
                                Id = buyer.Id,
                                CarChassisNumber = car.ChassisNumber,
                                RelationType = "Buyer",
                                Customer = buyer.Customer
                            }
                        };
                    }

                    return cars;
                },
                page,
                20,
                cachedCount,
                after,
                before,
                c => c.SoldAt,
                c => c.ChassisNumber,
                countTask: soldCountTask);

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.SearchChassis = searchChassis;
            ViewBag.SearchName = searchName;
            ViewBag.RecordCount = result.TotalCount;
            ViewBag.CanEditSoldDate = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

            return View(result);
        }

        /// <summary>
        /// Update exit-from-parking date (SoldAt) from the sold-cars report.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> UpdateSoldExitDate(string chassisNumber, string persianDateTime)
        {
            if (string.IsNullOrWhiteSpace(chassisNumber))
                return Json(new { success = false, message = "شماره شاسی نامعتبر است" });

            persianDateTime = (persianDateTime ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(persianDateTime) || !PersianDateHelper.IsValidPersianDateTime(persianDateTime))
                return Json(new { success = false, message = "تاریخ نامعتبر است. مثال: 1404/01/15 14:30:00" });

            var car = await _context.Cars.FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);
            if (car == null)
                return Json(new { success = false, message = "خودرو یافت نشد" });

            var soldAt = PersianDateHelper.ConvertToGregorian(persianDateTime);
            car.SoldAt = soldAt;
            car.UpdateAt = DateTime.Now;
            if (car.CarPositionId != 2)
                car.CarPositionId = 2;

            await _context.SaveChangesAsync();
            _countCache.Invalidate(ListCountKeys.CarsSoldReport);
            _countCache.InvalidatePrefix(ListCountKeys.ReportsSoldPrefix);

            return Json(new
            {
                success = true,
                message = "تاریخ خروج ذخیره شد",
                display = PersianDateHelper.ConvertToPersian(soldAt)
            });
        }

        [HttpGet]
        public async Task<IActionResult> ExportSoldCarsReportExcel(string fromDate, string toDate, string searchChassis, string searchName)
        {
            var query = _context.Cars
                .AsNoTracking()
                .Where(c => c.CarPositionId == 2);

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (gregorianFrom.HasValue)
                {
                    var from = gregorianFrom.Value.Date;
                    query = query.Where(c => c.SoldAt.HasValue && c.SoldAt.Value >= from);
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianTo = ConvertPersianToGregorian(toDate);
                if (gregorianTo.HasValue)
                {
                    var toExclusive = gregorianTo.Value.Date.AddDays(1);
                    query = query.Where(c => c.SoldAt.HasValue && c.SoldAt.Value < toExclusive);
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
                query = query.Where(c => c.ChassisNumber.StartsWith(searchChassis));

            if (!string.IsNullOrEmpty(searchName))
                query = query.Where(c => c.Name.StartsWith(searchName));

            var maxRows = CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows;
            var cars = await query
                .OrderByDescending(c => c.SoldAt)
                .ThenByDescending(c => c.ChassisNumber)
                .Take(maxRows)
                .Select(c => new
                {
                    c.ChassisNumber,
                    c.Name,
                    c.LicensePlate,
                    c.Model,
                    c.Color,
                    c.EntryDate,
                    c.SoldAt,
                    c.UpdateAt,
                    AgentName = c.Agent != null ? c.Agent.Name : null,
                    LegacyBuyerType = c.Customer != null ? (CustomerType?)c.Customer.Type : null,
                    LegacyBuyerFirst = c.Customer != null ? c.Customer.FirstName : null,
                    LegacyBuyerLast = c.Customer != null ? c.Customer.LastName : null
                })
                .ToListAsync();

            var chassisIds = cars.Select(c => c.ChassisNumber).ToList();
            var buyerNames = await _context.CustomerCars
                .AsNoTracking()
                .Where(cc => chassisIds.Contains(cc.CarChassisNumber) && cc.RelationType == "Buyer")
                .OrderByDescending(cc => cc.Id)
                .Select(cc => new
                {
                    cc.CarChassisNumber,
                    Name = ((cc.Customer.FirstName ?? "") + " " + (cc.Customer.LastName ?? "")).Trim()
                })
                .ToListAsync();

            var buyerByChassis = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var b in buyerNames)
            {
                if (!buyerByChassis.ContainsKey(b.CarChassisNumber) && !string.IsNullOrWhiteSpace(b.Name))
                    buyerByChassis[b.CarChassisNumber] = b.Name;
            }

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش فروش");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش خودروهای فروخته شده";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkOrange);

                worksheet.Cells["A2"].Value = $"از تاریخ: {(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}";
                worksheet.Cells["B2"].Value = $"تا تاریخ: {(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}";
                worksheet.Cells["A3"].Value = $"تعداد کل: {cars.Count} مورد";
                worksheet.Cells["A3"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "شماره شاسی", "نام خودرو", "پلاک", "مدل", "رنگ",
                                     "تاریخ ورود (شمسی)", "کارگزار", "خریدار", "تاریخ خروج از پارکینگ (شمسی)" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[5, i + 1].Value = headers[i];
                    worksheet.Cells[5, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[5, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[5, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[5, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.DarkOrange);
                    worksheet.Cells[5, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 6;
                int index = 1;
                foreach (var car in cars)
                {
                    string buyerName = "—";
                    if (!string.IsNullOrEmpty(car.ChassisNumber)
                        && buyerByChassis.TryGetValue(car.ChassisNumber, out var fromRelation)
                        && !string.IsNullOrWhiteSpace(fromRelation))
                    {
                        buyerName = fromRelation;
                    }
                    else if (car.LegacyBuyerType == CustomerType.Buyer)
                    {
                        var legacy = $"{car.LegacyBuyerFirst} {car.LegacyBuyerLast}".Trim();
                        if (!string.IsNullOrWhiteSpace(legacy))
                            buyerName = legacy;
                    }

                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = car.ChassisNumber ?? "—";
                    worksheet.Cells[row, 3].Value = car.Name ?? "—";
                    worksheet.Cells[row, 4].Value = car.LicensePlate ?? "—";
                    worksheet.Cells[row, 5].Value = car.Model ?? "—";
                    worksheet.Cells[row, 6].Value = car.Color ?? "—";
                    worksheet.Cells[row, 7].Value = car.EntryDate.HasValue ? ConvertToPersianDate(car.EntryDate.Value) : "—";
                    worksheet.Cells[row, 8].Value = car.AgentName ?? "—";
                    worksheet.Cells[row, 9].Value = buyerName;
                    var exitAt = car.SoldAt ?? car.UpdateAt;
                    worksheet.Cells[row, 10].Value = exitAt.HasValue ? ConvertToPersianDate(exitAt.Value) : "—";
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(6, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                var fileName = $"گزارش_فروش_{(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}_تا_{(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        // ==================== متدهای کمکی برای تبدیل تاریخ ====================

        private DateTime? ConvertPersianToGregorian(string persianDate)
        {
            if (string.IsNullOrEmpty(persianDate)) return null;
            try
            {
                var parts = persianDate.Split('/');
                if (parts.Length == 3)
                {
                    int year = int.Parse(parts[0]);
                    int month = int.Parse(parts[1]);
                    int day = int.Parse(parts[2]);
                    var pc = new System.Globalization.PersianCalendar();
                    return pc.ToDateTime(year, month, day, 0, 0, 0, 0);
                }
            }
            catch
            {
                // Ignore parsing errors
            }
            return null;
        }

        private string ConvertToPersianDate(DateTime? gregorianDate)
        {
            if (!gregorianDate.HasValue || gregorianDate.Value == DateTime.MinValue || gregorianDate.Value == DateTime.MaxValue)
                return "—";
            var pc = new System.Globalization.PersianCalendar();
            var dt = gregorianDate.Value;
            var year = pc.GetYear(dt);
            var month = pc.GetMonth(dt);
            var day = pc.GetDayOfMonth(dt);
            return $"{year}/{month:D2}/{day:D2}";
        }

        private string ConvertToPersianDateTime(DateTime? gregorianDateTime)
        {
            if (!gregorianDateTime.HasValue || gregorianDateTime.Value == DateTime.MinValue || gregorianDateTime.Value == DateTime.MaxValue)
                return "—";
            var dt = gregorianDateTime.Value;
            var pc = new System.Globalization.PersianCalendar();
            var year = pc.GetYear(dt);
            var month = pc.GetMonth(dt);
            var day = pc.GetDayOfMonth(dt);
            var hour = dt.Hour;
            var minute = dt.Minute;
            var second = dt.Second;
            return $"{year}/{month:D2}/{day:D2} {hour:D2}:{minute:D2}:{second:D2}";
        }
    }
}