using System.Diagnostics;
using CarShowroom.Models;
using CarShowroom.Data;              // Required for ApplicationDbContext
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;   // For ToListAsync

namespace CarShowroom.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _context;   // Added for notes

        public HomeController(ILogger<HomeController> logger,
                              UserManager<ApplicationUser> userManager,
                              SignInManager<ApplicationUser> signInManager,
                              ApplicationDbContext context)   // Inject context
        {
            _logger = logger;
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
        }

        // ===== DASHBOARD (shows today’s notes) =====
        public async Task<IActionResult> Index()
        {
            // If not logged in, redirect to login page
            if (!User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Login");
            }

            // Load today's notes (not completed)
            var today = DateTime.Today;
            var todayNotes = await _context.Notes
    .Where(n => n.DueDateTime.Date == today && !n.IsCompleted)
    .OrderByDescending(n => n.DueDateTime)
    .ToListAsync();

            ViewBag.Notes = todayNotes;   // This fills the notes section in the dashboard

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // ===== LOGIN =====
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }


        [HttpPost]
        public async Task<IActionResult> Login(string username, string password)
        {
            // ===== حذف خطاهای خودکار ASP.NET =====
            ModelState.Remove("username");
            ModelState.Remove("password");

            // ===== اعتبارسنجی دستی خودتان =====
            if (string.IsNullOrWhiteSpace(username))
                ModelState.AddModelError("username", " نام کاربری الزامی است ");

            if (string.IsNullOrWhiteSpace(password))
                ModelState.AddModelError("password", "رمز عبور الزامی است");

            // ===== اگر خطایی وجود داشت، برگرد به صفحه =====
            if (!ModelState.IsValid)
                return View();
            // ==================================

            var user = await _userManager.FindByNameAsync(username);
            if (user != null && await _userManager.CheckPasswordAsync(user, password))
            {
                await _signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Index");
            }
            ModelState.AddModelError("", "نام کاربری یا رمز عبور اشتباه است");
            return View();
        }

        // ===== REGISTER =====
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Register(string username, string email, string password)
        {
            var user = new ApplicationUser { UserName = username, Email = email };
            var result = await _userManager.CreateAsync(user, password);
            if (result.Succeeded)
            {
                await _signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Index");
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View();
        }

        // ===== LOGOUT =====
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index");
        }

        // ===== ERROR =====
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}