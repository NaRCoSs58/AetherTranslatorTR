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

    private static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherTranslatorTR");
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
            : "url_" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(url))).Substring(0, 16) + ".jpg";
        string path = Path.Combine(CacheDir, name);
        if (File.Exists(path) && new FileInfo(path).Length > 1024) return path;
        try
        {
            byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
            if (bytes.Length <= 2048) return null;
            Directory.CreateDirectory(CacheDir);
            await File.WriteAllBytesAsync(path, bytes).ConfigureAwait(false);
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
    /// <summary>Nexus bu modun resmi olmadığını son 7 günde bildirdiyse true (yeniden denemeye gerek yok).</summary>
    public static bool IsKnownNone(string domain, int id) =>
        id > 0 && File.Exists(NonePath(domain, id)) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(NonePath(domain, id))).TotalDays < 7;

    /// <summary>
    /// Kurulu modların resimlerini kendiliğinden indirir; artık kurulu olmayan modların resimlerini (ve "resim yok" işaretlerini) siler.
    /// Boş liste hiçbir şeyi silmez (tarama hatasına karşı).
    /// </summary>
    public static async Task SyncAsync(string domain, IReadOnlyCollection<int> installedIds)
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
        var batch = BatchResolveAsync(domain, installedIds.Where(id => Cached(domain, id) == null).ToList());
        lock (Batches) Batches[domain] = batch;
        await batch;
        await Task.WhenAll(installedIds.Select(id => FetchAsync(domain, id)));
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
                var body = JsonSerializer.Serialize(new
                {
                    query = "query($ids:[CompositeDomainWithIdInput!]!){legacyModsByDomain(ids:$ids){nodes{modId pictureUrl thumbnailUrl}}}",
                    variables = new { ids = chunk.Select(i => new { gameDomain = domain, modId = i }) }
                });
                string json = string.Empty;
                for (int attempt = 0; attempt < 3 && json.Length == 0; attempt++)
                {
                    try
                    {
                        using var resp = await Http.PostAsync("https://api-router.nexusmods.com/graphql",
                            new StringContent(body, System.Text.Encoding.UTF8, "application/json")).ConfigureAwait(false);
                        if (resp.IsSuccessStatusCode) json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { await Task.Delay(400).ConfigureAwait(false); }
                }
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
                    if (string.IsNullOrEmpty(url))
                    {
                        Directory.CreateDirectory(CacheDir);
                        await File.WriteAllTextAsync(NonePath(domain, id), "yok").ConfigureAwait(false);
                    }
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
        if (File.Exists(NonePath(domain, id)) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(NonePath(domain, id))).TotalDays < 7) return null;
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
