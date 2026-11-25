using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    /// <summary>Due-date notes with browser reminders. Persian date/time on the forms.</summary>
    [Authorize]
    public class NotesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IListCountCache _countCache;

        public NotesController(ApplicationDbContext context, IListCountCache countCache)
        {
            _context = context;
            _countCache = countCache;
        }

        private string ConvertToPersianDateTime(DateTime? date)
        {
            if (!date.HasValue || date.Value == DateTime.MinValue || date.Value == DateTime.MaxValue)
                return "—";
            var dt = date.Value;
            var pc = new System.Globalization.PersianCalendar();
            var persianDate = $"{pc.GetYear(dt)}/{pc.GetMonth(dt):D2}/{pc.GetDayOfMonth(dt):D2}";
            var time = dt.ToString("HH:mm");
            return $"{persianDate} {time}";
        }

        private DateTime? ConvertPersianToGregorian(string persianDate, string time)
        {
            if (string.IsNullOrEmpty(persianDate)) return null;
            try
            {
                var dateParts = persianDate.Split('/');
                var timeParts = (time ?? "00:00").Split(':');
                int year = int.Parse(dateParts[0]);
                int month = int.Parse(dateParts[1]);
                int day = int.Parse(dateParts[2]);
                int hour = int.Parse(timeParts[0]);
                int minute = int.Parse(timeParts[1]);
                var pc = new System.Globalization.PersianCalendar();
                return pc.ToDateTime(year, month, day, hour, minute, 0, 0);
            }
            catch { return null; }
        }

        /// <summary>Note list: today (default), future, past, or all.</summary>
        public async Task<IActionResult> Index(
            bool future = false,
            bool past = false,
            bool all = false,
            int page = 1,
            string? after = null,
            string? before = null)
        {
            var query = _context.Notes.AsNoTracking();
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);

            string countKey;
            if (future)
            {
                query = query.Where(n => n.DueDateTime >= tomorrow);
                countKey = ListCountKeys.NotesFuture;
            }
            else if (past)
            {
                query = query.Where(n => n.DueDateTime < today);
                countKey = ListCountKeys.NotesPast;
            }
            else if (all)
            {
                countKey = ListCountKeys.NotesAll;
            }
            else
            {
                // Default: today's notes (fast + useful)
                query = query.Where(n => n.DueDateTime >= today && n.DueDateTime < tomorrow);
                countKey = ListCountKeys.NotesToday;
            }

            ViewBag.Future = future;
            ViewBag.Past = past;
            ViewBag.All = all;
            ViewBag.Today = !future && !past && !all;

            var (precomputedCount, countTask) = _countCache.ResolveForSeek(
                countKey,
                () => query.CountAsync(),
                after,
                before);

            // Sort by DueDateTime to match filters and IX_Notes_DueDateTime.
            var result = await PaginatedList<Note>.CreateByDateKeySeekAsync(
                query,
                n => (DateTime?)n.DueDateTime,
                n => n.Id,
                id => id.ToString(),
                s => int.Parse(s),
                async ids => await _context.Notes.AsNoTracking()
                    .Where(n => ids.Contains(n.Id))
                    .ToListAsync(),
                page,
                12,
                precomputedCount,
                after,
                before,
                n => n.DueDateTime,
                n => n.Id,
                countTask: countTask);

            return View(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = AppRoles.CanManageData)]
        public async Task<IActionResult> DeleteAllPast()
        {
            var today = DateTime.Today;
            var deleted = await _context.Notes
                .Where(n => n.DueDateTime < today)
                .ExecuteDeleteAsync();

            _countCache.InvalidatePrefix(ListCountKeys.NotesAll);
            _countCache.InvalidatePrefix(ListCountKeys.NotesToday);
            _countCache.InvalidatePrefix(ListCountKeys.NotesFuture);
            _countCache.InvalidatePrefix(ListCountKeys.NotesPast);

            TempData["Success"] = deleted > 0
                ? $"{deleted} یادداشت گذشته با موفقیت حذف شدند."
                : "هیچ یادداشت گذشته‌ای برای حذف وجود ندارد.";

            return RedirectToAction(nameof(Index), new { past = true });
        }

        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string title, string content, string persianDate, string persianTime)
        {
            if (string.IsNullOrEmpty(title))
            {
                ModelState.AddModelError("Title", "عنوان یادداشت الزامی است");
                return View();
            }

            var dueDateTime = ConvertPersianToGregorian(persianDate, persianTime);
            if (!dueDateTime.HasValue)
            {
                ModelState.AddModelError("", "تاریخ و زمان نامعتبر است");
                return View();
            }

            var note = new Note
            {
                Title = title,
                Content = content ?? string.Empty,
                DueDateTime = dueDateTime.Value,
                CreatedAt = DateTime.Now,
                IsNotified = false,
                IsCompleted = false
            };

            _context.Add(note);
            await _context.SaveChangesAsync();
            _countCache.InvalidatePrefix(ListCountKeys.NotesAll);
            _countCache.InvalidatePrefix(ListCountKeys.NotesToday);
            _countCache.InvalidatePrefix(ListCountKeys.NotesFuture);
            _countCache.InvalidatePrefix(ListCountKeys.NotesPast);
            TempData["Success"] = "یادداشت با موفقیت اضافه شد.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var note = await _context.Notes.FindAsync(id);
            if (note == null) return NotFound();
            return View(note);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, string title, string content, string persianDate, string persianTime, bool isCompleted)
        {
            var note = await _context.Notes.FindAsync(id);
            if (note == null) return NotFound();

            if (string.IsNullOrEmpty(title))
            {
                ModelState.AddModelError("Title", "عنوان یادداشت الزامی است");
                return View(note);
            }

            var dueDateTime = ConvertPersianToGregorian(persianDate, persianTime);
            if (!dueDateTime.HasValue)
            {
                ModelState.AddModelError("", "تاریخ و زمان نامعتبر است");
                return View(note);
            }

            note.Title = title;
            note.Content = content ?? string.Empty;
            note.DueDateTime = dueDateTime.Value;
            note.IsCompleted = isCompleted;

            _context.Update(note);
            await _context.SaveChangesAsync();
            _countCache.InvalidatePrefix(ListCountKeys.NotesAll);
            _countCache.InvalidatePrefix(ListCountKeys.NotesToday);
            _countCache.InvalidatePrefix(ListCountKeys.NotesFuture);
            _countCache.InvalidatePrefix(ListCountKeys.NotesPast);
            TempData["Success"] = "یادداشت ویرایش شد.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();
            var note = await _context.Notes.FindAsync(id);
            if (note == null) return NotFound();
            return View(note);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var note = await _context.Notes.FindAsync(id);
            if (note != null)
            {
                _context.Notes.Remove(note);
                await _context.SaveChangesAsync();
                _countCache.InvalidatePrefix(ListCountKeys.NotesAll);
                _countCache.InvalidatePrefix(ListCountKeys.NotesToday);
                _countCache.InvalidatePrefix(ListCountKeys.NotesFuture);
                _countCache.InvalidatePrefix(ListCountKeys.NotesPast);
            }
            TempData["Success"] = "یادداشت حذف شد.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        /// <summary>Notes due today (used by the browser reminder script).</summary>
        public async Task<IActionResult> GetDueNotes()
        {
            var now = DateTime.Now;
            var dueNotes = await _context.Notes
                .Where(n => n.DueDateTime <= now && !n.IsNotified && !n.IsCompleted)
                .OrderBy(n => n.DueDateTime)
                .Take(PerformanceDefaults.DueNotesBatch)
                .ToListAsync();

            foreach (var note in dueNotes)
                note.IsNotified = true;
            if (dueNotes.Count > 0)
                await _context.SaveChangesAsync();

            var result = dueNotes.Select(n => new
            {
                n.Id,
                n.Title,
                n.Content,
                n.DueDateTime,
                PersianDueTime = ConvertToPersianDateTime(n.DueDateTime)
            });

            return Ok(result);
        }
    }
}
