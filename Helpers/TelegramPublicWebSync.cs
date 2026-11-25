using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
    /// <summary>
    /// Sync public Telegram channels via https://t.me/s/{username} (no API ID / login).
    /// Private channels are not supported on this path.
    /// </summary>
    public class TelegramPublicWebSync
    {
        private readonly TelegramHttpOptions _proxyOptions;
        private readonly ILogger<TelegramPublicWebSync> _logger;

        private static readonly Regex TextRx = new(
            @"tgme_widget_message_text[^""]*""[^>]*>(?<text>[\s\S]*?)</div>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex DateRx = new(
            @"<time[^>]*datetime=""(?<dt>[^""]+)""",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex BeforeRx = new(
            @"\?before=(?<id>\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex TitleRx = new(
            @"tgme_channel_info_header_title[^>]*><span[^>]*>(?<t>[^<]+)</span>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex TagRx = new("<[^>]+>", RegexOptions.Compiled);

        public TelegramPublicWebSync(TelegramHttpOptions proxyOptions, ILogger<TelegramPublicWebSync> logger)
        {
            _proxyOptions = proxyOptions;
            _logger = logger;
        }

        public static string NormalizeUsername(string raw)
        {
            raw = (raw ?? string.Empty).Trim();
            raw = raw.Replace("https://t.me/", "", StringComparison.OrdinalIgnoreCase)
                     .Replace("http://t.me/", "", StringComparison.OrdinalIgnoreCase)
                     .Replace("https://telegram.me/", "", StringComparison.OrdinalIgnoreCase)
                     .Trim('/');
            if (raw.StartsWith("@")) raw = raw[1..];
            var slash = raw.IndexOf('/');
            if (slash >= 0) raw = raw[..slash];
            return raw.Trim();
        }

        public static long UsernameToChannelKey(string username)
        {
            // Stable negative id space so it won't collide with real Telegram channel ids
            unchecked
            {
                long hash = 17;
                foreach (var c in username.ToLowerInvariant())
                    hash = hash * 31 + c;
                if (hash > 0) hash = -hash;
                if (hash == 0) hash = -1;
                return hash;
            }
        }

        public async Task<(bool Ok, string Message, string? Title)> ProbeChannelAsync(string username, CancellationToken ct = default)
        {
            username = NormalizeUsername(username);
            if (string.IsNullOrWhiteSpace(username) || !Regex.IsMatch(username, @"^[A-Za-z][A-Za-z0-9_]{3,31}$"))
                return (false, "نام کاربری کانال نامعتبر است (مثال: Gallerykhodro_HaBiBi).", null);

            try
            {
                var html = await FetchAsync(username, null, ct);
                if (html.Contains("tgme_page_error", StringComparison.OrdinalIgnoreCase) ||
                    html.Contains("If you have <strong>Telegram</strong>", StringComparison.OrdinalIgnoreCase) && !html.Contains("tgme_widget_message"))
                    return (false, "کانال پیدا نشد یا خصوصی است. فقط کانال‌های عمومی پشتیبانی می‌شوند.", null);

                var title = TitleRx.Match(html).Groups["t"].Success
                    ? WebUtility.HtmlDecode(TitleRx.Match(html).Groups["t"].Value).Trim()
                    : username;

                return (true, "کانال عمومی پیدا شد.", title);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Probe public channel failed: {User}", username);
                return (false, FormatNetworkError(ex), null);
            }
        }

        /// <summary>Diagnose whether this process can reach t.me (Chrome VPN extensions do not count).</summary>
        public async Task<(bool Ok, string Message)> TestConnectivityAsync(CancellationToken ct = default)
        {
            const string url = "https://t.me/s/telegram";
            var attempts = new List<(string Label, string? Proxy)>();

            var configured = _proxyOptions.ProxyUrl;
            if (!string.IsNullOrWhiteSpace(configured))
                attempts.Add(("پروکسی ذخیره‌شده", configured));

            var winProxy = TryReadWindowsInternetProxy();
            if (!string.IsNullOrWhiteSpace(winProxy) &&
                !string.Equals(winProxy, configured, StringComparison.OrdinalIgnoreCase))
                attempts.Add(("پروکسی ویندوز", winProxy));

            attempts.Add(("اتصال مستقیم", null));
            foreach (var p in TelegramHttpOptions.CommonLocalProxies)
            {
                if (!string.Equals(p, configured, StringComparison.OrdinalIgnoreCase))
                    attempts.Add(("پورت محلی " + p, p));
            }

            var errors = new List<string>();
            foreach (var (label, proxy) in attempts)
            {
                try
                {
                    var html = await FetchWithProxyAsync(url, proxy, ct);
                    if (html.Contains("tgme_widget_message", StringComparison.OrdinalIgnoreCase) ||
                        html.Contains("tgme_channel_info", StringComparison.OrdinalIgnoreCase) ||
                        html.Length > 500)
                    {
                        if (!string.IsNullOrWhiteSpace(proxy) &&
                            !string.Equals(proxy, _proxyOptions.ProxyUrl, StringComparison.OrdinalIgnoreCase))
                        {
                            _proxyOptions.SetProxy(proxy);
                        }

                        return (true,
                            $"اتصال به تلگرام برقرار شد از طریق «{label}»" +
                            (proxy != null ? $" ({proxy})" : "") +
                            ". حالا می‌توانید کانال عمومی را اضافه کنید. ورود به اکانت لازم نیست.");
                    }

                    errors.Add($"{label}: پاسخ نامعتبر");
                }
                catch (Exception ex)
                {
                    var shortMsg = ex.GetBaseException().Message;
                    if (shortMsg.Length > 80) shortMsg = shortMsg[..80] + "…";
                    errors.Add($"{label}: {shortMsg}");
                }
            }

            return (false,
                "نرم‌افزار به t.me دسترسی ندارد (کروم جدا است). " +
                "افزونه VPN کروم روی این برنامه اثر ندارد. " +
                "VPN سیستم‌عامل را روشن کنید یا پورت Clash/V2Ray را وارد کنید (مثلاً http://127.0.0.1:7890). " +
                "جزئیات: " + string.Join(" | ", errors.Take(3)));
        }

        /// <summary>Read IE / Windows "Internet Options" proxy (often what Chrome uses for system proxy).</summary>
        public static string? TryReadWindowsInternetProxy()
        {
            if (!OperatingSystem.IsWindows())
                return null;

            return ReadWindowsInternetProxyCore();
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows")]
        private static string? ReadWindowsInternetProxyCore()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
                if (key == null) return null;
                var enabled = Convert.ToInt32(key.GetValue("ProxyEnable", 0));
                if (enabled != 1) return null;
                var server = key.GetValue("ProxyServer") as string;
                if (string.IsNullOrWhiteSpace(server)) return null;

                // Formats: "127.0.0.1:7890" or "http=127.0.0.1:7890;https=..."
                if (server.Contains('='))
                {
                    foreach (var part in server.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var kv = part.Split('=', 2);
                        if (kv.Length == 2 &&
                            (kv[0].Equals("https", StringComparison.OrdinalIgnoreCase) ||
                             kv[0].Equals("http", StringComparison.OrdinalIgnoreCase)))
                        {
                            server = kv[1];
                            break;
                        }
                    }
                }

                if (server.Contains("://", StringComparison.Ordinal))
                    return server.Trim();
                return "http://" + server.Trim();
            }
            catch
            {
                return null;
            }
        }

        public static string FormatNetworkError(Exception ex)
        {
            var msg = ex.Message + (ex.InnerException != null ? " " + ex.InnerException.Message : "");
            if (msg.Contains("refused", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("actively refused", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("No connection", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("Name or service not known", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("Could not resolve", StringComparison.OrdinalIgnoreCase))
            {
                return "دسترسی به t.me از این برنامه مسدود است. " +
                       "باز شدن در Chrome کافی نیست (افزونه VPN فقط برای مرورگر است). " +
                       "VPN سیستم را روشن کنید یا پروکسی Clash/V2Ray را ذخیره کنید " +
                       "(مثال: http://127.0.0.1:7890). ورود به اکانت تلگرام برای کانال عمومی لازم نیست.";
            }

            return "خطا در دسترسی به کانال: " + ex.Message;
        }

        public async Task<int> SyncChannelAsync(
            ApplicationDbContext db,
            SocialTelegramChannel channel,
            int maxMessages = 200,
            int maxDays = 7,
            CancellationToken ct = default)
        {
            var username = NormalizeUsername(channel.Username ?? "");
            if (string.IsNullOrEmpty(username))
                return 0;

            var since = DateTime.UtcNow.AddDays(-maxDays);
            var saved = 0;
            string? before = null;
            var highestId = channel.LastSyncedMessageId ?? 0;

            for (var page = 0; page < 15 && saved < maxMessages; page++)
            {
                var html = await FetchAsync(username, before, ct);
                var posts = ParseMessages(html, username);
                if (posts.Count == 0)
                    break;

                var oldestOnPage = posts.Min(p => p.MessageId);
                var stop = false;

                foreach (var post in posts.OrderByDescending(p => p.MessageId))
                {
                    if (post.Date < since)
                    {
                        stop = true;
                        continue;
                    }

                    if (post.MessageId > highestId)
                        highestId = post.MessageId;

                    var exists = await db.SocialTelegramMessages.AnyAsync(m =>
                        m.ChannelId == channel.Id && m.TelegramMessageId == post.MessageId, ct);
                    if (exists)
                        continue;

                    var text = post.Text.Trim();
                    if (string.IsNullOrWhiteSpace(text))
                        continue;

                    db.SocialTelegramMessages.Add(new SocialTelegramMessage
                    {
                        ChannelId = channel.Id,
                        TelegramMessageId = post.MessageId,
                        Text = text.Length > 8000 ? text[..8000] : text,
                        ExtractedPhone = TelegramSocialService.ExtractPhonePublic(text),
                        ExtractedPrice = TelegramSocialService.ExtractPricePublic(text),
                        ExtractedModel = TelegramSocialService.ExtractModelPublic(text),
                        MessageDate = post.Date,
                        SyncedAt = DateTime.Now
                    });
                    saved++;
                    if (saved >= maxMessages)
                        break;
                }

                await db.SaveChangesAsync(ct);

                if (stop || posts.All(p => p.Date < since))
                    break;

                before = oldestOnPage.ToString(CultureInfo.InvariantCulture);
                if (!BeforeRx.IsMatch(html) && page > 0)
                    break;
            }

            channel.LastSyncedMessageId = highestId > 0 ? highestId : channel.LastSyncedMessageId;
            channel.LastSyncedAt = DateTime.Now;
            if (!string.IsNullOrWhiteSpace(channel.Username) && string.IsNullOrWhiteSpace(channel.Title))
                channel.Title = channel.Username;
            await db.SaveChangesAsync(ct);
            return saved;
        }

        private async Task<string> FetchAsync(string username, string? before, CancellationToken ct)
        {
            var url = before == null
                ? $"https://t.me/s/{username}"
                : $"https://t.me/s/{username}?before={before}";

            var configured = _proxyOptions.ProxyUrl;
            try
            {
                return await FetchWithProxyAsync(url, configured, ct);
            }
            catch (Exception ex) when (IsConnectivityFailure(ex) && string.IsNullOrWhiteSpace(configured))
            {
                var candidates = new List<string?>();
                var win = TryReadWindowsInternetProxy();
                if (!string.IsNullOrWhiteSpace(win))
                    candidates.Add(win);
                candidates.AddRange(TelegramHttpOptions.CommonLocalProxies);

                foreach (var proxy in candidates.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    try
                    {
                        var html = await FetchWithProxyAsync(url, proxy, ct);
                        _proxyOptions.SetProxy(proxy);
                        _logger.LogInformation("Auto-detected working Telegram proxy: {Proxy}", proxy);
                        return html;
                    }
                    catch
                    {
                        // try next
                    }
                }

                throw;
            }
        }

        private static bool IsConnectivityFailure(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException!)
            {
                if (e is HttpRequestException or TaskCanceledException or TimeoutException or SocketException)
                    return true;
                var m = e.Message ?? "";
                if (m.Contains("refused", StringComparison.OrdinalIgnoreCase) ||
                    m.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                    m.Contains("unreachable", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static async Task<string> FetchWithProxyAsync(string url, string? proxyUrl, CancellationToken ct)
        {
            using var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.All,
                UseProxy = true
            };

            if (!string.IsNullOrWhiteSpace(proxyUrl))
            {
                handler.Proxy = new WebProxy(proxyUrl.Trim());
                handler.UseProxy = true;
            }

            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(45) };
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
            req.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9,fa;q=0.8");
            req.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml");

            var res = await client.SendAsync(req, ct);
            res.EnsureSuccessStatusCode();
            return await res.Content.ReadAsStringAsync(ct);
        }

        private static List<(int MessageId, string Text, DateTime Date)> ParseMessages(string html, string username)
        {
            var list = new List<(int, string, DateTime)>();
            var matches = Regex.Matches(
                html,
                @"data-post=""([^""]+)""([\s\S]*?)(?=data-post=""|$)",
                RegexOptions.IgnoreCase);

            foreach (Match m in matches)
            {
                var dataPost = m.Groups[1].Value; // channel/123
                var body = m.Groups[2].Value;
                var idPart = dataPost.Contains('/') ? dataPost.Split('/').Last() : dataPost;
                if (!int.TryParse(idPart, out var msgId))
                    continue;

                var textMatch = TextRx.Match(body);
                if (!textMatch.Success)
                    continue;

                var rawHtml = textMatch.Groups["text"].Value;
                var text = WebUtility.HtmlDecode(TagRx.Replace(rawHtml.Replace("<br>", "\n").Replace("<br/>", "\n").Replace("<br />", "\n"), " ")).Trim();
                text = Regex.Replace(text, @"\s+\n", "\n");
                text = Regex.Replace(text, @"[ \t]{2,}", " ");
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                var date = DateTime.UtcNow;
                var dm = DateRx.Match(body);
                if (dm.Success && DateTime.TryParse(dm.Groups["dt"].Value, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
                    date = parsed;

                list.Add((msgId, text, date));
            }

            return list;
        }
    }
}
