using System.Diagnostics;
using System.IO;
using CarShowroom.Models;
using CarShowroom.Application.Abstractions;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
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
        private readonly IApplicationDbContext _context;
        private readonly IDashboardStatsService _dashboardStats;
        private readonly IServiceScopeFactory _scopeFactory;

        public HomeController(ILogger<HomeController> logger,
                              UserManager<ApplicationUser> userManager,
                              SignInManager<ApplicationUser> signInManager,
                              IApplicationDbContext context,
                              IDashboardStatsService dashboardStats,
                              IServiceScopeFactory scopeFactory)
        {
            _logger = logger;
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _dashboardStats = dashboardStats;
            _scopeFactory = scopeFactory;
            ExcelPackage.License.SetNonCommercialPersonal("CarShowroom");
        }

        /// <summary>Dashboard. Uses cache when possible; otherwise shows a shell and loads stats in the background.</summary>
        /// <summary>Dashboard. Uses cache; first load after restart fills stats in the background.</summary>
        public async Task<IActionResult> Index(bool refresh = false)
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var todayNotes = await _context.Notes
                .AsNoTracking()
                .Where(n => n.DueDateTime >= today && n.DueDateTime < tomorrow && !n.IsCompleted)
                .OrderByDescending(n => n.CreatedAt)
                .Take(30)
                .ToListAsync();

            ViewBag.Notes = todayNotes;

            if (refresh)
            {
                var refreshed = await _dashboardStats.GetAsync(forceRefresh: true);
                TempData["Success"] = "داشبورد با موفقیت به‌روزرسانی شد";
                ViewBag.DeferredDashboard = false;
                return View(refreshed);
            }

            if (_dashboardStats.TryGetCached(out var cached) && cached != null)
            {
                ViewBag.DeferredDashboard = false;
                return View(cached);
            }

            // Cold cache: render shell immediately (keeps login snappy), load stats via AJAX
            ViewBag.DeferredDashboard = true;
            WarmDashboardInBackground();
            return View(new DashboardViewModel { GeneratedAt = DateTime.Now });
        }

        /// <summary>JSON ping used by the dashboard after a cold cache.</summary>
        [HttpGet]
        public async Task<IActionResult> DashboardData()
        {
            await _dashboardStats.GetAsync();
            return Json(new { ready = true });
        }

        /// <summary>
        /// Drill-down lists for dashboard KPI / alert clicks (paginated — full set).
        /// </summary>
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Drilldown(string type, int page = 1)
        {
            type = (type ?? string.Empty).Trim().ToLowerInvariant();
            const int longParkedDays = 45;
            const int soldWithoutDocDays = 90;
            const int pageSize = 50;

            ViewBag.BackUrl = Url.Action(nameof(Index));
            ViewBag.DrilldownType = type;
            ViewBag.ShowDaysParked = false;

            IQueryable<Car> query;
            string title;

            switch (type)
            {
                case "longparked":
                {
                    var before = DateTime.Today.AddDays(-longParkedDays);
                    query = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 1 && c.EntryDate != null && c.EntryDate < before)
                        .OrderBy(c => c.EntryDate);
                    title = $"خودروهای بیش از {longParkedDays} روز در پارکینگ";
                    ViewBag.ShowDaysParked = true;
                    break;
                }
                case "soldwithoutdoc":
                {
                    var since = DateTime.Today.AddDays(-soldWithoutDocDays);
                    query = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 2 && c.SoldAt != null && c.SoldAt >= since)
                        .Where(c => !_context.Documents.Any(d => d.CarChassisNumber == c.ChassisNumber))
                        .OrderByDescending(c => c.SoldAt);
                    title = "خروج‌های اخیر بدون مدرک";
                    break;
                }
                case "parked":
                {
                    query = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 1)
                        .OrderByDescending(c => c.EntryDate ?? c.CreateAt);
                    title = "خودروهای داخل پارکینگ";
                    ViewBag.ShowDaysParked = true;
                    break;
                }
                case "sold":
                {
                    query = _context.Cars.AsNoTracking()
                        .Where(c => c.CarPositionId == 2)
                        .OrderByDescending(c => c.SoldAt ?? c.UpdateAt);
                    title = "خودروهای خروجی / فروش";
                    break;
                }
                case "monthentries":
                {
                    var (start, end) = GetCurrentPersianMonthBounds();
                    query = _context.Cars.AsNoTracking()
                        .Where(c => c.EntryDate != null && c.EntryDate >= start && c.EntryDate < end)
                        .OrderByDescending(c => c.EntryDate);
                    title = "ورود خودرو — این ماه";
                    break;
                }
                case "monthsold":
                {
                    var (start, end) = GetCurrentPersianMonthBounds();
                    query = _context.Cars.AsNoTracking()
                        .Where(c => c.SoldAt != null && c.SoldAt >= start && c.SoldAt < end)
                        .OrderByDescending(c => c.SoldAt);
                    title = "فروش / خروج — این ماه";
                    break;
                }
                default:
                    return RedirectToAction(nameof(Index));
            }

            var result = await PaginatedList<Car>.CreateByKeysAsync(
                query,
                c => c.ChassisNumber,
                async ids => await _context.Cars.AsNoTracking()
                    .Where(c => ids.Contains(c.ChassisNumber))
                    .Include(c => c.Agent)
                    .Include(c => c.CarPosition)
                    .AsSplitQuery()
                    .ToListAsync(),
                page,
                pageSize);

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

            // Cars — prefer prefix matches; avoid deep Includes for list cards.
            var carsQuery = _context.Cars.AsNoTracking().AsQueryable();
            if (SearchPatterns.LooksLikeChassis(term) || SearchPatterns.LooksLikePhone(term))
            {
                carsQuery = carsQuery.Where(c =>
                    c.ChassisNumber.StartsWith(term) ||
                    (c.LicensePlate != null && c.LicensePlate.StartsWith(term)));
            }
            else if (SearchPatterns.LooksLikeNationalCode(term))
            {
                carsQuery = carsQuery.Where(c =>
                    c.CustomerCars.Any(cc => cc.Customer.NationalCode.StartsWith(term)) ||
                    (c.Customer != null && c.Customer.NationalCode.StartsWith(term)));
            }
            else
            {
                carsQuery = carsQuery.Where(c =>
                    c.Name.StartsWith(term) ||
                    (c.Owner != null && c.Owner.StartsWith(term)) ||
                    c.ChassisNumber.StartsWith(term));
            }

            model.Cars = await carsQuery
                .OrderByDescending(c => c.CreateAt)
                .Take(take)
                .ToListAsync();

            // Customers
            var customersQuery = _context.Customers
                .AsNoTracking()
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .AsQueryable();

            if (SearchPatterns.LooksLikeNationalCode(term))
            {
                customersQuery = customersQuery.Where(c => c.NationalCode.StartsWith(term));
            }
            else if (SearchPatterns.LooksLikePhone(term))
            {
                customersQuery = customersQuery.Where(c =>
                    c.PhoneNumber.StartsWith(term) ||
                    (c.LandlinePhone != null && c.LandlinePhone.StartsWith(term)));
            }
            else
            {
                customersQuery = customersQuery.Where(c =>
                    c.FirstName.StartsWith(term) ||
                    c.LastName.StartsWith(term) ||
                    (c.CarChassisNumber != null && c.CarChassisNumber.StartsWith(term)));
            }

            model.Customers = await customersQuery
                .AsSplitQuery()
                .OrderByDescending(c => c.CreateAt)
                .Take(take)
                .ToListAsync();

            // Documents
            var docsQuery = _context.Documents
                .AsNoTracking()
                .Include(d => d.Customer)
                .Include(d => d.Car)
                .Include(d => d.PowerOfAttorneyType)
                .AsQueryable();

            if (SearchPatterns.LooksLikeNationalCode(term))
            {
                docsQuery = docsQuery.Where(d =>
                    d.Customer != null && d.Customer.NationalCode.StartsWith(term));
            }
            else if (SearchPatterns.LooksLikeChassis(term))
            {
                docsQuery = docsQuery.Where(d =>
                    d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(term));
            }
            else
            {
                docsQuery = docsQuery.Where(d =>
                    (d.RecipientName != null && d.RecipientName.StartsWith(term)) ||
                    (d.Customer != null && (
                        d.Customer.FirstName.StartsWith(term) ||
                        d.Customer.LastName.StartsWith(term))));
            }

            model.Documents = await docsQuery
                .OrderByDescending(d => d.CreateAt)
                .Take(take)
                .ToListAsync();

            // Notes — title prefix only (content Contains is too expensive at 1M scale)
            model.Notes = await _context.Notes
                .AsNoTracking()
                .Where(n => n.Title.StartsWith(term))
                .OrderByDescending(n => n.CreatedAt)
                .Take(take)
                .ToListAsync();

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
