using System.Collections.Generic;

namespace CarShowroom.Models
{
    /// <summary>Entertainment home: points, streak, tips, and game shortcuts.</summary>
    public class EntertainmentHubViewModel
    {
        public int TotalPoints { get; set; }
        public int LoginStreak { get; set; }
        public int? UserRank { get; set; }
        public List<string> Badges { get; set; } = new();
        public List<string> EconomicSummary { get; set; } = new();
        public List<EntertainmentAlertItem> Alerts { get; set; } = new();
        public string DailyTip { get; set; } = string.Empty;
        public string DailyFortune { get; set; } = string.Empty;
        public string DailyPoem { get; set; } = string.Empty;
        public string RadioPick { get; set; } = string.Empty;
        public string RadioPickSlug { get; set; } = string.Empty;
        public EntertainmentOccasionItem? UpcomingOccasion { get; set; }
        public List<EntertainmentTopCarItem> TopSellingCars { get; set; } = new();
        public List<EntertainmentLeaderboardRow> Leaderboard { get; set; } = new();
        public EntertainmentProverbItem? DailyProverb { get; set; }
        public int PointsEarnedToday { get; set; }
    }

    public class EntertainmentCultureViewModel
    {
        public string WeekLabel { get; set; } = string.Empty;
        public string PoolInfo { get; set; } = string.Empty;
        public EntertainmentProverbItem FeaturedProverb { get; set; } = new();
        public EntertainmentPoemItem FeaturedPoem { get; set; } = new();
        public List<EntertainmentProverbItem> WeeklyProverbs { get; set; } = new();
        public List<EntertainmentPoemItem> WeeklyPoems { get; set; } = new();
        public List<EntertainmentRiddleItem> WeeklyRiddles { get; set; } = new();
    }

    public class EntertainmentStoriesViewModel
    {
        public string WeekLabel { get; set; } = string.Empty;
        public List<EntertainmentStoryItem> Stories { get; set; } = new();
    }

    public class EntertainmentProverbItem
    {
        public string Text { get; set; } = string.Empty;
        public string Meaning { get; set; } = string.Empty;
    }

    public class EntertainmentPoemItem
    {
        public string Poet { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    public class EntertainmentRiddleItem
    {
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
    }

    public class EntertainmentAlertItem
    {
        public string Title { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
    }

    public class EntertainmentOccasionItem
    {
        public string Title { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
        public string Icon { get; set; } = "bi-calendar-event";
    }

    public class EntertainmentTopCarItem
    {
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class EntertainmentLeaderboardRow
    {
        public int Rank { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public int TotalPoints { get; set; }
        public bool IsCurrentUser { get; set; }
    }

    public class EntertainmentStoryItem
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
    }

    public class EntertainmentPriceChallengeItem
    {
        public string Name { get; set; } = string.Empty;
        public string Year { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public int PriceMillion { get; set; }
        public string Hint { get; set; } = string.Empty;
        public string SilhouetteHue { get; set; } = "#2563eb";
    }

    public class EntertainmentGuessCarItem
    {
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
        public string SilhouetteHue { get; set; } = "#7c3aed";
        public string Emoji { get; set; } = "🚗";
    }

    public class EntertainmentQuizItem
    {
        public string Question { get; set; } = string.Empty;
        public List<string> Options { get; set; } = new();
        public int CorrectIndex { get; set; }
    }
}
