using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Data;
using CarShowroom.Models;
using CarShowroom.Helpers;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using Microsoft.Extensions.Logging;

namespace CarShowroom.Controllers
{
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ReportsController> _logger;

        public ReportsController(ApplicationDbContext context, ILogger<ReportsController> logger)
        {
            _context = context;
            _logger = logger;
            ExcelPackage.License.SetNonCommercialPersonal("CarShowroom");
        }

        // ==================== صفحه اصلی گزارشات ====================
        [HttpGet]
        public IActionResult Index()
        {
            _logger.LogInformation("===== REPORTS INDEX ACTION CALLED =====");
            ViewBag.Message = "Reports Index page loaded successfully";
            return View();
        }

        // ==================== گزارش مدارک (با تاریخ شمسی) ====================
        [HttpGet]
        public async Task<IActionResult> SalesReport(string fromDate, string toDate, string searchCustomer, string searchCar, int page = 1)
        {
            _logger.LogInformation("===== SALES REPORT ACTION CALLED =====");

            DateTime? gregorianFrom = null;
            DateTime? gregorianTo = null;

            if (!string.IsNullOrEmpty(fromDate))
            {
                gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (!gregorianFrom.HasValue)
                {
                    TempData["Error"] = "تاریخ شروع نامعتبر است. فرمت صحیح: 1404/01/15";
                    return RedirectToAction(nameof(Index));
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                gregorianTo = ConvertPersianToGregorian(toDate);
                if (!gregorianTo.HasValue)
                {
                    TempData["Error"] = "تاریخ پایان نامعتبر است. فرمت صحیح: 1404/01/15";
                    return RedirectToAction(nameof(Index));
                }
            }

            var query = _context.Documents
                .AsNoTracking()
                .Include(d => d.Customer)
                .Include(d => d.Car)
                .Include(d => d.PowerOfAttorneyType)
                .AsQueryable();

            if (gregorianFrom.HasValue && gregorianTo.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }
            else if (gregorianFrom.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value);
            }
            else if (gregorianTo.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }

            if (!string.IsNullOrEmpty(searchCustomer))
            {
                query = query.Where(d => d.Customer != null && d.Customer.NationalCode.StartsWith(searchCustomer));
            }

            if (!string.IsNullOrEmpty(searchCar))
            {
                query = query.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(searchCar));
            }

