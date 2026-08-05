using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    [Authorize]
    public class CarsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CarsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string searchString, int page = 1)
        {
            var parkedCars = await _context.Cars.CountAsync(c => c.CarPositionId == 1);
            ViewBag.parkedCars = parkedCars;
            ViewData["CurrentFilter"] = searchString;

            IQueryable<Car> cars;

            if (!string.IsNullOrEmpty(searchString))
            {
                cars = _context.Cars
                    .Include(c => c.Agent)
                    .Include(c => c.CarPosition)
                    .Include(c => c.Customer)
                    .Where(c => c.ChassisNumber.Contains(searchString) ||
                                c.Name.Contains(searchString) ||
                                c.LicensePlate.Contains(searchString) ||
                                (c.Owner != null && c.Owner.Contains(searchString)));
            }
            else
            {
                cars = _context.Cars
                    .Include(c => c.Agent)
                    .Include(c => c.CarPosition)
                    .Include(c => c.Customer)
                    .Where(c => c.CarPositionId == 1);
            }

            cars = cars.OrderByDescending(c => c.CreateAt);
            return View(await PaginatedList<Car>.CreateAsync(cars, page, 12));
        }

        // GET: Cars/Details/5
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var car = await _context.Cars
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .Include(c => c.Customer)
                .FirstOrDefaultAsync(m => m.ChassisNumber == id);
            if (car == null)
                return NotFound();

            return View(car);
        }

        // GET: Cars/Create
        [Authorize(Roles = AppRoles.CanManageData)]
        public IActionResult Create()
        {
            LoadDropdowns();
            return View(new Car());
        }

        // POST: Cars/Create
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
                TempData["Success"] = "خودرو با موفقیت ثبت شد";
                return RedirectToAction(nameof(Index));
            }

            LoadDropdowns(car.AgentId, car.CarPositionId);
            return View(car);
        }

        // GET: Cars/Edit/5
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

        // POST: Cars/Edit/5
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

        // GET: Cars/Delete/5
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var car = await _context.Cars
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .Include(c => c.Customer)
                .FirstOrDefaultAsync(m => m.ChassisNumber == id);
            if (car == null)
                return NotFound();

            bool hasCustomer = car.Customer != null;
            ViewBag.HasCustomers = hasCustomer;
            ViewBag.CustomerNames = hasCustomer ? $"{car.Customer?.FirstName} {car.Customer?.LastName}" : "هیچ";
            ViewBag.CustomersCount = hasCustomer ? 1 : 0;

            return View(car);
        }

        // POST: Cars/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var car = await _context.Cars
                .Include(c => c.Customer)
                .FirstOrDefaultAsync(c => c.ChassisNumber == id);

            if (car == null)
                return NotFound();

            if (car.Customer != null)
            {
                TempData["Error"] = $"این خودرو به مشتری {car.Customer.FirstName} {car.Customer.LastName} فروخته شده است. ابتدا مشتری مربوطه را ویرایش کنید.";
                return RedirectToAction(nameof(Index));
            }

            _context.Cars.Remove(car);
            await _context.SaveChangesAsync();
            TempData["Success"] = "خودرو با موفقیت حذف شد";
            return RedirectToAction(nameof(Index));
        }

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

            return RedirectToAction(nameof(Index));
        }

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
                _context.Agents.OrderByDescending(a => a.CreateAt),
                "Id",
                "Name",
                selectedAgentId
            );

            ViewBag.CarPositionId = new SelectList(
                _context.CarPositions.OrderByDescending(cp => cp.CreateAt),
                "Id",
                "Name",
                selectedCarPositionId
            );

            ViewBag.CarNameSuggestions = _context.Cars
                .Where(c => c.Name != null && c.Name != "")
                .Select(c => c.Name)
                .Distinct()
                .OrderBy(n => n)
                .Take(300)
                .ToList();

            ViewBag.CarModelSuggestions = _context.Cars
                .Where(c => c.Model != null && c.Model != "")
                .Select(c => c.Model!)
                .Distinct()
                .OrderBy(n => n)
                .Take(300)
                .ToList();

            ViewBag.CarColorSuggestions = _context.Cars
                .Where(c => c.Color != null && c.Color != "")
                .Select(c => c.Color!)
                .Distinct()
                .OrderBy(n => n)
                .Take(300)
                .ToList();

            ViewBag.CarOwnerSuggestions = _context.Cars
                .Where(c => c.Owner != null && c.Owner != "")
                .Select(c => c.Owner!)
                .Distinct()
                .OrderBy(n => n)
                .Take(300)
                .ToList();
        }

        private bool CarExists(string id)
        {
            return _context.Cars.Any(e => e.ChassisNumber == id);
        }
    }
}