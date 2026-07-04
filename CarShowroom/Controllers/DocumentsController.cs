using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;

namespace CarShowroom.Controllers
{
    public class DocumentsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DocumentsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Documents
        public async Task<IActionResult> Index(string searchNationalCode, string searchChassisNumber)
        {
            var query = _context.Documents
                .Include(d => d.Car)
                .Include(d => d.Customer)
                .Include(d => d.PowerOfAttorneyType)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchNationalCode))
            {
                query = query.Where(d => d.Customer != null && d.Customer.NationalCode.Contains(searchNationalCode));
                ViewData["CurrentNationalCodeFilter"] = searchNationalCode;
            }

            if (!string.IsNullOrEmpty(searchChassisNumber))
            {
                query = query.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.Contains(searchChassisNumber));
                ViewData["CurrentChassisFilter"] = searchChassisNumber;
            }

            var documents = await query
                .OrderByDescending(d => d.Id)
                .ToListAsync();

            return View(documents);
        }

        // GET: Documents/Details/5
        public async Task<IActionResult> Details(int? id)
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

        // GET: Documents/Create
        public IActionResult Create()
        {
            LoadDropdowns();
            return View(new Document());
        }

        // POST: Documents/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Document document,
                                                string DocumentSigningDate_Persian,
                                                string DocumentSigningDate_Time,
                                                string DocumentDeliveryDate_Persian,
                                                string DocumentDeliveryDate_Time,
                                                string DocumentsSendDate_Persian,
                                                string DocumentsSendDate_Time,
                                                string customerNationalCodeInput) // <-- new parameter
        {
            // Convert dates – will set to null if Persian date is empty or invalid
            ConvertDates(document, DocumentSigningDate_Persian, DocumentSigningDate_Time,
                        DocumentDeliveryDate_Persian, DocumentDeliveryDate_Time,
                        DocumentsSendDate_Persian, DocumentsSendDate_Time);

            // Only CustomerId is required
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

            // Optional: validate car only if provided
            if (!string.IsNullOrEmpty(document.CarChassisNumber))
            {
                var carExists = await _context.Cars.AnyAsync(c => c.ChassisNumber == document.CarChassisNumber);
                if (!carExists)
                {
                    ModelState.AddModelError("CarChassisNumber", "شماره شاسی خودرو در سیستم ثبت نشده است");
                }
            }

            // Optional: validate attorney type only if provided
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
                _context.Add(document);
                await _context.SaveChangesAsync();
                TempData["Success"] = "سند با موفقیت ثبت شد";
                return RedirectToAction(nameof(Index));
            }

            // If we get here, something failed – preserve entered values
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

            // Validation: only CustomerId is required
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

            if (!string.IsNullOrEmpty(existingDocument.CarChassisNumber))
            {
                var carExists = await _context.Cars.AnyAsync(c => c.ChassisNumber == existingDocument.CarChassisNumber);
                if (!carExists)
                {
                    ModelState.AddModelError("CarChassisNumber", "شماره شاسی خودرو در سیستم ثبت نشده است");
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
                    _context.Update(existingDocument);
                    await _context.SaveChangesAsync();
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
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var document = await _context.Documents.FindAsync(id);
            if (document != null)
            {
                _context.Documents.Remove(document);
                await _context.SaveChangesAsync();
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

            var customer = await _context.Customers
                .Include(c => c.Car)
                .FirstOrDefaultAsync(c => c.NationalCode == nationalCode);

            if (customer == null)
                return Json(new { exists = false });

            var car = customer.Car;

            return Json(new
            {
                exists = true,
                fullName = $"{customer.FirstName} {customer.LastName}",
                phoneNumber = customer.PhoneNumber,
                carChassisNumber = car?.ChassisNumber,
                carName = car?.Name,
                carLicensePlate = car?.LicensePlate
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetCarInfo(string chassisNumber)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { exists = false });

            var car = await _context.Cars
                .Include(c => c.Customer)
                .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

            if (car == null)
                return Json(new { exists = false });

            var owner = car.Customer;

            return Json(new
            {
                exists = true,
                carName = car.Name,
                licensePlate = car.LicensePlate ?? "",
                color = car.Color ?? "",
                model = car.Model ?? "",
                ownerNationalCode = owner?.NationalCode,
                ownerName = owner != null ? $"{owner.FirstName} {owner.LastName}" : null
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetCustomerIdByNationalCode(string nationalCode)
        {
            if (string.IsNullOrEmpty(nationalCode))
                return Json(new { id = 0 });

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.NationalCode == nationalCode);

            if (customer == null)
                return Json(new { id = 0 });

            return Json(new { id = customer.Id });
        }

        // ============ HELPER METHODS ============

        private void LoadDropdowns(Document? document = null)
        {
            var carsList = _context.Cars.ToList();
            var cars = carsList
                .Select(c => new
                {
                    c.ChassisNumber,
                    DisplayText = $"{c.ChassisNumber} - {c.Name} - {(c.LicensePlate ?? "بدون پلاک")}"
                })
                .OrderBy(c => c.DisplayText)
                .ToList();

            ViewBag.CarChassisNumber = new SelectList(
                cars,
                "ChassisNumber",
                "DisplayText",
                document?.CarChassisNumber
            );

            var customersList = _context.Customers.ToList();
            var customers = customersList
                .Select(c => new
                {
                    c.Id,
                    DisplayText = $"{c.NationalCode} - {c.FirstName} {c.LastName}"
                })
                .OrderBy(c => c.DisplayText)
                .ToList();

            ViewBag.CustomerId = new SelectList(
                customers,
                "Id",
                "DisplayText",
                document?.CustomerId
            );

            ViewBag.PowerOfAttorneyTypeId = new SelectList(
                _context.PowerOfAttorneyTypes.OrderBy(p => p.Name).ToList(),
                "Id",
                "Name",
                document?.PowerOfAttorneyTypeId
            );
        }

        // ===== ✅ CORRECTED: ConvertDates – sets null if Persian date is empty =====
        private void ConvertDates(Document document,
                                  string signingDatePersian, string signingDateTime,
                                  string deliveryDatePersian, string deliveryDateTime,
                                  string sendDatePersian, string sendDateTime)
        {
            // DocumentSigningDate
            if (!string.IsNullOrWhiteSpace(signingDatePersian))
            {
                string timeValue = string.IsNullOrEmpty(signingDateTime) ? "00:00:00" : signingDateTime;
                string fullPersianDateTime = signingDatePersian + " " + timeValue;
                if (PersianDateHelper.IsValidPersianDateTime(fullPersianDateTime))
                {
                    document.DocumentSigningDate = PersianDateHelper.ConvertToGregorian(fullPersianDateTime);
                }
                else
                {
                    document.DocumentSigningDate = null; // invalid -> null
                }
            }
            else
            {
                document.DocumentSigningDate = null; // empty -> null
            }

            // DocumentDeliveryDate
            if (!string.IsNullOrWhiteSpace(deliveryDatePersian))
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

            // DocumentsSendDate
            if (!string.IsNullOrWhiteSpace(sendDatePersian))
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