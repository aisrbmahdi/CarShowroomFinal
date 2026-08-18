using System.Text.Json;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    /// <summary>Optional local HTTP/SOCKS proxy for reaching t.me (VPN / Clash / V2Ray).</summary>
    public class TelegramHttpOptions
    {
        private readonly string _path;
        private readonly object _gate = new();
        private string? _proxyUrl;

        public TelegramHttpOptions(IWebHostEnvironment env, IConfiguration config)
        {
            var dir = Path.Combine(env.ContentRootPath, "App_Data", "telegram");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, "http-proxy.json");

            var fromConfig = config["Telegram:HttpProxy"];
            if (!string.IsNullOrWhiteSpace(fromConfig))
                _proxyUrl = fromConfig.Trim();

            LoadFromDisk();
        }

        public string? ProxyUrl
        {
            get { lock (_gate) return _proxyUrl; }
        }

        public void SetProxy(string? proxyUrl)
        {
            proxyUrl = string.IsNullOrWhiteSpace(proxyUrl) ? null : proxyUrl.Trim();
            lock (_gate)
            {
                _proxyUrl = proxyUrl;
                var json = JsonSerializer.Serialize(new { HttpProxy = proxyUrl ?? "" });
                File.WriteAllText(_path, json);
            }
        }

        private void LoadFromDisk()
        {
            try
            {
                if (!File.Exists(_path)) return;
                using var doc = JsonDocument.Parse(File.ReadAllText(_path));
                if (doc.RootElement.TryGetProperty("HttpProxy", out var p))
                {
                    var v = p.GetString();
                    if (!string.IsNullOrWhiteSpace(v))
                        _proxyUrl = v.Trim();
                    else if (File.Exists(_path))
                        _proxyUrl = null;
                }
            }
            catch
            {
                // ignore corrupt proxy file
            }
        }

        /// <summary>Common local ports used by Clash / V2RayN / Qv2ray on Windows.</summary>
        public static readonly string[] CommonLocalProxies =
        {
            "http://127.0.0.1:7890",
            "http://127.0.0.1:10809",
            "http://127.0.0.1:2080",
            "http://127.0.0.1:1080",
            "socks5://127.0.0.1:10808",
            "socks5://127.0.0.1:7891",
            "socks5://127.0.0.1:1080"
        };
    }
}
