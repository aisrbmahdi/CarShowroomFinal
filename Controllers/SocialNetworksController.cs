using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarShowroom.Controllers
{
    /// <summary>Telegram follow: login, channel pick, message search, saved alerts.</summary>
    /// <summary>Telegram follow: login, channel pick, message search, saved alerts.</summary>
    [Authorize]
    public class SocialNetworksController : Controller
    {
        private readonly ITelegramSocialService _telegram;

        public SocialNetworksController(ITelegramSocialService telegram)
        {
            _telegram = telegram;
        }

        /// <summary>Telegram home: connection status and last-window message search.</summary>
        [HttpGet]
        public async Task<IActionResult> Index(string? q)
        {
            var model = await _telegram.GetStatusLiteAsync();
            model.SearchQuery = q;
            model.SearchWindowHours = TelegramSocialService.SearchWindowHours;
            var (matches, related) = await _telegram.GetLastWeekMessagesAsync(q);
            model.SearchResults = matches;
            model.RelatedSearchResults = related;
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> MessagesFeed(string? q)
        {
            var model = await _telegram.GetStatusLiteAsync();
            model.SearchQuery = q;
            model.SearchWindowHours = TelegramSocialService.SearchWindowHours;
            var (matches, related) = await _telegram.GetLastWeekMessagesAsync(q);
            model.SearchResults = matches;
            model.RelatedSearchResults = related;
            return PartialView("_MessagesFeed", model);
        }

        [HttpGet]
        public async Task<IActionResult> StatusBar()
        {
            var model = await _telegram.GetStatusLiteAsync();
            return PartialView("_StatusBar", model);
        }

        [HttpGet]
        public async Task<IActionResult> AlertsJson()
        {
            var alerts = await _telegram.ConsumeNewSearchAlertsAsync();
            return Json(new { alerts });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddSavedSearch(string? q, string? query)
        {
            var text = !string.IsNullOrWhiteSpace(query) ? query : q;
            var (ok, message) = await _telegram.AddSavedSearchAsync(text ?? "");
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { ok, message });
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index), new { q = text });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveSavedSearch(int id, string? q)
        {
            var (ok, message) = await _telegram.RemoveSavedSearchAsync(id);
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { ok, message });
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index), new { q });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSavedSearchAlert(int id, bool enabled, string? q)
        {
            var (ok, message) = await _telegram.ToggleSavedSearchAlertAsync(id, enabled);
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return Json(new { ok, message });
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index), new { q });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HideMessage(long id)
        {
            var (ok, message) = await _telegram.HideMessageAsync(id, true);
            return Json(new { ok, message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> ClearSyncErrors(string? q)
        {
            var cleared = await _telegram.ClearChannelSyncErrorsAsync(selectedOnly: true);
            _telegram.RequestBackgroundSyncIfStale(TimeSpan.Zero);
            TempData["Success"] = cleared > 0
                ? $"{cleared} خطای کانال پاک شد و همگام‌سازی دوباره شروع شد."
                : "خطای ذخیره‌شده‌ای نبود؛ همگام‌سازی دوباره شروع شد.";
            return RedirectToAction(nameof(Index), new { q });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> SaveApiSettings(int apiId, string apiHash)
        {
            var (ok, message) = await _telegram.SaveApiSettingsAsync(apiId, apiHash);
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Connect(string phone)
        {
            var (ok, message, _) = await _telegram.StartLoginWithPhoneAsync(phone);
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> VerifyLogin(string codeOrPassword)
        {
            var (ok, message, _) = await _telegram.ContinueLoginAsync(codeOrPassword);
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> Disconnect()
        {
            await _telegram.DisconnectAsync();
            TempData["Success"] = "اتصال تلگرام قطع شد (کانال‌ها و پیام‌های ذخیره‌شده باقی می‌مانند).";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> RefreshChannels()
        {
            var (ok, message) = await _telegram.RefreshJoinedChannelsAsync();
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> ToggleChannel(int id, bool selected)
        {
            await _telegram.SetChannelSelectedAsync(id, selected);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> SaveHttpProxy(string? httpProxy)
        {
            var (ok, message) = await _telegram.SaveHttpProxyAsync(httpProxy);
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> TestTelegramConnection()
        {
            var (ok, message) = await _telegram.TestTelegramConnectivityAsync();
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> AddPublicChannel(string username)
        {
            var (ok, message) = await _telegram.AddPublicChannelAsync(username);
            TempData[ok ? "Success" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public IActionResult SyncNow(string? q)
        {
            _telegram.RequestBackgroundSyncIfStale(TimeSpan.Zero);
            TempData["Success"] = "به‌روزرسانی در پس‌زمینه شروع شد. لیست تا یک دقیقه دیگر تازه می‌شود.";
            return RedirectToAction(nameof(Index), new { q });
        }
    }
}
