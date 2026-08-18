PATH: D:\14050421\CarShowroomFinal\CarShowroom\Controllers\BackupController.cs

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        /// <summary>List drives or subfolders for the on-server folder picker.</summary>
        [HttpGet]
        public IActionResult Browse(string? path = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    var drives = DriveInfo.GetDrives()
                        .Where(d => d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable || d.DriveType == DriveType.Network))
                        .Select(d => new
                        {
                            name = d.Name.TrimEnd('\\'),
                            path = d.RootDirectory.FullName,
                            label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? d.Name : $"{d.Name} ({d.VolumeLabel})",
                            isDrive = true
                        })
                        .ToList();

                    return Json(new { ok = true, path = "", parent = (string?)null, items = drives });
                }

                path = path.Trim().Trim('"');
                if (!Path.IsPathRooted(path))
                    return Json(new { ok = false, error = "مسیر نامعتبر است." });

                path = Path.GetFullPath(path);
                if (!Directory.Exists(path))
                    return Json(new { ok = false, error = "پوشه پیدا نشد." });

                string? parent = null;
                var parentInfo = Directory.GetParent(path);
                if (parentInfo != null)
                    parent = parentInfo.FullName;

                var items = new List<object>();
                foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var info = new DirectoryInfo(dir);
                        // skip system / hidden-ish
                        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        items.Add(new
                        {
                            name = info.Name,
                            path = info.FullName,
                            label = info.Name,
                            isDrive = false
                        });
                    }
                    catch
                    {
                        // skip inaccessible
                    }
                }

                return Json(new { ok = true, path, parent, items });
            }
            catch (Exception ex)
            {
                return Json(new { ok = false, error = ex.Message });
            }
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
            catch (Exception ex)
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
        public async Task<IActionResult> SaveAuto(bool autoDailyEnabled, string dailyTime)
        {
            try
            {
                await _backup.SaveAutoSettingsAsync(autoDailyEnabled, dailyTime);
                return RedirectToAction(nameof(Index), new
                {
                    msg = autoDailyEnabled
                        ? $"پشتیبان خودکار روزانه فعال شد (ساعت {dailyTime})."
                        : "پشتیبان خودکار روزانه غیرفعال شد.",
                    ok = true
                });
            }
            catch (Exception ex)
            {
                var vm = BuildPage();
                vm.StatusMessage = ex.Message;
                vm.StatusOk = false;
                return View("Index", vm);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create()
        {
            var (ok, message, filePath) = await _backup.CreateBackupAsync(overwriteDaily: false);
            if (ok && !string.IsNullOrEmpty(filePath))
                message += " فایل: " + Path.GetFileName(filePath);

            return RedirectToAction(nameof(Index), new { msg = message, ok });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateDailyOverwrite()
        {
            var (ok, message, filePath) = await _backup.CreateBackupAsync(overwriteDaily: true);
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
            catch (Exception ex)
            {
                return RedirectToAction(nameof(Index), new { msg = "حذف ممکن نشد: " + ex.Message, ok = false });
            }
        }

        private BackupPageViewModel BuildPage()
        {
            string db;
            try { db = _backup.GetDatabaseName(); }
            catch { db = "—"; }

            var settings = _backup.GetSettings();
            string folder;
            try { folder = _backup.GetFolderPath(); }
            catch { folder = settings.FolderPath; }

            return new BackupPageViewModel
            {
                FolderPath = folder,
                DatabaseName = db,
                Files = _backup.ListBackups(),
                AutoDailyEnabled = settings.AutoDailyEnabled,
                DailyTime = settings.DailyTime,
                DailyFileName = _backup.GetDailyFileName(),
                LastDailyBackupAt = settings.LastDailyBackupAt,
                LastDailyBackupMessage = settings.LastDailyBackupMessage,
                LastDailyBackupOk = settings.LastDailyBackupOk
            };
        }
    }
}
