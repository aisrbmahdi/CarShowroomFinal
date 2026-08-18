using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Application.Abstractions;
using CarShowroom.Models;
using CarShowroom.Helpers;

namespace CarShowroom.Controllers
{
    /// <summary>Power-of-attorney documents linked to a customer and a chassis number.</summary>
    [Authorize]
    public class DocumentsController : Controller
    {
        private readonly IApplicationDbContext _context;
        private readonly IListCountCache _countCache;

        public DocumentsController(IApplicationDbContext context, IListCountCache countCache)
        {
            _context = context;
            _countCache = countCache;
        }

        // GET: Documents
        public async Task<IActionResult> Index(string searchNationalCode, string searchChassisNumber, int page = 1)
        {
            var filtered = _context.Documents.AsNoTracking().AsQueryable();

            var national = SearchPatterns.Normalize(searchNationalCode);
            var chassis = SearchPatterns.Normalize(searchChassisNumber);

            if (!string.IsNullOrEmpty(national))
            {
                filtered = filtered.Where(d => d.Customer != null && d.Customer.NationalCode.StartsWith(national));
                ViewData["CurrentNationalCodeFilter"] = searchNationalCode;
            }

            if (!string.IsNullOrEmpty(chassis))
            {
                filtered = filtered.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(chassis));
                ViewData["CurrentChassisFilter"] = searchChassisNumber;
            }

            // Newest first by Id (CreateAt can be null on older rows and sorts them off page 1)
            var ordered = filtered.OrderByDescending(d => d.Id);

            int? cachedCount = null;
            if (string.IsNullOrEmpty(national) && string.IsNullOrEmpty(chassis))
            {
                cachedCount = await _countCache.GetOrCreateAsync(
                    ListCountKeys.DocumentsAll,
                    () => _context.Documents.AsNoTracking().CountAsync());
            }

            var result = await PaginatedList<Document>.CreateByKeysAsync(
                ordered,
                d => d.Id,
                async ids => await _context.Documents
                    .AsNoTracking()
                    .Where(d => ids.Contains(d.Id))
                    .Include(d => d.Car)
                    .Include(d => d.Customer)
                    .Include(d => d.PowerOfAttorneyType)
                    .AsSplitQuery()
                    .ToListAsync(),
                page,
                12,
                cachedCount);

            return View(result);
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

                        var hasDocument = await _context.Documents
                            .AnyAsync(d => d.CarChassisNumber == document.CarChassisNumber &&
                                          d.CustomerId == document.CustomerId);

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

                        var hasDocument = await _context.Documents
                            .AnyAsync(d => d.CarChassisNumber == existingDocument.CarChassisNumber &&
                                          d.CustomerId == existingDocument.CustomerId &&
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
            var customer = customers.FirstOrDefault();

            // Get all car chassis numbers for this national code (CustomerCar + legacy)
            var chassisNumbers = await CustomerCarHelper.GetChassisNumbersForNationalCodeAsync(
                _context, nationalCode);

            // Get car information for all cars
            var carsList = new List<object>();
            if (chassisNumbers.Any())
            {
                var cars = await _context.Cars
                    .Where(c => chassisNumbers.Contains(c.ChassisNumber))
                    .ToListAsync();

                foreach (var car in cars)
                {
                    var hasDocument = await _context.Documents
                        .AnyAsync(d => d.CarChassisNumber == car.ChassisNumber &&
                                      d.CustomerId == customer.Id);

                    carsList.Add(new
                    {
                        chassisNumber = car.ChassisNumber,
                        name = car.Name ?? "",
                        licensePlate = car.LicensePlate ?? "",
                        color = car.Color ?? "",
                        model = car.Model ?? "",
                        hasDocument = hasDocument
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

            if (owners != null && owners.Any())
            {
                // Use the first owner
                var owner = owners.FirstOrDefault();
                ownerId = owner.Id;
                ownerName = $"{owner.FirstName} {owner.LastName}";
                ownerNationalCode = owner.NationalCode;

                // Check if document exists for this car and customer
                hasDocument = await _context.Documents
                    .AnyAsync(d => d.CarChassisNumber == car.ChassisNumber &&
                                  d.CustomerId == owner.Id);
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

                var primaryCustomerId = customers.First().Id;

                // Get car information for all chassis numbers
                var cars = await _context.Cars
                    .Where(c => chassisNumbers.Contains(c.ChassisNumber))
                    .OrderByDescending(c => c.CreateAt)
                    .Select(c => new
                    {
                        chassisNumber = c.ChassisNumber,
                        name = c.Name ?? "",
                        licensePlate = c.LicensePlate ?? "",
                        color = c.Color ?? "",
                        model = c.Model ?? "",
                        hasDocument = _context.Documents
                            .Any(d => d.CarChassisNumber == c.ChassisNumber &&
                                      d.CustomerId == primaryCustomerId)
                    })
                    .ToListAsync();

                return Json(new { cars = cars });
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

            var hasDocument = await _context.Documents
                .AnyAsync(d => d.CarChassisNumber == chassisNumber && d.CustomerId == customerId);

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