using System.Globalization;
using System.Text;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Opaque cursors for keyset (seek) pagination — avoids slow OFFSET on deep pages.
    /// </summary>
    public static class PageCursor
    {
        private const char Sep = '\u001f';

        public static string Encode(DateTime? sortDate, string key)
        {
            var ticks = (sortDate ?? DateTime.MinValue).Ticks.ToString(CultureInfo.InvariantCulture);
            return ToBase64(ticks + Sep + (key ?? string.Empty));
        }

        public static string Encode(long sortValue, string key)
            => ToBase64(sortValue.ToString(CultureInfo.InvariantCulture) + Sep + (key ?? string.Empty));

        public static string EncodeKey(string key)
            => ToBase64(key ?? string.Empty);

        public static bool TryDecodeDateKey(string? cursor, out DateTime sortDate, out string key)
        {
            sortDate = DateTime.MinValue;
            key = string.Empty;
            var parts = DecodeParts(cursor);
            if (parts == null || parts.Length < 2) return false;
            if (!long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ticks))
                return false;
            sortDate = new DateTime(ticks, DateTimeKind.Unspecified);
            key = parts[1];
            return true;
        }

        public static bool TryDecodeLongKey(string? cursor, out long sortValue, out string key)
        {
            sortValue = 0;
            key = string.Empty;
            var parts = DecodeParts(cursor);
            if (parts == null || parts.Length < 2) return false;
            if (!long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out sortValue))
                return false;
            key = parts[1];
            return true;
        }

        public static bool TryDecodeKey(string? cursor, out string key)
        {
            key = string.Empty;
            var parts = DecodeParts(cursor);
            if (parts == null || parts.Length < 1) return false;
            key = parts[0];
            return key.Length > 0;
        }

        private static string[]? DecodeParts(string? cursor)
        {
            if (string.IsNullOrWhiteSpace(cursor)) return null;
            try
            {
                var raw = Encoding.UTF8.GetString(Convert.FromBase64String(cursor.Trim()));
                return raw.Split(Sep);
            }
            catch
            {
                return null;
            }
        }

        private static string ToBase64(string value)
            => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
    }
}