            var result = await PaginatedList<Document>.CreateAsync(
                query.OrderByDescending(d => d.CreateAt), page, 20);

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.SearchCustomer = searchCustomer;
            ViewBag.SearchCar = searchCar;
            ViewBag.RecordCount = result.TotalCount;
            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportSalesReportExcel(string fromDate, string toDate, string searchCustomer, string searchCar)
        {
            DateTime? gregorianFrom = null;
            DateTime? gregorianTo = null;

            if (!string.IsNullOrEmpty(fromDate))
            {
                gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (!gregorianFrom.HasValue)
                {
                    TempData["Error"] = "تاریخ شروع نامعتبر است.";
                    return RedirectToAction(nameof(SalesReport));
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                gregorianTo = ConvertPersianToGregorian(toDate);
                if (!gregorianTo.HasValue)
                {
                    TempData["Error"] = "تاریخ پایان نامعتبر است.";
                    return RedirectToAction(nameof(SalesReport));
                }
            }

            var query = _context.Documents
                .AsNoTracking()
                .Include(d => d.Customer)
                .Include(d => d.Car)
                .Include(d => d.PowerOfAttorneyType)
                .AsQueryable();

            if (gregorianFrom.HasValue && gregorianTo.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }
            else if (gregorianFrom.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value >= gregorianFrom.Value);
            }
            else if (gregorianTo.HasValue)
            {
                query = query.Where(d => d.DocumentSigningDate.HasValue &&
                                         d.DocumentSigningDate.Value <= gregorianTo.Value);
            }

            if (!string.IsNullOrEmpty(searchCustomer))
            {
                query = query.Where(d => d.Customer != null && d.Customer.NationalCode.StartsWith(searchCustomer));
            }

            if (!string.IsNullOrEmpty(searchCar))
            {
                query = query.Where(d => d.CarChassisNumber != null && d.CarChassisNumber.StartsWith(searchCar));
            }

            var documents = await query
                .OrderByDescending(d => d.CreateAt)
                .Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows)
                .ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش مدارک");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش مدارک";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkBlue);

                worksheet.Cells["A2"].Value = $"از تاریخ: {(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}";
                worksheet.Cells["B2"].Value = $"تا تاریخ: {(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}";
                worksheet.Cells["A3"].Value = $"تعداد کل: {documents.Count} مورد";
                worksheet.Cells["A3"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "شماره شاسی", "نام خودرو", "پلاک", "کد ملی مشتری",
                                     "نام مشتری", "تاریخ تنظیم سند (شمسی)", "تاریخ تحویل سند (شمسی)", "تاریخ ارسال مدارک (شمسی)",
                                     "نوع وکالت", "مدت وکالت", "تحویل گیرنده", "توضیحات" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[5, i + 1].Value = headers[i];
                    worksheet.Cells[5, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[5, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[5, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[5, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.Navy);
                    worksheet.Cells[5, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    worksheet.Cells[5, i + 1].Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                }

                int row = 6;
                int index = 1;
                foreach (var doc in documents)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = doc.CarChassisNumber ?? "—";
                    worksheet.Cells[row, 3].Value = doc.Car?.Name ?? "—";
                    worksheet.Cells[row, 4].Value = doc.Car?.LicensePlate ?? "—";
                    worksheet.Cells[row, 5].Value = doc.Customer?.NationalCode ?? "—";
                    worksheet.Cells[row, 6].Value = doc.Customer != null ? $"{doc.Customer.FirstName} {doc.Customer.LastName}" : "—";
                    worksheet.Cells[row, 7].Value = ConvertToPersianDateTime(doc.DocumentSigningDate);
                    worksheet.Cells[row, 8].Value = ConvertToPersianDateTime(doc.DocumentDeliveryDate);
                    worksheet.Cells[row, 9].Value = ConvertToPersianDateTime(doc.DocumentsSendDate);
                    worksheet.Cells[row, 10].Value = doc.PowerOfAttorneyType?.Name ?? "—";
                    worksheet.Cells[row, 11].Value = doc.PowerOfAttorneyDuration ?? "—";
                    worksheet.Cells[row, 12].Value = doc.RecipientName ?? "—";
                    worksheet.Cells[row, 13].Value = doc.Description ?? "—";

                    for (int i = 1; i <= headers.Length; i++)
                    {
                        worksheet.Cells[row, i].Style.Border.Top.Style = ExcelBorderStyle.Thin;
                        worksheet.Cells[row, i].Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
                        worksheet.Cells[row, i].Style.Border.Left.Style = ExcelBorderStyle.Thin;
                        worksheet.Cells[row, i].Style.Border.Right.Style = ExcelBorderStyle.Thin;
                    }
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(6, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                var fileName = $"گزارش_مدارک_{(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}_تا_{(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        // ==================== گزارش خودروهای وارد شده ====================
        [HttpGet]
        public async Task<IActionResult> CarsReport(string fromDate, string toDate, string searchChassis, string searchName, int page = 1)
        {
            var query = _context.Cars
                .AsNoTracking()
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .Include(c => c.Customer)
                .AsQueryable();

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFromDate = ConvertPersianToGregorian(fromDate);
                if (gregorianFromDate.HasValue)
                {
                    query = query.Where(c => c.EntryDate.HasValue && c.EntryDate.Value.Date >= gregorianFromDate.Value.Date);
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianToDate = ConvertPersianToGregorian(toDate);
                if (gregorianToDate.HasValue)
                {
                    query = query.Where(c => c.EntryDate.HasValue && c.EntryDate.Value.Date <= gregorianToDate.Value.Date);
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
            {
                query = query.Where(c => c.ChassisNumber.StartsWith(searchChassis));
            }

            if (!string.IsNullOrEmpty(searchName))
            {
                query = query.Where(c => c.Name.StartsWith(searchName));
            }

            var result = await PaginatedList<Car>.CreateAsync(
                query.OrderByDescending(c => c.CreateAt), page, 20);

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.SearchChassis = searchChassis;
            ViewBag.SearchName = searchName;
            ViewBag.RecordCount = result.TotalCount;

            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportCarsReportExcel(string fromDate, string toDate, string searchChassis, string searchName)
        {
            var query = _context.Cars
                .AsNoTracking()
                .Include(c => c.Agent)
                .Include(c => c.CarPosition)
                .AsQueryable();

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFromDate = ConvertPersianToGregorian(fromDate);
                if (gregorianFromDate.HasValue)
                {
                    query = query.Where(c => c.EntryDate.HasValue && c.EntryDate.Value.Date >= gregorianFromDate.Value.Date);
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianToDate = ConvertPersianToGregorian(toDate);
                if (gregorianToDate.HasValue)
                {
                    query = query.Where(c => c.EntryDate.HasValue && c.EntryDate.Value.Date <= gregorianToDate.Value.Date);
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
            {
                query = query.Where(c => c.ChassisNumber.StartsWith(searchChassis));
            }

            if (!string.IsNullOrEmpty(searchName))
            {
                query = query.Where(c => c.Name.StartsWith(searchName));
            }

            var cars = await query.OrderByDescending(c => c.CreateAt).Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows).ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش خودروها");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش خودروهای وارد شده";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkGreen);

                worksheet.Cells["A2"].Value = $"از تاریخ: {(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}";
                worksheet.Cells["B2"].Value = $"تا تاریخ: {(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}";
                worksheet.Cells["A3"].Value = $"تعداد کل: {cars.Count} مورد";
                worksheet.Cells["A3"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "شماره شاسی", "نام خودرو", "پلاک", "مدل", "رنگ",
                                     "تاریخ ورود (شمسی)", "کارگزار", "موقعیت", "تاریخ آخرین تغییر وضعیت (شمسی)" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[5, i + 1].Value = headers[i];
                    worksheet.Cells[5, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[5, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[5, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[5, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.DarkGreen);
                    worksheet.Cells[5, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 6;
                int index = 1;
                foreach (var car in cars)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = car.ChassisNumber ?? "—";
                    worksheet.Cells[row, 3].Value = car.Name ?? "—";
                    worksheet.Cells[row, 4].Value = car.LicensePlate ?? "—";
                    worksheet.Cells[row, 5].Value = car.Model ?? "—";
                    worksheet.Cells[row, 6].Value = car.Color ?? "—";
                    worksheet.Cells[row, 7].Value = car.EntryDate.HasValue ? ConvertToPersianDate(car.EntryDate.Value) : "—";
                    worksheet.Cells[row, 8].Value = car.Agent?.Name ?? "—";
                    worksheet.Cells[row, 9].Value = car.CarPosition?.Name ?? "—";
                    worksheet.Cells[row, 10].Value = car.UpdateAt.HasValue ? ConvertToPersianDate(car.UpdateAt.Value) : "—";
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(6, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                var fileName = $"گزارش_خودروها_{(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}_تا_{(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        // ==================== گزارش مشتریان ====================
        [HttpGet]
        public async Task<IActionResult> CustomersReport(string searchNationalCode, string searchName, int page = 1)
        {
            var query = _context.Customers
                .AsNoTracking()
                .Include(c => c.Car)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchNationalCode))
                query = query.Where(c => c.NationalCode.StartsWith(searchNationalCode));

            if (!string.IsNullOrEmpty(searchName))
                query = query.Where(c => c.FirstName.StartsWith(searchName) || c.LastName.StartsWith(searchName));

            var result = await PaginatedList<Customer>.CreateAsync(
                query.OrderByDescending(c => c.CreateAt), page, 20);

            ViewBag.SearchNationalCode = searchNationalCode;
            ViewBag.SearchName = searchName;
            ViewBag.RecordCount = result.TotalCount;
            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportCustomersReportExcel(string searchNationalCode, string searchName)
        {
            var query = _context.Customers
                .AsNoTracking()
                .Include(c => c.Car)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchNationalCode))
                query = query.Where(c => c.NationalCode.StartsWith(searchNationalCode));

            if (!string.IsNullOrEmpty(searchName))
                query = query.Where(c => c.FirstName.StartsWith(searchName) || c.LastName.StartsWith(searchName));

            var customers = await query.OrderByDescending(c => c.CreateAt).Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows).ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش مشتریان");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش مشتریان";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkCyan);

                worksheet.Cells["A2"].Value = $"تعداد کل: {customers.Count} مورد";
                worksheet.Cells["A2"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "کد ملی", "نام", "نام خانوادگی", "شماره همراه",
                                     "تلفن ثابت", "شماره شاسی خودرو", "نام خودرو", "تاریخ خرید (شمسی)" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[4, i + 1].Value = headers[i];
                    worksheet.Cells[4, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[4, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[4, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[4, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.DarkCyan);
                    worksheet.Cells[4, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 5;
                int index = 1;
                foreach (var customer in customers)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = customer.NationalCode ?? "—";
                    worksheet.Cells[row, 3].Value = customer.FirstName ?? "—";
                    worksheet.Cells[row, 4].Value = customer.LastName ?? "—";
                    worksheet.Cells[row, 5].Value = customer.PhoneNumber ?? "—";
                    worksheet.Cells[row, 6].Value = customer.LandlinePhone ?? "—";
                    worksheet.Cells[row, 7].Value = customer.Car?.ChassisNumber ?? "—";
                    worksheet.Cells[row, 8].Value = customer.Car != null ? $"{customer.Car.Name} ({customer.Car.LicensePlate})" : "بدون خودرو";
                    worksheet.Cells[row, 9].Value = customer.BuyAt.HasValue ? ConvertToPersianDate(customer.BuyAt.Value) : "—";
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(5, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "گزارش_مشتریان.xlsx");
            }
        }

        // ==================== گزارش خودروهای فروخته شده ====================
        [HttpGet]
        public async Task<IActionResult> SoldCarsReport(string fromDate, string toDate, string searchChassis, string searchName, int page = 1)
        {
            var query = _context.Cars
                .AsNoTracking()
                .Include(c => c.Agent)
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Customer)
                .Where(c => c.CarPositionId == 2 || c.SoldAt != null);

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (gregorianFrom.HasValue)
                {
                    var from = gregorianFrom.Value.Date;
                    query = query.Where(c =>
                        (c.SoldAt.HasValue && c.SoldAt.Value >= from) ||
                        (!c.SoldAt.HasValue && c.UpdateAt.HasValue && c.UpdateAt.Value >= from) ||
                        (!c.SoldAt.HasValue && !c.UpdateAt.HasValue && c.EntryDate.HasValue && c.EntryDate.Value >= from));
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianTo = ConvertPersianToGregorian(toDate);
                if (gregorianTo.HasValue)
                {
                    var toExclusive = gregorianTo.Value.Date.AddDays(1);
                    query = query.Where(c =>
                        (c.SoldAt.HasValue && c.SoldAt.Value < toExclusive) ||
                        (!c.SoldAt.HasValue && c.UpdateAt.HasValue && c.UpdateAt.Value < toExclusive) ||
                        (!c.SoldAt.HasValue && !c.UpdateAt.HasValue && c.EntryDate.HasValue && c.EntryDate.Value < toExclusive));
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
                query = query.Where(c => c.ChassisNumber.StartsWith(searchChassis));

            if (!string.IsNullOrEmpty(searchName))
                query = query.Where(c => c.Name.StartsWith(searchName));

            var result = await PaginatedList<Car>.CreateAsync(
                query.OrderByDescending(c => c.SoldAt ?? c.UpdateAt ?? c.CreateAt), page, 20);

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;
            ViewBag.SearchChassis = searchChassis;
            ViewBag.SearchName = searchName;
            ViewBag.RecordCount = result.TotalCount;

            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> ExportSoldCarsReportExcel(string fromDate, string toDate, string searchChassis, string searchName)
        {
            var query = _context.Cars
                .AsNoTracking()
                .Include(c => c.Agent)
                .Include(c => c.Customer)
                .Include(c => c.CustomerCars)
                    .ThenInclude(cc => cc.Customer)
                .Where(c => c.CarPositionId == 2 || c.SoldAt != null);

            if (!string.IsNullOrEmpty(fromDate))
            {
                DateTime? gregorianFrom = ConvertPersianToGregorian(fromDate);
                if (gregorianFrom.HasValue)
                {
                    var from = gregorianFrom.Value.Date;
                    query = query.Where(c =>
                        (c.SoldAt.HasValue && c.SoldAt.Value >= from) ||
                        (!c.SoldAt.HasValue && c.UpdateAt.HasValue && c.UpdateAt.Value >= from) ||
                        (!c.SoldAt.HasValue && !c.UpdateAt.HasValue && c.EntryDate.HasValue && c.EntryDate.Value >= from));
                }
            }

            if (!string.IsNullOrEmpty(toDate))
            {
                DateTime? gregorianTo = ConvertPersianToGregorian(toDate);
                if (gregorianTo.HasValue)
                {
                    var toExclusive = gregorianTo.Value.Date.AddDays(1);
                    query = query.Where(c =>
                        (c.SoldAt.HasValue && c.SoldAt.Value < toExclusive) ||
                        (!c.SoldAt.HasValue && c.UpdateAt.HasValue && c.UpdateAt.Value < toExclusive) ||
                        (!c.SoldAt.HasValue && !c.UpdateAt.HasValue && c.EntryDate.HasValue && c.EntryDate.Value < toExclusive));
                }
            }

            if (!string.IsNullOrEmpty(searchChassis))
                query = query.Where(c => c.ChassisNumber.StartsWith(searchChassis));

            if (!string.IsNullOrEmpty(searchName))
                query = query.Where(c => c.Name.StartsWith(searchName));

            var cars = await query.OrderByDescending(c => c.SoldAt ?? c.UpdateAt ?? c.CreateAt).Take(CarShowroom.Helpers.PerformanceDefaults.ExcelExportMaxRows).ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("گزارش فروش");
                worksheet.View.RightToLeft = true;

                worksheet.Cells["A1"].Value = "گزارش خودروهای فروخته شده";
                worksheet.Cells["A1"].Style.Font.Size = 16;
                worksheet.Cells["A1"].Style.Font.Bold = true;
                worksheet.Cells["A1"].Style.Font.Color.SetColor(System.Drawing.Color.DarkOrange);

                worksheet.Cells["A2"].Value = $"از تاریخ: {(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}";
                worksheet.Cells["B2"].Value = $"تا تاریخ: {(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}";
                worksheet.Cells["A3"].Value = $"تعداد کل: {cars.Count} مورد";
                worksheet.Cells["A3"].Style.Font.Bold = true;

                string[] headers = { "ردیف", "شماره شاسی", "نام خودرو", "پلاک", "مدل", "رنگ",
                                     "تاریخ ورود (شمسی)", "کارگزار", "مشتری", "تاریخ آخرین تغییر وضعیت (شمسی)" };

                for (int i = 0; i < headers.Length; i++)
                {
                    worksheet.Cells[5, i + 1].Value = headers[i];
                    worksheet.Cells[5, i + 1].Style.Font.Bold = true;
                    worksheet.Cells[5, i + 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
                    worksheet.Cells[5, i + 1].Style.Fill.PatternType = ExcelFillStyle.Solid;
                    worksheet.Cells[5, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.DarkOrange);
                    worksheet.Cells[5, i + 1].Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 6;
                int index = 1;
                foreach (var car in cars)
                {
                    worksheet.Cells[row, 1].Value = index++;
                    worksheet.Cells[row, 2].Value = car.ChassisNumber ?? "—";
                    worksheet.Cells[row, 3].Value = car.Name ?? "—";
                    worksheet.Cells[row, 4].Value = car.LicensePlate ?? "—";
                    worksheet.Cells[row, 5].Value = car.Model ?? "—";
                    worksheet.Cells[row, 6].Value = car.Color ?? "—";
                    worksheet.Cells[row, 7].Value = car.EntryDate.HasValue ? ConvertToPersianDate(car.EntryDate.Value) : "—";
                    worksheet.Cells[row, 8].Value = car.Agent?.Name ?? "—";
                    worksheet.Cells[row, 9].Value = car.Customer != null ? $"{car.Customer.FirstName} {car.Customer.LastName}" : "—";
                    worksheet.Cells[row, 10].Value = car.UpdateAt.HasValue ? ConvertToPersianDate(car.UpdateAt.Value) : "—";
                    row++;
                }

                worksheet.Cells.AutoFitColumns();
                worksheet.View.FreezePanes(6, 1);

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                var fileName = $"گزارش_فروش_{(string.IsNullOrEmpty(fromDate) ? "همه" : fromDate)}_تا_{(string.IsNullOrEmpty(toDate) ? "همه" : toDate)}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        // ==================== متدهای کمکی برای تبدیل تاریخ ====================

        private DateTime? ConvertPersianToGregorian(string persianDate)
        {
            if (string.IsNullOrEmpty(persianDate)) return null;
            try
            {
                var parts = persianDate.Split('/');
                if (parts.Length == 3)
                {
                    int year = int.Parse(parts[0]);
                    int month = int.Parse(parts[1]);
                    int day = int.Parse(parts[2]);
                    var pc = new System.Globalization.PersianCalendar();
                    return pc.ToDateTime(year, month, day, 0, 0, 0, 0);
                }
            }
            catch
            {
                // Ignore parsing errors
            }
            return null;
        }

        private string ConvertToPersianDate(DateTime? gregorianDate)
        {
            if (!gregorianDate.HasValue || gregorianDate.Value == DateTime.MinValue || gregorianDate.Value == DateTime.MaxValue)
                return "—";
            var pc = new System.Globalization.PersianCalendar();
            var dt = gregorianDate.Value;
            var year = pc.GetYear(dt);
            var month = pc.GetMonth(dt);
            var day = pc.GetDayOfMonth(dt);
            return $"{year}/{month:D2}/{day:D2}";
        }

        private string ConvertToPersianDateTime(DateTime? gregorianDateTime)
        {
            if (!gregorianDateTime.HasValue || gregorianDateTime.Value == DateTime.MinValue || gregorianDateTime.Value == DateTime.MaxValue)
                return "—";
            var dt = gregorianDateTime.Value;
            var pc = new System.Globalization.PersianCalendar();
            var year = pc.GetYear(dt);
            var month = pc.GetMonth(dt);
            var day = pc.GetDayOfMonth(dt);
            var hour = dt.Hour;
            var minute = dt.Minute;
            var second = dt.Second;
            return $"{year}/{month:D2}/{day:D2} {hour:D2}:{minute:D2}:{second:D2}";
        }
    }
}