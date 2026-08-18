using CarShowroom.Application.Abstractions;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    /// <summary>Customers (seller/buyer) and their cars. Writes require Admin or Manager.</summary>
    /// <summary>Customers (seller/buyer) and their cars. Writes require Admin or Manager.</summary>
    [Authorize]
    public class CustomersController : Controller
    {
        private readonly IApplicationDbContext _context;
        private readonly IListCountCache _countCache;

        public CustomersController(IApplicationDbContext context, IListCountCache countCache)
        {
            _context = context;
            _countCache = countCache;
        }

        // GET: Customers
        public async Task<IActionResult> Index(string searchNationalCode, string searchName, int page = 1)
        {
            var filtered = _context.Customers.AsNoTracking().AsQueryable();

            var national = SearchPatterns.Normalize(searchNationalCode);
            var name = SearchPatterns.Normalize(searchName);

            if (!string.IsNullOrEmpty(national))
                filtered = filtered.Where(c => c.NationalCode.StartsWith(national));

            if (!string.IsNullOrEmpty(name))
            {
                filtered = filtered.Where(c =>
                    c.FirstName.StartsWith(name) ||
                    c.LastName.StartsWith(name));
            }

            ViewData["CurrentNationalCodeFilter"] = searchNationalCode;
            ViewData["CurrentNameFilter"] = searchName;

            var ordered = filtered.OrderByDescending(c => c.CreateAt);

            int? cachedCount = null;
            if (string.IsNullOrEmpty(national) && string.IsNullOrEmpty(name))
            {
                cachedCount = await _countCache.GetOrCreateAsync(
                    ListCountKeys.CustomersAll,
                    () => _context.Customers.AsNoTracking().CountAsync());
            }

            var result = await PaginatedList<Customer>.CreateByKeysAsync(
                ordered,
                c => c.Id,
                async ids => await _context.Customers
                    .AsNoTracking()
                    .Where(c => ids.Contains(c.Id))
                    .Include(c => c.Car)
                    .Include(c => c.CustomerCars)
                        .ThenInclude(cc => cc.Car)
                    .AsSplitQuery()
                    .ToListAsync(),
                page,
                12,
                cachedCount);

            return View(result);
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
            string oldChassis = existingCustomer.CarChassisNumber;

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
            }

            await _context.SaveChangesAsync();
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
            ViewBag.DocumentsCount = hasDocuments ? customer.Documents.Count : 0;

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
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .FirstOrDefaultAsync(c => c.NationalCode == nationalCode);

            if (customer == null)
                return Json(new { exists = false });

            var cars = new List<Car>();

            // خودرو از رابطه قدیمی
            if (customer.Car != null)
                cars.Add(customer.Car);

            // خودروها از رابطه جدید
            if (customer.CustomerCars != null)
            {
                foreach (var cc in customer.CustomerCars)
                {
                    if (cc.Car != null && !cars.Any(c => c.ChassisNumber == cc.Car.ChassisNumber))
                        cars.Add(cc.Car);
                }
            }

            var firstCar = cars.FirstOrDefault();

            return Json(new
            {
                exists = true,
                fullName = $"{customer.FirstName} {customer.LastName}",
                phoneNumber = customer.PhoneNumber,
                carChassisNumber = firstCar?.ChassisNumber,
                carName = firstCar?.Name,
                carLicensePlate = firstCar?.LicensePlate,
                carsCount = cars.Count
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetCarInfo(string chassisNumber)
        {
            if (string.IsNullOrEmpty(chassisNumber))
                return Json(new { exists = false });

            var car = await _context.Cars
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

                var car = await _context.Cars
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

        private void LoadAllCarsForEdit(int customerId, string selectedChassisNumber = null)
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