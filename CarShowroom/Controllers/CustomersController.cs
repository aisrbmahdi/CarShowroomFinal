using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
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

        // GET: Customers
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

        // GET: Customers/Details/5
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

        // GET: Customers/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Customers/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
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
                if (!string.IsNullOrEmpty(selectedCarChassisNumber))
                {
                    var existingCar = await _context.Cars
                        .Include(c => c.Customer)
                        .FirstOrDefaultAsync(c => c.ChassisNumber == selectedCarChassisNumber);

                    if (existingCar != null)
                    {
                        // ===== منطق انتقال خودرو =====

                        // وضعیت 1: خودرو بدون مالک است
                        if (existingCar.Customer == null)
                        {
                            // هر دو (فروشنده و خریدار) می‌توانند ثبت کنند
                            customer.CarChassisNumber = selectedCarChassisNumber;
                        }
                        // وضعیت 2: خودرو به فروشنده تعلق دارد
                        else if (existingCar.Customer.Type == CustomerType.Seller)
                        {
                            // فقط خریدار می‌تواند ثبت کند (انتقال مالکیت)
                            if (customer.Type == CustomerType.Buyer)
                            {
                                // خودرو را از فروشنده جدا می‌کنیم (فروشنده حذف نمی‌شود)
                                var previousOwner = existingCar.Customer;
                                previousOwner.CarChassisNumber = null;
                                _context.Entry(previousOwner).State = EntityState.Modified;

                                // خودرو را به خریدار جدید متصل می‌کنیم
                                customer.CarChassisNumber = selectedCarChassisNumber;
                            }
                            else
                            {
                                ModelState.AddModelError("", "❌ این خودرو قبلاً توسط فروشنده دیگری ثبت شده است و فقط خریدار می‌تواند آن را خریداری کند");
                                return View(customer);
                            }
                        }
                        // وضعیت 3: خودرو به خریدار تعلق دارد (قبلاً فروخته شده)
                        else if (existingCar.Customer.Type == CustomerType.Buyer)
                        {
                            ModelState.AddModelError("", "❌ این خودرو قبلاً به خریدار فروخته شده است و قابل فروش مجدد نیست");
                            return View(customer);
                        }
                    }
                    else
                    {
                        ModelState.AddModelError("", "❌ شماره شاسی وارد شده در سیستم ثبت نشده است");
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

        // GET: Customers/Edit/5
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

        // POST: Customers/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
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
                LoadAllCarsForEdit(id, selectedCarChassisNumber);
                return View(customer);
            }

            var existingCustomer = await _context.Customers
                .Include(c => c.Car)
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

            string oldChassis = existingCustomer.CarChassisNumber;

            if (string.IsNullOrWhiteSpace(selectedCarChassisNumber))
            {
                // حذف خودرو از مشتری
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
                    ModelState.AddModelError("", "❌ شماره شاسی وارد شده در سیستم ثبت نشده است");
                    LoadAllCarsForEdit(id, selectedCarChassisNumber);
                    return View(customer);
                }

                // ===== منطق جدید برای ویرایش =====
                bool canAssign = false;
                string errorMessage = "";

                // اگر خودرو به همین مشتری تعلق دارد
                if (newCar.Customer != null && newCar.Customer.Id == id)
                {
                    canAssign = true;
                }
                // اگر خودرو بدون مالک است
                else if (newCar.Customer == null)
                {
                    canAssign = true;
                }
                // اگر خودرو به فروشنده تعلق دارد
                else if (newCar.Customer.Type == CustomerType.Seller)
                {
                    // فقط خریدار می‌تواند آن را بگیرد (انتقال مالکیت)
                    if (customer.Type == CustomerType.Buyer)
                    {
                        canAssign = true;

                        // خودرو را از فروشنده جدا می‌کنیم (فروشنده حذف نمی‌شود)
                        var previousOwner = newCar.Customer;
                        previousOwner.CarChassisNumber = null;
                        _context.Entry(previousOwner).State = EntityState.Modified;
                    }
                    else
                    {
                        errorMessage = "❌ این خودرو قبلاً توسط فروشنده دیگری ثبت شده است و فقط خریدار می‌تواند آن را خریداری کند";
                    }
                }
                // اگر خودرو به خریدار تعلق دارد (قبلاً فروخته شده)
                else if (newCar.Customer.Type == CustomerType.Buyer)
                {
                    errorMessage = "❌ این خودرو قبلاً به خریدار فروخته شده است و قابل فروش مجدد نیست";
                }

                if (!canAssign)
                {
                    ModelState.AddModelError("", errorMessage);
                    LoadAllCarsForEdit(id, selectedCarChassisNumber);
                    return View(customer);
                }

                // اگر خودرو عوض شده و قبلاً خودروی دیگری داشت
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

        // GET: Customers/Delete/5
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

        // POST: Customers/Delete/5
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

        // ============ AJAX ACTIONS ============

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

                bool isAvailable = false;
                bool isAssignedToThisCustomer = false;
                string ownerNationalCode = "";
                string ownerName = "";
                string ownerType = "";
                string statusMessage = "";
                string statusType = ""; // available, assigned, seller, buyer

                if (car.Customer == null)
                {
                    // خودرو بدون مالک
                    isAvailable = true;
                    statusMessage = "✓ خودرو بدون مالک است - قابل ثبت برای فروشنده و خریدار";
                    statusType = "available";
                }
                else if (currentCustomerId.HasValue && car.Customer.Id == currentCustomerId.Value)
                {
                    // خودرو به همین مشتری تعلق دارد
                    isAssignedToThisCustomer = true;
                    ownerNationalCode = car.Customer.NationalCode;
                    ownerName = $"{car.Customer.FirstName} {car.Customer.LastName}";
                    ownerType = car.Customer.Type == CustomerType.Buyer ? "خریدار" : "فروشنده";
                    statusMessage = $"✓ این خودرو به همین مشتری ({ownerName}) تعلق دارد";
                    statusType = "assigned";
                }
                else if (car.Customer.Type == CustomerType.Seller)
                {
                    // خودرو به فروشنده تعلق دارد
                    ownerNationalCode = car.Customer.NationalCode;
                    ownerName = $"{car.Customer.FirstName} {car.Customer.LastName}";
                    ownerType = "فروشنده";
                    statusMessage = $"ℹ️ این خودرو به فروشنده ({ownerName}) تعلق دارد - فقط خریدار می‌تواند ثبت کند";
                    statusType = "seller";
                }
                else // Buyer
                {
                    // خودرو به خریدار تعلق دارد (قبلاً فروخته شده)
                    ownerNationalCode = car.Customer.NationalCode;
                    ownerName = $"{car.Customer.FirstName} {car.Customer.LastName}";
                    ownerType = "خریدار";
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
                    isAvailable = isAvailable,
                    isAssignedToThisCustomer = isAssignedToThisCustomer,
                    ownerNationalCode = ownerNationalCode,
                    ownerName = ownerName,
                    ownerType = ownerType,
                    statusMessage = statusMessage,
                    statusType = statusType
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
                .FirstOrDefaultAsync(c => c.ChassisNumber == chassisNumber);

            if (car == null)
                return Json(new { available = false, message = "شماره شاسی معتبر نیست" });

            if (car.Customer != null && (!currentCustomerId.HasValue || car.Customer.Id != currentCustomerId.Value))
                return Json(new { available = false, message = "این خودرو قبلاً به مشتری دیگری اختصاص داده شده است" });

            return Json(new { available = true, message = "" });
        }

        // ============ HELPER METHODS ============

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