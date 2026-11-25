using System.Diagnostics;
using System.IO;
using CarShowroom.Models;
using CarShowroom.Data;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace CarShowroom.Controllers
{
    /// <summary>
    /// Dashboard, login/logout, and quick search.
    /// Identity cookie is issued here; public registration is not used.
    /// </summary>
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _context;
        private readonly IDashboardStatsService _dashboardStats;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IMemoryCache _cache;
        private readonly IListCountCache _countCache;

        public HomeController(ILogger<HomeController> logger,
                              UserManager<ApplicationUser> userManager,
                              SignInManager<ApplicationUser> signInManager,
                              ApplicationDbContext context,
                              IDashboardStatsService dashboardStats,
                              IServiceScopeFactory scopeFactory,
                              IMemoryCache cache,
                              IListCountCache countCache)
        {
            _logger = logger;
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _dashboardStats = dashboardStats;
            _scopeFactory = scopeFactory;
            _cache = cache;
            _countCache = countCache;
        }

        /// <summary>Dashboard. Uses cache; first load after restart fills stats in the background.</summary>
        public async Task<IActionResult> Index(bool refresh = false)
        {
            if (refresh)
            {
                var refreshed = await _dashboardStats.GetAsync(forceRefresh: true);
                TempData["Success"] = "داشبورد با موفقیت به‌روزرسانی شد";
                ViewBag.DeferredDashboard = false;
                ViewBag.Notes = await LoadTodayNotesAsync();
                return View(refreshed);
            }

            if (_dashboardStats.TryGetCached(out var cached) && cached != null)
            {
                ViewBag.DeferredDashboard = false;
                ViewBag.Notes = await LoadTodayNotesAsync();
                return View(cached);
            }

            // Cold cache: render shell immediately (keeps login snappy), skip notes DB hit, load stats via AJAX
            ViewBag.DeferredDashboard = true;
            ViewBag.Notes = Array.Empty<Note>();
            WarmDashboardInBackground();
            return View(new DashboardViewModel { GeneratedAt = DateTime.Now });
        }

        private async Task<List<Note>> LoadTodayNotesAsync()
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            return await _cache.GetOrCreateAsync("home:today-notes:" + today.ToString("yyyyMMdd"), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
                return await _context.Notes
                    .AsNoTracking()
                    .Where(n => n.DueDateTime >= today && n.DueDateTime < tomorrow && !n.IsCompleted)
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(20)
                    .ToListAsync();
            }) ?? new List<Note>();
        }

        /// <summary>JSON ping used by the dashboard after a cold cache (non-blocking poll).</summary>
        [HttpGet]
        public IActionResult DashboardData()
        {
            if (_dashboardStats.TryGetCached(out _))
                return Json(new { ready = true });

            WarmDashboardInBackground();
            return Json(new { ready = false });
        }

        /// <summary>
        /// Drill-down lists for dashboard KPI / alert clicks (keyset-paginated).
        /// </summary>
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Drilldown(
            string type,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            type = (type ?? string.Empty).Trim().ToLowerInvariant();
            const int longParkedDays = 45;
            const int soldWithoutDocDays = 90;
            const int pageSize = 50;

            ViewBag.BackUrl = Url.Action(nameof(Index));
            ViewBag.DrilldownType = type;
            ViewBag.ShowDaysParked = false;

            IQueryable<Car> filtered;
            string title;
            System.Linq.Expressions.Expression<Func<Car, DateTime?>> dateSelector;
            Func<Car, DateTime?> getDate;
            bool ascending = false;
            string countKey = ListCountKeys.DrilldownPrefix + type;

            switch (type)
            {
                case "longparked":
                {
                    var cutoff = DateTime.Today.AddDays(-longParkedDays);
                    filtered = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 1 && c.EntryDate != null && c.EntryDate < cutoff);
                    dateSelector = c => c.EntryDate;
                    getDate = c => c.EntryDate;
                    ascending = true;
                    title = $"خودروهای بیش از {longParkedDays} روز در پارکینگ";
                    ViewBag.ShowDaysParked = true;
                    break;
                }
                case "soldwithoutdoc":
                {
                    var since = DateTime.Today.AddDays(-soldWithoutDocDays);
                    // Anti-join via LEFT JOIN is usually cheaper than correlated NOT EXISTS on large sets.
                    filtered = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 2 && c.SoldAt != null && c.SoldAt >= since)
                        .Where(c => !_context.Documents.Any(d => d.CarChassisNumber == c.ChassisNumber));
                    dateSelector = c => c.SoldAt;
                    getDate = c => c.SoldAt;
                    title = "خروج‌های اخیر بدون مدرک";
                    countKey += ":" + since.ToString("yyyyMMdd");
                    break;
                }
                case "parked":
                {
                    filtered = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 1);
                    dateSelector = c => c.EntryDate ?? c.CreateAt;
                    getDate = c => c.EntryDate ?? c.CreateAt;
                    title = "خودروهای داخل پارکینگ";
                    ViewBag.ShowDaysParked = true;
                    break;
                }
                case "sold":
                {
                    filtered = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 2);
                    dateSelector = c => c.SoldAt ?? c.UpdateAt;
                    getDate = c => c.SoldAt ?? c.UpdateAt;
                    title = "خودروهای خروجی / فروش";
                    break;
                }
                case "monthentries":
                {
                    var (start, end) = GetCurrentPersianMonthBounds();
                    filtered = _context.Cars.AsNoTracking()
                        .Where(c => c.EntryDate != null && c.EntryDate >= start && c.EntryDate < end);
                    dateSelector = c => c.EntryDate;
                    getDate = c => c.EntryDate;
                    title = "ورود خودرو — این ماه";
                    countKey += ":" + start.ToString("yyyyMM");
                    break;
                }
                case "monthsold":
                {
                    var (start, end) = GetCurrentPersianMonthBounds();
                    filtered = _context.Cars.AsNoTracking()
                        .Where(c => c.SoldAt != null && c.SoldAt >= start && c.SoldAt < end);
                    dateSelector = c => c.SoldAt;
                    getDate = c => c.SoldAt;
                    title = "فروش / خروج — این ماه";
                    countKey += ":" + start.ToString("yyyyMM");
                    break;
                }
                default:
                    return RedirectToAction(nameof(Index));
            }

            var (cachedCount, countTask) = _countCache.ResolveForSeek(
                countKey,
                () => filtered.CountAsync(),
                after,
                before,
                seconds: 90);

            var result = await PaginatedList<Car>.CreateByDateKeySeekAsync(
                filtered,
                dateSelector,
                c => c.ChassisNumber,
                k => k,
                s => s,
                async ids => await _context.Cars.AsNoTracking()
                    .Where(c => ids.Contains(c.ChassisNumber))
                    .Select(c => new Car
                    {
                        ChassisNumber = c.ChassisNumber,
                        Name = c.Name,
                        Model = c.Model,
                        LicensePlate = c.LicensePlate,
                        EntryDate = c.EntryDate,
                        CreateAt = c.CreateAt,
                        SoldAt = c.SoldAt,
                        UpdateAt = c.UpdateAt,
                        CarPositionId = c.CarPositionId,
                        AgentId = c.AgentId,
                        Agent = c.Agent == null ? null : new Agent { Id = c.Agent.Id, Name = c.Agent.Name },
                        CarPosition = c.CarPosition == null
                            ? null
                            : new CarPosition { Id = c.CarPosition.Id, Name = c.CarPosition.Name }
                    })
                    .ToListAsync(),
                page,
                pageSize,
                cachedCount,
                after,
                before,
                getDate,
                c => c.ChassisNumber,
                ascending,
                countTask);

            ViewBag.TitleText = title;
            ViewBag.Subtitle = $"مجموع {result.TotalCount:N0} مورد · صفحه {result.PageIndex} از {result.TotalPages}";
            return View(result);
        }

        private static (DateTime Start, DateTime End) GetCurrentPersianMonthBounds()
        {
            var pc = new System.Globalization.PersianCalendar();
            var now = DateTime.Now;
            var year = pc.GetYear(now);
            var month = pc.GetMonth(now);
            var start = pc.ToDateTime(year, month, 1, 0, 0, 0, 0);
            var nextMonth = month == 12 ? 1 : month + 1;
            var nextYear = month == 12 ? year + 1 : year;
            var end = pc.ToDateTime(nextYear, nextMonth, 1, 0, 0, 0, 0);
            return (start, end);
        }

        private void WarmDashboardInBackground()
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    var dash = scope.ServiceProvider.GetRequiredService<IDashboardStatsService>();
                    await dash.GetAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Background dashboard warm-up failed");
                }
            });
        }

        [HttpGet]
        public async Task<IActionResult> ExportDashboardExcel()
        {
            var stats = await _dashboardStats.GetAsync();
            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("Dashboard");

            sheet.Cells[1, 1].Value = "داشبورد جهان خودرو";
            sheet.Cells[1, 1, 1, 3].Merge = true;
            sheet.Cells[1, 1].Style.Font.Bold = true;
            sheet.Cells[1, 1].Style.Font.Size = 14;

            sheet.Cells[2, 1].Value = "زمان تولید";
            sheet.Cells[2, 2].Value = stats.GeneratedAt.ToString("yyyy/MM/dd HH:mm");

            var row = 4;
            void Add(string label, object value)
            {
                sheet.Cells[row, 1].Value = label;
                sheet.Cells[row, 2].Value = value;
                row++;
            }

            Add("کل خودروها", stats.TotalCars);
            Add("در پارکینگ", stats.ParkedCars);
            Add("خروج / فروش", stats.SoldCars);
            Add("مشتریان", stats.TotalCustomers);
            Add("فروشنده", stats.SellerCustomers);
            Add("خریدار", stats.BuyerCustomers);
            Add("مدارک", stats.TotalDocuments);
            Add("یادداشت امروز", stats.TodayNotesCount);
            Add($"ورود ({stats.ThisMonthLabel})", stats.CarsEnteredThisMonth);
            Add($"ورود ({stats.LastMonthLabel})", stats.CarsEnteredLastMonth);
            Add($"خروج ({stats.ThisMonthLabel})", stats.CarsSoldThisMonth);
            Add($"خروج ({stats.LastMonthLabel})", stats.CarsSoldLastMonth);
            Add($"مدارک ({stats.ThisMonthLabel})", stats.DocumentsThisMonth);
            Add($"مدارک ({stats.LastMonthLabel})", stats.DocumentsLastMonth);
            Add($"مشتری ({stats.ThisMonthLabel})", stats.CustomersThisMonth);
            Add($"مشتری ({stats.LastMonthLabel})", stats.CustomersLastMonth);
            Add("درصد پارکینگ", stats.ParkingPercent);
            Add("درصد خروج", stats.SoldPercent);
            Add("پوشش مدارک %", stats.DocumentCoveragePercent);
            Add("یادداشت سررسید گذشته", stats.OverdueNotesCount);
            Add("پارکینگ طولانی‌مدت", stats.LongParkedCarsCount);
            Add("فروش بدون مدرک (۹۰ روز)", stats.SoldWithoutDocumentCount);

            row += 1;
            sheet.Cells[row, 1].Value = "روند ماهانه — ورود";
            sheet.Cells[row, 1].Style.Font.Bold = true;
            row++;
            foreach (var p in stats.MonthlyEntries)
            {
                sheet.Cells[row, 1].Value = p.Label;
                sheet.Cells[row, 2].Value = p.Count;
                row++;
            }

            row += 1;
            sheet.Cells[row, 1].Value = "روند ماهانه — خروج";
            sheet.Cells[row, 1].Style.Font.Bold = true;
            row++;
            foreach (var p in stats.MonthlySold)
            {
                sheet.Cells[row, 1].Value = p.Label;
                sheet.Cells[row, 2].Value = p.Count;
                row++;
            }

            row += 1;
            sheet.Cells[row, 1].Value = "روند ماهانه — مدارک";
            sheet.Cells[row, 1].Style.Font.Bold = true;
            row++;
            foreach (var p in stats.MonthlyDocuments)
            {
                sheet.Cells[row, 1].Value = p.Label;
                sheet.Cells[row, 2].Value = p.Count;
                row++;
            }

            sheet.Cells[sheet.Dimension.Address].AutoFitColumns();
            sheet.View.RightToLeft = true;

            var bytes = package.GetAsByteArray();
            var fileName = $"dashboard-{DateTime.Now:yyyyMMdd-HHmm}.xlsx";
            return File(bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        }

        /// <summary>
        /// جستجوی سریع در خودرو، مشتری، سند و یادداشت
        /// </summary>
        [HttpGet]
        /// <summary>One search box across cars, customers, documents, and notes.</summary>
        public async Task<IActionResult> QuickSearch(string? q)
        {
            var model = new QuickSearchViewModel
            {
                Query = (q ?? string.Empty).Trim()
            };

            if (!model.HasSearched)
                return View(model);

            var term = SearchPatterns.Normalize(model.Query);
            var take = PerformanceDefaults.QuickSearchTake;
            var carCap = PerformanceDefaults.CustomerListCarsCap;

            // Four independent scopes so searches run in parallel without sharing one DbContext.
            async Task<List<Car>> LoadCarsAsync()
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var q = db.Cars.AsNoTracking().AsQueryable();
                if (SearchPatterns.LooksLikeChassis(term) || SearchPatterns.LooksLikePhone(term))
                {
                    q = q.Where(c => c.ChassisNumber.StartsWith(term))
                        .Union(q.Where(c => c.LicensePlate != null && c.LicensePlate.StartsWith(term)));
                }
                else if (SearchPatterns.LooksLikeNationalCode(term))
                {
                    // Same linked-car set as navigation Any/OR — semi-join for speed.
                    q = q.WhereLinkedNationalStartsWith(db, term);
                }
                else
                {
                    q = q.Where(c => c.Name.StartsWith(term))
                        .Union(q.Where(c => c.Owner != null && c.Owner.StartsWith(term)))
                        .Union(q.Where(c => c.ChassisNumber.StartsWith(term)));
                }

                return await q.OrderByDescending(c => c.CreateAt).Take(take).ToListAsync();
            }

            async Task<List<Customer>> LoadCustomersAsync()
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var q = db.Customers.AsNoTracking().AsQueryable();
                if (SearchPatterns.LooksLikeNationalCode(term))
                    q = q.Where(c => c.NationalCode.StartsWith(term));
                else if (SearchPatterns.LooksLikePhone(term))
                {
                    q = q.WherePhoneStartsWith(term);
                }
                else
                {
                    q = q.WhereNameStartsWith(term)
                        .Union(q.Where(c => c.CarChassisNumber != null && c.CarChassisNumber.StartsWith(term)));
                }

                var ids = await q.OrderByDescending(c => c.CreateAt).Take(take).Select(c => c.Id).ToListAsync();
                if (ids.Count == 0) return new List<Customer>();

                var loaded = await db.Customers.AsNoTracking()
                    .Where(c => ids.Contains(c.Id))
                    .Include(c => c.Car)
                    .Include(c => c.CustomerCars.OrderByDescending(cc => cc.Id).Take(carCap))
                        .ThenInclude(cc => cc.Car)
                    .AsSplitQuery()
                    .ToListAsync();

                var map = loaded.ToDictionary(c => c.Id);
                return ids.Where(id => map.ContainsKey(id)).Select(id => map[id]).ToList();
            }

            async Task<List<Document>> LoadDocumentsAsync()
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var q = db.Documents.AsNoTracking().AsQueryable();
                if (SearchPatterns.LooksLikeNationalCode(term))
                {
                    q = q.WhereCustomerNationalStartsWith(db.Customers.AsNoTracking(), term);
                }
                else if (SearchPatterns.LooksLikeChassis(term))
                    q = q.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(term));
                else
                {
                    var nameCustomerIds = db.Customers.AsNoTracking()
                        .WhereNameStartsWith(term)
                        .Select(c => c.Id);
                    q = q.Where(d => d.RecipientName != null && d.RecipientName.StartsWith(term))
                        .Union(q.Where(d => nameCustomerIds.Contains(d.CustomerId)));
                }

                var ids = await q.OrderByDescending(d => d.Id).Take(take).Select(d => d.Id).ToListAsync();
                if (ids.Count == 0) return new List<Document>();

                var loaded = await db.Documents.AsNoTracking()
                    .Where(d => ids.Contains(d.Id))
                    .Include(d => d.Customer)
                    .Include(d => d.Car)
                    .Include(d => d.PowerOfAttorneyType)
                    .AsSplitQuery()
                    .ToListAsync();

                var map = loaded.ToDictionary(d => d.Id);
                return ids.Where(id => map.ContainsKey(id)).Select(id => map[id]).ToList();
            }

            async Task<List<Note>> LoadNotesAsync()
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                return await db.Notes.AsNoTracking()
                    .Where(n => n.Title.StartsWith(term))
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(take)
                    .ToListAsync();
            }

            var carsTask = LoadCarsAsync();
            var customersTask = LoadCustomersAsync();
            var docsTask = LoadDocumentsAsync();
            var notesTask = LoadNotesAsync();
            await Task.WhenAll(carsTask, customersTask, docsTask, notesTask);

            model.Cars = carsTask.Result;
            model.Customers = customersTask.Result;
            model.Documents = docsTask.Result;
            model.Notes = notesTask.Result;

            return View(model);
        }

        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [HttpGet]
        /// <summary>Custom login page (Identity cookie). Registration is not offered here.</summary>
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction(nameof(Index));

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string username, string password, string? returnUrl = null)
        {
            ModelState.Remove("username");
            ModelState.Remove("password");
            ModelState.Remove("returnUrl");

            if (string.IsNullOrWhiteSpace(username))
                ModelState.AddModelError("username", " نام کاربری الزامی است ");

            if (string.IsNullOrWhiteSpace(password))
                ModelState.AddModelError("password", "رمز عبور الزامی است");

            if (!ModelState.IsValid)
                return View();

            var user = await _userManager.FindByNameAsync(username);
            if (user != null)
            {
                var result = await _signInManager.PasswordSignInAsync(
                    user, password, isPersistent: false, lockoutOnFailure: true);

                if (result.Succeeded)
                {
                    WarmDashboardInBackground();
                    if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                        return Redirect(returnUrl);
                    return RedirectToAction(nameof(Index));
                }

                if (result.IsLockedOut)
                {
                    ModelState.AddModelError("", "حساب موقتاً قفل شده است. کمی بعد دوباره تلاش کنید.");
                    return View();
                }
            }

            ModelState.AddModelError("", "نام کاربری یا رمز عبور اشتباه است");
            return View();
        }

        // Public registration disabled — admins create users via UsersController
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register()
        {
            return RedirectToAction(nameof(Login));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        /// <summary>Signs the user out and returns to login.</summary>
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
