using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Controllers
{
    /// <summary>Staff accounts. Only Admin. The jahankhodro user cannot be deleted.</summary>
    /// <summary>Staff accounts. Only Admin. The jahankhodro user cannot be deleted.</summary>
    /// <summary>Staff accounts. Only Admin. The jahankhodro user cannot be deleted.</summary>
    [Authorize(Roles = AppRoles.Admin)]
    public class UsersController : Controller
    {
        private const string ProtectedAdminUserName = "jahankhodro";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public UsersController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        /// <summary>Staff list with roles.</summary>
        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users
                .OrderBy(u => u.UserName)
                .ToListAsync();

            var items = new List<UserListItemViewModel>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                var role = roles.FirstOrDefault() ?? AppRoles.User;
                items.Add(new UserListItemViewModel
                {
                    Id = user.Id,
                    UserName = user.UserName ?? "",
                    Email = user.Email,
                    Role = role,
                    RoleDisplay = AppRoles.GetDisplayName(role),
                    IsProtectedAdmin = IsProtectedAdmin(user)
                });
            }

            return View(items);
        }

        [HttpGet]
        /// <summary>Form to create a staff account and assign a role.</summary>
        public IActionResult Create()
        {
            LoadRoleOptions(AppRoles.User);
            return View(new CreateUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateUserViewModel model)
        {
            LoadRoleOptions(model.Role);

            if (!IsValidAssignableRole(model.Role))
                ModelState.AddModelError(nameof(model.Role), "نقش انتخاب‌شده معتبر نیست");

            if (!ModelState.IsValid)
                return View(model);

            var existing = await _userManager.FindByNameAsync(model.UserName);
            if (existing != null)
            {
                ModelState.AddModelError(nameof(model.UserName), "این نام کاربری قبلاً ثبت شده است");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = model.UserName.Trim(),
                Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError("", TranslateIdentityError(error.Description));
                return View(model);
            }

            await _userManager.AddToRoleAsync(user, model.Role);
            TempData["Success"] = $"کاربر «{user.UserName}» با نقش «{AppRoles.GetDisplayName(model.Role)}» ایجاد شد.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            var model = new EditUserViewModel
            {
                Id = user.Id,
                UserName = user.UserName ?? "",
                Email = user.Email,
                Role = roles.FirstOrDefault() ?? AppRoles.User,
                IsProtectedAdmin = IsProtectedAdmin(user)
            };

            LoadRoleOptions(model.Role);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, EditUserViewModel model)
        {
            if (id != model.Id)
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            model.UserName = user.UserName ?? "";
            model.IsProtectedAdmin = IsProtectedAdmin(user);
            LoadRoleOptions(model.Role);

            if (string.IsNullOrWhiteSpace(model.NewPassword))
            {
                ModelState.Remove(nameof(model.NewPassword));
                ModelState.Remove(nameof(model.ConfirmNewPassword));
            }

            if (!IsValidAssignableRole(model.Role))
                ModelState.AddModelError(nameof(model.Role), "نقش انتخاب‌شده معتبر نیست");

            if (model.IsProtectedAdmin && model.Role != AppRoles.Admin)
                ModelState.AddModelError(nameof(model.Role), "نقش کاربر اصلی سیستم قابل تغییر نیست");

            if (!ModelState.IsValid)
                return View(model);

            user.Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                    ModelState.AddModelError("", TranslateIdentityError(error.Description));
                return View(model);
            }

            if (!model.IsProtectedAdmin)
            {
                var currentRoles = await _userManager.GetRolesAsync(user);
                if (currentRoles.Any())
                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                await _userManager.AddToRoleAsync(user, model.Role);
            }

            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var passResult = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
                if (!passResult.Succeeded)
                {
                    foreach (var error in passResult.Errors)
                        ModelState.AddModelError("", TranslateIdentityError(error.Description));
                    return View(model);
                }
            }

            TempData["Success"] = $"کاربر «{user.UserName}» به‌روزرسانی شد.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            if (IsProtectedAdmin(user))
            {
                TempData["Error"] = "کاربر اصلی سیستم قابل حذف نیست.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);
            if (user.Id == currentUserId)
            {
                TempData["Error"] = "نمی‌توانید حساب خودتان را حذف کنید.";
                return RedirectToAction(nameof(Index));
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? AppRoles.User;
            ViewBag.RoleDisplay = AppRoles.GetDisplayName(role);
            return View(user);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
                return NotFound();

            if (IsProtectedAdmin(user))
            {
                TempData["Error"] = "کاربر اصلی سیستم قابل حذف نیست.";
                return RedirectToAction(nameof(Index));
            }

            var currentUserId = _userManager.GetUserId(User);
            if (user.Id == currentUserId)
            {
                TempData["Error"] = "نمی‌توانید حساب خودتان را حذف کنید.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _userManager.DeleteAsync(user);
            if (result.Succeeded)
                TempData["Success"] = $"کاربر «{user.UserName}» حذف شد.";
            else
                TempData["Error"] = "حذف کاربر با خطا مواجه شد.";

            return RedirectToAction(nameof(Index));
        }

        private void LoadRoleOptions(string? selected = null)
        {
            ViewBag.RoleOptions = new SelectList(
                AppRoles.All.Select(r => new
                {
                    Value = r,
                    Text = AppRoles.GetDisplayName(r)
                }),
                "Value",
                "Text",
                selected);
        }

        private static bool IsValidAssignableRole(string role) =>
            AppRoles.All.Contains(role);

        private static bool IsProtectedAdmin(ApplicationUser user) =>
            string.Equals(user.UserName, ProtectedAdminUserName, StringComparison.OrdinalIgnoreCase);

        private static string TranslateIdentityError(string description)
        {
            if (description.Contains("Passwords must be at least", StringComparison.OrdinalIgnoreCase))
                return "رمز عبور کوتاه است.";
            if (description.Contains("Username", StringComparison.OrdinalIgnoreCase) &&
                description.Contains("already taken", StringComparison.OrdinalIgnoreCase))
                return "این نام کاربری قبلاً ثبت شده است.";
            return description;
        }
    }
}
