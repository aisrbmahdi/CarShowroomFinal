using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace CarShowroom.Controllers
{
    /// <summary>Staff entertainment: news, radio/TV, games, language, scores.</summary>
    /// <summary>Staff entertainment: news, radio/TV, games, language, scores.</summary>
    [Authorize]
    public class EntertainmentController : Controller
    {
        private const string NewsCacheKey = "entertainment:news-economy-v2";
        private static readonly TimeSpan NewsCacheDuration = TimeSpan.FromMinutes(30);

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly ILogger<EntertainmentController> _logger;
        private readonly IEntertainmentHubService _hub;

        public EntertainmentController(
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache,
            ILogger<EntertainmentController> logger,
            IEntertainmentHubService hub)
        {
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _logger = logger;
            _hub = hub;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var vm = await _hub.BuildHubAsync(UserId(), DisplayName());
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> News()
        {
            var items = await GetNewsAsync();
            return View(items);
        }

        [HttpGet]
        public IActionResult Radio() => View(IranMediaCatalog.GetRadioPage());

        [HttpGet]
        public IActionResult Tv() => View(IranMediaCatalog.GetTvPage());

        [HttpGet]
        public IActionResult Games() => View();

        [HttpGet]
        public new IActionResult Challenge() => View();

        [HttpGet]
        public IActionResult Guess() => View();

        [HttpGet]
        public IActionResult Quiz() => View();

        [HttpGet]
        public IActionResult Memory() => View();

        [HttpGet]
        public IActionResult Typing() => View();

        [HttpGet]
        public IActionResult Scramble() => View();

        [HttpGet]
        public IActionResult Language() => View(EntertainmentLanguageCatalog.BuildHub());

        [HttpGet]
        public IActionResult LanguageLesson(string lang = "en", int i = 0)
        {
            var pack = EntertainmentLanguageCatalog.GetLesson(lang, i);
            if (pack == null) return RedirectToAction(nameof(Language));
            return View(pack);
        }

        [HttpGet]
        public IActionResult Calculator() => View();

        [HttpGet]
        public async Task<IActionResult> Leaderboard()
        {
            var rows = await _hub.GetLeaderboardAsync(UserId(), 50);
            return View(rows);
        }

        [HttpGet]
        public IActionResult Culture() => View(EntertainmentCultureRotation.BuildCulturePage());

        [HttpGet]
        public IActionResult Play() => View();

        [HttpGet]
        public IActionResult Media() => View();

        [HttpGet]
        public IActionResult Stories() => View(new EntertainmentStoriesViewModel
        {
            WeekLabel = $"هفته {EntertainmentCultureRotation.WeekOfYearDisplay()} — داستان‌های این هفته",
            Stories = EntertainmentCultureRotation.GetWeeklyStories(5)
        });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitScore([FromForm] string game, [FromForm] int points)
        {
            if (string.IsNullOrWhiteSpace(game)) return BadRequest();
            var earned = await _hub.AddPointsAsync(UserId(), DisplayName(), game.Trim(), points);
            return Json(new { ok = true, earned, total = await GetUserPointsAsync() });
        }

        private async Task<int> GetUserPointsAsync()
        {
            return await _hub.GetTotalPointsAsync(UserId());
        }

        private string UserId() => User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.Identity?.Name ?? "unknown";

        private string DisplayName() => User.Identity?.Name ?? "کاربر";

        /// <summary>پروکسی پلی‌لیست HLS — دور زدن CORS و mixed content (http روی https)</summary>
        [HttpGet]
        public async Task<IActionResult> Manifest(string slug, bool radio = false)
        {
            if (string.IsNullOrWhiteSpace(slug)) return BadRequest();

            var urls = IranMediaCatalog.BuildStreamUrls(slug, radio);
            foreach (var sourceUrl in urls)
            {
                try
                {
                    var client = CreateStreamClient(sourceUrl);
                    var text = await client.GetStringAsync(sourceUrl);
                    if (!text.Contains("#EXT", StringComparison.Ordinal))
                        continue;

                    var rewritten = RewriteManifest(text, sourceUrl);
                    Response.Headers["Cache-Control"] = "no-cache";
                    return Content(rewritten, "application/vnd.apple.mpegurl", Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Manifest failed {Url}", sourceUrl);
                }
            }

            return StatusCode(502, "هیچ منبع پخش در دسترس نبود");
        }

        [HttpGet]
        public async Task<IActionResult> StreamPart(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return BadRequest();
            try
            {
                var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(token));
                return await ProxyStreamPartAsync(decoded);
            }
            catch
            {
                return BadRequest();
            }
        }

        [HttpGet]
        public async Task<IActionResult> HlsPart(string u)
        {
            if (string.IsNullOrWhiteSpace(u)) return BadRequest();
            return await ProxyStreamPartAsync(Uri.UnescapeDataString(u));
        }

        private async Task<IActionResult> ProxyStreamPartAsync(string decoded)
        {
            if (!decoded.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !decoded.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return BadRequest();

            try
            {
                var client = CreateStreamClient(decoded);
                if (decoded.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                {
                    var text = await client.GetStringAsync(decoded);
                    var rewritten = RewriteManifest(text, decoded);
                    Response.Headers["Cache-Control"] = "no-cache";
                    return Content(rewritten, "application/vnd.apple.mpegurl", Encoding.UTF8);
                }

                var bytes = await client.GetByteArrayAsync(decoded);
                var ct = GuessMediaType(decoded);
                Response.Headers["Cache-Control"] = "public, max-age=120";
                return File(bytes, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "HlsPart failed {Url}", decoded);
                return StatusCode(502);
            }
        }

        private HttpClient CreateStreamClient(string sourceUrl)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(25);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");

            var host = new Uri(sourceUrl).Host;
            if (host.Contains("iranseda", StringComparison.OrdinalIgnoreCase))
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation("Referer", "http://iranseda.ir/");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", "http://iranseda.ir");
            }
            else if (host.Contains("telewebion", StringComparison.OrdinalIgnoreCase))
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation("Referer", IranMediaCatalog.TelewebionWebBase + "/");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", IranMediaCatalog.TelewebionWebBase);
            }
            else if (host.Contains("irib", StringComparison.OrdinalIgnoreCase))
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation("Referer", "https://www.irib.ir/");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", "https://www.irib.ir");
            }

            return client;
        }

        private static string GuessMediaType(string url)
        {
            var lower = url.ToLowerInvariant();
            if (lower.Contains(".m4s")) return "video/iso.segment";
            if (lower.EndsWith(".aac")) return "audio/aac";
            if (lower.EndsWith(".mp4")) return "video/mp4";
            if (lower.EndsWith(".ts")) return "video/mp2t";
            return "application/octet-stream";
        }

        private string RewriteManifest(string content, string manifestUrl)
        {
            var baseUri = new Uri(manifestUrl);
            var sb = new StringBuilder();
            foreach (var rawLine in content.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');
                var trimmed = line.Trim();

                if (trimmed.Length == 0)
                {
                    sb.AppendLine(line);
                    continue;
                }

                if (trimmed.StartsWith('#'))
                {
                    var uriMatch = System.Text.RegularExpressions.Regex.Match(trimmed, @"URI=""([^""]+)""");
                    if (uriMatch.Success)
                    {
                        var inner = uriMatch.Groups[1].Value;
                        var absInner = ToAbsoluteUrl(inner, baseUri);
                        var proxyInner = ToProxyUrl(absInner);
                        sb.AppendLine(trimmed.Replace($"URI=\"{inner}\"", $"URI=\"{proxyInner}\""));
                    }
                    else
                    {
                        sb.AppendLine(line);
                    }
                    continue;
                }

                var absolute = ToAbsoluteUrl(trimmed, baseUri);
                sb.AppendLine(ToProxyUrl(absolute));
            }
            return sb.ToString();
        }

        private static string ToAbsoluteUrl(string value, Uri baseUri)
        {
            return Uri.TryCreate(value, UriKind.Absolute, out var direct)
                ? direct!.ToString()
                : new Uri(baseUri, value).ToString();
        }

        private string ToProxyUrl(string absolute)
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes(absolute));
            return $"{Request.Scheme}://{Request.Host}/Entertainment/StreamPart/{token}";
        }

        private async Task<List<EntertainmentNewsItem>> GetNewsAsync()
        {
            if (_cache.TryGetValue(NewsCacheKey, out List<EntertainmentNewsItem>? cached) && cached != null)
                return cached;

            var feeds = new (string Url, string Source)[]
            {
                ("https://www.ibena.ir/fa/rss/allnews", "ایبنا"),
                ("https://www.ibena.ir/fa/rss/home", "ایبنا — اقتصاد ایران"),
                ("https://www.tgju.org/rss", "طلا و ارز"),
            };

            var all = new List<EntertainmentNewsItem>();
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(12);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CarShowroom/1.0");

            foreach (var (url, source) in feeds)
            {
                try
                {
                    var xml = await client.GetStringAsync(url);
                    all.AddRange(ParseRss(xml, source));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not load RSS {Url}", url);
                }
            }

            if (all.Count == 0)
            {
                all.Add(new EntertainmentNewsItem
                {
                    Title = "اخبار اقتصادی در دسترس نیست",
                    Summary = "اتصال اینترنت یا سرویس خبری موقتاً در دسترس نیست. بعداً دوباره امتحان کنید.",
                    Source = "سیستم"
                });
            }

            var result = all
                .OrderByDescending(x => x.Published ?? DateTime.MinValue)
                .Take(25)
                .ToList();

            _cache.Set(NewsCacheKey, result, NewsCacheDuration);
            return result;
        }

        private static List<EntertainmentNewsItem> ParseRss(string xml, string source)
        {
            var doc = XDocument.Parse(xml);
            var items = doc.Descendants().Where(x => x.Name.LocalName == "item").Take(12);
            var list = new List<EntertainmentNewsItem>();

            foreach (var item in items)
            {
                var title = item.Elements().FirstOrDefault(x => x.Name.LocalName == "title")?.Value?.Trim();
                if (string.IsNullOrWhiteSpace(title)) continue;

                var link = item.Elements().FirstOrDefault(x => x.Name.LocalName == "link")?.Value?.Trim() ?? "#";
                var desc = item.Elements().FirstOrDefault(x => x.Name.LocalName == "description")?.Value?.Trim() ?? "";
                desc = System.Net.WebUtility.HtmlDecode(desc);
                if (desc.Length > 180) desc = desc[..180] + "…";

                DateTime? pub = null;
                var pubRaw = item.Elements().FirstOrDefault(x => x.Name.LocalName == "pubDate")?.Value;
                if (pubRaw != null && DateTime.TryParse(pubRaw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dt))
                    pub = dt;

                list.Add(new EntertainmentNewsItem
                {
                    Title = title,
                    Link = link,
                    Summary = desc,
                    Source = source,
                    Published = pub
                });
            }

            return list;
        }
    }

    public class EntertainmentNewsItem
    {
        public string Title { get; set; } = string.Empty;
        public string Link { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public DateTime? Published { get; set; }
    }
}
