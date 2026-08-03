using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace CarShowroom.Controllers
{
    // [Authorize]  <-- REMOVED so anyone can access notes without logging in
    public class NotesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public NotesController(ApplicationDbContext context)
        {
            _context = context;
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

        // Index with three filters: all, future, past
        public async Task<IActionResult> Index(bool future = false, bool past = false, int page = 1)
        {
            var query = _context.Notes.AsQueryable();

            if (future)
            {
                var today = DateTime.Today;
                query = query.Where(n => n.DueDateTime.Date > today);
            }
            else if (past)
            {
                var today = DateTime.Today;
                query = query.Where(n => n.DueDateTime.Date < today);
            }
            // else: all notes

            query = query.OrderByDescending(n => n.CreatedAt);

            ViewBag.Future = future;
            ViewBag.Past = past;
            return View(await PaginatedList<Note>.CreateAsync(query, page, 12));
        }

        // Delete all past notes (DueDateTime < today)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAllPast()
        {
            var today = DateTime.Today;
            var pastNotes = await _context.Notes
                .Where(n => n.DueDateTime.Date < today)
                .ToListAsync();

            if (pastNotes.Any())
            {
                _context.Notes.RemoveRange(pastNotes);
                await _context.SaveChangesAsync();
                TempData["Success"] = $"{pastNotes.Count} یادداشت گذشته با موفقیت حذف شدند.";
            }
            else
            {
                TempData["Success"] = "هیچ یادداشت گذشته‌ای برای حذف وجود ندارد.";
            }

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
                Content = content,
                DueDateTime = dueDateTime.Value,
                CreatedAt = DateTime.Now,
                IsNotified = false,
                IsCompleted = false
            };

            _context.Add(note);
            await _context.SaveChangesAsync();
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
            note.Content = content;
            note.DueDateTime = dueDateTime.Value;
            note.IsCompleted = isCompleted;

            _context.Update(note);
            await _context.SaveChangesAsync();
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
            _context.Notes.Remove(note);
            await _context.SaveChangesAsync();
            TempData["Success"] = "یادداشت حذف شد.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> GetDueNotes()
        {
            var now = DateTime.Now;
            var dueNotes = await _context.Notes
                .Where(n => n.DueDateTime <= now && !n.IsNotified && !n.IsCompleted)
                .ToListAsync();

            foreach (var note in dueNotes)
                note.IsNotified = true;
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