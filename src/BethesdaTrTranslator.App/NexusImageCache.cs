using BethesdaTrTranslator.Core;
using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace BethesdaTrTranslator.App;

/// <summary>
/// Mod resimleri için Nexus sayfasının "og:image" resmini alır ve diske kaydeder (ikinci açılışta internet gerekmez).
/// Kullanıcının "Nexus'ta gözat" penceresindeki oturumunu (aynı WebView2 klasörü) kullanır; API anahtarı yoktur.
/// </summary>
internal static class NexusImageCache
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static Window? _host;
    private static WebView2? _view;
    private static DateTime _sessionFailedAt = DateTime.MinValue;

    private static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
    private static string CacheDir => Path.Combine(Root, "ModImages");

    public static string? Cached(string domain, int id)
    {
        string p = Path.Combine(CacheDir, $"{domain}_{id}.jpg");
        return File.Exists(p) && new FileInfo(p).Length > 1024 ? p : null;
    }

    /// <summary>
    /// Vortex'in kaydettiği resim adresini (Nexus CDN) doğrudan indirir ve önbelleğe yazar; sayfa/oturum gerekmez.
    /// id &gt; 0 ise Nexus önbelleğiyle aynı dosyaya yazılır (sonraki açılışta anında gelir).
    /// </summary>
    public static async Task<string?> DownloadUrlAsync(string domain, int id, string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
        string name = id > 0 ? $"{domain}_{id}.jpg"
            : UrlName(url);
        string path = Path.Combine(CacheDir, name);
        if (File.Exists(path) && new FileInfo(path).Length > 1024) return path;
        try
        {
            byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
            if (bytes.Length <= 2048) return null;
            Directory.CreateDirectory(CacheDir);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".yeni"; // yarım inen resim hiç görünmesin
            await File.WriteAllBytesAsync(temp, bytes).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
            return path;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static readonly SemaphoreSlim Parallel = new(4, 4);
    private static Task<bool>? _session;

    private static string NonePath(string domain, int id) => Path.Combine(CacheDir, $"{domain}_{id}.none");

    /// <summary>
    /// <paramref name="wanted"/> modların resim ve açıklamasını indirir; <paramref name="installedIds"/> dışında kalan (kaldırılmış)
    /// modların dosyalarını siler. Kapalı modlar da kuruludur: listede olmalıdır. Boş liste hiçbir şeyi silmez (tarama hatasına karşı).
    /// </summary>
    public static async Task SyncAsync(string domain, IReadOnlyCollection<int> installedIds, IReadOnlyCollection<int> wanted, bool allowBrowser)
    {
        if (installedIds.Count == 0) return;
        try
        {
            if (Directory.Exists(CacheDir))
                foreach (string f in Directory.EnumerateFiles(CacheDir, domain + "_*"))
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    if (int.TryParse(name.AsSpan(domain.Length + 1), out int id) && !installedIds.Contains(id))
                        try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
        }
        catch (IOException) { }
        var ask = wanted.Where(id => Cached(domain, id) == null && !HasNoPicture(domain, id) || !File.Exists(TextPath(domain, id, ".en"))).ToList();
        if (ask.Count == 0) return;
        var batch = BatchResolveAsync(domain, ask);
        lock (Batches) Batches[domain] = batch;
        await batch;
        if (allowBrowser) await Task.WhenAll(wanted.Select(id => FetchAsync(domain, id)));
    }

    /// <summary>Nexus'ta bu modun resmi olmadığı yakın zamanda öğrenildi.</summary>
    public static bool HasNoPicture(string domain, int id) =>
        File.Exists(NonePath(domain, id)) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(NonePath(domain, id))).TotalDays < 7;

    public static string? CachedUrl(string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
        string p = Path.Combine(CacheDir, UrlName(url));
        return File.Exists(p) && new FileInfo(p).Length > 1024 ? p : null;
    }

    private static string UrlName(string url) => "url_" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(url))).Substring(0, 16) + ".jpg";

    // Açıklamalar resimlerin yanında durur: ".en" Nexus'taki aslı, ".ozet" Türkçesi.
    private static string TextPath(string domain, int id, string ext, string name = "") =>
        Path.Combine(CacheDir, (id > 0 ? $"{domain}_{id}" : "yerel_" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(domain + "|" + name.ToLowerInvariant()))).Substring(0, 16)) + ext);

    private static string ReadText(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : string.Empty; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return string.Empty; }
    }

    public static string EnglishSummary(string domain, int id, string name = "") => id > 0 || name.Length > 0 ? ReadText(TextPath(domain, id, ".en", name)) : string.Empty;
    public static string TurkishSummary(string domain, int id, string name) => ReadText(TextPath(domain, id, ".ozet", name));
    public static void SaveTurkishSummary(string domain, int id, string name, string text)
    {
        try { Directory.CreateDirectory(CacheDir); File.WriteAllText(TextPath(domain, id, ".ozet", name), text); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static async Task<string> QueryAsync(object request)
    {
        string body = JsonSerializer.Serialize(request);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                using var resp = await Http.PostAsync("https://api-router.nexusmods.com/graphql", new StringContent(body, System.Text.Encoding.UTF8, "application/json")).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode) return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
            await Task.Delay(400).ConfigureAwait(false);
        }
        return string.Empty;
    }

    /// <summary>
    /// Sayfasına resim konmamış mod için aynı modun başka sayfasındaki (eski/yeni oyun sürümü, dil paketi) resim: yalnız adı
    /// aynı olan ya da bu adla başlayan mod kabul edilir. Sorgu yanıt vermediyse null, resim yoksa boş döner.
    /// </summary>
    private static async Task<string?> SisterPictureAsync(string domain, string name)
    {
        string bare = System.Text.RegularExpressions.Regex.Replace(name, @"(?i)\s+(?:SSE|SE|AE)$", string.Empty).Trim();
        if (bare.Length < 8) return string.Empty;
        string json = await QueryAsync(new
        {
            query = "query($n:String!){mods(count:20,filter:{name:{value:$n,op:WILDCARD}}){nodes{name pictureUrl game{domainName}}}}",
            variables = new { n = bare }
        }).ConfigureAwait(false);
        if (json.Length == 0) return null;
        string family = domain.StartsWith("skyrim", StringComparison.Ordinal) ? "skyrim" : domain.StartsWith("oblivion", StringComparison.Ordinal) ? "oblivion" : domain;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || !data.TryGetProperty("mods", out var mods) || !mods.TryGetProperty("nodes", out var nodes)) return null;
        return nodes.EnumerateArray()
            .Where(m => m.GetProperty("pictureUrl").ValueKind == JsonValueKind.String && (m.GetProperty("game").GetProperty("domainName").GetString() ?? "").StartsWith(family, StringComparison.Ordinal))
            .Select(m => (Name: m.GetProperty("name").GetString() ?? "", Url: m.GetProperty("pictureUrl").GetString()!))
            .Where(m => m.Name.StartsWith(bare, StringComparison.OrdinalIgnoreCase)).OrderBy(m => m.Name.Length).Select(m => m.Url).FirstOrDefault() ?? string.Empty;
    }
    public static string? CachedName(string domain, string name)
    {
        string p = TextPath(domain, 0, ".jpg", name);
        return File.Exists(p) && new FileInfo(p).Length > 1024 ? p : null;
    }

    /// <summary>Nexus numarası bilinmeyen modu (Quick Configuration, elle kopyalanan) adıyla arar; yalnız adı tutan mod kabul edilir.</summary>
    public static async Task<bool> FindByNameAsync(string domain, string name)
    {
        string none = TextPath(domain, 0, ".none", name);
        if (CachedName(domain, name) != null || File.Exists(none) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(none)).TotalDays < 7) return false;
        var words = BethesdaTrTranslator.Core.Games.ModCardTexts.SearchWords(name);
        if (words.Length == 0) return false;
        await Parallel.WaitAsync().ConfigureAwait(false);
        try
        {
            // Bitişik yazılmış adlar da bulunsun diye önce en ayırt edici sözcükle aranır.
            string longest = words.OrderByDescending(w => w.Length).First();
            var found = new List<(string Name, string Url, string Summary)>();
            foreach (string asked in new[] { string.Join(" ", words), string.Concat(words), longest }.Distinct().Where(a => a.Length > 3))
            {
                string json = await QueryAsync(new
                {
                    query = "query($n:String!,$d:String!){mods(count:50,filter:{name:{value:$n,op:WILDCARD},gameDomainName:{value:$d,op:EQUALS}}){nodes{name summary pictureUrl}}}",
                    variables = new { n = asked, d = domain }
                }).ConfigureAwait(false);
                if (json.Length == 0) return false; // ağ yok: sonra yeniden
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("mods", out var mods)) return false;
                foreach (var m in mods.GetProperty("nodes").EnumerateArray())
                    if (m.GetProperty("pictureUrl").ValueKind == JsonValueKind.String && BethesdaTrTranslator.Core.Games.ModCardTexts.SameMod(words, m.GetProperty("name").GetString() ?? ""))
                        found.Add((m.GetProperty("name").GetString()!, m.GetProperty("pictureUrl").GetString()!, m.GetProperty("summary").GetString() ?? ""));
                if (found.Count > 0) break;
            }
            Directory.CreateDirectory(CacheDir);
            if (found.Count == 0) { await File.WriteAllTextAsync(none, "yok").ConfigureAwait(false); return false; }
            var best = found.OrderBy(f => f.Name.Length).First();
            if (await DownloadUrlAsync(domain, 0, best.Url).ConfigureAwait(false) is not { } file) return false;
            File.Copy(file, TextPath(domain, 0, ".jpg", name), true);
            await File.WriteAllTextAsync(TextPath(domain, 0, ".en", name), best.Summary).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException or KeyNotFoundException or UnauthorizedAccessException) { return false; }
        finally { Parallel.Release(); }
    }

    private static readonly Dictionary<string, Task> Batches = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Nexus'un herkese açık GraphQL API'si (anahtar/oturum gerekmez): tek istekte 50 modun resim adresi gelir,
    /// resimler paralel indirilir. Resmi olmayan mod için ".none" işareti yazılır. Gizli tarayıcı yalnızca yedek yol kalır.
    /// </summary>
    private static async Task BatchResolveAsync(string domain, List<int> ids)
    {
        foreach (var chunk in ids.Chunk(50))
        {
            try
            {
                string json = await QueryAsync(new
                {
                    query = "query($ids:[CompositeDomainWithIdInput!]!){legacyModsByDomain(ids:$ids){nodes{modId name summary pictureUrl thumbnailUrl}}}",
                    variables = new { ids = chunk.Select(i => new { gameDomain = domain, modId = i }) }
                }).ConfigureAwait(false);
                if (json.Length == 0) continue;
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("data", out var data) ||
                    !data.TryGetProperty("legacyModsByDomain", out var l) || !l.TryGetProperty("nodes", out var nodes)) continue;
                var jobs = new List<Task>();
                foreach (var n in nodes.EnumerateArray())
                {
                    int id = n.GetProperty("modId").GetInt32();
                    string? url = n.TryGetProperty("pictureUrl", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()
                                : n.TryGetProperty("thumbnailUrl", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                    Directory.CreateDirectory(CacheDir);
                    await File.WriteAllTextAsync(TextPath(domain, id, ".en"), n.TryGetProperty("summary", out var s) ? s.GetString() ?? string.Empty : string.Empty).ConfigureAwait(false);
                    if (Cached(domain, id) != null) continue;
                    if (string.IsNullOrEmpty(url)) url = await SisterPictureAsync(domain, n.GetProperty("name").GetString() ?? string.Empty).ConfigureAwait(false);
                    if (url == null) continue; // yanıt yok: sonra yeniden sorulur
                    if (url.Length == 0) await File.WriteAllTextAsync(NonePath(domain, id), "yok").ConfigureAwait(false);
                    else jobs.Add(DownloadUrlAsync(domain, id, url));
                }
                await Task.WhenAll(jobs).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException or KeyNotFoundException or UnauthorizedAccessException) { }
        }
    }

    public static async Task<string?> FetchAsync(string domain, int id)
    {
        string? c = Cached(domain, id);
        if (c != null) return c;
        Task? pending; lock (Batches) Batches.TryGetValue(domain, out pending);
        if (pending != null) { try { await pending; } catch (Exception) { } c = Cached(domain, id); if (c != null) return c; }
        if (HasNoPicture(domain, id)) return null;
        // Nexus oturumu/Cloudflare bu çalıştırmada düştüyse 10 dk boyunca gizli WebView tekrar döndürülmez.
        if (DateTime.UtcNow - _sessionFailedAt < TimeSpan.FromMinutes(10)) return null;
        await Parallel.WaitAsync();
        try
        {
            if (DateTime.UtcNow - _sessionFailedAt < TimeSpan.FromMinutes(10)) return null;
            c = Cached(domain, id);
            if (c != null) return c;
            await Gate.WaitAsync();
            try { await EnsureAsync(); } finally { Gate.Release(); }
            var core = _view?.CoreWebView2;
            if (core == null) return null;
            _session ??= OpenSessionAsync(core);
            if (!await _session) { _session = null; _sessionFailedAt = DateTime.UtcNow; return null; }

            // Hızlı yol: nexusmods.com sayfasının içinden (aynı oturum/çerez) mod sayfası getirilir; sayfa açılmaz.
            string expr = "(async()=>{try{const r=await fetch('/" + domain + "/mods/" + id + "',{credentials:'include'});const t=await r.text();" +
                "const m=t.match(/property=\"og:image\"\\s+content=\"([^\"]+)\"/)||t.match(/content=\"([^\"]+)\"\\s+property=\"og:image\"/);return m?m[1]:'';}catch(e){return ''}})()";
            string req = JsonSerializer.Serialize(new { expression = expr, awaitPromise = true, returnByValue = true });
            var call = core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", req);
            if (await Task.WhenAny(call, Task.Delay(15000)) != call) return null; // takılmasın
            string res = await call;
            string url = string.Empty;
            using (var doc = JsonDocument.Parse(res))
                if (doc.RootElement.TryGetProperty("result", out var r1) && r1.TryGetProperty("value", out var v1)) url = v1.GetString() ?? string.Empty;

            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.Contains("noimage", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(CacheDir);
                if (url.Length > 0) await File.WriteAllTextAsync(NonePath(domain, id), "yok"); // modun resmi yok: tekrar tekrar sorulmaz
                return null;
            }

            byte[]? bytes = null;
            string full = url.Replace("/thumbnails/", "/");
            foreach (string candidate in new[] { full, url })
            {
                try { bytes = await Http.GetByteArrayAsync(candidate); if (bytes.Length > 2048) break; bytes = null; }
                catch (HttpRequestException) { bytes = null; }
            }
            if (bytes == null) return null;
            Directory.CreateDirectory(CacheDir);
            string path = Path.Combine(CacheDir, $"{domain}_{id}.jpg");
            await File.WriteAllBytesAsync(path, bytes);
            return path;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or JsonException
                                      or TaskCanceledException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
        finally { Parallel.Release(); }
    }

    // Nexus ana sayfasını bir kez açar (Cloudflare çerezi alınır); sonraki tüm istekler sayfa içinden yapılır.
    private static async Task<bool> OpenSessionAsync(CoreWebView2 core)
    {
        var tcs = new TaskCompletionSource<bool>();
        void Done(object? s, CoreWebView2NavigationCompletedEventArgs e) => tcs.TrySetResult(e.IsSuccess);
        core.NavigationCompleted += Done;
        try
        {
            core.Navigate("https://www.nexusmods.com/");
            if (await Task.WhenAny(tcs.Task, Task.Delay(30000)) != tcs.Task || !await tcs.Task) return false;
        }
        finally { core.NavigationCompleted -= Done; }
        for (int i = 0; i < 10; i++)
        {
            string title = JsonSerializer.Deserialize<string>(await core.ExecuteScriptAsync("document.title")) ?? string.Empty;
            if (!title.Contains("moment", StringComparison.OrdinalIgnoreCase) && !title.Contains("Just", StringComparison.OrdinalIgnoreCase)) return true;
            await Task.Delay(1500);
        }
        return false;
    }
    private static async Task EnsureAsync()
    {
        if (_view?.CoreWebView2 != null) return;
        _view = new WebView2();
        _host = new Window
        {
            Width = 900, Height = 700, Left = -5000, Top = -5000, ShowInTaskbar = false, ShowActivated = false,
            WindowStyle = WindowStyle.None, Content = _view, Owner = Application.Current?.MainWindow
        };
        _host.Show();
        string dir = Path.Combine(Root, "NexusBrowser");
        Directory.CreateDirectory(dir);
        var env = await CoreWebView2Environment.CreateAsync(null, dir);
        await _view.EnsureCoreWebView2Async(env);
    }

    public static void Shutdown()
    {
        try { _host?.Close(); } catch (InvalidOperationException) { }
        _host = null; _view = null; _session = null;
    }
}
