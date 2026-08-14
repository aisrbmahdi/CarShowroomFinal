using System;
using System.Globalization;

namespace CarShowroom.Helpers
{
    /// <summary>Jalali (Persian) ↔ Gregorian helpers for form fields and lists.</summary>
    public static class PersianDateHelper
    {
        private static readonly PersianCalendar pc = new PersianCalendar();

        public static DateTime ConvertToGregorian(string persianDateTime)
        {
            try
            {
                // Trim any extra spaces
                persianDateTime = persianDateTime.Trim();

                var parts = persianDateTime.Split(' ');
                var dateParts = parts[0].Split('/');

                int year = int.Parse(dateParts[0]);
                int month = int.Parse(dateParts[1]);
                int day = int.Parse(dateParts[2]);

                int hour = 0, minute = 0, second = 0;

                // Check if time part exists
                if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                {
                    var timeParts = parts[1].Split(':');
                    hour = int.Parse(timeParts[0]);
                    minute = int.Parse(timeParts[1]);
                    second = timeParts.Length > 2 ? int.Parse(timeParts[2]) : 0;
                }

                // Convert Persian to Gregorian
                DateTime gregorianDate = pc.ToDateTime(year, month, day, hour, minute, second, 0);

                return gregorianDate;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error converting date: {ex.Message}");
                return DateTime.Now;
            }
        }

        public static string ConvertToPersian(DateTime gregorianDate)
        {
            if (gregorianDate == DateTime.MinValue)
                return "";

            var year = pc.GetYear(gregorianDate);
            var month = pc.GetMonth(gregorianDate);
            var day = pc.GetDayOfMonth(gregorianDate);
            var hour = gregorianDate.Hour;
            var minute = gregorianDate.Minute;
            var second = gregorianDate.Second;

            return $"{year}/{month:D2}/{day:D2} {hour:D2}:{minute:D2}:{second:D2}";
        }

        /// <summary>Shamsi date+time without seconds, e.g. 1405/05/17 10:53</summary>
        public static string ConvertToPersianDateTime(DateTime? gregorianDate)
        {
            if (!gregorianDate.HasValue || gregorianDate.Value == DateTime.MinValue)
                return "";

            var d = gregorianDate.Value.Kind == DateTimeKind.Utc
                ? gregorianDate.Value.ToLocalTime()
                : gregorianDate.Value;

            var year = pc.GetYear(d);
            var month = pc.GetMonth(d);
            var day = pc.GetDayOfMonth(d);
            return $"{year}/{month:D2}/{day:D2} {d.Hour:D2}:{d.Minute:D2}";
        }

        public static string ConvertToPersianDateOnly(DateTime gregorianDate)
        {
            if (gregorianDate == DateTime.MinValue)
                return "";

            var year = pc.GetYear(gregorianDate);
            var month = pc.GetMonth(gregorianDate);
            var day = pc.GetDayOfMonth(gregorianDate);

            return $"{year}/{month:D2}/{day:D2}";
        }

        public static bool IsValidPersianDateTime(string persianDateTime)
        {
            try
            {
                if (string.IsNullOrEmpty(persianDateTime)) return false;

                persianDateTime = persianDateTime.Trim();
                var parts = persianDateTime.Split(' ');

                if (parts.Length < 1 || parts.Length > 2) return false;

                // Validate date part
                var dateParts = parts[0].Split('/');
                if (dateParts.Length != 3) return false;

                int year = int.Parse(dateParts[0]);
                int month = int.Parse(dateParts[1]);
                int day = int.Parse(dateParts[2]);

                // Basic range validation
                if (year < 1300 || year > 1500) return false;
                if (month < 1 || month > 12) return false;
                if (day < 1 || day > 31) return false;

                // Persian month length validation
                if (month <= 6 && day > 31) return false;
                if (month > 6 && month <= 11 && day > 30) return false;
                if (month == 12 && day > 30) return false;

                // Validate time part if exists
                if (parts.Length == 2 && !string.IsNullOrEmpty(parts[1]))
                {
                    var timeParts = parts[1].Split(':');
                    if (timeParts.Length < 2 || timeParts.Length > 3) return false;

                    int hour = int.Parse(timeParts[0]);
                    int minute = int.Parse(timeParts[1]);

                    if (hour < 0 || hour > 23) return false;
                    if (minute < 0 || minute > 59) return false;

                    if (timeParts.Length == 3)
                    {
                        int second = int.Parse(timeParts[2]);
                        if (second < 0 || second > 59) return false;
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}