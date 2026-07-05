using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    public class CustomersController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CustomersController(ApplicationDbContext context)
        {
            _context = context;
        }

        // ============================================================
        //  Helper: Convert Persian (Shamsi) date string to DateTime?
        // ============================================================
        private DateTime? PersianToGregorian(string persianDate)
        {
            if (string.IsNullOrWhiteSpace(persianDate))
                return null;

            var parts = persianDate.Split('/');
            if (parts.Length != 3)
                return null;

            if (!int.TryParse(parts[0], out int year) ||
                !int.TryParse(parts[1], out int month) ||
                !int.TryParse(parts[2], out int day))
                return null;

            try
            {
                var pc = new System.Globalization.PersianCalendar();
                var dt = pc.ToDateTime(year, month, day, 0, 0, 0, 0);
                return dt;
            }
            catch
            {
                return null;
            }
        }

        // ============================================================
        //  GET: Customers/Index
        // ============================================================
        public async Task<IActionResult> Index(string searchNationalCode, string searchName)
        {
            var customers = _context.Customers
                .Include(c => c.Car)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchNationalCode))
                customers = customers.Where(c => c.NationalCode.Contains(searchNationalCode));

            if (!string.IsNullOrEmpty(searchName))
                customers = customers.Where(c => c.FirstName.Contains(searchName) || c.LastName.Contains(searchName));

            ViewData["CurrentNationalCodeFilter"] = searchNationalCode;
            ViewData["CurrentNameFilter"] = searchName;

            return View(await customers.ToListAsync());
        }

        // ============================================================
        //  GET: Customers/Details/5   (با Id)
        // ============================================================
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var customer = await _context.Customers
                .Include(c => c.Car)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (customer == null)
                return NotFound();

            return View(customer);
        }

        // ============================================================
        //  AJAX: GetCustomerInfo (با کد ملی - برای جستجو)
        // ============================================================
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

        // ============================================================
        //  AJAX: GetCarInfo (با شماره شاسی)
        // ============================================================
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

        // ============================================================
        //  AJAX: CheckCarExistence (با پشتیبانی از Id مشتری فعلی)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> CheckCarExistence(string chassisNumber, int? currentCustomerId = null)
        {
            try
            {
                if (string.IsNullOrEmpty(chassisNumber))
                    return Json(new { exists = false });

                var car = await _context.Cars
                    .Include(c => c.Customer)
                    .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

                if (car == null)
                    return Json(new { exists = false });

                bool isAvailable = car.Customer == null || (currentCustomerId.HasValue && car.Customer.Id == currentCustomerId.Value);

                return Json(new
                {
                    exists = true,
                    carName = car.Name,
                    licensePlate = car.LicensePlate ?? "",
                    color = car.Color ?? "",
                    model = car.Model ?? "",
                    isAvailable = isAvailable,
                    ownerName = car.Customer != null ? $"{car.Customer.FirstName} {car.Customer.LastName}" : null
                });
            }
            catch (Exception ex)
            {
                return Json(new { exists = false, error = ex.Message });
            }
        }

        // ============================================================
        //  GET: Customers/Create
        // ============================================================
        public IActionResult Create()
        {
            return View();
        }

        // ============================================================
        //  POST: Customers/Create
        // ============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("NationalCode,FirstName,LastName,PhoneNumber,LandlinePhone,Address")] Customer customer,
            string selectedCarChassisNumber,
            string BuyAt_Persian)
        {
            if (!string.IsNullOrEmpty(BuyAt_Persian))
            {
                var converted = PersianToGregorian(BuyAt_Persian);
                if (converted.HasValue)
                    customer.BuyAt = converted.Value;
                else
                    ModelState.AddModelError("BuyAt", "فرمت تاریخ خرید صحیح نیست. (مثال: 1404/01/15)");
            }
            else
            {
                customer.BuyAt = null;
            }

            if (ModelState.IsValid)
            {
                if (!string.IsNullOrEmpty(selectedCarChassisNumber))
                {
                    var existingCar = await _context.Cars
                        .Include(c => c.Customer)
                        .FirstOrDefaultAsync(c => c.ChassisNumber == selectedCarChassisNumber);

                    if (existingCar != null)
                    {
                        if (existingCar.Customer == null)
                        {
                            customer.CarChassisNumber = selectedCarChassisNumber;
                        }
                        else
                        {
                            ModelState.AddModelError("", "این خودرو قبلاً به مشتری دیگری اختصاص داده شده است");
                            return View(customer);
                        }
                    }
                    else
                    {
                        ModelState.AddModelError("", "شماره شاسی وارد شده در سیستم ثبت نشده است");
                        return View(customer);
                    }
                }

                _context.Add(customer);
                await _context.SaveChangesAsync();
                TempData["Success"] = "مشتری با موفقیت ثبت شد";
                return RedirectToAction(nameof(Index));
            }

            return View(customer);
        }

        // ============================================================
        //  GET: Customers/Edit/5   (با Id)
        // ============================================================
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var customer = await _context.Customers
                .Include(c => c.Car)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (customer == null)
                return NotFound();

            LoadAllCarsForEdit(customer.Id, customer.CarChassisNumber);
            return View(customer);
        }

        // ============================================================
        //  POST: Customers/Edit/5   (با Id)
        // ============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,NationalCode,FirstName,LastName,PhoneNumber,LandlinePhone,Address")] Customer customer,
            string selectedCarChassisNumber,
            string BuyAt_Persian)
        {
            if (id != customer.Id)
                return NotFound();

            DateTime? buyAt = null;
            if (!string.IsNullOrEmpty(BuyAt_Persian))
            {
                var converted = PersianToGregorian(BuyAt_Persian);
                if (converted.HasValue)
                    buyAt = converted.Value;
                else
                    ModelState.AddModelError("BuyAt", "فرمت تاریخ خرید صحیح نیست. (مثال: 1404/01/15)");
            }

            if (!ModelState.IsValid)
            {
                LoadAllCarsForEdit(id, selectedCarChassisNumber);
                return View(customer);
            }

            var existingCustomer = await _context.Customers
                .Include(c => c.Car)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (existingCustomer == null)
                return NotFound();

            // به‌روزرسانی فیلدها
            existingCustomer.NationalCode = customer.NationalCode;
            existingCustomer.FirstName = customer.FirstName;
            existingCustomer.LastName = customer.LastName;
            existingCustomer.PhoneNumber = customer.PhoneNumber;
            existingCustomer.LandlinePhone = customer.LandlinePhone;
            existingCustomer.Address = customer.Address;
            existingCustomer.BuyAt = buyAt;

            // مدیریت خودرو
            string oldChassis = existingCustomer.CarChassisNumber;

            if (string.IsNullOrWhiteSpace(selectedCarChassisNumber))
            {
                if (!string.IsNullOrEmpty(oldChassis))
                {
                    var oldCar = await _context.Cars
                        .FirstOrDefaultAsync(c => c.ChassisNumber == oldChassis);
                    if (oldCar != null)
                    {
                        oldCar.Customer = null;
                        _context.Entry(oldCar).State = EntityState.Modified;
                    }
                }
                existingCustomer.CarChassisNumber = null;
            }
            else
            {
                var newCar = await _context.Cars
                    .Include(c => c.Customer)
                    .FirstOrDefaultAsync(c => c.ChassisNumber == selectedCarChassisNumber);

                if (newCar == null)
                {
                    ModelState.AddModelError("", "شماره شاسی وارد شده در سیستم ثبت نشده است");
                    LoadAllCarsForEdit(id, selectedCarChassisNumber);
                    return View(customer);
                }

                if (newCar.Customer != null && newCar.Customer.Id != id)
                {
                    ModelState.AddModelError("", "این خودرو قبلاً به مشتری دیگری اختصاص داده شده است");
                    LoadAllCarsForEdit(id, selectedCarChassisNumber);
                    return View(customer);
                }

                if (!string.IsNullOrEmpty(oldChassis) && oldChassis != selectedCarChassisNumber)
                {
                    var oldCar = await _context.Cars
                        .FirstOrDefaultAsync(c => c.ChassisNumber == oldChassis);
                    if (oldCar != null)
                    {
                        oldCar.Customer = null;
                        _context.Entry(oldCar).State = EntityState.Modified;
                    }
                }

                existingCustomer.CarChassisNumber = selectedCarChassisNumber;
                newCar.Customer = existingCustomer;
                _context.Entry(newCar).State = EntityState.Modified;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "مشتری با موفقیت ویرایش شد";
            return RedirectToAction(nameof(Index));
        }

        // ============================================================
        //  GET: Customers/Delete/5   (با Id)
        // ============================================================
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var customer = await _context.Customers
                .Include(c => c.Car)
                .Include(c => c.Documents)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (customer == null)
                return NotFound();

            var hasDocuments = customer.Documents != null && customer.Documents.Any();
            ViewBag.HasDocuments = hasDocuments;
            ViewBag.DocumentsCount = hasDocuments ? customer.Documents.Count : 0;

            return View(customer);
        }

        // ============================================================
        //  POST: Customers/Delete/5   (با Id)
        // ============================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var customer = await _context.Customers
                    .Include(c => c.Documents)
                    .Include(c => c.Car)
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

                if (customer.Car != null)
                {
                    customer.CarChassisNumber = null;
                }

                _context.Customers.Remove(customer);
                await _context.SaveChangesAsync();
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

        // ============================================================
        //  AJAX: CheckCarAvailability (برای Create/Edit)
        // ============================================================
        [HttpGet]
        public async Task<IActionResult> CheckCarAvailability(string chassisNumber, int? currentCustomerId = null)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { available = true, message = "" });

            var car = await _context.Cars
                .Include(c => c.Customer)
                .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

            if (car == null)
                return Json(new { available = false, message = "شماره شاسی معتبر نیست" });

            if (car.Customer != null && (!currentCustomerId.HasValue || car.Customer.Id != currentCustomerId.Value))
                return Json(new { available = false, message = "این خودرو قبلاً به مشتری دیگری اختصاص داده شده است" });

            return Json(new { available = true, message = "" });
        }

        // ============================================================
        //  Helper methods for dropdowns
        // ============================================================
        private void LoadAvailableCars(string selectedChassisNumber = null)
        {
            var availableCars = _context.Cars
                .Include(c => c.Customer)
                .Where(c => c.Customer == null)
                .Select(c => new
                {
                    c.ChassisNumber,
                    DisplayText = $"{c.Name} - {c.ChassisNumber} - {(c.LicensePlate ?? "بدون پلاک")}"
                })
                .ToList();

            ViewBag.AvailableCars = new SelectList(availableCars, "ChassisNumber", "DisplayText", selectedChassisNumber);
        }

        private void LoadAllCarsForEdit(int customerId, string selectedChassisNumber = null)
        {
            var allCars = _context.Cars
                .Include(c => c.Customer)
                .Select(c => new
                {
                    c.ChassisNumber,
                    DisplayText = $"{c.Name} - {c.ChassisNumber} - {(c.LicensePlate ?? "بدون پلاک")}",
                    IsAssignedToThisCustomer = c.Customer != null && c.Customer.Id == customerId,
                    IsAvailable = c.Customer == null
                })
                .ToList();

            ViewBag.AllCars = new SelectList(
                allCars
                    .Where(c => c.IsAvailable || c.IsAssignedToThisCustomer)
                    .Select(c => new { c.ChassisNumber, c.DisplayText }),
                "ChassisNumber",
                "DisplayText",
                selectedChassisNumber ?? allCars.FirstOrDefault(c => c.IsAssignedToThisCustomer)?.ChassisNumber
            );
        }

        private bool CustomerExists(int id)
        {
            return _context.Customers.Any(e => e.Id == id);
        }
    }
}