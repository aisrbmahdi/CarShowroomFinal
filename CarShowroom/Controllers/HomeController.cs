using System.Diagnostics;
using CarShowroom.Models;
using CarShowroom.Data;
using CarShowroom.Helpers;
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
                .AsNoTracking()
                .Where(n => n.DueDateTime >= today && n.DueDateTime < tomorrow && !n.IsCompleted)
                .OrderByDescending(n => n.CreatedAt)
                .Take(30)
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

            var term = SearchPatterns.Normalize(model.Query);
            var take = PerformanceDefaults.QuickSearchTake;

            // Cars — prefer prefix matches; avoid deep Includes for list cards.
            var carsQuery = _context.Cars.AsNoTracking().AsQueryable();
            if (SearchPatterns.LooksLikeChassis(term) || SearchPatterns.LooksLikePhone(term))
            {
                carsQuery = carsQuery.Where(c =>
                    c.ChassisNumber.StartsWith(term) ||
                    (c.LicensePlate != null && c.LicensePlate.StartsWith(term)));
            }
            else if (SearchPatterns.LooksLikeNationalCode(term))
            {
                carsQuery = carsQuery.Where(c =>
                    c.CustomerCars.Any(cc => cc.Customer.NationalCode.StartsWith(term)) ||
                    (c.Customer != null && c.Customer.NationalCode.StartsWith(term)));
            }
            else
            {
                carsQuery = carsQuery.Where(c =>
                    c.Name.StartsWith(term) ||
                    (c.Owner != null && c.Owner.StartsWith(term)) ||
                    c.ChassisNumber.StartsWith(term));
            }

            model.Cars = await carsQuery
                .OrderByDescending(c => c.CreateAt)
                .Take(take)
                .ToListAsync();

            // Customers
            var customersQuery = _context.Customers
                .AsNoTracking()
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Car)
                .AsQueryable();

            if (SearchPatterns.LooksLikeNationalCode(term))
            {
                customersQuery = customersQuery.Where(c => c.NationalCode.StartsWith(term));
            }
            else if (SearchPatterns.LooksLikePhone(term))
            {
                customersQuery = customersQuery.Where(c =>
                    c.PhoneNumber.StartsWith(term) ||
                    (c.LandlinePhone != null && c.LandlinePhone.StartsWith(term)));
            }
            else
            {
                customersQuery = customersQuery.Where(c =>
                    c.FirstName.StartsWith(term) ||
                    c.LastName.StartsWith(term) ||
                    (c.CarChassisNumber != null && c.CarChassisNumber.StartsWith(term)));
            }

            model.Customers = await customersQuery
                .AsSplitQuery()
                .OrderByDescending(c => c.CreateAt)
                .Take(take)
                .ToListAsync();

            // Documents
            var docsQuery = _context.Documents
                .AsNoTracking()
                .Include(d => d.Customer)
                .Include(d => d.Car)
                .Include(d => d.PowerOfAttorneyType)
                .AsQueryable();

            if (SearchPatterns.LooksLikeNationalCode(term))
            {
                docsQuery = docsQuery.Where(d =>
                    d.Customer != null && d.Customer.NationalCode.StartsWith(term));
            }
            else if (SearchPatterns.LooksLikeChassis(term))
            {
                docsQuery = docsQuery.Where(d =>
                    d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(term));
            }
            else
            {
                docsQuery = docsQuery.Where(d =>
                    (d.RecipientName != null && d.RecipientName.StartsWith(term)) ||
                    (d.Customer != null && (
                        d.Customer.FirstName.StartsWith(term) ||
                        d.Customer.LastName.StartsWith(term))));
            }

            model.Documents = await docsQuery
                .OrderByDescending(d => d.CreateAt)
                .Take(take)
                .ToListAsync();

            // Notes — title prefix only (content Contains is too expensive at 1M scale)
            model.Notes = await _context.Notes
                .AsNoTracking()
                .Where(n => n.Title.StartsWith(term))
                .OrderByDescending(n => n.CreatedAt)
                .Take(take)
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
