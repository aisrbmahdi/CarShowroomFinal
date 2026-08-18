using System.Text.RegularExpressions;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.EntityFrameworkCore;
using TL;
using WTelegram;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>Telegram MTProto client: login, channel list, message search, background sync.</summary>
    public interface ITelegramSocialService
    {
        Task<SocialNetworksIndexViewModel> GetStatusAsync();
        Task<SocialNetworksIndexViewModel> GetStatusLiteAsync();
        Task<(bool Ok, string Message)> SaveApiSettingsAsync(int apiId, string apiHash);
        Task<(bool Ok, string Message, string? NextStep)> StartLoginWithPhoneAsync(string phone);
        Task<(bool Ok, string Message, string? NextStep)> ContinueLoginAsync(string codeOrPassword);
        Task DisconnectAsync();
        Task<(bool Ok, string Message)> RefreshJoinedChannelsAsync();
        Task SetChannelSelectedAsync(int channelDbId, bool selected);
        Task<(bool Ok, string Message)> AddPublicChannelAsync(string usernameOrLink);
        Task<(bool Ok, string Message)> SaveHttpProxyAsync(string? proxyUrl);
        Task<(bool Ok, string Message)> TestTelegramConnectivityAsync();
        /// <summary>Non-blocking sync if last run is older than the given age.</summary>
        void RequestBackgroundSyncIfStale(TimeSpan minAge);
        Task<(bool Ok, string Message, int Saved)> SyncSelectedChannelsAsync(int maxPerChannel = 300);
        Task<List<SocialTelegramMessage>> SearchAsync(string? query = null, int take = 150);
        /// <summary>Messages from selected channels in the last 24 hours (newest first). Multi-word = AND; related = partial matches.</summary>
        Task<(List<SocialTelegramMessage> Matches, List<SocialTelegramMessage> Related)> GetLastWeekMessagesAsync(string? query = null, int take = 150);

        Task<(bool Ok, string Message)> AddSavedSearchAsync(string query);
        Task<(bool Ok, string Message)> RemoveSavedSearchAsync(int id);
        Task<(bool Ok, string Message)> ToggleSavedSearchAlertAsync(int id, bool enabled);
        Task<(bool Ok, string Message)> HideMessageAsync(long messageId, bool hidden = true);
        Task<List<SocialSearchAlertDto>> ConsumeNewSearchAlertsAsync();
        /// <summary>Hard-delete messages older than the search window (24 hours).</summary>
        Task<int> DeleteExpiredMessagesAsync();
        /// <summary>Clear stuck LastSyncError flags (optionally only selected channels).</summary>
        Task<int> ClearChannelSyncErrorsAsync(bool selectedOnly = true);
    }

    public class TelegramSocialService : ITelegramSocialService, IAsyncDisposable
    {
        private readonly IDbContextFactory<ApplicationDbContext> _dbFactory;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly ILogger<TelegramSocialService> _logger;
        private readonly TelegramPublicWebSync _webSync;
        private readonly TelegramHttpOptions _httpOptions;
        private readonly SemaphoreSlim _gate = new(1, 1); // Telegram client login/API
        private readonly SemaphoreSlim _syncMutex = new(1, 1); // prevent overlapping channel syncs

        private Client? _client;
        private string? _pendingLoginWhat;
        private string _sessionPath = string.Empty;
        private int _bgSyncRunning;

        private static readonly Regex PhoneRx = new(
            @"(?:(?:\+98|0098|0)?9\d{9}|\+?\d{10,13})",
            RegexOptions.Compiled);

        private static readonly Regex PriceRx = new(
            @"(?:قیمت|مبلغ|تومان|تومن|میلیون|ملیون)\s*[:\-٫.]?\s*([\d٬,.\s]{2,20})|([\d٬,]{3,20})\s*(?:تومان|تومن|میلیون)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ModelRx = new(
            @"(?:مدل|سال)\s*[:\-٫.]?\s*([۱۲۳۴۵۶۷۸۹۰0-9]{2,4})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public TelegramSocialService(
            IDbContextFactory<ApplicationDbContext> dbFactory,
            IWebHostEnvironment env,
            IConfiguration config,
            ILogger<TelegramSocialService> logger,
            TelegramPublicWebSync webSync,
            TelegramHttpOptions httpOptions)
        {
            _dbFactory = dbFactory;
            _env = env;
            _config = config;
            _logger = logger;
            _webSync = webSync;
            _httpOptions = httpOptions;
            _sessionPath = Path.Combine(_env.ContentRootPath, "App_Data", "telegram", "wtelegram.session");
        }

        public async Task<SocialNetworksIndexViewModel> GetStatusAsync()
        {
            // Restore previous Telegram session after app restart (stays logged in)
            await TryRestoreSessionAsync();

            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await GetOrCreateSettingsAsync(db);
            var channels = await db.SocialTelegramChannels
                .AsNoTracking()
                .OrderByDescending(c => c.IsSelected)
                .ThenBy(c => c.Title)
                .ToListAsync();

            var msgCount = await db.SocialTelegramMessages.AsNoTracking().CountAsync();
            var connected = _client?.User != null;
            if (connected && !settings.IsConnected)
            {
                await MarkConnectedAsync(db, settings);
                settings.IsConnected = true;
            }

            return new SocialNetworksIndexViewModel
            {
                HasCredentials = settings.ApiId > 0 && !string.IsNullOrWhiteSpace(settings.ApiHash),
                IsConnected = connected,
                AccountName = settings.AccountName,
                PhoneNumber = settings.PhoneNumber,
                PendingLoginStep = _pendingLoginWhat,
                LastSyncAt = settings.LastSyncAt,
                SelectedChannelCount = channels.Count(c => c.IsSelected),
                MessageCount = msgCount,
                ApiId = settings.ApiId,
                ApiHash = settings.ApiHash ?? string.Empty,
                PhoneInput = settings.PhoneNumber,
                Channels = channels,
                HasSavedSession = File.Exists(_sessionPath),
                HttpProxy = _httpOptions.ProxyUrl ?? string.Empty,
                AutoSyncMinutes = Math.Clamp(_config.GetValue("Telegram:AutoSyncMinutes", 1), 1, 60)
            };
        }

        /// <summary>Fast status for page/poll — never waits on Telegram login restore.</summary>
        public async Task<SocialNetworksIndexViewModel> GetStatusLiteAsync()
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await db.SocialTelegramSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
            var channels = await db.SocialTelegramChannels
                .AsNoTracking()
                .OrderByDescending(c => c.IsSelected)
                .ThenBy(c => c.Title)
                .ToListAsync();
            var msgCount = await db.SocialTelegramMessages.AsNoTracking().CountAsync(m => !m.IsHidden);
            var savedSearches = await db.SocialTelegramSavedSearches
                .AsNoTracking()
                .OrderByDescending(s => s.CreatedAt)
                .Take(30)
                .ToListAsync();

            var proxy = _httpOptions.ProxyUrl ?? string.Empty;
            return new SocialNetworksIndexViewModel
            {
                HasCredentials = settings != null && settings.ApiId > 0 && !string.IsNullOrWhiteSpace(settings.ApiHash),
                IsConnected = _client?.User != null,
                AccountName = settings?.AccountName,
                PhoneNumber = settings?.PhoneNumber,
                PendingLoginStep = _pendingLoginWhat,
                LastSyncAt = settings?.LastSyncAt,
                SelectedChannelCount = channels.Count(c => c.IsSelected),
                MessageCount = msgCount,
                ApiId = settings?.ApiId ?? 0,
                ApiHash = settings?.ApiHash ?? string.Empty,
                PhoneInput = settings?.PhoneNumber ?? string.Empty,
                Channels = channels,
                HasSavedSession = File.Exists(_sessionPath),
                HttpProxy = proxy,
                HasProxyConfigured = !string.IsNullOrWhiteSpace(proxy),
                AutoSyncMinutes = Math.Clamp(_config.GetValue("Telegram:AutoSyncMinutes", 1), 1, 60),
                ConnectivityOk = settings?.LastConnectivityOk,
                ConnectivityAt = settings?.LastConnectivityAt,
                ConnectivityMessage = settings?.LastConnectivityMessage,
                ChannelsWithErrors = channels.Count(c => c.IsSelected && !string.IsNullOrWhiteSpace(c.LastSyncError)),
                SavedSearches = savedSearches
            };
        }

        public Task<(bool Ok, string Message)> SaveHttpProxyAsync(string? proxyUrl)
        {
            proxyUrl = string.IsNullOrWhiteSpace(proxyUrl) ? null : proxyUrl.Trim();
            if (proxyUrl != null)
            {
                if (!Uri.TryCreate(proxyUrl, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != "http" && uri.Scheme != "https" && uri.Scheme != "socks5" && uri.Scheme != "socks4"))
                {
                    return Task.FromResult((false,
                        "آدرس پروکسی نامعتبر است. مثال: http://127.0.0.1:7890 یا socks5://127.0.0.1:10808"));
                }
            }

            _httpOptions.SetProxy(proxyUrl);
            return Task.FromResult((true,
                proxyUrl == null
                    ? "پروکسی پاک شد. اتصال مستقیم استفاده می‌شود."
                    : $"پروکسی ذخیره شد: {proxyUrl}"));
        }

        public async Task<(bool Ok, string Message)> TestTelegramConnectivityAsync()
        {
            var (ok, message) = await _webSync.TestConnectivityAsync();
            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await GetOrCreateSettingsAsync(db);
            settings.LastConnectivityOk = ok;
            settings.LastConnectivityAt = DateTime.Now;
            settings.LastConnectivityMessage = message.Length > 400 ? message[..400] : message;
            settings.UpdatedAt = DateTime.Now;
            await db.SaveChangesAsync();
            return (ok, message);
        }

        public async Task<(bool Ok, string Message)> SaveApiSettingsAsync(int apiId, string apiHash)
        {
            if (apiId <= 0 || string.IsNullOrWhiteSpace(apiHash))
                return (false, "API ID و API Hash را وارد کنید (از my.telegram.org).");

            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await GetOrCreateSettingsAsync(db);
            settings.ApiId = apiId;
            settings.ApiHash = apiHash.Trim();
            settings.UpdatedAt = DateTime.Now;
            await db.SaveChangesAsync();
            return (true, "تنظیمات تلگرام در دیتابیس ذخیره شد. حالا با شماره وارد شوید.");
        }

        public async Task<(bool Ok, string Message, string? NextStep)> StartLoginWithPhoneAsync(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return (false, "شماره موبایل الزامی است.", null);

            phone = NormalizePhone(phone);

            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await GetOrCreateSettingsAsync(db);
            if (settings.ApiId <= 0 || string.IsNullOrWhiteSpace(settings.ApiHash))
            {
                return (false,
                    "ابتدا API ID و API Hash را ذخیره کنید (در همین صفحه، بخش تنظیمات).",
                    null);
            }

            settings.PhoneNumber = phone;
            settings.IsConnected = false;
            settings.UpdatedAt = DateTime.Now;
            await db.SaveChangesAsync();

            await _gate.WaitAsync();
            try
            {
                await DisposeClientUnsafeAsync();
                EnsureSessionDir();
                _client = new Client(ConfigCallback);
                var what = await _client.Login(phone);
                _pendingLoginWhat = what;
                if (what == null)
                {
                    await MarkConnectedAsync(db, settings);
                    return (true, "اتصال تلگرام برقرار شد (نشست ذخیره شد و دفعات بعد خودکار می‌ماند).", null);
                }

                return (true, DescribeLoginStep(what), what);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Telegram login start failed");
                await DisposeClientUnsafeAsync();
                return (false, "خطا در شروع ورود تلگرام: " + ex.Message, null);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<(bool Ok, string Message, string? NextStep)> ContinueLoginAsync(string codeOrPassword)
        {
            if (string.IsNullOrWhiteSpace(codeOrPassword))
                return (false, "کد یا رمز را وارد کنید.", _pendingLoginWhat);

            await _gate.WaitAsync();
            try
            {
                if (_client == null)
                    return (false, "جلسه ورود منقضی شده. دوباره از اول وصل شوید.", null);

                var what = await _client.Login(codeOrPassword.Trim());
                _pendingLoginWhat = what;
                if (what == null)
                {
                    await using var db = await _dbFactory.CreateDbContextAsync();
                    var settings = await GetOrCreateSettingsAsync(db);
                    await MarkConnectedAsync(db, settings);
                    return (true, "با موفقیت وارد تلگرام شدید.", null);
                }

                return (true, DescribeLoginStep(what), what);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Telegram login continue failed");
                return (false, "خطا: " + ex.Message, _pendingLoginWhat);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task DisconnectAsync()
        {
            await _gate.WaitAsync();
            try
            {
                await DisposeClientUnsafeAsync();
                _pendingLoginWhat = null;
                try
                {
                    if (File.Exists(_sessionPath))
                        File.Delete(_sessionPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not delete Telegram session file");
                }

                await using var db = await _dbFactory.CreateDbContextAsync();
                var settings = await GetOrCreateSettingsAsync(db);
                settings.IsConnected = false;
                settings.UpdatedAt = DateTime.Now;
                await db.SaveChangesAsync();
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task TryRestoreSessionAsync()
        {
            if (_client?.User != null)
                return;
            if (!File.Exists(_sessionPath))
                return;

            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await GetOrCreateSettingsAsync(db);
            if (settings.ApiId <= 0 || string.IsNullOrWhiteSpace(settings.ApiHash) || string.IsNullOrWhiteSpace(settings.PhoneNumber))
                return;

            // Never block the web page waiting for a long sync/login lock
            if (!await _gate.WaitAsync(TimeSpan.FromMilliseconds(150)))
            {
                _logger.LogDebug("Skip session restore — Telegram client busy");
                return;
            }
            try
            {
                if (_client?.User != null)
                    return;

                EnsureSessionDir();
                _client ??= new Client(ConfigCallback);
                if (_client.User != null)
                {
                    if (!settings.IsConnected)
                        await MarkConnectedAsync(db, settings);
                    return;
                }

                var what = await _client.Login(settings.PhoneNumber);
                if (what == null && _client.User != null)
                {
                    await MarkConnectedAsync(db, settings);
                    _pendingLoginWhat = null;
                }
                else
                {
                    // Session needs interactive login again
                    _pendingLoginWhat = what;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Telegram session restore skipped");
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<(bool Ok, string Message)> RefreshJoinedChannelsAsync()
        {
            await _gate.WaitAsync();
            try
            {
                var client = await EnsureLoggedInClientAsync();
                if (client == null)
                    return (false, "ابتدا به تلگرام وصل شوید.");

                var dialogs = await client.Messages_GetAllDialogs();
                var found = new List<(long Id, long AccessHash, string Title, string? Username)>();

                foreach (Dialog dialog in dialogs.dialogs)
                {
                    var peer = dialogs.UserOrChat(dialog);
                    if (peer is Channel ch && ch.IsActive)
                    {
                        found.Add((ch.ID, ch.access_hash, ch.Title ?? ("Channel " + ch.ID), ch.username));
                    }
                }

                await using var db = await _dbFactory.CreateDbContextAsync();
                var existing = await db.SocialTelegramChannels.ToListAsync();
                var byTgId = existing.ToDictionary(c => c.TelegramChannelId);

                foreach (var f in found)
                {
                    if (byTgId.TryGetValue(f.Id, out var row))
                    {
                        row.Title = f.Title;
                        row.Username = f.Username;
                        row.AccessHash = f.AccessHash;
                    }
                    else
                    {
                        db.SocialTelegramChannels.Add(new SocialTelegramChannel
                        {
                            TelegramChannelId = f.Id,
                            AccessHash = f.AccessHash,
                            Title = f.Title,
                            Username = f.Username,
                            IsSelected = false,
                            AddedAt = DateTime.Now
                        });
                    }
                }

                await db.SaveChangesAsync();
                return (true, $"{found.Count} کانال/سوپرگروه یافت شد. فقط موارد انتخاب‌شده همگام می‌شوند.");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Refresh channels failed");
                return (false, "خطا در دریافت کانال‌ها: " + ex.Message);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<(bool Ok, string Message)> AddPublicChannelAsync(string usernameOrLink)
        {
            var username = TelegramPublicWebSync.NormalizeUsername(usernameOrLink);
            var (ok, msg, title) = await _webSync.ProbeChannelAsync(username);
            if (!ok)
                return (false, msg);

            await using var db = await _dbFactory.CreateDbContextAsync();
            var key = TelegramPublicWebSync.UsernameToChannelKey(username);
            var existing = await db.SocialTelegramChannels
                .FirstOrDefaultAsync(c =>
                    c.TelegramChannelId == key ||
                    (c.Username != null && c.Username.ToLower() == username.ToLower()));

            if (existing != null)
            {
                existing.IsSelected = true;
                existing.Title = title ?? existing.Title;
                existing.Username = username;
                existing.AccessHash = 0; // web mode
                await db.SaveChangesAsync();
                RequestBackgroundSyncIfStale(TimeSpan.Zero);
                return (true, $"کانال «{existing.Title}» فعال شد. پیام‌ها به‌صورت خودکار به‌روز می‌شوند.");
            }

            db.SocialTelegramChannels.Add(new SocialTelegramChannel
            {
                TelegramChannelId = key,
                AccessHash = 0,
                Title = title ?? username,
                Username = username,
                IsSelected = true,
                AddedAt = DateTime.Now
            });
            await db.SaveChangesAsync();
            // Fetch messages right away so user doesn't need to click sync
            _ = Task.Run(async () =>
            {
                try { await SyncSelectedChannelsAsync(200); }
                catch (Exception ex) { _logger.LogWarning(ex, "Post-add sync failed"); }
            });
            return (true, $"کانال عمومی «{title}» اضافه و فعال شد. پیام‌ها به‌زودی به‌صورت خودکار به‌روز می‌شوند.");
        }

        public void RequestBackgroundSyncIfStale(TimeSpan minAge)
        {
            if (Interlocked.CompareExchange(ref _bgSyncRunning, 1, 0) != 0)
                return;

            _ = Task.Run(async () =>
            {
                try
                {
                    await using var db = await _dbFactory.CreateDbContextAsync();
                    var settings = await db.SocialTelegramSettings.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == 1);
                    if (settings?.LastSyncAt != null &&
                        DateTime.Now - settings.LastSyncAt.Value < minAge)
                        return;

                    var any = await db.SocialTelegramChannels.AnyAsync(c => c.IsSelected);
                    if (!any) return;

                    await SyncSelectedChannelsAsync(200);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Background stale sync skipped/failed");
                }
                finally
                {
                    Interlocked.Exchange(ref _bgSyncRunning, 0);
                }
            });
        }

        public async Task SetChannelSelectedAsync(int channelDbId, bool selected)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var ch = await db.SocialTelegramChannels.FirstOrDefaultAsync(c => c.Id == channelDbId);
            if (ch == null) return;
            ch.IsSelected = selected;
            await db.SaveChangesAsync();
        }

        public async Task<(bool Ok, string Message, int Saved)> SyncSelectedChannelsAsync(int maxPerChannel = 300)
        {
            // Don't pile up sync jobs — skip if one is already running
            if (!await _syncMutex.WaitAsync(0))
                return (false, "همگام‌سازی قبلی هنوز در حال اجراست.", 0);

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var selected = await db.SocialTelegramChannels.Where(c => c.IsSelected).ToListAsync();
                if (selected.Count == 0)
                    return (false, "هیچ کانالی انتخاب نشده است.", 0);

                var saved = 0;
                var webCount = 0;
                var accountCount = 0;

                // 1) Public web channels — no Telegram client lock (keeps the website responsive)
                foreach (var ch in selected.Where(c => c.AccessHash == 0 && !string.IsNullOrWhiteSpace(c.Username)))
                {
                    try
                    {
                        var n = await _webSync.SyncChannelAsync(db, ch, maxPerChannel, SyncWindowDays);
                        saved += n;
                        webCount++;
                        ClearChannelError(db, ch);
                        ch.LastSyncedAt = DateTime.Now;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Web sync failed for {User}", ch.Username);
                        ch.LastSyncError = TruncateError(ex.Message);
                        db.Entry(ch).Property(x => x.LastSyncError).IsModified = true;
                    }
                }
                await db.SaveChangesAsync();

                // 2) Account-linked channels (optional) — only these need the client lock
                var accountChannels = selected.Where(c => c.AccessHash != 0).ToList();
                if (accountChannels.Count > 0)
                {
                    await _gate.WaitAsync();
                    try
                    {
                        var client = await EnsureLoggedInClientAsync();
                        if (client == null)
                        {
                            if (webCount == 0)
                                return (false, "برای کانال‌های اکانت باید وارد تلگرام شوید. برای کانال عمومی فقط @username اضافه کنید.", 0);
                        }
                        else
                        {
                            foreach (var ch in accountChannels)
                            {
                                try
                                {
                                var peer = new InputPeerChannel(ch.TelegramChannelId, ch.AccessHash);
                                var offsetId = 0;
                                var batchSaved = 0;
                                var highestId = ch.LastSyncedMessageId ?? 0;
                                var since = DateTime.UtcNow.AddDays(-SyncWindowDays);

                                for (var page = 0; page < 25 && batchSaved < maxPerChannel; page++)
                                {
                                    var history = await client.Messages_GetHistory(peer, offset_id: offsetId, limit: 80);
                                    if (history.Messages.Length == 0)
                                        break;

                                    foreach (var msgBase in history.Messages)
                                    {
                                        if (msgBase is not Message msg || string.IsNullOrWhiteSpace(msg.message))
                                            continue;

                                        if (msg.Date < since)
                                            continue;

                                        if (msg.ID > highestId)
                                            highestId = msg.ID;

                                        var exists = await db.SocialTelegramMessages.AnyAsync(m =>
                                            m.ChannelId == ch.Id && m.TelegramMessageId == msg.ID);
                                        if (exists)
                                            continue;

                                        var text = msg.message.Trim();
                                        db.SocialTelegramMessages.Add(new SocialTelegramMessage
                                        {
                                            ChannelId = ch.Id,
                                            TelegramMessageId = msg.ID,
                                            Text = text.Length > 8000 ? text[..8000] : text,
                                            ExtractedPhone = ExtractPhone(text),
                                            ExtractedPrice = ExtractPrice(text),
                                            ExtractedModel = ExtractModel(text),
                                            MessageDate = msg.Date,
                                            SyncedAt = DateTime.Now
                                        });
                                        batchSaved++;
                                        saved++;
                                        if (batchSaved >= maxPerChannel)
                                            break;
                                    }

                                    offsetId = history.Messages[^1].ID;
                                    if (history.Messages.Length < 80)
                                        break;
                                }

                                ch.LastSyncedMessageId = highestId > 0 ? highestId : ch.LastSyncedMessageId;
                                ch.LastSyncedAt = DateTime.Now;
                                ClearChannelError(db, ch);
                                await db.SaveChangesAsync();
                                accountCount++;
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogWarning(ex, "Account sync failed for channel {Id}", ch.Id);
                                    ch.LastSyncError = TruncateError(ex.Message);
                                    db.Entry(ch).Property(x => x.LastSyncError).IsModified = true;
                                    await db.SaveChangesAsync();
                                }
                            }
                        }
                    }
                    finally
                    {
                        _gate.Release();
                    }
                }

                var settings = await GetOrCreateSettingsAsync(db);
                settings.LastSyncAt = DateTime.Now;
                settings.UpdatedAt = DateTime.Now;
                await db.SaveChangesAsync();

                return (true,
                    $"همگام‌سازی انجام شد: {saved} پیام جدید (وب عمومی: {webCount} کانال" +
                    (accountCount > 0 ? $"، اکانت: {accountCount} کانال" : "") + ").",
                    saved);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Sync failed");
                return (false, "خطا در همگام‌سازی: " + ex.Message, 0);
            }
            finally
            {
                _syncMutex.Release();
            }
        }

        /// <summary>How far back sync pulls messages into storage (days).</summary>
        public const int SyncWindowDays = 1;

        /// <summary>How far back Index search/list shows messages (hours). Also used for DB cleanup.</summary>
        public const int SearchWindowHours = 24;

        public async Task<List<SocialTelegramMessage>> SearchAsync(string? query = null, int take = 150)
        {
            var (matches, related) = await GetLastWeekMessagesAsync(query, take);
            return matches.Concat(related).ToList();
        }

        public async Task<(List<SocialTelegramMessage> Matches, List<SocialTelegramMessage> Related)> GetLastWeekMessagesAsync(
            string? query = null, int take = 150)
        {
            query = (query ?? string.Empty).Trim();
            var since = DateTime.UtcNow.AddHours(-SearchWindowHours);
            var terms = SplitSearchTerms(query);

            await using var db = await _dbFactory.CreateDbContextAsync();

            var baseQ = db.SocialTelegramMessages
                .AsNoTracking()
                .Include(m => m.Channel)
                .Where(m => m.Channel != null && m.Channel.IsSelected)
                .Where(m => !m.IsHidden)
                .Where(m => m.MessageDate >= since);

            if (terms.Count == 0)
            {
                var all = await baseQ
                    .OrderByDescending(m => m.MessageDate)
                    .Take(take)
                    .ToListAsync();
                return (all, new List<SocialTelegramMessage>());
            }

            // All words must appear in the full message text (e.g. "پانا 405" → پانا AND 405)
            var andQ = baseQ;
            foreach (var term in terms)
            {
                var t = term;
                andQ = andQ.Where(m =>
                    m.Text.Contains(t) ||
                    (m.ExtractedPhone != null && m.ExtractedPhone.Contains(t)) ||
                    (m.ExtractedPrice != null && m.ExtractedPrice.Contains(t)) ||
                    (m.ExtractedModel != null && m.ExtractedModel.Contains(t)));
            }

            var primary = await andQ
                .OrderByDescending(m => m.MessageDate)
                .Take(take)
                .ToListAsync();

            if (terms.Count < 2 || primary.Count >= take)
                return (primary, new List<SocialTelegramMessage>());

            var primaryIds = primary.Select(m => m.Id).ToHashSet();
            var relatedCandidates = await baseQ
                .OrderByDescending(m => m.MessageDate)
                .Take(300)
                .ToListAsync();

            var related = relatedCandidates
                .Where(m => !primaryIds.Contains(m.Id))
                .Select(m => new
                {
                    Msg = m,
                    Score = terms.Count(t => BuildSearchHaystack(m).Contains(t, StringComparison.OrdinalIgnoreCase))
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.Msg.MessageDate)
                .Take(Math.Min(40, take - primary.Count))
                .Select(x => x.Msg)
                .ToList();

            return (primary, related);
        }

        private static List<string> SplitSearchTerms(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<string>();

            return query
                .Split(new[] { ' ', '\t', '\r', '\n', '،', ',', ';', '|', '/', '\\' },
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }

        private static string BuildSearchHaystack(SocialTelegramMessage m)
        {
            return string.Join('\n',
                m.Text ?? "",
                m.ExtractedPhone ?? "",
                m.ExtractedPrice ?? "",
                m.ExtractedModel ?? "");
        }

        private static string TruncateError(string? msg)
        {
            msg = (msg ?? "").Trim();
            if (msg.Length <= 400) return msg;
            return msg[..400];
        }

        private static void ClearChannelError(ApplicationDbContext db, SocialTelegramChannel ch)
        {
            ch.LastSyncError = null;
            db.Entry(ch).Property(x => x.LastSyncError).IsModified = true;
        }

        public async Task<int> ClearChannelSyncErrorsAsync(bool selectedOnly = true)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var q = db.SocialTelegramChannels.Where(c => c.LastSyncError != null && c.LastSyncError != "");
            if (selectedOnly)
                q = q.Where(c => c.IsSelected);

            var list = await q.ToListAsync();
            foreach (var ch in list)
                ClearChannelError(db, ch);

            await db.SaveChangesAsync();
            return list.Count;
        }

        public async Task<(bool Ok, string Message)> AddSavedSearchAsync(string query)
        {
            query = (query ?? "").Trim();
            if (query.Length < 2)
                return (false, "عبارت جستجو خیلی کوتاه است.");
            if (query.Length > 200)
                query = query[..200];

            await using var db = await _dbFactory.CreateDbContextAsync();
            var exists = await db.SocialTelegramSavedSearches
                .FirstOrDefaultAsync(s => s.Query.ToLower() == query.ToLower());
            if (exists != null)
                return (true, "این جستجو از قبل ذخیره شده است.");

            db.SocialTelegramSavedSearches.Add(new SocialTelegramSavedSearch
            {
                Query = query,
                AlertEnabled = true,
                LastNotifiedMessageId = 0,
                CreatedAt = DateTime.Now
            });
            await db.SaveChangesAsync();
            return (true, "جستجو ذخیره شد. اگر آگهی جدید بیاید خبر می‌دهیم.");
        }

        public async Task<(bool Ok, string Message)> RemoveSavedSearchAsync(int id)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var row = await db.SocialTelegramSavedSearches.FirstOrDefaultAsync(s => s.Id == id);
            if (row == null) return (false, "جستجو پیدا نشد.");
            db.SocialTelegramSavedSearches.Remove(row);
            await db.SaveChangesAsync();
            return (true, "جستجوی ذخیره‌شده حذف شد.");
        }

        public async Task<(bool Ok, string Message)> ToggleSavedSearchAlertAsync(int id, bool enabled)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var row = await db.SocialTelegramSavedSearches.FirstOrDefaultAsync(s => s.Id == id);
            if (row == null) return (false, "جستجو پیدا نشد.");
            row.AlertEnabled = enabled;
            await db.SaveChangesAsync();
            return (true, enabled ? "هشدار روشن شد." : "هشدار خاموش شد.");
        }

        public async Task<(bool Ok, string Message)> HideMessageAsync(long messageId, bool hidden = true)
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var msg = await db.SocialTelegramMessages.FirstOrDefaultAsync(m => m.Id == messageId);
            if (msg == null) return (false, "پیام پیدا نشد.");
            msg.IsHidden = hidden;
            await db.SaveChangesAsync();
            return (true, hidden ? "آگهی مخفی شد." : "آگهی دوباره نمایش داده می‌شود.");
        }

        /// <summary>Find new matches for alert-enabled saved searches and mark them as notified.</summary>
        public async Task<List<SocialSearchAlertDto>> ConsumeNewSearchAlertsAsync()
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var searches = await db.SocialTelegramSavedSearches
                .Where(s => s.AlertEnabled)
                .ToListAsync();
            if (searches.Count == 0)
                return new List<SocialSearchAlertDto>();

            var since = DateTime.UtcNow.AddHours(-SearchWindowHours);
            var recent = await db.SocialTelegramMessages
                .AsNoTracking()
                .Where(m => !m.IsHidden && m.MessageDate >= since)
                .Select(m => new { m.Id, m.Text, m.ExtractedPhone, m.ExtractedPrice, m.ExtractedModel })
                .ToListAsync();

            var alerts = new List<SocialSearchAlertDto>();
            foreach (var s in searches)
            {
                var terms = SplitSearchTerms(s.Query);
                if (terms.Count == 0) continue;

                var hits = recent
                    .Where(m => m.Id > s.LastNotifiedMessageId)
                    .Where(m =>
                    {
                        var hay = string.Join('\n', m.Text ?? "", m.ExtractedPhone ?? "", m.ExtractedPrice ?? "", m.ExtractedModel ?? "");
                        return terms.All(t => hay.Contains(t, StringComparison.OrdinalIgnoreCase));
                    })
                    .ToList();

                if (hits.Count == 0) continue;

                var maxId = hits.Max(h => h.Id);
                s.LastNotifiedMessageId = maxId;
                alerts.Add(new SocialSearchAlertDto
                {
                    SearchId = s.Id,
                    Query = s.Query,
                    NewCount = hits.Count,
                    MaxMessageId = maxId
                });
            }

            if (alerts.Count > 0)
                await db.SaveChangesAsync();

            return alerts;
        }

        public async Task<int> DeleteExpiredMessagesAsync()
        {
            var cutoff = DateTime.UtcNow.AddHours(-SearchWindowHours);
            await using var db = await _dbFactory.CreateDbContextAsync();
            // MessageDate from Telegram is UTC; also drop very old SyncedAt rows if date parsing was wrong
            var deleted = await db.SocialTelegramMessages
                .Where(m => m.MessageDate < cutoff)
                .ExecuteDeleteAsync();

            if (deleted > 0)
                _logger.LogInformation("Deleted {Count} Telegram messages older than {Hours}h", deleted, SearchWindowHours);

            return deleted;
        }

        /// <summary>HTML-safe full message with search terms highlighted.</summary>
        public static string FormatMessageHtml(string? text, string? query)
        {
            var raw = text ?? "";
            var encoded = System.Net.WebUtility.HtmlEncode(raw);
            var terms = SplitSearchTerms(query ?? "");
            foreach (var term in terms.OrderByDescending(t => t.Length))
            {
                var encTerm = System.Net.WebUtility.HtmlEncode(term);
                if (encTerm.Length == 0) continue;
                encoded = Regex.Replace(
                    encoded,
                    Regex.Escape(encTerm),
                    "<mark class=\"msg-hit\">$0</mark>",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            return encoded.Replace("\r\n", "\n").Replace("\n", "<br />");
        }

        public async ValueTask DisposeAsync()
        {
            await _gate.WaitAsync();
            try
            {
                await DisposeClientUnsafeAsync();
            }
            finally
            {
                _gate.Release();
                _gate.Dispose();
            }
        }

        private async Task MarkConnectedAsync(ApplicationDbContext db, SocialTelegramSettings settings)
        {
            settings.IsConnected = true;
            settings.AccountName = _client?.User == null
                ? settings.PhoneNumber
                : $"{_client.User.first_name} {_client.User.last_name}".Trim();
            settings.UpdatedAt = DateTime.Now;
            await db.SaveChangesAsync();
            _pendingLoginWhat = null;
        }

        private async Task<Client?> EnsureLoggedInClientAsync()
        {
            if (_client?.User != null)
                return _client;

            await using var db = await _dbFactory.CreateDbContextAsync();
            var settings = await GetOrCreateSettingsAsync(db);
            if (settings.ApiId <= 0 || string.IsNullOrWhiteSpace(settings.ApiHash) || string.IsNullOrWhiteSpace(settings.PhoneNumber))
                return null;

            EnsureSessionDir();
            _client ??= new Client(ConfigCallback);

            if (_client.User == null)
            {
                // Session file may already complete login without prompting
                try
                {
                    var what = await _client.Login(settings.PhoneNumber);
                    if (what != null)
                    {
                        _pendingLoginWhat = what;
                        settings.IsConnected = false;
                        await db.SaveChangesAsync();
                        return null;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Auto re-login failed");
                    return null;
                }
            }

            if (_client.User != null && !settings.IsConnected)
            {
                await MarkConnectedAsync(db, settings);
            }

            return _client.User != null ? _client : null;
        }

        private (int ApiId, string ApiHash) ResolveAppApi(SocialTelegramSettings? settings)
        {
            // Primary: database (editable in UI)
            if (settings != null && settings.ApiId > 0 && !string.IsNullOrWhiteSpace(settings.ApiHash))
                return (settings.ApiId, settings.ApiHash.Trim());

            // Optional fallback from config
            var cfgId = _config.GetValue<int>("Telegram:ApiId");
            var cfgHash = (_config["Telegram:ApiHash"] ?? string.Empty).Trim();
            if (cfgId > 0 && !string.IsNullOrWhiteSpace(cfgHash))
                return (cfgId, cfgHash);

            return (0, string.Empty);
        }

        private string? ConfigCallback(string what)
        {
            using var db = _dbFactory.CreateDbContext();
            var s = db.SocialTelegramSettings.AsNoTracking().FirstOrDefault(x => x.Id == 1);
            var (apiId, apiHash) = ResolveAppApi(s);
            return what switch
            {
                "api_id" => apiId.ToString(),
                "api_hash" => apiHash,
                "phone_number" => s?.PhoneNumber ?? "",
                "session_pathname" => _sessionPath,
                _ => null
            };
        }

        private async Task DisposeClientUnsafeAsync()
        {
            if (_client != null)
            {
                try { _client.Dispose(); } catch { /* ignore */ }
                _client = null;
            }
            await Task.CompletedTask;
        }

        private void EnsureSessionDir()
        {
            var dir = Path.GetDirectoryName(_sessionPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
        }

        private static async Task<SocialTelegramSettings> GetOrCreateSettingsAsync(ApplicationDbContext db)
        {
            var s = await db.SocialTelegramSettings.FirstOrDefaultAsync(x => x.Id == 1);
            if (s != null) return s;
            s = new SocialTelegramSettings { Id = 1, UpdatedAt = DateTime.Now };
            db.SocialTelegramSettings.Add(s);
            await db.SaveChangesAsync();
            return s;
        }

        private static string NormalizePhone(string phone)
        {
            phone = phone.Trim().Replace(" ", "").Replace("-", "");
            if (phone.StartsWith("09"))
                return "+98" + phone[1..];
            if (phone.StartsWith("9") && phone.Length == 10)
                return "+98" + phone;
            if (!phone.StartsWith("+"))
                return "+" + phone;
            return phone;
        }

        private static string DescribeLoginStep(string what) => what switch
        {
            "verification_code" => "کد تأیید تلگرام را وارد کنید (پیامک یا اپ تلگرام).",
            "password" => "رمز تأیید دو مرحله‌ای (2FA) را وارد کنید.",
            "name" => "نام حساب جدید را وارد کنید (نام و نام خانوادگی).",
            _ => "اطلاعات تکمیلی ورود لازم است: " + what
        };

        private static string? ExtractPhone(string text)
        {
            var m = PhoneRx.Match(text);
            return m.Success ? m.Value : null;
        }

        private static string? ExtractPrice(string text)
        {
            var m = PriceRx.Match(text);
            if (!m.Success) return null;
            var val = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
        }

        private static string? ExtractModel(string text)
        {
            var m = ModelRx.Match(text);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        public static string? ExtractPhonePublic(string text) => ExtractPhone(text);
        public static string? ExtractPricePublic(string text) => ExtractPrice(text);
        public static string? ExtractModelPublic(string text) => ExtractModel(text);
    }

    /// <summary>Periodic sync of selected Telegram channels (public web + account).</summary>
    public class TelegramSocialSyncHostedService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<TelegramSocialSyncHostedService> _logger;

        public TelegramSocialSyncHostedService(
            IServiceScopeFactory scopeFactory,
            IConfiguration config,
            ILogger<TelegramSocialSyncHostedService> logger)
        {
            _scopeFactory = scopeFactory;
            _config = config;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Wait briefly for app + DB, then sync on a short loop
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

            var minutes = _config.GetValue("Telegram:AutoSyncMinutes", 1);
            if (minutes < 1) minutes = 1;
            if (minutes > 60) minutes = 60;
            var interval = TimeSpan.FromMinutes(minutes);

            _logger.LogInformation("Telegram auto-sync every {Minutes} minute(s)", minutes);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var svc = scope.ServiceProvider.GetRequiredService<ITelegramSocialService>();
                    var (ok, msg, saved) = await svc.SyncSelectedChannelsAsync(200);
                    if (ok && saved > 0)
                        _logger.LogInformation("Telegram auto-sync saved {Count} messages", saved);
                    else if (!ok)
                        _logger.LogDebug("Telegram auto-sync: {Msg}", msg);

                    var purged = await svc.DeleteExpiredMessagesAsync();
                    if (purged > 0)
                        _logger.LogInformation("Telegram cleanup removed {Count} old messages", purged);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Telegram background sync error");
                }

                await Task.Delay(interval, stoppingToken);
            }
        }
    }
}
