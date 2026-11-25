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
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    /// <summary>Customers (seller/buyer) and their cars. Writes require Admin or Manager.</summary>
    [Authorize]
    public class CustomersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IListCountCache _countCache;
        private readonly IParkedCarsCounter _parkedCarsCounter;
        private readonly IDashboardStatsService _dashboardStats;
        private readonly IMemoryCache _cache;

        public CustomersController(
            ApplicationDbContext context,
            IListCountCache countCache,
            IParkedCarsCounter parkedCarsCounter,
            IDashboardStatsService dashboardStats,
            IMemoryCache cache)
        {
            _context = context;
            _countCache = countCache;
            _parkedCarsCounter = parkedCarsCounter;
            _dashboardStats = dashboardStats;
            _cache = cache;
        }

        private void InvalidateCustomerCaches()
        {
            _countCache.InvalidatePrefix(ListCountKeys.CustomersAll);
            _dashboardStats.Invalidate();
        }

        /// <summary>
        /// Same distinct-chassis-per-national-code semantics as the old UNION + in-memory Distinct,
        /// but aggregated in SQL so page national codes never pull millions of pair rows.
        /// </summary>
        private async Task<Dictionary<string, int>> LoadDistinctCarCountsByNationalAsync(List<string> nationalCodes)
        {
            var byNational = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (nationalCodes.Count == 0)
                return byNational;

            var conn = _context.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await _context.Database.OpenConnectionAsync();

            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 30;

            var paramNames = new List<string>(nationalCodes.Count);
            for (var i = 0; i < nationalCodes.Count; i++)
            {
                var name = "@nc" + i;
                paramNames.Add(name);
                var p = cmd.CreateParameter();
                p.ParameterName = name;
                p.Value = nationalCodes[i];
                cmd.Parameters.Add(p);
            }

            var inList = string.Join(",", paramNames);
            cmd.CommandText = $@"
SELECT nc, COUNT(DISTINCT chassis) AS cnt
FROM (
    SELECT c.NationalCode AS nc, c.CarChassisNumber AS chassis
    FROM Customers c
    WHERE c.NationalCode IN ({inList})
      AND c.CarChassisNumber IS NOT NULL AND c.CarChassisNumber <> N''
    UNION ALL
    SELECT c.NationalCode, cc.CarChassisNumber
    FROM CustomerCars cc
    INNER JOIN Customers c ON c.Id = cc.CustomerId
    WHERE c.NationalCode IN ({inList})
      AND cc.CarChassisNumber IS NOT NULL AND cc.CarChassisNumber <> N''
) x
GROUP BY nc;";

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var nc = reader.IsDBNull(0) ? "" : (reader.GetString(0) ?? "").Trim();
                if (nc.Length == 0) continue;
                byNational[nc] = reader.GetInt32(1);
            }

            return byNational;
        }

        // GET: Customers
        public async Task<IActionResult> Index(
            string searchNationalCode,
            string searchName,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            var filtered = _context.Customers.AsNoTracking().AsQueryable();

            var national = SearchPatterns.Normalize(searchNationalCode);
            var name = SearchPatterns.Normalize(searchName);

            if (!string.IsNullOrEmpty(national))
                filtered = filtered.Where(c => c.NationalCode.StartsWith(national));

            // UNION of prefix seeks — same OR results, better index use.
            if (!string.IsNullOrEmpty(name))
                filtered = filtered.WhereNameStartsWith(name);

            ViewData["CurrentNationalCodeFilter"] = searchNationalCode;
            ViewData["CurrentNameFilter"] = searchName;

            string countKey;
            if (string.IsNullOrEmpty(national) && string.IsNullOrEmpty(name))
            {
                countKey = ListCountKeys.CustomersAll;
            }
            else
            {
                countKey = ListCountKeys.CustomersSearchPrefix
                    + (national ?? string.Empty).ToLowerInvariant() + "|"
                    + (name ?? string.Empty).ToLowerInvariant();
            }

            int? precomputedCount;
            Task<int>? countTask;
            var unfiltered = string.IsNullOrEmpty(national) && string.IsNullOrEmpty(name);
            if (unfiltered
                && string.IsNullOrEmpty(after)
                && string.IsNullOrEmpty(before)
                && !_countCache.TryGet(countKey, out _))
            {
                // Mega-DB: never block first paint on COUNT(*) of 10M customers —
                // same partition-metadata approach the dashboard already uses.
                var approx = await DbScaleHints.GetApproxTableCountAsync(_context, "Customers", _cache);
                if (approx >= PerformanceDefaults.HugeDbCarThreshold)
                {
                    var n = (int)Math.Min(int.MaxValue, approx);
                    precomputedCount = await _countCache.GetOrCreateAsync(countKey, () => Task.FromResult(n), 180);
                    countTask = null;
                }
                else
                {
                    (precomputedCount, countTask) = _countCache.ResolveForSeek(
                        countKey,
                        () => _context.Customers.AsNoTracking().CountAsync(),
                        after,
                        before,
                        seconds: 180);
                }
            }
            else
            {
                (precomputedCount, countTask) = _countCache.ResolveForSeek(
                    countKey,
                    () => unfiltered
                        ? _context.Customers.AsNoTracking().CountAsync()
                        : filtered.CountAsync(),
                    after,
                    before,
                    seconds: unfiltered ? 180 : 90);
            }

            var carCap = PerformanceDefaults.CustomerListCarsCap;
            var result = await PaginatedList<Customer>.CreateByDateKeySeekAsync(
                filtered,
                c => c.CreateAt,
                c => c.Id,
                id => id.ToString(),
                s => int.Parse(s),
                async ids => await _context.Customers
                    .AsNoTracking()
                    .Where(c => ids.Contains(c.Id))
                    .Include(c => c.Car)
                    // Cap linked cars on the list page — Details still loads the full set.
                    .Include(c => c.CustomerCars.OrderByDescending(cc => cc.Id).Take(carCap))
                        .ThenInclude(cc => cc.Car)
                    .AsSplitQuery()
                    .ToListAsync(),
                page,
                12,
                precomputedCount,
                after,
                before,
                c => c.CreateAt,
                c => c.Id,
                countTask: countTask);

            // Distinct chassis per national code — UNION of pairs only (no full customer fan-out).
            var pageIds = result.Select(c => c.Id).ToList();
            Dictionary<int, int> carCounts;
            if (pageIds.Count == 0)
            {
                carCounts = new Dictionary<int, int>();
            }
            else
            {
                var nationalCodes = result
                    .Select(c => (c.NationalCode ?? string.Empty).Trim())
                    .Where(n => n.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var byNational = nationalCodes.Count > 0
                    ? await LoadDistinctCarCountsByNationalAsync(nationalCodes)
                    : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                carCounts = new Dictionary<int, int>(pageIds.Count);
                foreach (var c in result)
                {
                    var key = (c.NationalCode ?? string.Empty).Trim();
                    carCounts[c.Id] = key.Length > 0 && byNational.TryGetValue(key, out var n) ? n : 0;
                }
            }
            ViewBag.CustomerCarCounts = carCounts;

            // Use un-ordered filtered set so GROUP BY stays a cheap NationalCode seek.
            ViewBag.CustomerGroups = await PersonListGrouping.BuildCustomerGroupsAsync(result, filtered);
            return View(result);
        }

        /// <summary>Lazy siblings for a multi-customer national-code card on the Index page.</summary>
        [HttpGet]
        public async Task<IActionResult> GroupSiblings(
            string nationalCode,
            int? excludeId,
            string? searchNationalCode,
            string? searchName)
        {
            nationalCode = (nationalCode ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(nationalCode) || nationalCode == "—")
                return Json(new { items = Array.Empty<object>() });

            var filtered = _context.Customers.AsNoTracking().AsQueryable();
            var national = SearchPatterns.Normalize(searchNationalCode);
            var name = SearchPatterns.Normalize(searchName);

            if (!string.IsNullOrEmpty(national))
                filtered = filtered.Where(c => c.NationalCode.StartsWith(national));
            if (!string.IsNullOrEmpty(name))
                filtered = filtered.WhereNameStartsWith(name);

            var skipId = excludeId ?? 0;
            var items = await filtered
                .Where(c => c.NationalCode == nationalCode && c.Id != skipId)
                .OrderByDescending(c => c.CreateAt)
                .Take(PersonListGrouping.MaxPerPerson)
                .Select(c => new
                {
                    id = c.Id,
                    name = (c.FirstName + " " + c.LastName).Trim(),
                    phone = c.PhoneNumber,
                    type = c.Type == CustomerType.Buyer ? "خریدار" : "فروشنده",
                    typeCode = (int)c.Type,
                    chassis = c.CarChassisNumber,
                    url = Url.Action("Details", new { id = c.Id })
                })
                .ToListAsync();

            return Json(new { items });
        }

        // GET: Customers/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var customer = await _context.Customers
                .AsNoTracking()
                .Include(c => c.Car)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .Include(c => c.Documents)
                .AsSplitQuery()
                .FirstOrDefaultAsync(m => m.Id == id);

            if (customer == null)
                return NotFound();

            // One person (national code) may have multiple customer rows / cars — show them all.
            var national = (customer.NationalCode ?? string.Empty).Trim();
            List<Customer> samePerson;
            if (national.Length == 0)
            {
                samePerson = new List<Customer> { customer };
            }
            else
            {
                samePerson = await _context.Customers
                    .AsNoTracking()
                    .Where(c => c.NationalCode == national)
                    .Include(c => c.Car)
                    .Include(c => c.CustomerCars)
                        .ThenInclude(cc => cc.Car)
                    .AsSplitQuery()
                    .OrderByDescending(c => c.BuyAt ?? c.CreateAt)
                    .ToListAsync();

                if (samePerson.Count == 0)
                    samePerson = new List<Customer> { customer };
            }

            var linkedCars = new List<CustomerLinkedCarItem>();
            var seenChassis = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var person in samePerson)
            {
                void AddCar(Car? car, string relationLabel)
                {
                    if (car == null || string.IsNullOrWhiteSpace(car.ChassisNumber))
                        return;
                    if (!seenChassis.Add(car.ChassisNumber))
                        return;

                    linkedCars.Add(new CustomerLinkedCarItem
                    {
                        Car = car,
                        RelationLabel = relationLabel,
                        BuyAt = person.BuyAt,
                        RegisteredAt = person.CreateAt,
                        CustomerId = person.Id,
                        CustomerType = person.Type
                    });
                }

                if (person.CustomerCars != null)
                {
                    foreach (var cc in person.CustomerCars)
                    {
                        var label = cc.RelationType == "Seller" ? "فروشنده" : "خریدار";
                        AddCar(cc.Car, label);
                    }
                }

                if (person.Car != null)
                {
                    var label = person.Type == CustomerType.Seller ? "فروشنده" : "خریدار";
                    AddCar(person.Car, label);
                }
            }

            ViewBag.LinkedCars = linkedCars;
            ViewBag.SamePersonCount = samePerson.Count;
            return View(customer);
        }

        // GET: Customers/Create
        [Authorize(Roles = AppRoles.CanManageData)]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Customers/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Create(
            [Bind("NationalCode,FirstName,LastName,PhoneNumber,LandlinePhone,Address,Type")] Customer customer,
            string selectedCarChassisNumber,
            string BuyAt_Persian,
            string BuyAt_Time)
        {
            // ===== تبدیل تاریخ =====
            if (!string.IsNullOrWhiteSpace(BuyAt_Persian) && BuyAt_Persian != "0000/00/00")
            {
                string timeValue = string.IsNullOrEmpty(BuyAt_Time) ? "00:00:00" : BuyAt_Time;
                string fullPersianDateTime = BuyAt_Persian + " " + timeValue;

                if (PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    customer.BuyAt = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
                }
                else
                {
                    ModelState.AddModelError("BuyAt", "فرمت تاریخ خرید صحیح نیست. (مثال: 1404/01/15 14:30:00)");
                }
            }
            else
            {
                customer.BuyAt = null;
            }

            if (ModelState.IsValid)
            {
                // ===== ابتدا مشتری را ذخیره می‌کنیم =====
                _context.Add(customer);
                await _context.SaveChangesAsync();

                // ===== اگر خودرو انتخاب شده =====
                if (!string.IsNullOrEmpty(selectedCarChassisNumber))
                {
                    var existingCar = await _context.Cars
                        .Include(c => c.Customer)
                        .Include(c => c.CustomerCars)
                            .ThenInclude(cc => cc.Customer)
                        .FirstOrDefaultAsync(c => c.ChassisNumber == selectedCarChassisNumber);

                    if (existingCar != null)
                    {
                        // ===== بررسی روابط از هر دو منبع =====
                        bool hasSeller = false;
                        bool hasBuyer = false;

                        // 1. بررسی در رابطه قدیمی (One-to-One)
                        if (existingCar.Customer != null)
                        {
                            if (existingCar.Customer.Type == CustomerType.Seller)
                                hasSeller = true;
                            else if (existingCar.Customer.Type == CustomerType.Buyer)
                                hasBuyer = true;
                        }

                        // 2. بررسی در رابطه جدید (Many-to-Many)
                        if (existingCar.CustomerCars != null && existingCar.CustomerCars.Any())
                        {
                            foreach (var cc in existingCar.CustomerCars)
                            {
                                if (cc.RelationType == "Seller")
                                    hasSeller = true;
                                else if (cc.RelationType == "Buyer")
                                    hasBuyer = true;
                            }
                        }

                        // ===== منطق ثبت =====

                        // وضعیت 1: خودرو بدون مالک است
                        if (!hasSeller && !hasBuyer)
                        {
                            // ===== استفاده از CustomerCars =====
                            var customerCar = new CustomerCar
                            {
                                CustomerId = customer.Id,
                                CarChassisNumber = selectedCarChassisNumber,
                                RelationType = customer.Type == CustomerType.Buyer ? "Buyer" : "Seller",
                                AssignedAt = DateTime.Now
                            };
                            _context.CustomerCars.Add(customerCar);

                            // ===== پر کردن فیلدهای قدیمی برای سازگاری =====
                            customer.CarChassisNumber = selectedCarChassisNumber;
                            existingCar.CustomerId = customer.Id;

                            if (customer.Type == CustomerType.Buyer)
                                MarkCarSoldOutOfParking(existingCar);
                        }
                        // وضعیت 2: فقط فروشنده دارد
                        else if (hasSeller && !hasBuyer)
                        {
                            if (customer.Type == CustomerType.Buyer)
                            {
                                // ===== استفاده از CustomerCars =====
                                var customerCar = new CustomerCar
                                {
                                    CustomerId = customer.Id,
                                    CarChassisNumber = selectedCarChassisNumber,
                                    RelationType = "Buyer",
                                    AssignedAt = DateTime.Now
                                };
                                _context.CustomerCars.Add(customerCar);

                                // ===== به‌روزرسانی فیلدهای قدیمی =====
                                var seller = existingCar.Customer ?? existingCar.CustomerCars?
                                    .FirstOrDefault(cc => cc.RelationType == "Seller")?.Customer;

                                if (seller != null && seller.Id != customer.Id)
                                {
                                    seller.CarChassisNumber = null;
                                    _context.Entry(seller).State = EntityState.Modified;
                                }

                                customer.CarChassisNumber = selectedCarChassisNumber;
                                existingCar.CustomerId = customer.Id;
                                MarkCarSoldOutOfParking(existingCar);
                            }
                            else
                            {
                                TempData["Error"] = "❌ این خودرو قبلاً توسط فروشنده ثبت شده است و فقط خریدار می‌تواند آن را خریداری کند";
                                return RedirectToAction(nameof(Index));
                            }
                        }
                        // وضعیت 3: هم فروشنده و هم خریدار دارند
                        else if (hasSeller && hasBuyer)
                        {
                            TempData["Error"] = "❌ این خودرو قبلاً به فروشنده و خریدار متصل شده است و قابل ثبت مجدد نیست";
                            return RedirectToAction(nameof(Index));
                        }
                        // وضعیت 4: فقط خریدار دارد
                        else if (!hasSeller && hasBuyer)
                        {
                            TempData["Error"] = "❌ این خودرو قبلاً به خریدار فروخته شده است و قابل فروش مجدد نیست";
                            return RedirectToAction(nameof(Index));
                        }
                    }
                    else
                    {
                        TempData["Error"] = "❌ شماره شاسی وارد شده در سیستم ثبت نشده است";
                        return RedirectToAction(nameof(Index));
                    }
                }

                await _context.SaveChangesAsync();
                InvalidateCustomerCaches();
                TempData["Success"] = "مشتری با موفقیت ثبت شد";
                return RedirectToAction(nameof(Index));
            }

            return View(customer);
        }

        // GET: Customers/Edit/5
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var customer = await _context.Customers
                .Include(c => c.Car)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (customer == null)
                return NotFound();

            LoadAllCarsForEdit(customer.Id);
            return View(customer);
        }

        // POST: Customers/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,NationalCode,FirstName,LastName,PhoneNumber,LandlinePhone,Address,Type")] Customer customer,
            string selectedCarChassisNumber,
            string BuyAt_Persian,
            string BuyAt_Time)
        {
            if (id != customer.Id)
                return NotFound();

            // ===== تبدیل تاریخ =====
            DateTime? buyAt = null;
            if (!string.IsNullOrWhiteSpace(BuyAt_Persian) && BuyAt_Persian != "0000/00/00")
            {
                string timeValue = string.IsNullOrEmpty(BuyAt_Time) ? "00:00:00" : BuyAt_Time;
                string fullPersianDateTime = BuyAt_Persian + " " + timeValue;

                if (PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    buyAt = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
                }
                else
                {
                    ModelState.AddModelError("BuyAt", "فرمت تاریخ خرید صحیح نیست. (مثال: 1404/01/15 14:30:00)");
                }
            }

            if (!ModelState.IsValid)
            {
                LoadAllCarsForEdit(id);
                return View(customer);
            }

            var existingCustomer = await _context.Customers
                .Include(c => c.Car)
                .Include(c => c.CustomerCars)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (existingCustomer == null)
                return NotFound();

            // به‌روزرسانی اطلاعات مشتری
            existingCustomer.NationalCode = customer.NationalCode;
            existingCustomer.FirstName = customer.FirstName;
            existingCustomer.LastName = customer.LastName;
            existingCustomer.PhoneNumber = customer.PhoneNumber;
            existingCustomer.LandlinePhone = customer.LandlinePhone;
            existingCustomer.Address = customer.Address;
            existingCustomer.BuyAt = buyAt;
            existingCustomer.Type = customer.Type;

            // ===== مدیریت خودرو =====
            string? oldChassis = existingCustomer.CarChassisNumber;

            if (string.IsNullOrWhiteSpace(selectedCarChassisNumber))
            {
                // حذف خودرو از مشتری
                if (!string.IsNullOrEmpty(oldChassis))
                {
                    // حذف از رابطه جدید
                    var relationToRemove = existingCustomer.CustomerCars
                        .FirstOrDefault(cc => cc.CarChassisNumber == oldChassis);

                    if (relationToRemove != null)
                    {
                        _context.CustomerCars.Remove(relationToRemove);
                    }

                    // پاک کردن فیلدهای قدیمی
                    existingCustomer.CarChassisNumber = null;

                    var oldCar = await _context.Cars
                        .FirstOrDefaultAsync(c => c.ChassisNumber == oldChassis);
                    if (oldCar != null)
                    {
                        oldCar.CustomerId = null;
                        _context.Entry(oldCar).State = EntityState.Modified;
                    }
                }
            }
            else
            {
                var newCar = await _context.Cars
                    .Include(c => c.Customer)
                    .Include(c => c.CustomerCars)
                        .ThenInclude(cc => cc.Customer)
                    .FirstOrDefaultAsync(c => c.ChassisNumber == selectedCarChassisNumber);

                if (newCar == null)
                {
                    ModelState.AddModelError("", "❌ شماره شاسی وارد شده در سیستم ثبت نشده است");
                    LoadAllCarsForEdit(id);
                    return View(customer);
                }

                // ===== بررسی روابط از هر دو منبع =====
                bool hasSeller = false;
                bool hasBuyer = false;
                bool isAssignedToThisCustomer = false;
                int buyerCustomerId = 0;
                int sellerCustomerId = 0;

                // 1. بررسی در رابطه قدیمی (One-to-One)
                if (newCar.Customer != null)
                {
                    if (newCar.Customer.Id == id)
                        isAssignedToThisCustomer = true;

                    if (newCar.Customer.Type == CustomerType.Seller)
                    {
                        hasSeller = true;
                        sellerCustomerId = newCar.Customer.Id;
                    }
                    else if (newCar.Customer.Type == CustomerType.Buyer)
                    {
                        hasBuyer = true;
                        buyerCustomerId = newCar.Customer.Id;
                    }
                }

                // 2. بررسی در رابطه جدید (Many-to-Many)
                if (newCar.CustomerCars != null && newCar.CustomerCars.Any())
                {
                    foreach (var cc in newCar.CustomerCars)
                    {
                        if (cc.CustomerId == id)
                            isAssignedToThisCustomer = true;

                        if (cc.RelationType == "Seller")
                        {
                            hasSeller = true;
                            sellerCustomerId = cc.CustomerId;
                        }
                        else if (cc.RelationType == "Buyer")
                        {
                            hasBuyer = true;
                            buyerCustomerId = cc.CustomerId;
                        }
                    }
                }

                // ===== منطق ویرایش (اصلاح شده) =====
                bool canAssign = false;
                string errorMessage = "";

                // وضعیت 1: خودرو به همین مشتری تعلق دارد
                if (isAssignedToThisCustomer)
                {
                    canAssign = true;
                }
                // وضعیت 2: خودرو بدون مالک است
                else if (!hasSeller && !hasBuyer)
                {
                    canAssign = true;
                }
                // وضعیت 3: فقط فروشنده دارد
                else if (hasSeller && !hasBuyer)
                {
                    // فقط خریدار می‌تواند ثبت کند
                    if (customer.Type == CustomerType.Buyer)
                    {
                        // بررسی اینکه آیا این خریدار قبلاً این خودرو را دارد
                        if (buyerCustomerId == 0 || buyerCustomerId == id)
                        {
                            canAssign = true;
                        }
                        else
                        {
                            errorMessage = "❌ این خودرو قبلاً به خریدار دیگری فروخته شده است";
                        }
                    }
                    else
                    {
                        errorMessage = "❌ این خودرو قبلاً توسط فروشنده ثبت شده است و فقط خریدار می‌تواند آن را خریداری کند";
                    }
                }
                // وضعیت 4: هم فروشنده و هم خریدار دارند (کامل شده)
                else if (hasSeller && hasBuyer)
                {
                    // اگر کاربر خودش است، اجازه بده
                    if (isAssignedToThisCustomer)
                    {
                        canAssign = true;
                    }
                    else
                    {
                        errorMessage = "❌ این خودرو قبلاً به فروشنده و خریدار متصل شده است و قابل ثبت مجدد نیست";
                    }
                }
                // وضعیت 5: فقط خریدار دارد
                else if (!hasSeller && hasBuyer)
                {
                    // ===== مهم: اگر خودرو فقط خریدار دارد =====
                    // اگر کاربر خودش است، اجازه بده
                    if (customer.Id == buyerCustomerId)
                    {
                        canAssign = true;
                    }
                    else
                    {
                        errorMessage = "❌ این خودرو قبلاً به خریدار فروخته شده است و قابل فروش مجدد نیست";
                    }
                }

                if (!canAssign)
                {
                    ModelState.AddModelError("", errorMessage);
                    LoadAllCarsForEdit(id);
                    return View(customer);
                }

                // ===== بررسی: اگر کاربر فروشنده است و خودرو خریدار دارد، اجازه نده =====
                if (customer.Type == CustomerType.Seller && hasBuyer && !isAssignedToThisCustomer)
                {
                    ModelState.AddModelError("", "❌ یک فروشنده نمی‌تواند خودرویی را ثبت کند که قبلاً به خریدار فروخته شده است");
                    LoadAllCarsForEdit(id);
                    return View(customer);
                }

                // ===== اجرای تغییرات =====

                // اگر خودرو عوض شده و قبلاً خودروی دیگری داشت
                if (!string.IsNullOrEmpty(oldChassis) && oldChassis != selectedCarChassisNumber)
                {
                    // حذف رابطه قبلی
                    var oldRelation = existingCustomer.CustomerCars
                        .FirstOrDefault(cc => cc.CarChassisNumber == oldChassis);

                    if (oldRelation != null)
                    {
                        _context.CustomerCars.Remove(oldRelation);
                    }

                    // پاک کردن فیلد قدیمی
                    var oldCar = await _context.Cars
                        .FirstOrDefaultAsync(c => c.ChassisNumber == oldChassis);
                    if (oldCar != null)
                    {
                        oldCar.CustomerId = null;
                        _context.Entry(oldCar).State = EntityState.Modified;
                    }
                }

                // اضافه کردن رابطه جدید (اگر قبلاً وجود نداشته باشد)
                var newRelation = existingCustomer.CustomerCars
                    .FirstOrDefault(cc => cc.CarChassisNumber == selectedCarChassisNumber);

                if (newRelation == null && !isAssignedToThisCustomer)
                {
                    var customerCar = new CustomerCar
                    {
                        CustomerId = id,
                        CarChassisNumber = selectedCarChassisNumber,
                        RelationType = customer.Type == CustomerType.Buyer ? "Buyer" : "Seller",
                        AssignedAt = DateTime.Now
                    };
                    _context.CustomerCars.Add(customerCar);
                }

                // به‌روزرسانی فیلدهای قدیمی
                existingCustomer.CarChassisNumber = selectedCarChassisNumber;
                newCar.CustomerId = id;
                _context.Entry(newCar).State = EntityState.Modified;

                if (customer.Type == CustomerType.Buyer)
                    MarkCarSoldOutOfParking(newCar);
            }

            await _context.SaveChangesAsync();
            InvalidateCustomerCaches();
            TempData["Success"] = "مشتری با موفقیت ویرایش شد";
            return RedirectToAction(nameof(Index));
        }

        // GET: Customers/Delete/5
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var customer = await _context.Customers
                .Include(c => c.Car)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .Include(c => c.Documents)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (customer == null)
                return NotFound();

            var hasDocuments = customer.Documents != null && customer.Documents.Any();
            ViewBag.HasDocuments = hasDocuments;
            ViewBag.DocumentsCount = hasDocuments ? customer.Documents!.Count : 0;

            return View(customer);
        }

        // POST: Customers/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var customer = await _context.Customers
                    .Include(c => c.Documents)
                    .Include(c => c.CustomerCars)
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (customer == null)
                {
                    TempData["Error"] = "مشتری یافت نشد";
                    return RedirectToAction(nameof(Index));
                }

                bool hasDocuments = customer.Documents != null && customer.Documents.Any();
                if (hasDocuments)
                {
                    TempData["Error"] = "❌ امکان حذف این مشتری وجود ندارد زیرا برای این مشتری سند ثبت شده است. ابتدا اسناد مربوطه را حذف کنید.";
                    return RedirectToAction(nameof(Delete), new { id = id });
                }

                // حذف روابط CustomerCar
                if (customer.CustomerCars != null && customer.CustomerCars.Any())
                {
                    foreach (var relation in customer.CustomerCars.ToList())
                    {
                        _context.CustomerCars.Remove(relation);
                    }
                }

                _context.Customers.Remove(customer);
                await _context.SaveChangesAsync();
                InvalidateCustomerCaches();
                TempData["Success"] = "مشتری با موفقیت حذف شد";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                TempData["Error"] = $"خطا در حذف مشتری: {ex.Message}";
                return RedirectToAction(nameof(Delete), new { id = id });
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"خطای غیرمنتظره: {ex.Message}";
                return RedirectToAction(nameof(Delete), new { id = id });
            }
        }

        // ============ AJAX ACTIONS ============

        [HttpGet]
        public async Task<IActionResult> GetCustomerInfo(string nationalCode)
        {
            if (string.IsNullOrEmpty(nationalCode))
                return Json(new { exists = false });

            // Same result as before, without change-tracking or loading the full graph into memory.
            var customer = await _context.Customers.AsNoTracking()
                .Where(c => c.NationalCode == nationalCode)
                .Select(c => new
                {
                    c.FirstName,
                    c.LastName,
                    c.PhoneNumber,
                    LegacyChassis = c.CarChassisNumber,
                    LegacyName = c.Car != null ? c.Car.Name : null,
                    LegacyPlate = c.Car != null ? c.Car.LicensePlate : null,
                    Links = c.CustomerCars.Select(cc => new
                    {
                        cc.CarChassisNumber,
                        Name = cc.Car != null ? cc.Car.Name : null,
                        Plate = cc.Car != null ? cc.Car.LicensePlate : null
                    })
                })
                .FirstOrDefaultAsync();

            if (customer == null)
                return Json(new { exists = false });

            var cars = new List<(string Chassis, string? Name, string? Plate)>();
            if (!string.IsNullOrEmpty(customer.LegacyChassis))
                cars.Add((customer.LegacyChassis, customer.LegacyName, customer.LegacyPlate));

            foreach (var link in customer.Links)
            {
                if (string.IsNullOrEmpty(link.CarChassisNumber))
                    continue;
                if (cars.Any(x => string.Equals(x.Chassis, link.CarChassisNumber, StringComparison.OrdinalIgnoreCase)))
                    continue;
                cars.Add((link.CarChassisNumber, link.Name, link.Plate));
            }

            var firstCar = cars.FirstOrDefault();
            return Json(new
            {
                exists = true,
                fullName = $"{customer.FirstName} {customer.LastName}",
                phoneNumber = customer.PhoneNumber,
                carChassisNumber = firstCar.Chassis,
                carName = firstCar.Name,
                carLicensePlate = firstCar.Plate,
                carsCount = cars.Count
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetCarInfo(string chassisNumber)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { exists = false });

            var car = await _context.Cars.AsNoTracking()
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Customer)
                .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

            if (car == null)
                return Json(new { exists = false });

            var seller = car.CustomerCars?.FirstOrDefault(cc => cc.RelationType == "Seller")?.Customer
                         ?? car.Customer;
            var buyer = car.CustomerCars?.FirstOrDefault(cc => cc.RelationType == "Buyer")?.Customer;

            return Json(new
            {
                exists = true,
                carName = car.Name,
                licensePlate = car.LicensePlate ?? "",
                color = car.Color ?? "",
                model = car.Model ?? "",
                sellerNationalCode = seller?.NationalCode,
                sellerName = seller != null ? $"{seller.FirstName} {seller.LastName}" : null,
                buyerNationalCode = buyer?.NationalCode,
                buyerName = buyer != null ? $"{buyer.FirstName} {buyer.LastName}" : null,
                hasSeller = seller != null,
                hasBuyer = buyer != null
            });
        }

        [HttpGet]
        public async Task<IActionResult> CheckCarExistence(string chassisNumber, int? currentCustomerId = null)
        {
            try
            {
                if (string.IsNullOrEmpty(chassisNumber))
                    return Json(new { exists = false });

                var car = await _context.Cars.AsNoTracking()
                    .Include(c => c.Customer)
                    .Include(c => c.CustomerCars)
                        .ThenInclude(cc => cc.Customer)
                    .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

                if (car == null)
                    return Json(new { exists = false });

                // ===== بررسی روابط از هر دو منبع =====
                bool hasSeller = false;
                bool hasBuyer = false;
                bool isAssignedToThisCustomer = false;
                string ownerNationalCode = "";
                string ownerName = "";
                string ownerType = "";
                string statusMessage = "";
                string statusType = "";

                // 1. بررسی در رابطه قدیمی
                if (car.Customer != null)
                {
                    if (car.Customer.Type == CustomerType.Seller)
                        hasSeller = true;
                    else if (car.Customer.Type == CustomerType.Buyer)
                        hasBuyer = true;

                    if (currentCustomerId.HasValue && car.Customer.Id == currentCustomerId.Value)
                    {
                        isAssignedToThisCustomer = true;
                        ownerNationalCode = car.Customer.NationalCode;
                        ownerName = $"{car.Customer.FirstName} {car.Customer.LastName}";
                        ownerType = car.Customer.Type == CustomerType.Buyer ? "خریدار" : "فروشنده";
                    }
                }

                // 2. بررسی در رابطه جدید
                if (car.CustomerCars != null && car.CustomerCars.Any())
                {
                    foreach (var cc in car.CustomerCars)
                    {
                        if (cc.RelationType == "Seller")
                            hasSeller = true;
                        else if (cc.RelationType == "Buyer")
                            hasBuyer = true;

                        if (currentCustomerId.HasValue && cc.CustomerId == currentCustomerId.Value)
                        {
                            isAssignedToThisCustomer = true;
                            ownerNationalCode = cc.Customer?.NationalCode ?? "";
                            ownerName = cc.Customer != null ? $"{cc.Customer.FirstName} {cc.Customer.LastName}" : "";
                            ownerType = cc.RelationType == "Seller" ? "فروشنده" : "خریدار";
                        }
                    }
                }

                // ===== تعیین وضعیت =====
                if (!hasSeller && !hasBuyer)
                {
                    statusMessage = "✓ خودرو بدون مالک است - قابل ثبت برای فروشنده و خریدار";
                    statusType = "available";
                }
                else if (isAssignedToThisCustomer)
                {
                    statusMessage = $"✓ این خودرو به همین مشتری ({ownerName}) تعلق دارد";
                    statusType = "assigned";
                }
                else if (hasSeller && !hasBuyer)
                {
                    var seller = car.CustomerCars?.FirstOrDefault(cc => cc.RelationType == "Seller")?.Customer
                                 ?? car.Customer;

                    if (seller != null)
                    {
                        ownerNationalCode = seller.NationalCode;
                        ownerName = $"{seller.FirstName} {seller.LastName}";
                        ownerType = "فروشنده";
                    }
                    statusMessage = $"ℹ️ این خودرو به فروشنده ({ownerName}) تعلق دارد - فقط خریدار می‌تواند ثبت کند";
                    statusType = "seller";
                }
                else if (hasSeller && hasBuyer)
                {
                    statusMessage = $"❌ این خودرو قبلاً به فروشنده و خریدار متصل شده است و قابل ثبت مجدد نیست";
                    statusType = "complete";
                }
                else if (!hasSeller && hasBuyer)
                {
                    var buyer = car.CustomerCars?.FirstOrDefault(cc => cc.RelationType == "Buyer")?.Customer
                                ?? car.Customer;

                    if (buyer != null)
                    {
                        ownerNationalCode = buyer.NationalCode;
                        ownerName = $"{buyer.FirstName} {buyer.LastName}";
                        ownerType = "خریدار";
                    }
                    statusMessage = $"❌ این خودرو قبلاً به خریدار ({ownerName}) فروخته شده است و قابل فروش مجدد نیست";
                    statusType = "buyer";
                }

                return Json(new
                {
                    exists = true,
                    carName = car.Name ?? "",
                    licensePlate = car.LicensePlate ?? "",
                    color = car.Color ?? "",
                    model = car.Model ?? "",
                    isAvailable = !hasSeller && !hasBuyer,
                    isAssignedToThisCustomer = isAssignedToThisCustomer,
                    ownerNationalCode = ownerNationalCode,
                    ownerName = ownerName,
                    ownerType = ownerType,
                    statusMessage = statusMessage,
                    statusType = statusType,
                    hasSeller = hasSeller,
                    hasBuyer = hasBuyer
                });
            }
            catch (Exception ex)
            {
                return Json(new { exists = false, error = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> CheckCarAvailability(string chassisNumber, int? currentCustomerId = null)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { available = true, message = "" });

            var car = await _context.Cars
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

            if (car == null)
                return Json(new { available = false, message = "شماره شاسی معتبر نیست" });

            bool hasSeller = false;
            bool hasBuyer = false;
            bool isAssigned = false;

            if (car.Customer != null)
            {
                if (currentCustomerId.HasValue && car.Customer.Id == currentCustomerId.Value)
                    isAssigned = true;

                if (car.Customer.Type == CustomerType.Seller)
                    hasSeller = true;
                else if (car.Customer.Type == CustomerType.Buyer)
                    hasBuyer = true;
            }

            if (car.CustomerCars != null && car.CustomerCars.Any())
            {
                foreach (var cc in car.CustomerCars)
                {
                    if (currentCustomerId.HasValue && cc.CustomerId == currentCustomerId.Value)
                        isAssigned = true;

                    if (cc.RelationType == "Seller")
                        hasSeller = true;
                    else if (cc.RelationType == "Buyer")
                        hasBuyer = true;
                }
            }

            if (isAssigned)
                return Json(new { available = true, message = "خودرو به این مشتری تعلق دارد" });

            if (!hasSeller && !hasBuyer)
                return Json(new { available = true, message = "خودرو بدون مالک است" });

            if (hasSeller && !hasBuyer)
                return Json(new { available = true, message = "خودرو به فروشنده تعلق دارد - خریدار می‌تواند ثبت کند" });

            if (hasSeller && hasBuyer)
                return Json(new { available = false, message = "خودرو قبلاً به فروشنده و خریدار متصل شده است" });

            if (!hasSeller && hasBuyer)
                return Json(new { available = false, message = "خودرو قبلاً به خریدار فروخته شده است" });

            return Json(new { available = true, message = "" });
        }

        // ============ HELPER METHODS ============

        /// <summary>When a buyer (sale) is registered, move the car out of parking.</summary>
        private void MarkCarSoldOutOfParking(Car car)
        {
            const int outParkingId = 2;
            var changed = false;
            if (car.CarPositionId != outParkingId)
            {
                car.CarPositionId = outParkingId;
                changed = true;
            }
            if (car.SoldAt == null)
            {
                car.SoldAt = DateTime.Now;
                changed = true;
            }
            if (changed)
            {
                car.UpdateAt = DateTime.Now;
                _context.Entry(car).State = EntityState.Modified;
                _parkedCarsCounter.Invalidate();
            }
        }

        private void LoadAllCarsForEdit(int customerId, string? selectedChassisNumber = null)
        {
            // Car picker on Create/Edit is AJAX search — do not load all Cars into a SelectList.
            var customerRelations = _context.CustomerCars
                .AsNoTracking()
                .Where(cc => cc.CustomerId == customerId)
                .Select(cc => cc.CarChassisNumber)
                .ToList();

            var customer = _context.Customers.AsNoTracking().FirstOrDefault(c => c.Id == customerId);
            if (customer != null && !string.IsNullOrEmpty(customer.CarChassisNumber) &&
                !customerRelations.Contains(customer.CarChassisNumber))
            {
                customerRelations.Add(customer.CarChassisNumber);
            }

            ViewBag.CurrentCarChassisNumber = selectedChassisNumber ?? customerRelations.FirstOrDefault();
        }

        private bool CustomerExists(int id)
        {
            return _context.Customers.Any(e => e.Id == id);
        }
    }
}