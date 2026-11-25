namespace CarShowroom.Models
{
    /// <summary>Telegram social page: login state, channels, and search hits.</summary>
    public class SocialNetworksIndexViewModel
    {
        public bool HasCredentials { get; set; }
        public bool IsConnected { get; set; }
        public string? AccountName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? PendingLoginStep { get; set; }
        public DateTime? LastSyncAt { get; set; }
        public int SelectedChannelCount { get; set; }
        public int MessageCount { get; set; }
        public string? StatusMessage { get; set; }
        public bool StatusIsError { get; set; }

        public int ApiId { get; set; }
        public string ApiHash { get; set; } = string.Empty;
        public string PhoneInput { get; set; } = string.Empty;
        public bool HasSavedSession { get; set; }
        public int SearchWindowHours { get; set; } = 24;
        public string HttpProxy { get; set; } = string.Empty;
        public int AutoSyncMinutes { get; set; } = 1;

        public bool? ConnectivityOk { get; set; }
        public DateTime? ConnectivityAt { get; set; }
        public string? ConnectivityMessage { get; set; }
        public int ChannelsWithErrors { get; set; }
        public bool HasProxyConfigured { get; set; }

        public List<SocialTelegramChannel> Channels { get; set; } = new();
        public List<SocialTelegramSavedSearch> SavedSearches { get; set; } = new();
        /// <summary>Messages that contain all search words.</summary>
        public List<SocialTelegramMessage> SearchResults { get; set; } = new();
        /// <summary>Messages that contain some (but not all) search words.</summary>
        public List<SocialTelegramMessage> RelatedSearchResults { get; set; } = new();
        public string? SearchQuery { get; set; }
    }

    public class SocialSearchAlertDto
    {
        public int SearchId { get; set; }
        public string Query { get; set; } = string.Empty;
        public int NewCount { get; set; }
        public long MaxMessageId { get; set; }
    }
}
