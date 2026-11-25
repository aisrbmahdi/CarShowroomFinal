using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    /// <summary>
    /// Car inventory. Chassis number is the primary key.
    /// Create/edit/delete and parking toggle require Admin or Manager.
    /// </summary>
    [Authorize]
    public class CarsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IParkedCarsCounter _parkedCarsCounter;
        private readonly IListCountCache _countCache;
        private readonly IMemoryCache _cache;
        private readonly IDashboardStatsService _dashboardStats;

        public CarsController(
            ApplicationDbContext context,
            IParkedCarsCounter parkedCarsCounter,
            IListCountCache countCache,
            IMemoryCache cache,
            IDashboardStatsService dashboardStats)
        {
            _context = context;
            _parkedCarsCounter = parkedCarsCounter;
            _countCache = countCache;
            _cache = cache;
            _dashboardStats = dashboardStats;
        }

        /// <summary>Paged car list — one card per car (no owner stacking).</summary>
        public async Task<IActionResult> Index(string searchString, int page = 1, string? after = null, string? before = null)
        {
            ViewData["CurrentFilter"] = searchString;
            ViewBag.parkedCars = await _parkedCarsCounter.GetCountAsync();

            // Lean list rows only — no Includes / no owner grouping.
            var baseCars = _context.Cars.AsNoTracking();
            IQueryable<Car> filtered;

            var term = SearchPatterns.Normalize(searchString);
            if (!string.IsNullOrEmpty(term))
            {
                // UNION of prefix seeks uses indexes better than a single OR scan.
                if (SearchPatterns.LooksLikeChassis(term))
                {
                    filtered = baseCars.Where(c => c.ChassisNumber.StartsWith(term))
                        .Union(baseCars.Where(c => c.LicensePlate != null && c.LicensePlate.StartsWith(term)));
                }
                else
                {
                    filtered = baseCars.Where(c => c.Name.StartsWith(term))
                        .Union(baseCars.Where(c => c.Owner != null && c.Owner.StartsWith(term)))
                        .Union(baseCars.Where(c => c.ChassisNumber.StartsWith(term)));
                }
            }
            else
            {
                filtered = baseCars.Where(c => c.CarPositionId == 1);
            }

            int? precomputedCount;
            Task<int>? countTask;
            if (string.IsNullOrEmpty(term))
            {
                // Parked counter is already cached — reuse as exact total.
                precomputedCount = (int)ViewBag.parkedCars;
                countTask = null;
            }
            else
            {
                var countKey = ListCountKeys.CarsSearchPrefix + term.ToLowerInvariant();
                (precomputedCount, countTask) = _countCache.ResolveForSeek(
                    countKey,
                    () => filtered.CountAsync(),
                    after,
                    before,
                    seconds: 90);
            }

            // Seek pagination (after/before) keeps next/prev fast on huge inventories.
            var pageCars = await PaginatedList<Car>.CreateByDateKeySeekAsync(
                filtered,
                c => c.CreateAt,
                c => c.ChassisNumber,
                k => k,
                s => s,
                async ids => await _context.Cars.AsNoTracking()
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
                        CarPositionId = c.CarPositionId
                    })
                    .ToListAsync(),
                page,
                12,
                precomputedCount,
                after,
                before,
                c => c.CreateAt,
                c => c.ChassisNumber,
                countTask: countTask);

            return View(pageCars);
        }

        // GET: Cars/Details/5
        /// <summary>Car details including linked customers.</summary>
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var car = await _context.Cars
                .AsNoTracking()
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Customer)
                .AsSplitQuery()
                .FirstOrDefaultAsync(m => m.ChassisNumber == id);
            if (car == null)
                return NotFound();

            return View(car);
        }

        // GET: Cars/Create
        /// <summary>Empty create form (Admin/Manager). Default position is پارکینگ.</summary>
        [Authorize(Roles = AppRoles.CanManageData)]
        public IActionResult Create()
        {
            var parkingId = _context.CarPositions.AsNoTracking()
                .Where(p => p.Name == "پارکینگ")
                .Select(p => (int?)p.Id)
                .FirstOrDefault() ?? 1;

            var car = new Car { CarPositionId = parkingId };
            LoadDropdowns(selectedCarPositionId: parkingId);
            return View(car);
        }

        // POST: Cars/Create
        /// <summary>Saves a new car. Persian entry date is converted to Gregorian.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Create(Car car, string PersianEntryDate, string TimePart)
        {
            string timeValue = string.IsNullOrEmpty(TimePart) ? "00:00:00" : TimePart;
            string fullPersianDateTime = PersianEntryDate + " " + timeValue;

            if (string.IsNullOrEmpty(PersianEntryDate) || !PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
            {
                ModelState.AddModelError("", "تاریخ وارد شده معتبر نیست. فرمت صحیح: 1404/01/15 14:30:00");
                LoadDropdowns(car.AgentId, car.CarPositionId);
                return View(car);
            }

            car.EntryDate = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);

            if (!car.CarPositionId.HasValue || car.CarPositionId <= 0)
            {
                car.CarPositionId = await _context.CarPositions.AsNoTracking()
                    .Where(p => p.Name == "پارکینگ")
                    .Select(p => (int?)p.Id)
                    .FirstOrDefaultAsync() ?? 1;
            }

            if (ModelState.IsValid)
            {
                if (await _context.Cars.AnyAsync(c => c.ChassisNumber == car.ChassisNumber))
                {
                    ModelState.AddModelError("ChassisNumber", "شماره شاسی تکراری است");
                    LoadDropdowns(car.AgentId, car.CarPositionId);
                    return View(car);
                }

                _context.Add(car);
                await _context.SaveChangesAsync();
                _parkedCarsCounter.Invalidate();
                _dashboardStats.Invalidate();
                InvalidateListCounts();
                InvalidateSuggestionCache();
                TempData["Success"] = "خودرو با موفقیت ثبت شد";
                return RedirectToAction(nameof(Index));
            }

            LoadDropdowns(car.AgentId, car.CarPositionId);
            return View(car);
        }

        // GET: Cars/Edit
        /// <summary>Edit form for an existing car.</summary>
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var car = await _context.Cars.FindAsync(id);
            if (car == null)
                return NotFound();

            LoadDropdowns(car.AgentId, car.CarPositionId);
            return View(car);
        }

        // POST: Cars/Edit
        /// <summary>Saves car edits, including Persian entry date.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Edit(string id, Car car, string PersianEntryDate, string TimePart)
        {
            if (id != car.ChassisNumber)
                return NotFound();

            if (!string.IsNullOrEmpty(PersianEntryDate))
            {
                string timeValue = string.IsNullOrEmpty(TimePart) ? "00:00" : TimePart;
                string fullPersianDateTime = PersianEntryDate + " " + timeValue;

                if (!PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    ModelState.AddModelError("", "تاریخ وارد شده معتبر نیست. فرمت صحیح: 1404/01/15 14:30");
                    LoadDropdowns(car.AgentId, car.CarPositionId);
                    return View(car);
                }

                car.EntryDate = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
            }
            else
            {
                var existingCar = await _context.Cars.AsNoTracking().FirstOrDefaultAsync(c => c.ChassisNumber == id);
                if (existingCar != null)
                {
                    car.EntryDate = existingCar.EntryDate;
                }
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(car);
                    await _context.SaveChangesAsync();
                    _parkedCarsCounter.Invalidate();
                    _dashboardStats.Invalidate();
                    InvalidateListCounts();
                    InvalidateSuggestionCache();
                    TempData["Success"] = "خودرو با موفقیت ویرایش شد";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CarExists(car.ChassisNumber))
                        return NotFound();
                    else
                        throw;
                }
            }

            LoadDropdowns(car.AgentId, car.CarPositionId);
            return View(car);
        }

        // GET: Cars/Delete
        /// <summary>Confirm delete. Blocked while documents or customers are still linked.</summary>
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var car = await _context.Cars
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Customer)
                .FirstOrDefaultAsync(m => m.ChassisNumber == id);
            if (car == null)
                return NotFound();

            var documentsCount = await _context.Documents
                .AsNoTracking()
                .CountAsync(d => d.CarChassisNumber == id);

            var relatedCustomers = new List<string>();
            if (car.Customer != null)
                relatedCustomers.Add($"{car.Customer.FirstName} {car.Customer.LastName}".Trim());

            if (car.CustomerCars != null)
            {
                foreach (var cc in car.CustomerCars)
                {
                    if (cc.Customer == null) continue;
                    var name = $"{cc.Customer.FirstName} {cc.Customer.LastName}".Trim();
                    if (!string.IsNullOrEmpty(name) && !relatedCustomers.Contains(name))
                        relatedCustomers.Add(name);
                }
            }

            ViewBag.HasDocuments = documentsCount > 0;
            ViewBag.DocumentsCount = documentsCount;
            ViewBag.HasCustomers = relatedCustomers.Count > 0;
            ViewBag.CustomerNames = relatedCustomers.Count > 0 ? string.Join("، ", relatedCustomers) : "هیچ";
            ViewBag.CustomersCount = relatedCustomers.Count;
            ViewBag.CanDelete = documentsCount == 0 && relatedCustomers.Count == 0;

            return View(car);
        }

        // POST: Cars/Delete
        /// <summary>Deletes the car after the confirm page.</summary>
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                var car = await _context.Cars
                    .Include(c => c.Customer)
                    .Include(c => c.CustomerCars)
                    .FirstOrDefaultAsync(c => c.ChassisNumber == id);

                if (car == null)
                    return NotFound();

                var documentsCount = await _context.Documents
                    .CountAsync(d => d.CarChassisNumber == id);
                if (documentsCount > 0)
                {
                    TempData["Error"] = $"امکان حذف این خودرو وجود ندارد زیرا {documentsCount} سند به آن متصل است. ابتدا اسناد مربوطه را حذف کنید.";
                    return RedirectToAction(nameof(Delete), new { id });
                }

                if (car.Customer != null || (car.CustomerCars != null && car.CustomerCars.Any()))
                {
                    TempData["Error"] = "این خودرو به مشتری متصل است. ابتدا رابطه مشتری را ویرایش یا حذف کنید.";
                    return RedirectToAction(nameof(Delete), new { id });
                }

                _context.Cars.Remove(car);
                await _context.SaveChangesAsync();
                _parkedCarsCounter.Invalidate();
                _dashboardStats.Invalidate();
                InvalidateListCounts();
                InvalidateSuggestionCache();
                TempData["Success"] = "خودرو با موفقیت حذف شد";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "حذف خودرو ممکن نیست؛ رکوردهای مرتبط (سند یا مشتری) هنوز وجود دارند.";
                return RedirectToAction(nameof(Delete), new { id });
            }
        }

        /// <summary>
        /// Switches پارکینگ ↔ خروج. Sets <see cref="Car.SoldAt"/> when the car leaves.
        /// </summary>
        /// <summary>
        /// Switches پارکینگ ↔ خروج. Sets <see cref="Car.SoldAt"/> when the car leaves.
        /// </summary>
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> ToggleParking(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var car = await _context.Cars.FindAsync(id);
            if (car == null)
                return NotFound();

            const int inParkingId = 1;
            const int outParkingId = 2;

            if (car.CarPositionId == inParkingId)
            {
                car.CarPositionId = outParkingId;
                car.SoldAt = DateTime.Now;
            }
            else if (car.CarPositionId == outParkingId)
            {
                car.CarPositionId = inParkingId;
                car.SoldAt = null;
            }
            else
            {
                car.CarPositionId = inParkingId;
                car.SoldAt = null;
            }

            car.UpdateAt = DateTime.Now;

            _context.Update(car);
            await _context.SaveChangesAsync();
            _parkedCarsCounter.Invalidate();
            _dashboardStats.Invalidate();
            InvalidateListCounts();

            return RedirectToAction(nameof(Index));
        }

        /// <summary>Creates an agent (broker) from the car form via AJAX, or returns the existing id.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> AddAgent(string agentName)
        {
            if (string.IsNullOrWhiteSpace(agentName))
            {
                return Json(new { success = false, message = "نام کارگزار نمی تواند خالی باشد" });
            }

            var existingAgent = await _context.Agents.FirstOrDefaultAsync(a => a.Name == agentName);
            if (existingAgent != null)
            {
                return Json(new { success = true, agentId = existingAgent.Id, agentName = existingAgent.Name, existing = true });
            }

            var newAgent = new Agent { Name = agentName };
            _context.Agents.Add(newAgent);
            await _context.SaveChangesAsync();

            return Json(new { success = true, agentId = newAgent.Id, agentName = newAgent.Name, existing = false });
        }

        // Helper methods
        private void LoadDropdowns(int? selectedAgentId = null, int? selectedCarPositionId = null)
        {
            ViewBag.AgentId = new SelectList(
                _context.Agents.AsNoTracking().OrderByDescending(a => a.CreateAt),
                "Id",
                "Name",
                selectedAgentId
            );

            ViewBag.CarPositionId = new SelectList(
                _context.CarPositions.AsNoTracking().OrderByDescending(cp => cp.CreateAt),
                "Id",
                "Name",
                selectedCarPositionId
            );

            ViewBag.CarNameSuggestions = GetCachedSuggestions("perf:car-name-suggestions", () =>
                _context.Cars.AsNoTracking()
                    .Where(c => c.Name != null && c.Name != "")
                    .Select(c => c.Name)
                    .Distinct()
                    .OrderBy(n => n)
                    .Take(300)
                    .ToList());

            ViewBag.CarModelSuggestions = GetCachedSuggestions("perf:car-model-suggestions", () =>
                _context.Cars.AsNoTracking()
                    .Where(c => c.Model != null && c.Model != "")
                    .Select(c => c.Model!)
                    .Distinct()
                    .OrderBy(n => n)
                    .Take(300)
                    .ToList());

            ViewBag.CarColorSuggestions = GetCachedSuggestions("perf:car-color-suggestions", () =>
                _context.Cars.AsNoTracking()
                    .Where(c => c.Color != null && c.Color != "")
                    .Select(c => c.Color!)
                    .Distinct()
                    .OrderBy(n => n)
                    .Take(300)
                    .ToList());

            ViewBag.CarOwnerSuggestions = GetCachedSuggestions("perf:car-owner-suggestions", () =>
                _context.Cars.AsNoTracking()
                    .Where(c => c.Owner != null && c.Owner != "")
                    .Select(c => c.Owner!)
                    .Distinct()
                    .OrderBy(n => n)
                    .Take(300)
                    .ToList());
        }

        private List<string> GetCachedSuggestions(string key, Func<List<string>> factory)
        {
            return _cache.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow =
                    TimeSpan.FromMinutes(PerformanceDefaults.SuggestionCacheMinutes);
                return factory();
            }) ?? new List<string>();
        }

        private void InvalidateSuggestionCache()
        {
            _cache.Remove("perf:car-name-suggestions");
            _cache.Remove("perf:car-model-suggestions");
            _cache.Remove("perf:car-color-suggestions");
            _cache.Remove("perf:car-owner-suggestions");
        }

        private void InvalidateListCounts()
        {
            _countCache.InvalidatePrefix(ListCountKeys.CarsSearchPrefix);
            _countCache.InvalidatePrefix(ListCountKeys.DrilldownPrefix);
            _countCache.InvalidatePrefix(ListCountKeys.ReportsCarsPrefix);
            _countCache.InvalidatePrefix(ListCountKeys.ReportsSoldPrefix);
            _countCache.Invalidate(ListCountKeys.CarsSoldReport);
            _countCache.Invalidate(ListCountKeys.CarsAll);
            _countCache.Invalidate(ListCountKeys.CarsParked);
        }

        private bool CarExists(string id)
        {
            return _context.Cars.Any(e => e.ChassisNumber == id);
        }
    }
}