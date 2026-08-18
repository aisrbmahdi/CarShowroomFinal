PATH: D:\14050421\CarShowroomFinal\CarShowroom\Controllers\BackupController.cs

using System.IO;
using System.Threading.Tasks;
using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarShowroom.Controllers
{
    [Authorize(Roles = AppRoles.Admin)]
    public class BackupController : Controller
    {
        private readonly IBackupService _backup;

        public BackupController(IBackupService backup)
        {
            _backup = backup;
        }

        [HttpGet]
        public IActionResult Index(string? msg = null, bool ok = false)
        {
            var vm = BuildPage();
            if (!string.IsNullOrWhiteSpace(msg))
            {
                vm.StatusMessage = msg;
                vm.StatusOk = ok;
            }
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveFolder(string folderPath)
        {
            try
            {
                await _backup.SaveFolderPathAsync(folderPath);
                return RedirectToAction(nameof(Index), new { msg = "مسیر ذخیره پشتیبان ذخیره شد.", ok = true });
            }
            catch (System.Exception ex)
            {
                var vm = BuildPage();
                vm.FolderPath = folderPath ?? vm.FolderPath;
                vm.StatusMessage = ex.Message;
                vm.StatusOk = false;
                return View("Index", vm);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create()
        {
            var (ok, message, filePath) = await _backup.CreateBackupAsync();
            if (ok && !string.IsNullOrEmpty(filePath))
                message += " فایل: " + Path.GetFileName(filePath);

            return RedirectToAction(nameof(Index), new { msg = message, ok });
        }

        [HttpGet]
        public IActionResult Download(string file)
        {
            var path = _backup.ResolveBackupFile(file);
            if (path == null)
                return NotFound();

            return PhysicalFile(path, "application/octet-stream", Path.GetFileName(path));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(string file)
        {
            var path = _backup.ResolveBackupFile(file);
            if (path == null)
                return RedirectToAction(nameof(Index), new { msg = "فایل پیدا نشد.", ok = false });

            try
            {
                System.IO.File.Delete(path);
                return RedirectToAction(nameof(Index), new { msg = "فایل پشتیبان حذف شد.", ok = true });
            }
            catch (System.Exception ex)
            {
                return RedirectToAction(nameof(Index), new { msg = "حذف ممکن نشد: " + ex.Message, ok = false });
            }
        }

        private BackupPageViewModel BuildPage()
        {
            string db;
            try { db = _backup.GetDatabaseName(); }
            catch { db = "—"; }

            string folder;
            try { folder = _backup.GetFolderPath(); }
            catch { folder = ""; }

            return new BackupPageViewModel
            {
                FolderPath = folder,
                DatabaseName = db,
                Files = _backup.ListBackups()
            };
        }
    }
}
