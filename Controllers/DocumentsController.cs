using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;

namespace CarShowroom.Controllers
{
    /// <summary>Power-of-attorney documents linked to a customer and a chassis number.</summary>
    [Authorize]
    public class DocumentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IListCountCache _countCache;
        private readonly IDashboardStatsService _dashboardStats;
        private readonly IMemoryCache _cache;

        public DocumentsController(
            ApplicationDbContext context,
            IListCountCache countCache,
            IDashboardStatsService dashboardStats,
            IMemoryCache cache)
        {
            _context = context;
            _countCache = countCache;
            _dashboardStats = dashboardStats;
            _cache = cache;
        }

        // GET: Documents
        public async Task<IActionResult> Index(
            string searchNationalCode,
            string searchChassisNumber,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            var filtered = _context.Documents.AsNoTracking().AsQueryable();

            var national = SearchPatterns.Normalize(searchNationalCode);
            var chassis = SearchPatterns.Normalize(searchChassisNumber);

            if (!string.IsNullOrEmpty(national))
            {
                // Semi-join on CustomerId — same rows as navigation NationalCode.StartsWith.
                filtered = filtered.WhereCustomerNationalStartsWith(
                    _context.Customers.AsNoTracking(), national);
                ViewData["CurrentNationalCodeFilter"] = searchNationalCode;
            }

            if (!string.IsNullOrEmpty(chassis))
            {
                filtered = filtered.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(chassis));
                ViewData["CurrentChassisFilter"] = searchChassisNumber;
            }

            var unfiltered = string.IsNullOrEmpty(national) && string.IsNullOrEmpty(chassis);
            var countKey = unfiltered
                ? ListCountKeys.DocumentsAll
                : ListCountKeys.DocumentsSearchPrefix
                    + (national ?? string.Empty).ToLowerInvariant() + "|"
                    + (chassis ?? string.Empty).ToLowerInvariant();

