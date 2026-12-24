using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Supplies embedded 16:9 widescreen slide playlists per game and asynchronously refreshes
    /// newest official Steam Store screenshots/backdrops in %LocalAppData% when games receive updates.
    /// </summary>
    public sealed class LiveSteamArtworkService : IDisposable
    {
        public static string? CacheRootOverride { get; set; }
        private readonly HttpClient _http;
        private readonly string _cacheRoot;
        private readonly ConcurrentDictionary<string, ImageSource> _memCache = new(StringComparer.OrdinalIgnoreCase);

        public LiveSteamArtworkService()
        {
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "AetherTranslatorTR/2.2");
            _cacheRoot = CacheRootOverride ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "AetherTranslatorTR",
                    "LiveArtworkCache");
        }

        public List<Uri> GetBuiltInSlides(AppVisualMode mode)
        {
            string[] names = mode switch
            {
                AppVisualMode.Skyrim => new[] { "skyrim_hero.jpg" },
                AppVisualMode.Fallout4 => new[] { "fallout4_hero.jpg" },
                AppVisualMode.Fallout76 => new[] { "fallout76_hero.jpg" },
                AppVisualMode.Fallout3 => new[] { "fallout3_hero.jpg" },
                AppVisualMode.FalloutNV => new[] { "fallout_nv_hero.jpg" },
                AppVisualMode.OblivionClassic => new[] { "oblivion_classic_hero.jpg" },
                AppVisualMode.OblivionRemastered => new[] { "oblivion_remastered_hero.jpg" },
                _ => new[] { "skyrim_hero.jpg", "fallout4_hero.jpg", "fallout76_hero.jpg", "fallout_nv_hero.jpg" }
            };

            return names
                .Select(n => new Uri($"pack://application:,,,/AetherTranslatorTR;component/Assets/{n}", UriKind.Absolute))
                .ToList();
        }

        public List<Uri> GetCachedSteamSlides(AppVisualMode mode)
        {
            var dir = Path.Combine(_cacheRoot, mode.ToString());
            if (!Directory.Exists(dir)) return new List<Uri>();

            // Etkinlik görselleri (en yenisi önce) mağaza görsellerinden önce gösterilir.
            return Directory.GetFiles(dir, "event_*.jpg").OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Concat(Directory.GetFiles(dir, "live_*.jpg").Where(IsGoodWallpaper).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                .Select(f => new Uri(f, UriKind.Absolute))
                .ToList();
        }

        // Bulanık görünenleri ele: dar bannerlar (1920x620) ve düşük çözünürlük (<1600 px) kullanılmaz.
        private static bool IsGoodWallpaper(string path)
        {
            try
            {
                var f = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                double ratio = (double)f.PixelWidth / Math.Max(1, f.PixelHeight);
                return f.PixelWidth >= 1600 && ratio >= 1.5 && ratio <= 1.9;
            }
            catch { return false; }
        }

        public List<Uri> GetPortalSlides(AppVisualMode mode)
        {
            var builtIn = GetBuiltInSlides(mode);
            var cached = GetCachedSteamSlides(mode);
            return MergeSlides(mode, builtIn, cached);
        }

        /// <summary>Oyun seçme kartının arka planı küçük olduğu için eski oyunların düşük çözünürlüklü görselleri de kullanılır.</summary>
        public List<Uri> GetCardSlides(AppVisualMode mode)
        {
            var slides = GetBuiltInSlides(mode);
            string dir = Path.Combine(_cacheRoot, mode.ToString());
            if (Directory.Exists(dir))
                slides.AddRange(Directory.GetFiles(dir, "event_*.jpg").OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .Concat(Directory.GetFiles(dir, "live_*.jpg").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    .Where(IsCardImage).Select(f => new Uri(f, UriKind.Absolute)));
            return slides;
        }

        private static bool IsCardImage(string path)
        {
            try
            {
                var f = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
                double ratio = (double)f.PixelWidth / Math.Max(1, f.PixelHeight);
                return f.PixelWidth >= 800 && ratio is >= 1.2 and <= 2.4;
            }
            catch { return false; }
        }

        public ImageSource? LoadImage(Uri uri, int width = 2560)
        {
            string key = uri.ToString();
            if (_memCache.TryGetValue(key, out var cached))
                return cached;

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = uri;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                if (uri.IsFile) bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache; // aynı adla yenilenen etkinlik görseli eski kalmasın
                bmp.DecodePixelWidth = width;
                bmp.EndInit();
                bmp.Freeze();
                _memCache.TryAdd(key, bmp);
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        public async Task<IReadOnlyList<Uri>> SyncLatestFromSteamAsync(AppVisualMode mode, bool forceRefresh, CancellationToken ct)
        {
            string[] appIds = mode switch
            {
                AppVisualMode.Skyrim => new[] { "489830", "1746860" },
                AppVisualMode.Fallout4 => new[] { "377160" },
                AppVisualMode.Fallout76 => new[] { "1151340" },
                AppVisualMode.Fallout3 => new[] { "22370" },
                AppVisualMode.FalloutNV => new[] { "22380" },
                AppVisualMode.OblivionClassic => new[] { "22330" },
                AppVisualMode.OblivionRemastered => new[] { "2623190" },
                _ => Array.Empty<string>()
            };

            if (appIds.Length == 0)
                return GetBuiltInSlides(mode);

            string modeDir = Path.Combine(_cacheRoot, mode.ToString());
            Directory.CreateDirectory(modeDir);
            string stampPath = Path.Combine(modeDir, "last_sync_v3.txt"); // v3: oyunun bütün mağaza görselleri ve ek paketleri

            if (!forceRefresh && File.Exists(stampPath))
            {
                if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(stampPath)).TotalHours < 6)
                {
                    var existing = GetCachedSteamSlides(mode);
                    if (existing.Count > 0)
                        return MergeSlides(mode, GetBuiltInSlides(mode), existing);
                }
            }

            const int maxImages = 24;
            var remoteUrls = new List<string>();
            var pages = new List<string>(appIds);
            for (int page = 0; page < pages.Count && remoteUrls.Count < maxImages; page++)
            {
                ct.ThrowIfCancellationRequested();
                string appId = pages[page];
                bool addOn = page >= appIds.Length;
                // Official high-resolution key art (no HUD/UI) — the best-looking themed background Steam publishes.
                string keyArt = $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/library_hero.jpg";
                if (!addOn && !remoteUrls.Contains(keyArt, StringComparer.OrdinalIgnoreCase)) remoteUrls.Add(keyArt);
                try
                {
                    string jsonStr = await _http.GetStringAsync(
                        $"https://store.steampowered.com/api/appdetails?appids={appId}&l=english", ct);
                    using var doc = JsonDocument.Parse(jsonStr);
                    if (doc.RootElement.TryGetProperty(appId, out var appNode) &&
                        appNode.TryGetProperty("success", out var ok) && ok.GetBoolean() &&
                        appNode.TryGetProperty("data", out var data))
                    {
                        if (data.TryGetProperty("screenshots", out var shots) && shots.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var shot in shots.EnumerateArray())
                            {
                                if (shot.TryGetProperty("path_full", out var urlEl))
                                {
                                    string? u = urlEl.GetString();
                                    if (IsTrustedSteamImageUrl(u) && !remoteUrls.Contains(u!, StringComparer.OrdinalIgnoreCase))
                                        remoteUrls.Add(u!);
                                    if (remoteUrls.Count >= maxImages) break;
                                }
                            }
                        }
                        // Ana oyunun görselleri yetmezse kendi ek paketlerinin (Far Harbor, Dead Money...) mağaza görselleri eklenir.
                        if (!addOn && data.TryGetProperty("dlc", out var dlc) && dlc.ValueKind == JsonValueKind.Array)
                            foreach (var id in dlc.EnumerateArray().Take(8))
                                if (id.TryGetInt32(out int number) && !pages.Contains(number.ToString())) pages.Add(number.ToString());
                    }
                }
                catch
                {
                    // Non-fatal: fall back seamlessly to built-in curated slides
                }
            }

            var syncedUris = new List<Uri>();
            for (int i = 0; i < remoteUrls.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                string dst = Path.Combine(modeDir, $"live_{i + 1}.jpg");
                try
                {
                    using var response = await _http.GetAsync(remoteUrls[i], HttpCompletionOption.ResponseHeadersRead, ct);
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentLength is long contentLength && contentLength > 10 * 1024 * 1024)
                        continue;
                    if (response.Content.Headers.ContentType?.MediaType is string mediaType && !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                        continue;
                    byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct);
                    if (bytes.Length is > 8192 and <= 10 * 1024 * 1024 && IsJpeg(bytes))
                    {
                        string tempPath = dst + ".tmp";
                        await File.WriteAllBytesAsync(tempPath, bytes, ct);
                        File.Move(tempPath, dst, overwrite: true);
                        _memCache.TryRemove(new Uri(dst, UriKind.Absolute).ToString(), out _);
                        syncedUris.Add(new Uri(dst, UriKind.Absolute));
                    }
                }
                catch
                {
                    if (File.Exists(dst))
                        syncedUris.Add(new Uri(dst, UriKind.Absolute));
                }
            }

            if (syncedUris.Count > 0)
            {
                try { await File.WriteAllTextAsync(stampPath + ".tmp", DateTime.UtcNow.ToString("O"), ct); File.Move(stampPath + ".tmp", stampPath, overwrite: true); } catch { }
            }
            return MergeSlides(mode, GetBuiltInSlides(mode), GetCachedSteamSlides(mode));
        }

        private const string OnlineAppId = "1151340"; // Fallout 76
        private string OnlineDir => Path.Combine(_cacheRoot, nameof(AppVisualMode.Fallout76));
        public Uri? OnlineEventImage => Existing("event_1.jpg");
        public Uri? OnlineCoverImage => Existing("cover.jpg");
        private Uri? Existing(string name) => File.Exists(Path.Combine(OnlineDir, name)) ? new Uri(Path.Combine(OnlineDir, name)) : null;

        /// <summary>
        /// Fallout 76'nın Steam'deki son duyurularının geniş görsellerini ve güncel oyun kapağını indirir (hesap/anahtar istemez).
        /// Bakım ve kesinti duyuruları atlanır. Görsel değiştiyse true döner; internet yoksa eldekiler kalır.
        /// </summary>
        public async Task<bool> SyncOnlineEventArtAsync(CancellationToken ct)
        {
            Directory.CreateDirectory(OnlineDir);
            bool changed = false;
            try
            {
                using var doc = JsonDocument.Parse(await _http.GetStringAsync(
                    $"https://store.steampowered.com/events/ajaxgetpartnereventspageable/?appid={OnlineAppId}&offset=0&count=20&l=english", ct));
                string listPath = Path.Combine(OnlineDir, "events.txt");
                var urls = EventImages(doc.RootElement, 3);
                string list = string.Join("\n", urls);
                if (urls.Count > 0 && (!File.Exists(listPath) || await File.ReadAllTextAsync(listPath, ct) != list || OnlineEventImage == null))
                {
                    int saved = 0;
                    foreach (string url in urls)
                        if (await SaveImageAsync(url, Path.Combine(OnlineDir, $"event_{saved + 1}.jpg"), ct)) saved++;
                    if (saved > 0)
                    {
                        for (int i = saved + 1; i <= 3; i++) File.Delete(Path.Combine(OnlineDir, $"event_{i}.jpg"));
                        if (saved == urls.Count) await File.WriteAllTextAsync(listPath, list, ct);
                        changed = true;
                    }
                }
                string cover = Path.Combine(OnlineDir, "cover.jpg");
                if (!File.Exists(cover) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(cover)).TotalHours > 12)
                    changed |= await SaveImageAsync($"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{OnlineAppId}/library_600x900.jpg", cover, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or UnauthorizedAccessException or TaskCanceledException) { }
            return changed;
        }

        /// <summary>Duyuru listesinden en yeni farklı geniş görseller.</summary>
        internal static List<string> EventImages(JsonElement root, int max)
        {
            var urls = new List<string>();
            if (!root.TryGetProperty("events", out var events) || events.ValueKind != JsonValueKind.Array) return urls;
            foreach (var e in events.EnumerateArray())
            {
                string name = e.TryGetProperty("event_name", out var n) ? n.GetString() ?? "" : "";
                if (name.Contains("maintenance", StringComparison.OrdinalIgnoreCase) || name.Contains("upcoming update", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("Shelter", StringComparison.OrdinalIgnoreCase)) continue;
                if (!e.TryGetProperty("announcement_body", out var body) || !body.TryGetProperty("clanid", out var clan) ||
                    !e.TryGetProperty("jsondata", out var raw) || raw.GetString() is not { Length: > 0 } json) continue;
                using var data = JsonDocument.Parse(json);
                if (!data.RootElement.TryGetProperty("localized_title_image", out var images) || images.ValueKind != JsonValueKind.Array || images.GetArrayLength() == 0) continue;
                string? file = images[0].GetString();
                if (file == null || !System.Text.RegularExpressions.Regex.IsMatch(file, @"^[0-9a-f]{40}\.(?:jpg|jpeg|png)$")) continue;
                string url = $"https://clan.akamai.steamstatic.com/images/{clan}/{file}";
                if (!urls.Contains(url)) urls.Add(url);
                if (urls.Count == max) break;
            }
            return urls;
        }

        private async Task<bool> SaveImageAsync(string url, string path, CancellationToken ct)
        {
            using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 10 * 1024 * 1024) return false;
            byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct);
            bool png = bytes.Length > 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
            if (bytes.Length is <= 8192 or > 10 * 1024 * 1024 || !(png || IsJpeg(bytes))) return false;
            await File.WriteAllBytesAsync(path + ".tmp", bytes, ct);
            File.Move(path + ".tmp", path, overwrite: true);
            _memCache.TryRemove(new Uri(path).ToString(), out _);
            return true;
        }

        private static bool IsTrustedSteamImageUrl(string? value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return false;
            string host = uri.Host;
            return host.Equals("steamuserimages-a.akamaihd.net", StringComparison.OrdinalIgnoreCase) ||
                   host.Equals("shared.akamai.steamstatic.com", StringComparison.OrdinalIgnoreCase) ||
                   host.Equals("cdn.akamai.steamstatic.com", StringComparison.OrdinalIgnoreCase) ||
                   host.Equals("images.akamai.steamusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsJpeg(byte[] bytes) => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[^1] == 0xD9;

        private static List<Uri> MergeSlides(AppVisualMode mode, List<Uri> builtIn, List<Uri> live)
        {
            if (live.Count > 0) return live.ToList();
            var merged = new List<Uri>();
            if (builtIn.Count > 0) merged.Add(builtIn[0]); // keep signature hero/Vault Boy lead slide first
            merged.AddRange(live);
            for (int i = 1; i < builtIn.Count; i++)
                merged.Add(builtIn[i]);
            return merged;
        }

        public void Dispose() => _http.Dispose();
    }
}
