using System.Diagnostics;
using CarShowroom.Models;
using CarShowroom.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _context;

        public HomeController(ILogger<HomeController> logger,
                              UserManager<ApplicationUser> userManager,
                              SignInManager<ApplicationUser> signInManager,
                              ApplicationDbContext context)
        {
            _logger = logger;
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var todayNotes = await _context.Notes
                .Where(n => n.DueDateTime >= today && n.DueDateTime < tomorrow && !n.IsCompleted)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            ViewBag.Notes = todayNotes;
            return View();
        }

        /// <summary>
        /// جستجوی سریع در خودرو، مشتری، سند و یادداشت
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> QuickSearch(string? q)
        {
            var model = new QuickSearchViewModel
            {
                Query = (q ?? string.Empty).Trim()
            };

            if (!model.HasSearched)
                return View(model);

            var term = model.Query;

            model.Cars = await _context.Cars
                .AsNoTracking()
                .Include(c => c.CarPosition)
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Customer)
                .Where(c =>
                    c.ChassisNumber.Contains(term) ||
                    c.Name.Contains(term) ||
                    (c.LicensePlate != null && c.LicensePlate.Contains(term)) ||
                    (c.Owner != null && c.Owner.Contains(term)) ||
                    (c.Color != null && c.Color.Contains(term)) ||
                    (c.Model != null && c.Model.Contains(term)) ||
                    (c.Customer != null && (
                        c.Customer.NationalCode.Contains(term) ||
                        c.Customer.FirstName.Contains(term) ||
                        c.Customer.LastName.Contains(term))) ||
                    c.CustomerCars.Any(cc =>
                        cc.Customer.NationalCode.Contains(term) ||
                        cc.Customer.FirstName.Contains(term) ||
                        cc.Customer.LastName.Contains(term)))
                .OrderByDescending(c => c.CreateAt)
                .Take(50)
                .ToListAsync();

            model.Customers = await _context.Customers
                .AsNoTracking()
                .Include(c => c.Car)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .Where(c =>
                    c.NationalCode.Contains(term) ||
                    c.FirstName.Contains(term) ||
                    c.LastName.Contains(term) ||
                    (c.FirstName + " " + c.LastName).Contains(term) ||
                    (c.LastName + " " + c.FirstName).Contains(term) ||
                    c.PhoneNumber.Contains(term) ||
                    (c.LandlinePhone != null && c.LandlinePhone.Contains(term)) ||
                    (c.Address != null && c.Address.Contains(term)) ||
                    (c.CarChassisNumber != null && c.CarChassisNumber.Contains(term)))
                .OrderByDescending(c => c.CreateAt)
                .Take(50)
                .ToListAsync();

            model.Documents = await _context.Documents
                .AsNoTracking()
                .Include(d => d.Customer)
                .Include(d => d.Car)
                .Include(d => d.PowerOfAttorneyType)
                .Where(d =>
                    (d.RecipientName != null && d.RecipientName.Contains(term)) ||
                    (d.Description != null && d.Description.Contains(term)) ||
                    (d.CarChassisNumber != null && d.CarChassisNumber.Contains(term)) ||
                    (d.PowerOfAttorneyDuration != null && d.PowerOfAttorneyDuration.Contains(term)) ||
                    (d.Customer != null && (
                        d.Customer.NationalCode.Contains(term) ||
                        d.Customer.FirstName.Contains(term) ||
                        d.Customer.LastName.Contains(term) ||
                        (d.Customer.FirstName + " " + d.Customer.LastName).Contains(term))) ||
                    (d.Car != null && (
                        d.Car.Name.Contains(term) ||
                        (d.Car.LicensePlate != null && d.Car.LicensePlate.Contains(term)))) ||
                    (d.PowerOfAttorneyType != null && d.PowerOfAttorneyType.Name.Contains(term)))
                .OrderByDescending(d => d.CreateAt)
                .Take(50)
                .ToListAsync();

            model.Notes = await _context.Notes
                .AsNoTracking()
                .Where(n =>
                    n.Title.Contains(term) ||
                    (n.Content != null && n.Content.Contains(term)))
                .OrderByDescending(n => n.CreatedAt)
                .Take(50)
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
