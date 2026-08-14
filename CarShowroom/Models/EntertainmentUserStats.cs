using System;
using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Models
{
    /// <summary>Points, streak, and game scores per logged-in staff user.</summary>
    public class EntertainmentUserStats
    {
        [Key]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [MaxLength(200)]
        public string DisplayName { get; set; } = string.Empty;

        public int TotalPoints { get; set; }

        public int LoginStreak { get; set; }

        public DateTime? LastVisitDate { get; set; }

        [MaxLength(500)]
        public string BadgesJson { get; set; } = "[]";

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public class EntertainmentScoreLog
    {
        public int Id { get; set; }

        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [MaxLength(200)]
        public string DisplayName { get; set; } = string.Empty;

        [MaxLength(40)]
        public string GameType { get; set; } = string.Empty;

        public int Points { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
