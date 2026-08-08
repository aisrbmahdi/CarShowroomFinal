using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarShowroom.Controllers
{
    [Authorize]
    public class SocialNetworksController : Controller
    {
        private readonly ITelegramSocialService _telegram;

        public SocialNetworksController(ITelegramSocialService telegram)
        {
            _telegram = telegram;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? q)
        {
            // Fast DB-only load — never wait on Telegram sync/login
            var model = await _telegram.GetStatusLiteAsync();
            model.SearchQuery = q;
            model.SearchWindowDays = TelegramSocialService.SearchWindowDays;
            var (matches, related) = await _telegram.GetLastWeekMessagesAsync(q);
            model.SearchResults = matches;
            model.RelatedSearchResults = related;
            return View(model);
        }

        /// <summary>Lightweight HTML fragment for auto-refresh (DB read only).</summary>
        [HttpGet]
        public async Task<IActionResult> MessagesFeed(string? q)
        {
            var model = await _telegram.GetStatusLiteAsync();
            model.SearchQuery = q;
            model.SearchWindowDays = TelegramSocialService.SearchWindowDays;
            var (matches, related) = await _telegram.GetLastWeekMessagesAsync(q);
            model.SearchResults = matches;
            model.RelatedSearchResults = related;
            return PartialView("_MessagesFeed", model);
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
            // Non-blocking — page stays responsive
            _telegram.RequestBackgroundSyncIfStale(TimeSpan.Zero);
            TempData["Success"] = "به‌روزرسانی در پس‌زمینه شروع شد. لیست تا یک دقیقه دیگر تازه می‌شود.";
            return RedirectToAction(nameof(Index), new { q });
        }
    }
}
