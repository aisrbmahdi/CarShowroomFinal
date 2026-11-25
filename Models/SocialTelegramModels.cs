using System.ComponentModel.DataAnnotations;

namespace CarShowroom.Models
{
    /// <summary>Single-row Telegram account settings for social sync.</summary>
    public class SocialTelegramSettings
    {
        public int Id { get; set; } = 1;

        public int ApiId { get; set; }

        [MaxLength(100)]
        public string ApiHash { get; set; } = string.Empty;

        [MaxLength(30)]
        public string PhoneNumber { get; set; } = string.Empty;

        [MaxLength(120)]
        public string? AccountName { get; set; }

        public bool IsConnected { get; set; }

        public DateTime? LastSyncAt { get; set; }

        /// <summary>Last successful/failed connectivity probe to t.me.</summary>
        public bool? LastConnectivityOk { get; set; }

        public DateTime? LastConnectivityAt { get; set; }

        [MaxLength(400)]
        public string? LastConnectivityMessage { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class SocialTelegramChannel
    {
        public int Id { get; set; }

        public long TelegramChannelId { get; set; }

        public long AccessHash { get; set; }

        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Username { get; set; }

        public bool IsSelected { get; set; }

        public int? LastSyncedMessageId { get; set; }

        public DateTime? LastSyncedAt { get; set; }

        [MaxLength(400)]
        public string? LastSyncError { get; set; }

        public DateTime AddedAt { get; set; } = DateTime.Now;

        public ICollection<SocialTelegramMessage> Messages { get; set; } = new List<SocialTelegramMessage>();
    }

    public class SocialTelegramMessage
    {
        public long Id { get; set; }

        public int ChannelId { get; set; }
        public SocialTelegramChannel? Channel { get; set; }

        public int TelegramMessageId { get; set; }

        public string Text { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? ExtractedPhone { get; set; }

        [MaxLength(100)]
        public string? ExtractedPrice { get; set; }

        [MaxLength(150)]
        public string? ExtractedModel { get; set; }

        public DateTime MessageDate { get; set; }

        public DateTime SyncedAt { get; set; } = DateTime.Now;

        /// <summary>User hid this ad from the feed (فروخته شد / نادیده).</summary>
        public bool IsHidden { get; set; }
    }

    /// <summary>Pinned search phrases with optional new-match alerts.</summary>
    public class SocialTelegramSavedSearch
    {
        public int Id { get; set; }

        [MaxLength(200)]
        public string Query { get; set; } = string.Empty;

        public bool AlertEnabled { get; set; } = true;

        /// <summary>Highest SocialTelegramMessage.Id already notified for this search.</summary>
        public long LastNotifiedMessageId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