            int? precomputedCount;
            Task<int>? countTask;
            if (unfiltered
                && string.IsNullOrEmpty(after)
                && string.IsNullOrEmpty(before)
                && !_countCache.TryGet(countKey, out _))
            {
                var approx = await DbScaleHints.GetApproxTableCountAsync(_context, "Documents", _cache);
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
                        () => _context.Documents.AsNoTracking().CountAsync(),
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
                        ? _context.Documents.AsNoTracking().CountAsync()
                        : filtered.CountAsync(),
                    after,
                    before,
                    seconds: unfiltered ? 180 : 90);
            }

            // Newest first by Id — seek pagination keeps next/prev O(1) on large tables.
            var result = await PaginatedList<Document>.CreateByKeySeekAsync(
                filtered,
                d => d.Id,
                id => id.ToString(),
                s => int.Parse(s),
                async ids => await _context.Documents
                    .AsNoTracking()
                    .Where(d => ids.Contains(d.Id))
                    .Include(d => d.Customer)
                    .Include(d => d.Car)
                    .Include(d => d.PowerOfAttorneyType)
                    .AsSplitQuery()
                    .ToListAsync(),
                page,
                12,
                precomputedCount,
                after,
                before,
                d => d.Id,
                countTask: countTask);

            ViewBag.DocumentGroups = await PersonListGrouping.BuildDocumentGroupsAsync(
                result, filtered, _context.Customers.AsNoTracking());
            return View(result);
        }

        /// <summary>Lazy siblings for a multi-document person card on the Index page.</summary>
        [HttpGet]
        public async Task<IActionResult> GroupSiblings(
            string nationalCode,
            int? excludeId,
            string? searchNationalCode,
            string? searchChassisNumber)
        {
            nationalCode = (nationalCode ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(nationalCode) || nationalCode == "—")
                return Json(new { items = Array.Empty<object>() });

            var filtered = _context.Documents.AsNoTracking().AsQueryable();
            var national = SearchPatterns.Normalize(searchNationalCode);
            var chassis = SearchPatterns.Normalize(searchChassisNumber);

            if (!string.IsNullOrEmpty(national))
            {
                filtered = filtered.WhereCustomerNationalStartsWith(
                    _context.Customers.AsNoTracking(), national);
            }
            if (!string.IsNullOrEmpty(chassis))
                filtered = filtered.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(chassis));

            var skipId = excludeId ?? 0;
            var pc = new System.Globalization.PersianCalendar();
            var siblingCustomerIds = _context.Customers.AsNoTracking()
                .Where(c => c.NationalCode == nationalCode)
                .Select(c => c.Id);
            var rows = await filtered
                .Where(d => siblingCustomerIds.Contains(d.CustomerId) && d.Id != skipId)
                .OrderByDescending(d => d.Id)
                .Take(PersonListGrouping.MaxPerPerson)
                .Select(d => new
                {
                    d.Id,
                    d.CarChassisNumber,
                    CarName = d.Car != null ? d.Car.Name : null,
                    d.DocumentSigningDate,
                    TypeName = d.PowerOfAttorneyType != null ? d.PowerOfAttorneyType.Name : null
                })
                .ToListAsync();

            var items = rows.Select(d =>
            {
                string signing = "—";
                if (d.DocumentSigningDate.HasValue &&
                    d.DocumentSigningDate.Value != DateTime.MinValue &&
                    d.DocumentSigningDate.Value != DateTime.MaxValue)
                {
                    var dt = d.DocumentSigningDate.Value;
                    signing = $"{pc.GetYear(dt)}/{pc.GetMonth(dt):D2}/{pc.GetDayOfMonth(dt):D2}";
                }

                return new
                {
                    id = d.Id,
                    carName = string.IsNullOrWhiteSpace(d.CarName) ? "خودرو" : d.CarName,
                    chassis = d.CarChassisNumber,
                    signing,
                    typeName = d.TypeName,
                    url = Url.Action("Details", new { id = d.Id })
                };
            });

            return Json(new { items });
        }

        // GET: Documents/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var document = await _context.Documents
                .AsNoTracking()
                .Include(d => d.Car)
                .Include(d => d.Customer)
                .Include(d => d.PowerOfAttorneyType)
                .AsSplitQuery()
                .FirstOrDefaultAsync(m => m.Id == id);

            if (document == null)
                return NotFound();

            // All documents for the same national code — shown separately in Details.
            var national = (document.Customer?.NationalCode ?? string.Empty).Trim();
            List<Document> personDocuments;
            if (national.Length == 0)
            {
                personDocuments = new List<Document> { document };
            }
            else
            {
                var customerIds = await _context.Customers.AsNoTracking()
                    .Where(c => c.NationalCode == national)
                    .Select(c => c.Id)
                    .ToListAsync();

                personDocuments = await _context.Documents
                    .AsNoTracking()
                    .Where(d => customerIds.Contains(d.CustomerId))
                    .Include(d => d.Car)
                    .Include(d => d.Customer)
                    .Include(d => d.PowerOfAttorneyType)
                    .AsSplitQuery()
                    .OrderByDescending(d => d.DocumentSigningDate ?? d.CreateAt)
                    .ThenByDescending(d => d.Id)
                    .ToListAsync();

                if (personDocuments.Count == 0)
                    personDocuments = new List<Document> { document };
            }

            ViewBag.PersonDocuments = personDocuments;
            ViewBag.PersonNationalCode = string.IsNullOrWhiteSpace(national) ? "—" : national;
            ViewBag.PersonCustomerName = document.Customer == null
                ? "—"
                : $"{document.Customer.FirstName} {document.Customer.LastName}".Trim();
            return View(document);
        }

        // GET: Documents/Create
        [Authorize(Roles = AppRoles.CanManageData)]
        public IActionResult Create()
        {
            LoadDropdowns();
            return View(new Document());
        }

        // POST: Documents/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Create(Document document,
                                                string DocumentSigningDate_Persian,
                                                string DocumentSigningDate_Time,
                                                string DocumentDeliveryDate_Persian,
                                                string DocumentDeliveryDate_Time,
                                                string DocumentsSendDate_Persian,
                                                string DocumentsSendDate_Time,
                                                string customerNationalCodeInput)
        {
            // Convert dates
            ConvertDates(document, DocumentSigningDate_Persian, DocumentSigningDate_Time,
                        DocumentDeliveryDate_Persian, DocumentDeliveryDate_Time,
                        DocumentsSendDate_Persian, DocumentsSendDate_Time);

            // Validate Customer
            if (document.CustomerId <= 0)
            {
                ModelState.AddModelError("CustomerId", "انتخاب مشتری الزامی است");
            }
            else
            {
                var customerExists = await _context.Customers.AnyAsync(c => c.Id == document.CustomerId);
                if (!customerExists)
                {
                    ModelState.AddModelError("CustomerId", "مشتری انتخاب شده در سیستم ثبت نشده است");
                }
            }

            // Validate Car - Check if it exists AND belongs to the customer
            if (!string.IsNullOrEmpty(document.CarChassisNumber))
            {
                document.CarChassisNumber = document.CarChassisNumber.Trim();
                var car = await _context.Cars
                    .FirstOrDefaultAsync(c => c.ChassisNumber.Trim() == document.CarChassisNumber);

                if (car == null)
                {
                    ModelState.AddModelError("CarChassisNumber", "شماره شاسی خودرو در سیستم ثبت نشده است");
                }
                else
                {
                    document.CarChassisNumber = car.ChassisNumber;

                    // UI may pick the first customer row for a national code while the car
                    // is linked to another row with the same code — resolve the real owner.
                    var owningCustomerId = await CustomerCarHelper.ResolveOwningCustomerIdAsync(
                        _context, document.CustomerId, document.CarChassisNumber);

                    if (owningCustomerId == null)
                    {
                        ModelState.AddModelError("CarChassisNumber", "این خودرو به مشتری انتخاب شده تعلق ندارد");
                    }
                    else
                    {
                        document.CustomerId = owningCustomerId.Value;

                        // Block re-registration for this chassis under the same national code
                        // (customer may have multiple rows with the same code).
                        var nationalForDoc = await _context.Customers.AsNoTracking()
                            .Where(c => c.Id == document.CustomerId)
                            .Select(c => c.NationalCode)
                            .FirstOrDefaultAsync();
                        var siblingIds = string.IsNullOrWhiteSpace(nationalForDoc)
                            ? new List<int> { document.CustomerId }
                            : await _context.Customers.AsNoTracking()
                                .Where(c => c.NationalCode == nationalForDoc)
                                .Select(c => c.Id)
                                .ToListAsync();

                        var hasDocument = await _context.Documents
                            .AnyAsync(d => d.CarChassisNumber == document.CarChassisNumber &&
                                          siblingIds.Contains(d.CustomerId));

                        if (hasDocument)
                        {
                            ModelState.AddModelError("CarChassisNumber", "برای این خودرو قبلاً سند ثبت شده است");
                        }
                    }
                }
            }

            // Optional: validate attorney type
            if (document.PowerOfAttorneyTypeId.HasValue && document.PowerOfAttorneyTypeId.Value > 0)
            {
                var typeExists = await _context.PowerOfAttorneyTypes.AnyAsync(p => p.Id == document.PowerOfAttorneyTypeId.Value);
                if (!typeExists)
                {
                    ModelState.AddModelError("PowerOfAttorneyTypeId", "نوع وکالت انتخاب شده در سیستم ثبت نشده است");
                }
            }

            if (ModelState.IsValid)
            {
                document.CreateAt = DateTime.Now;
                document.RegisteredAt ??= document.CreateAt;
                _context.Add(document);
                await _context.SaveChangesAsync();
                _countCache.InvalidatePrefix(ListCountKeys.DocumentsAll);
                _dashboardStats.Invalidate();
                TempData["Success"] = "سند با موفقیت ثبت شد";
                return RedirectToAction(nameof(Index));
            }

            // If we get here, something failed
            LoadDropdowns(document);
            ViewBag.CustomerNationalCode = customerNationalCodeInput;
            ViewBag.DocumentSigningDate_Persian = DocumentSigningDate_Persian;
            ViewBag.DocumentSigningDate_Time = DocumentSigningDate_Time;
            ViewBag.DocumentDeliveryDate_Persian = DocumentDeliveryDate_Persian;
            ViewBag.DocumentDeliveryDate_Time = DocumentDeliveryDate_Time;
            ViewBag.DocumentsSendDate_Persian = DocumentsSendDate_Persian;
            ViewBag.DocumentsSendDate_Time = DocumentsSendDate_Time;
            return View(document);
        }

        // GET: Documents/Edit/5
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var document = await _context.Documents
                .Include(d => d.Car)
                .Include(d => d.Customer)
                .Include(d => d.PowerOfAttorneyType)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (document == null)
                return NotFound();

            LoadDropdowns(document);
            return View(document);
        }

        // POST: Documents/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Edit(int id, Document document,
                                              string DocumentSigningDate_Persian,
                                              string DocumentSigningDate_Time,
                                              string DocumentDeliveryDate_Persian,
                                              string DocumentDeliveryDate_Time,
                                              string DocumentsSendDate_Persian,
                                              string DocumentsSendDate_Time)
        {
            if (id != document.Id)
                return NotFound();

            var existingDocument = await _context.Documents.FindAsync(id);
            if (existingDocument == null)
                return NotFound();

            existingDocument.CustomerId = document.CustomerId;
            existingDocument.CarChassisNumber = document.CarChassisNumber;
            existingDocument.PowerOfAttorneyTypeId = document.PowerOfAttorneyTypeId;
            existingDocument.PowerOfAttorneyDuration = document.PowerOfAttorneyDuration;
            existingDocument.RecipientName = document.RecipientName;
            existingDocument.Description = document.Description;

            ConvertDates(existingDocument, DocumentSigningDate_Persian, DocumentSigningDate_Time,
                        DocumentDeliveryDate_Persian, DocumentDeliveryDate_Time,
                        DocumentsSendDate_Persian, DocumentsSendDate_Time);

            // Validate Customer
            if (existingDocument.CustomerId <= 0)
            {
                ModelState.AddModelError("CustomerId", "انتخاب مشتری الزامی است");
            }
            else
            {
                var customerExists = await _context.Customers.AnyAsync(c => c.Id == existingDocument.CustomerId);
                if (!customerExists)
                {
                    ModelState.AddModelError("CustomerId", "مشتری انتخاب شده در سیستم ثبت نشده است");
                }
            }

            // Validate Car
            if (!string.IsNullOrEmpty(existingDocument.CarChassisNumber))
            {
                existingDocument.CarChassisNumber = existingDocument.CarChassisNumber.Trim();
                var car = await _context.Cars
                    .FirstOrDefaultAsync(c => c.ChassisNumber.Trim() == existingDocument.CarChassisNumber);

                if (car == null)
                {
                    ModelState.AddModelError("CarChassisNumber", "شماره شاسی خودرو در سیستم ثبت نشده است");
                }
                else
                {
                    existingDocument.CarChassisNumber = car.ChassisNumber;

                    var owningCustomerId = await CustomerCarHelper.ResolveOwningCustomerIdAsync(
                        _context, existingDocument.CustomerId, existingDocument.CarChassisNumber);

                    if (owningCustomerId == null)
                    {
                        ModelState.AddModelError("CarChassisNumber", "این خودرو به مشتری انتخاب شده تعلق ندارد");
                    }
                    else
                    {
                        existingDocument.CustomerId = owningCustomerId.Value;

                        var nationalForDoc = await _context.Customers.AsNoTracking()
                            .Where(c => c.Id == existingDocument.CustomerId)
                            .Select(c => c.NationalCode)
                            .FirstOrDefaultAsync();
                        var siblingIds = string.IsNullOrWhiteSpace(nationalForDoc)
                            ? new List<int> { existingDocument.CustomerId }
                            : await _context.Customers.AsNoTracking()
                                .Where(c => c.NationalCode == nationalForDoc)
                                .Select(c => c.Id)
                                .ToListAsync();

                        var hasDocument = await _context.Documents
                            .AnyAsync(d => d.CarChassisNumber == existingDocument.CarChassisNumber &&
                                          siblingIds.Contains(d.CustomerId) &&
                                          d.Id != existingDocument.Id);

                        if (hasDocument)
                        {
                            ModelState.AddModelError("CarChassisNumber", "برای این خودرو قبلاً سند ثبت شده است");
                        }
                    }
                }
            }

            if (existingDocument.PowerOfAttorneyTypeId.HasValue && existingDocument.PowerOfAttorneyTypeId.Value > 0)
            {
                var typeExists = await _context.PowerOfAttorneyTypes.AnyAsync(p => p.Id == existingDocument.PowerOfAttorneyTypeId.Value);
                if (!typeExists)
                {
                    ModelState.AddModelError("PowerOfAttorneyTypeId", "نوع وکالت انتخاب شده در سیستم ثبت نشده است");
                }
            }

            if (ModelState.IsValid)
            {
                try
                {
                    existingDocument.UpdateAt = DateTime.Now;
                    if (existingDocument.CreateAt == null)
                        existingDocument.CreateAt = DateTime.Now;
                    _context.Update(existingDocument);
                    await _context.SaveChangesAsync();
                    _countCache.InvalidatePrefix(ListCountKeys.DocumentsAll);
                    _dashboardStats.Invalidate();
                    TempData["Success"] = "سند با موفقیت ویرایش شد";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!DocumentExists(id))
                        return NotFound();
                    else
                        throw;
                }
            }

            LoadDropdowns(existingDocument);
            return View(existingDocument);
        }

        // GET: Documents/Delete/5
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var document = await _context.Documents
                .Include(d => d.Car)
                .Include(d => d.Customer)
                .Include(d => d.PowerOfAttorneyType)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (document == null)
                return NotFound();

            return View(document);
        }

        // POST: Documents/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var document = await _context.Documents.FindAsync(id);
            if (document != null)
            {
                _context.Documents.Remove(document);
                await _context.SaveChangesAsync();
                _countCache.InvalidatePrefix(ListCountKeys.DocumentsAll);
                _dashboardStats.Invalidate();
                TempData["Success"] = "سند با موفقیت حذف شد";
            }
            return RedirectToAction(nameof(Index));
        }

        // ============ AJAX ACTIONS ============

        [HttpGet]
        public async Task<IActionResult> CheckCustomerExists(string nationalCode)
        {
            if (string.IsNullOrEmpty(nationalCode))
                return Json(new { exists = false });

            var exists = await _context.Customers.AnyAsync(c => c.NationalCode == nationalCode);
            return Json(new { exists = exists });
        }

        [HttpGet]
        public async Task<IActionResult> CheckCarExists(string chassisNumber)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { exists = false });

            var exists = await _context.Cars.AnyAsync(c => c.ChassisNumber == chassisNumber);
            return Json(new { exists = exists });
        }

        [HttpGet]
        public async Task<IActionResult> GetCustomerInfo(string nationalCode)
        {
            if (string.IsNullOrEmpty(nationalCode))
                return Json(new { exists = false });

            // Get ALL customers with this national code
            var customers = await _context.Customers
                .Where(c => c.NationalCode == nationalCode)
                .ToListAsync();

            if (customers == null || customers.Count == 0)
                return Json(new { exists = false });

            // Get the first customer
            var customer = customers[0];

            // Get all car chassis numbers for this national code (CustomerCar + legacy)
            var chassisNumbers = await CustomerCarHelper.GetChassisNumbersForNationalCodeAsync(
                _context, nationalCode);

            // Get car information for all cars (one docs query — same hasDocument flags)
            var carsList = new List<object>();
            if (chassisNumbers.Any())
            {
                var cars = await _context.Cars.AsNoTracking()
                    .Where(c => chassisNumbers.Contains(c.ChassisNumber))
                    .ToListAsync();

                // Any document under ANY customer row with this national code counts as registered
                var customerIds = customers.Select(c => c.Id).ToList();
                var docChassis = await _context.Documents.AsNoTracking()
                    .Where(d => customerIds.Contains(d.CustomerId)
                        && d.CarChassisNumber != null
                        && chassisNumbers.Contains(d.CarChassisNumber))
                    .Select(d => d.CarChassisNumber!)
                    .Distinct()
                    .ToListAsync();
                var docSet = docChassis.ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var car in cars)
                {
                    carsList.Add(new
                    {
                        chassisNumber = car.ChassisNumber,
                        name = car.Name ?? "",
                        licensePlate = car.LicensePlate ?? "",
                        color = car.Color ?? "",
                        model = car.Model ?? "",
                        hasDocument = docSet.Contains(car.ChassisNumber)
                    });
                }
            }

            // Build list of all customers with this national code
            var customerList = new List<object>();
            foreach (var c in customers)
            {
                customerList.Add(new
                {
                    id = c.Id,
                    nationalCode = c.NationalCode,
                    firstName = c.FirstName,
                    lastName = c.LastName,
                    phoneNumber = c.PhoneNumber,
                    carChassisNumber = c.CarChassisNumber ?? ""
                });
            }

            return Json(new
            {
                exists = true,
                fullName = $"{customer.FirstName} {customer.LastName}",
                phoneNumber = customer.PhoneNumber,
                customerId = customer.Id,
                hasDuplicates = customers.Count > 1,
                totalCustomers = customers.Count,
                customers = customerList,
                cars = carsList
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetCarInfo(string chassisNumber)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { exists = false });

            var car = await _context.Cars
                .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

            if (car == null)
                return Json(new { exists = false });

            // Find all customers who own this car (CustomerCar + legacy on Customer + legacy on Car)
            var ownerIdsFromRelations = await _context.CustomerCars
                .Where(cc => cc.CarChassisNumber == chassisNumber)
                .Select(cc => cc.CustomerId)
                .ToListAsync();

            if (car.CustomerId.HasValue && !ownerIdsFromRelations.Contains(car.CustomerId.Value))
                ownerIdsFromRelations.Add(car.CustomerId.Value);

            var owners = await _context.Customers
                .Where(c => c.CarChassisNumber == chassisNumber || ownerIdsFromRelations.Contains(c.Id))
                .ToListAsync();

            bool hasDocument = false;
            int ownerId = 0;
            string ownerName = "";
            string ownerNationalCode = "";

            if (owners.Count > 0)
            {
                // Use the first owner
                var owner = owners[0];
                ownerId = owner.Id;
                ownerName = $"{owner.FirstName} {owner.LastName}";
                ownerNationalCode = owner.NationalCode;

                // Document for this chassis under any customer with the same national code
                var siblingIds = string.IsNullOrWhiteSpace(ownerNationalCode)
                    ? owners.Select(o => o.Id).ToList()
                    : await _context.Customers.AsNoTracking()
                        .Where(c => c.NationalCode == ownerNationalCode)
                        .Select(c => c.Id)
                        .ToListAsync();

                hasDocument = await _context.Documents
                    .AnyAsync(d => d.CarChassisNumber == car.ChassisNumber &&
                                  siblingIds.Contains(d.CustomerId));
            }

            return Json(new
            {
                exists = true,
                carName = car.Name ?? "",
                licensePlate = car.LicensePlate ?? "",
                color = car.Color ?? "",
                model = car.Model ?? "",
                ownerNationalCode = ownerNationalCode,
                ownerName = ownerName,
                hasDocument = hasDocument,
                ownerId = ownerId
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetCustomerCars(string nationalCode)
        {
            if (string.IsNullOrEmpty(nationalCode))
                return Json(new { cars = new List<object>() });

            try
            {
                // Find all customers with this national code
                var customers = await _context.Customers
                    .Where(c => c.NationalCode == nationalCode)
                    .ToListAsync();

                if (customers == null || customers.Count == 0)
                    return Json(new { cars = new List<object>() });

                // Get all chassis numbers from CustomerCar + legacy
                var chassisNumbers = await CustomerCarHelper.GetChassisNumbersForNationalCodeAsync(
                    _context, nationalCode);

                if (chassisNumbers.Count == 0)
                    return Json(new { cars = new List<object>() });

                var customerIds = customers.Select(c => c.Id).ToList();
                var docChassis = await _context.Documents.AsNoTracking()
                    .Where(d => customerIds.Contains(d.CustomerId)
                        && d.CarChassisNumber != null
                        && chassisNumbers.Contains(d.CarChassisNumber))
                    .Select(d => d.CarChassisNumber!)
                    .Distinct()
                    .ToListAsync();
                var docSet = docChassis.ToHashSet(StringComparer.OrdinalIgnoreCase);

                var cars = await _context.Cars.AsNoTracking()
                    .Where(c => chassisNumbers.Contains(c.ChassisNumber))
                    .OrderByDescending(c => c.CreateAt)
                    .Select(c => new
                    {
                        chassisNumber = c.ChassisNumber,
                        name = c.Name ?? "",
                        licensePlate = c.LicensePlate ?? "",
                        color = c.Color ?? "",
                        model = c.Model ?? ""
                    })
                    .ToListAsync();

                var carsWithFlags = cars.Select(c => new
                {
                    c.chassisNumber,
                    c.name,
                    c.licensePlate,
                    c.color,
                    c.model,
                    hasDocument = docSet.Contains(c.chassisNumber)
                }).ToList();

                return Json(new { cars = carsWithFlags });
            }
            catch
            {
                return Json(new { cars = new List<object>() });
            }
        }

        [HttpGet]
        public async Task<IActionResult> CheckCarBelongsToCustomer(string chassisNumber, string nationalCode)
        {
            if (string.IsNullOrEmpty(chassisNumber) || string.IsNullOrEmpty(nationalCode))
                return Json(new { belongs = false });

            var belongs = await CustomerCarHelper.NationalCodeOwnsCarAsync(
                _context, nationalCode, chassisNumber);

            return Json(new { belongs });
        }

        [HttpGet]
        public async Task<IActionResult> CheckCarDocumentExists(string chassisNumber, int customerId)
        {
            if (string.IsNullOrEmpty(chassisNumber) || customerId <= 0)
                return Json(new { hasDocument = false });

            var nationalCode = await _context.Customers.AsNoTracking()
                .Where(c => c.Id == customerId)
                .Select(c => c.NationalCode)
                .FirstOrDefaultAsync();

            var siblingIds = string.IsNullOrWhiteSpace(nationalCode)
                ? new List<int> { customerId }
                : await _context.Customers.AsNoTracking()
                    .Where(c => c.NationalCode == nationalCode)
                    .Select(c => c.Id)
                    .ToListAsync();

            var hasDocument = await _context.Documents
                .AnyAsync(d => d.CarChassisNumber == chassisNumber && siblingIds.Contains(d.CustomerId));

            return Json(new { hasDocument = hasDocument });
        }

        // ============ HELPER METHODS ============

        private void LoadDropdowns(Document? document = null)
        {
            // Customer/car pickers are AJAX (national code + GetCustomerInfo).
            // Never load full Cars/Customers tables here — that hangs on large DBs.
            ViewBag.PowerOfAttorneyTypeId = new SelectList(
                _context.PowerOfAttorneyTypes.AsNoTracking().OrderBy(p => p.Name).ToList(),
                "Id",
                "Name",
                document?.PowerOfAttorneyTypeId
            );
        }

        private void ConvertDates(Document document,
                                  string signingDatePersian, string signingDateTime,
                                  string deliveryDatePersian, string deliveryDateTime,
                                  string sendDatePersian, string sendDateTime)
        {
            if (!string.IsNullOrWhiteSpace(signingDatePersian) && signingDatePersian != "0000/00/00")
            {
                string timeValue = string.IsNullOrEmpty(signingDateTime) ? "00:00:00" : signingDateTime;
                string fullPersianDateTime = signingDatePersian + " " + timeValue;
                if (PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    document.DocumentSigningDate = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
                }
                else
                {
                    document.DocumentSigningDate = null;
                }
            }
            else
            {
                document.DocumentSigningDate = null;
            }

            if (!string.IsNullOrWhiteSpace(deliveryDatePersian) && deliveryDatePersian != "0000/00/00")
            {
                string timeValue = string.IsNullOrEmpty(deliveryDateTime) ? "00:00:00" : deliveryDateTime;
                string fullPersianDateTime = deliveryDatePersian + " " + timeValue;
                if (PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    document.DocumentDeliveryDate = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
                }
                else
                {
                    document.DocumentDeliveryDate = null;
                }
            }
            else
            {
                document.DocumentDeliveryDate = null;
            }

            if (!string.IsNullOrWhiteSpace(sendDatePersian) && sendDatePersian != "0000/00/00")
            {
                string timeValue = string.IsNullOrEmpty(sendDateTime) ? "00:00:00" : sendDateTime;
                string fullPersianDateTime = sendDatePersian + " " + timeValue;
                if (PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    document.DocumentsSendDate = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
                }
                else
                {
                    document.DocumentsSendDate = null;
                }
            }
            else
            {
                document.DocumentsSendDate = null;
            }
        }

        private bool DocumentExists(int id)
        {
            return _context.Documents.Any(e => e.Id == id);
        }
    }
}