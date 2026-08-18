using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>Builds the entertainment home page and records game points.</summary>
    public interface IEntertainmentHubService
    {
        Task<EntertainmentHubViewModel> BuildHubAsync(string userId, string displayName);
        Task<int> AddPointsAsync(string userId, string displayName, string gameType, int points);
        Task<int> GetTotalPointsAsync(string userId);
        Task<List<EntertainmentLeaderboardRow>> GetLeaderboardAsync(string? currentUserId, int take = 20);
    }

    public class EntertainmentHubService : IEntertainmentHubService
    {
        private const string EconCacheKey = "entertainment:econ-summary";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(20);

        private readonly ApplicationDbContext _db;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly ILogger<EntertainmentHubService> _logger;

        public EntertainmentHubService(
            ApplicationDbContext db,
            IHttpClientFactory httpClientFactory,
            IMemoryCache cache,
            ILogger<EntertainmentHubService> logger)
        {
            _db = db;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _logger = logger;
        }

        public async Task<EntertainmentHubViewModel> BuildHubAsync(string userId, string displayName)
        {
            var visitPoints = await RecordVisitAsync(userId, displayName);
            var stats = await _db.EntertainmentUserStats.AsNoTracking()
                .FirstOrDefaultAsync(s => s.UserId == userId);

            var leaderboard = await GetLeaderboardAsync(userId, 8);
            var rank = leaderboard.FirstOrDefault(x => x.IsCurrentUser)?.Rank;

            var (summary, alerts) = await GetEconomicFeedAsync();
            var radio = EntertainmentContentCatalog.RadioPicks[
                EntertainmentContentCatalog.DaySeed() % EntertainmentContentCatalog.RadioPicks.Count];

            var since = DateTime.UtcNow.Date;
            var pointsToday = await _db.EntertainmentScoreLogs.AsNoTracking()
                .Where(x => x.UserId == userId && x.CreatedAt >= since)
                .SumAsync(x => x.Points);

            var topCars = await GetTopSellingCarsAsync();

            return new EntertainmentHubViewModel
            {
                TotalPoints = stats?.TotalPoints ?? 0,
                LoginStreak = stats?.LoginStreak ?? 0,
                UserRank = rank,
                Badges = ParseBadges(stats?.BadgesJson),
                EconomicSummary = summary,
                Alerts = alerts,
                DailyTip = EntertainmentContentCatalog.PickDaily(EntertainmentContentCatalog.SellerTips, 1),
                DailyFortune = EntertainmentContentCatalog.PickDaily(EntertainmentContentCatalog.Fortunes, 2),
                RadioPick = radio.Name,
                RadioPickSlug = radio.Slug,
                UpcomingOccasion = EntertainmentContentCatalog.PickOccasion(),
                TopSellingCars = topCars,
                Leaderboard = leaderboard,
                DailyProverb = EntertainmentCultureRotation.PickWeekly(EntertainmentCultureLibrary.Proverbs, 0),
                PointsEarnedToday = pointsToday + visitPoints
            };
        }

        private static EntertainmentOccasionItem PickOccasion()
        {
            return EntertainmentContentCatalog.PickOccasion();
        }

        public async Task<int> AddPointsAsync(string userId, string displayName, string gameType, int points)
        {
            if (points <= 0) return 0;
            points = Math.Min(points, 500);

            var stats = await _db.EntertainmentUserStats.FirstOrDefaultAsync(s => s.UserId == userId);
            if (stats == null)
            {
                stats = new EntertainmentUserStats
                {
                    UserId = userId,
                    DisplayName = displayName,
                    TotalPoints = 0,
                    LoginStreak = 0,
                    BadgesJson = "[]",
                    UpdatedAt = DateTime.UtcNow
                };
                _db.EntertainmentUserStats.Add(stats);
            }

            stats.DisplayName = displayName;
            stats.TotalPoints += points;
            stats.UpdatedAt = DateTime.UtcNow;
            stats.BadgesJson = UpdateBadges(stats.BadgesJson, stats.TotalPoints);

            _db.EntertainmentScoreLogs.Add(new EntertainmentScoreLog
            {
                UserId = userId,
                DisplayName = displayName,
                GameType = gameType,
                Points = points,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return points;
        }

        public async Task<int> GetTotalPointsAsync(string userId)
        {
            return await _db.EntertainmentUserStats.AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => s.TotalPoints)
                .FirstOrDefaultAsync();
        }

        public async Task<List<EntertainmentLeaderboardRow>> GetLeaderboardAsync(string? currentUserId, int take = 20)
        {
            var rows = await _db.EntertainmentUserStats.AsNoTracking()
                .OrderByDescending(s => s.TotalPoints)
                .ThenBy(s => s.DisplayName)
                .Take(take)
                .ToListAsync();

            var result = new List<EntertainmentLeaderboardRow>();
            int rank = 0;
            int prevPoints = -1;
            foreach (var row in rows)
            {
                if (row.TotalPoints != prevPoints)
                {
                    rank = result.Count + 1;
                    prevPoints = row.TotalPoints;
                }
                result.Add(new EntertainmentLeaderboardRow
                {
                    Rank = rank,
                    DisplayName = row.DisplayName,
                    TotalPoints = row.TotalPoints,
                    IsCurrentUser = row.UserId == currentUserId
                });
            }
            return result;
        }

        private async Task<int> RecordVisitAsync(string userId, string displayName)
        {
            var today = DateTime.UtcNow.Date;
            var stats = await _db.EntertainmentUserStats.FirstOrDefaultAsync(s => s.UserId == userId);
            if (stats == null)
            {
                stats = new EntertainmentUserStats
                {
                    UserId = userId,
                    DisplayName = displayName,
                    TotalPoints = 5,
                    LoginStreak = 1,
                    LastVisitDate = today,
                    BadgesJson = "[]",
                    UpdatedAt = DateTime.UtcNow
                };
                stats.BadgesJson = UpdateBadges(stats.BadgesJson, stats.TotalPoints);
                _db.EntertainmentUserStats.Add(stats);
                _db.EntertainmentScoreLogs.Add(new EntertainmentScoreLog
                {
                    UserId = userId,
                    DisplayName = displayName,
                    GameType = "daily",
                    Points = 5,
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
                return 5;
            }

            if (stats.LastVisitDate?.Date == today)
                return 0;

            var streak = stats.LastVisitDate?.Date == today.AddDays(-1) ? stats.LoginStreak + 1 : 1;
            stats.LoginStreak = streak;
            stats.LastVisitDate = today;
            stats.DisplayName = displayName;
            stats.TotalPoints += 5;
            stats.UpdatedAt = DateTime.UtcNow;
            stats.BadgesJson = UpdateBadges(stats.BadgesJson, stats.TotalPoints);

            _db.EntertainmentScoreLogs.Add(new EntertainmentScoreLog
            {
                UserId = userId,
                DisplayName = displayName,
                GameType = "daily",
                Points = 5,
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            return 5;
        }

        private async Task<List<EntertainmentTopCarItem>> GetTopSellingCarsAsync()
        {
            var since = DateTime.UtcNow.AddDays(-30);
            return await _db.Cars.AsNoTracking()
                .Where(c => c.SoldAt != null && c.SoldAt >= since && c.Name != null)
                .GroupBy(c => c.Name!)
                .Select(g => new EntertainmentTopCarItem { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .Take(5)
                .ToListAsync();
        }

        private async Task<(List<string> summary, List<EntertainmentAlertItem> alerts)> GetEconomicFeedAsync()
        {
            if (_cache.TryGetValue(EconCacheKey, out (List<string>, List<EntertainmentAlertItem>) cached))
                return cached;

            var summary = new List<string>();
            var alerts = new List<EntertainmentAlertItem>();
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(12);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CarShowroom/1.0");

            try
            {
                var xml = await client.GetStringAsync("https://www.tgju.org/rss");
                var doc = XDocument.Parse(xml);
                var items = doc.Descendants().Where(x => x.Name.LocalName == "item").Take(15).ToList();
                foreach (var item in items)
                {
                    var title = item.Elements().FirstOrDefault(x => x.Name.LocalName == "title")?.Value?.Trim();
                    if (string.IsNullOrWhiteSpace(title)) continue;
                    if (summary.Count < 3) summary.Add(title);
                    if (IsAlertTitle(title))
                        alerts.Add(new EntertainmentAlertItem { Title = title, Source = "طلا و ارز" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "tgju rss failed");
            }

            if (summary.Count == 0)
            {
                summary.Add("خلاصه بازار در دسترس نیست — بعداً دوباره امتحان کنید.");
            }

            var result = (summary, alerts.Take(5).ToList());
            _cache.Set(EconCacheKey, result, CacheDuration);
            return result;
        }

        private static bool IsAlertTitle(string title)
        {
            var t = title;
            return t.Contains("قیمت", StringComparison.Ordinal)
                || t.Contains("افزایش", StringComparison.Ordinal)
                || t.Contains("کاهش", StringComparison.Ordinal)
                || t.Contains("ارز", StringComparison.Ordinal)
                || t.Contains("طلا", StringComparison.Ordinal)
                || t.Contains("دلار", StringComparison.Ordinal)
                || t.Contains("خودرو", StringComparison.Ordinal);
        }

        private static List<string> ParseBadges(string? json)
        {
            if (string.IsNullOrWhiteSpace(json) || json == "[]") return new List<string>();
            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            }
            catch
            {
                return new List<string>();
            }
        }

        private static string UpdateBadges(string json, int totalPoints)
        {
            var badges = ParseBadges(json);
            foreach (var (pts, id, _) in EntertainmentContentCatalog.BadgeDefs)
            {
                if (totalPoints >= pts && !badges.Contains(id))
                    badges.Add(id);
            }
            return System.Text.Json.JsonSerializer.Serialize(badges);
        }
    }
}
