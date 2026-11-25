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
            return View(_backup.GetPage(msg, ok));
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
        public IActionResult SaveFolder(string folderPath)
        {
            var (ok, message) = _backup.SaveFolderPath(folderPath);
            if (ok)
                return RedirectToAction(nameof(Index), new { msg = message, ok = true });

            var vm = _backup.GetPage(message, false);
            vm.FolderPath = folderPath ?? vm.FolderPath;
            return View("Index", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveAuto(bool autoDailyEnabled, string dailyTime)
        {
            var (ok, message) = _backup.SaveAutoDaily(autoDailyEnabled, dailyTime);
            if (ok)
                return RedirectToAction(nameof(Index), new { msg = message, ok = true });

            return View("Index", _backup.GetPage(message, false));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create()
        {
            var (ok, message) = await _backup.CreateManualBackupAsync();
            return RedirectToAction(nameof(Index), new { msg = message, ok });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateDailyOverwrite()
        {
            var (ok, message) = await _backup.RunDailyBackupAsync();
            return RedirectToAction(nameof(Index), new { msg = message, ok });
        }

        [HttpGet]
        public IActionResult Download(string file)
        {
            var (ok, fullPath, fileName) = _backup.ResolveDownload(file);
            if (!ok)
                return NotFound();

            return PhysicalFile(fullPath, "application/octet-stream", fileName);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(string file)
        {
            var (ok, fullPath, _) = _backup.ResolveDownload(file);
            if (!ok)
                return RedirectToAction(nameof(Index), new { msg = "فایل پیدا نشد.", ok = false });

            try
            {
                System.IO.File.Delete(fullPath);
                return RedirectToAction(nameof(Index), new { msg = "فایل پشتیبان حذف شد.", ok = true });
            }
            catch (Exception ex)
            {
                return RedirectToAction(nameof(Index), new { msg = "حذف ممکن نشد: " + ex.Message, ok = false });
            }
        }
    }
}
