using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    public interface IOnlineTranslator
    {
        TranslationEngineMode EngineMode { get; set; }
        Task<bool> CheckInternetAsync(CancellationToken ct = default);
        Task<string> TranslateAsync(string englishText, CancellationToken ct = default);
        Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default);
    }

    public interface IContextAwareOnlineTranslator
    {
        Task<List<string>> TranslateBatchWithContextAsync(IReadOnlyList<string> englishTexts, TranslationEngineMode mode, string context, CancellationToken ct = default);
    }

    /// <summary>
    /// Ultra-fast multi-engine adaptive translation hub:
    /// - 12 isolated Bing Web LLM (usedLLM=true) sessions with HTML structured indexing
    /// - Google Clients5 Native Multi-q POST JSON Array (1:1 array, zero delimiters, immune to gtx 429)
    /// - Google Web Client-AT & Google GTX independent circuit-broken mirrors
    /// - Optional Official DeepL API v2 (Free :fx / Pro key) with native batch array support
    /// - MyMemory fallback with automatic spam/error payload firewall
    /// </summary>
    public sealed class KeylessOnlineTranslator : IOnlineTranslator, IContextAwareOnlineTranslator, IDisposable
    {
        internal const int BingChunkConcurrencyLimit = 6;

        private sealed class BingSessionSlot : IDisposable
        {
            public readonly HttpClient Client;
            public readonly SemaphoreSlim TokenLock = new(1, 1);
            public string? Key;
            public string? Token;
            public string Ig = string.Empty;
            public string Iid = "translator.5023";
            public DateTime ExpiresUtc = DateTime.MinValue;
            public long CooldownUntilTicks;
            private int _failureCount;

            public bool IsInCooldown => DateTime.UtcNow.Ticks < Interlocked.Read(ref CooldownUntilTicks);
            public void SetCooldown(TimeSpan duration) =>
                Interlocked.Exchange(ref CooldownUntilTicks, DateTime.UtcNow.Add(duration).Ticks);
            public void SetExponentialCooldown() => SetCooldown(TimeSpan.FromSeconds(
                CalculateExponentialBackoffSeconds(Interlocked.Increment(ref _failureCount), 3, 120)));
            public void ResetFailures() => Interlocked.Exchange(ref _failureCount, 0);

            public BingSessionSlot(HttpClient? sharedClient = null)
            {
                if (sharedClient != null)
                {
                    Client = sharedClient;
                }
                else
                {
                    var handler = new SocketsHttpHandler
                    {
                        UseCookies = true,
                        CookieContainer = new CookieContainer(),
                        MaxConnectionsPerServer = 10,
                        PooledConnectionLifetime = TimeSpan.FromSeconds(45),
                        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(20),
                        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
                    };
                    Client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
                    Client.DefaultRequestHeaders.UserAgent.ParseAdd(
                        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                }
            }

            public void Dispose()
            {
                TokenLock.Dispose();
                Client.Dispose();
            }
        }

        private const int BingPoolSize = 12;
        internal const int GlobalRequestConcurrencyLimit = 16;
        internal const int GoogleRequestConcurrencyLimit = 6;
        internal const int DeepLRequestConcurrencyLimit = 2;
        internal const int MyMemoryRequestConcurrencyLimit = 1;
        private const int OfficialCloudRequestConcurrencyLimit = 2;
        public const int MyMemoryAnonymousDailyCharacterLimit = 5000;
        private readonly BingSessionSlot[] _bingPool;
        private readonly HttpClient _http;
        private readonly SemaphoreSlim _globalRequestGate = new(GlobalRequestConcurrencyLimit);
        private readonly SemaphoreSlim _bingRequestGate = new(BingChunkConcurrencyLimit);
        private readonly SemaphoreSlim _googleRequestGate = new(GoogleRequestConcurrencyLimit);
        private readonly SemaphoreSlim _deepLRequestGate = new(DeepLRequestConcurrencyLimit);
        private readonly SemaphoreSlim _myMemoryRequestGate = new(MyMemoryRequestConcurrencyLimit);
        private readonly SemaphoreSlim _googleCloudRequestGate = new(OfficialCloudRequestConcurrencyLimit);
        private readonly SemaphoreSlim _azureRequestGate = new(OfficialCloudRequestConcurrencyLimit);
        private readonly object _myMemoryQuotaSync = new();
        private DateTime _myMemoryQuotaUtcDate = DateTime.UtcNow.Date;
        private int _myMemoryCharactersReservedToday;
        private Func<int, bool>? _myMemoryQuotaReservation;
        private int _poolCursor;
        private int _hybridCursor;

        // Independent circuit-breakers per endpoint (a 429 on GTX NEVER stalls Clients5 or Bing!)
        private long _clients5CooldownUntilTicks;
        private long _googleAtCooldownUntilTicks;
        private long _googleGtxCooldownUntilTicks;
        private long _myMemoryCooldownUntilTicks;
        private long _deepLCooldownUntilTicks;

        private string? _deepLApiKey;
        private string? _googleCloudApiKey;
        private string? _azureTranslatorApiKey;
        private string? _azureTranslatorRegion;
        private long _googleCloudCooldownUntilTicks;
        private long _azureCooldownUntilTicks;
        private int _googleCloudFailureCount;
        private int _azureFailureCount;
        private int _deepLFailureCount;
        private int _clients5FailureCount;
        private int _googleAtFailureCount;
        private int _googleGtxFailureCount;
        private int _myMemoryFailureCount;

        // Per-engine live telemetry counters
        private long _bingHits;
        private long _clients5Hits;
        private long _googleMirrorHits;
        private long _deepLHits;
        private long _googleCloudHits;
        private long _azureHits;
        private long _myMemoryHits;

        private const string BatchDelimiter = "\n===999===\n";
        private static readonly Regex BatchSplitRx = new(@"\s*===\s*999\s*===\s*", RegexOptions.Compiled);

        internal static int CalculateExponentialBackoffSeconds(int failureAttempt, int initialSeconds = 2, int maxSeconds = 60)
        {
            if (failureAttempt <= 0) return 0;
            int delay = Math.Max(1, initialSeconds);
            for (int i = 1; i < failureAttempt && delay < maxSeconds; i++)
                delay = delay > maxSeconds / 2 ? maxSeconds : delay * 2;
            return Math.Min(delay, maxSeconds);
        }

        private static void SetExponentialCooldown(ref long cooldownUntilTicks, ref int failureCount, int initialSeconds = 2, int maxSeconds = 60)
        {
            int attempt = Interlocked.Increment(ref failureCount);
            int seconds = CalculateExponentialBackoffSeconds(attempt, initialSeconds, maxSeconds);
            Interlocked.Exchange(ref cooldownUntilTicks, DateTime.UtcNow.AddSeconds(seconds).Ticks);
        }

        private bool IsClients5Healthy => DateTime.UtcNow.Ticks >= Interlocked.Read(ref _clients5CooldownUntilTicks);
        private bool IsGoogleAtHealthy => DateTime.UtcNow.Ticks >= Interlocked.Read(ref _googleAtCooldownUntilTicks);
        private bool IsGoogleGtxHealthy => DateTime.UtcNow.Ticks >= Interlocked.Read(ref _googleGtxCooldownUntilTicks);
        private bool IsMyMemoryHealthy => DateTime.UtcNow.Ticks >= Interlocked.Read(ref _myMemoryCooldownUntilTicks);
        private bool HasHealthyDeepLKey => !string.IsNullOrWhiteSpace(_deepLApiKey) &&
                                           DateTime.UtcNow.Ticks >= Interlocked.Read(ref _deepLCooldownUntilTicks);

        public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;

        public void Configure(string? deepLApiKey)
            => Configure(deepLApiKey, null, null, null);

        public void Configure(string? deepLApiKey, string? googleCloudApiKey, string? azureTranslatorApiKey,
            string? azureTranslatorRegion, Func<int, bool>? myMemoryQuotaReservation = null)
        {
            string? resolved = string.IsNullOrWhiteSpace(deepLApiKey)
                ? Environment.GetEnvironmentVariable("DEEPL_AUTH_KEY")
                : deepLApiKey;
            _deepLApiKey = string.IsNullOrWhiteSpace(resolved) ? null : resolved.Trim();
            _googleCloudApiKey = string.IsNullOrWhiteSpace(googleCloudApiKey)
                ? Environment.GetEnvironmentVariable("GOOGLE_TRANSLATE_API_KEY")
                : googleCloudApiKey.Trim();
            _azureTranslatorApiKey = string.IsNullOrWhiteSpace(azureTranslatorApiKey)
                ? Environment.GetEnvironmentVariable("AZURE_TRANSLATOR_KEY")
                : azureTranslatorApiKey.Trim();
            _azureTranslatorRegion = string.IsNullOrWhiteSpace(azureTranslatorRegion)
                ? Environment.GetEnvironmentVariable("AZURE_TRANSLATOR_REGION")
                : azureTranslatorRegion.Trim();
            if (myMemoryQuotaReservation != null) _myMemoryQuotaReservation = myMemoryQuotaReservation;
        }

        public async Task<string> TestDeepLConnectionAsync(string apiKey, CancellationToken ct = default)
        {
            string key = apiKey.Trim();
            if (key.Length < 20)
                return "DeepL anahtarı boş veya eksik görünüyor.";

            string url = key.EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
                ? "https://api-free.deepl.com/v2/translate"
                : "https://api.deepl.com/v2/translate";
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("DeepL-Auth-Key", key);
                req.Content = new StringContent(JsonSerializer.Serialize(new
                {
                    text = new[] { "Hello" },
                    source_lang = "EN",
                    target_lang = "TR"
                }), Encoding.UTF8, "application/json");

                using var resp = await SendWithLimitsAsync(_deepLRequestGate, () => _http.SendAsync(req, ct), ct);
                if (resp.StatusCode == HttpStatusCode.Unauthorized || resp.StatusCode == HttpStatusCode.Forbidden)
                    return "DeepL anahtarı reddedildi. Free anahtarı :fx ile bitmeli; Pro anahtarını kontrol edin.";
                if ((int)resp.StatusCode == 456)
                    return "DeepL kotası dolu. Anahtar geçerli, ancak hesap kotası yenilenmeli.";
                if (resp.StatusCode == HttpStatusCode.TooManyRequests)
                    return "DeepL geçici istek sınırına ulaştı. Biraz sonra tekrar deneyin.";
                if (!resp.IsSuccessStatusCode)
                    return $"DeepL bağlantı testi başarısız oldu (HTTP {(int)resp.StatusCode}).";

                string body = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("translations", out var translations) &&
                    translations.ValueKind == JsonValueKind.Array && translations.GetArrayLength() == 1 &&
                    translations[0].TryGetProperty("text", out var text) &&
                    TranslationQualityGuard.IsCleanApiPayload(text.GetString() ?? string.Empty))
                    return key.EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
                        ? "DeepL Free bağlantısı başarılı."
                        : "DeepL Pro bağlantısı başarılı.";
                return "DeepL yanıtı beklenen biçimde değil.";
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return "DeepL'e bağlanılamadı. İnternet, güvenlik duvarı veya zaman aşımını kontrol edin.";
            }
            catch (JsonException)
            {
                return "DeepL geçerli JSON yanıtı vermedi.";
            }
        }

        public async Task<string> TestGoogleCloudConnectionAsync(string apiKey, CancellationToken ct = default)
        {
            var result = await TryGoogleCloudBatchAsync(new[] { "Hello" }, apiKey.Trim(), ct);
            return result?.Count == 1
                ? "Google Cloud Translation bağlantısı başarılı."
                : "Google Cloud Translation testi başarısız. API etkinliğini, anahtarı ve proje kotasını kontrol edin.";
        }

        public async Task<string> TestAzureTranslatorConnectionAsync(string apiKey, string region, CancellationToken ct = default)
        {
            var result = await TryAzureTranslatorBatchAsync(new[] { "Hello" }, apiKey.Trim(), region.Trim(), ct);
            return result?.Count == 1
                ? "Azure Translator bağlantısı başarılı."
                : "Azure Translator testi başarısız. Anahtar, bölge ve kaynak kotasını kontrol edin.";
        }

        public string GetTelemetrySummary() =>
            $"BingLLM={Interlocked.Read(ref _bingHits)} | GoogleC5={Interlocked.Read(ref _clients5Hits)} | GoogleWeb={Interlocked.Read(ref _googleMirrorHits)} | GoogleCloud={Interlocked.Read(ref _googleCloudHits)} | Azure={Interlocked.Read(ref _azureHits)} | DeepL={Interlocked.Read(ref _deepLHits)} | MyMemory={Interlocked.Read(ref _myMemoryHits)}";

        public KeylessOnlineTranslator(HttpClient? httpClient = null)
        {
            Configure(null);
            _bingPool = new BingSessionSlot[BingPoolSize];
            for (int i = 0; i < BingPoolSize; i++)
                _bingPool[i] = new BingSessionSlot(httpClient);

            if (httpClient != null)
            {
                _http = httpClient;
            }
            else
            {
                var handler = new SocketsHttpHandler
                {
                    MaxConnectionsPerServer = 48,
                    PooledConnectionLifetime = TimeSpan.FromSeconds(45),
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
                };
                _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(18) };
                _http.DefaultRequestHeaders.UserAgent.ParseAdd(
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            }
        }

        private BingSessionSlot? NextAvailableBingSlot()
        {
            for (int attempt = 0; attempt < BingPoolSize; attempt++)
            {
                int idx = (int)((uint)Interlocked.Increment(ref _poolCursor) % BingPoolSize);
                if (!_bingPool[idx].IsInCooldown)
                    return _bingPool[idx];
            }
            return null;
        }

        public async Task<bool> CheckInternetAsync(CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (!NetworkInterface.GetIsNetworkAvailable())
                return false;

            // Race Clients5 Chrome mirror, Google-AT, and Bing token warm-up in parallel
            async Task<bool> ProbeClients5Async()
            {
                try
                {
                    var res = await TranslateViaGoogleClients5Async(new[] { "Hello" }, ct);
                    return res != null && res.Count == 1 && TranslationQualityGuard.IsCleanApiPayload(res[0]);
                }
                catch (OperationCanceledException) { throw; }
                catch { return false; }
            }
            var clients5Probe = ProbeClients5Async();

            async Task<bool> ProbeGoogleAtAsync()
            {
                try
                {
                    string s = await TranslateViaGoogleSingleAsync("Hello", "https://translate.google.com/translate_a/single?client=at&sl=en&tl=tr&dt=t", ct);
                    return TranslationQualityGuard.IsCleanApiPayload(s);
                }
                catch (OperationCanceledException) { throw; }
                catch { return false; }
            }
            var atProbe = ProbeGoogleAtAsync();

            var bingWarm = _bingPool.Take(3).Select(async slot =>
            {
                try
                {
                    await EnsureBingTokenAsync(slot, ct);
                    return true;
                }
                catch (OperationCanceledException) { throw; }
                catch { return false; }
            }).ToArray();

            bool[] results = await Task.WhenAll(
                clients5Probe,
                atProbe,
                Task.WhenAll(bingWarm).ContinueWith(t => t.Result.Any(x => x), ct));

            if (results.Any(r => r))
                return true;

            return false;
        }

        public Task<string> TranslateAsync(string englishText, CancellationToken ct = default) =>
            TranslateWithModeAsync(englishText, EngineMode, ct);

        private static readonly System.Threading.AsyncLocal<string?> ForcedSourceLang = new();
        private static readonly System.Threading.AsyncLocal<string?> ForcedTargetLang = new();

        /// <summary>
        /// Google bazı cümleleri ("What have you read about the \"Dragonborn\"?") hiç çevirmeden geri veriyor.
        /// Aynen dönen cümle bir kez de Bing'e sorulur.
        /// </summary>
        private async Task<List<string>> RetryEchoesAsync(IReadOnlyList<string> texts, List<string> result, CancellationToken ct)
        {
            if (EngineMode is not (TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.GoogleOnly) || result.Count != texts.Count) return result;
            var echo = Enumerable.Range(0, texts.Count).Where(i => IsSentenceEcho(texts[i], result[i])).Take(40).ToList();
            if (echo.Count == 0) return result;
            try
            {
                var again = await TranslateBatchWithModeAsync(echo.Select(i => texts[i]).ToList(), TranslationEngineMode.BingOnly, ct);
                for (int k = 0; k < echo.Count && again.Count == echo.Count; k++)
                    if (!string.IsNullOrWhiteSpace(again[k])) result[echo[k]] = again[k];
            }
            catch (HttpRequestException) { }
            catch (InvalidOperationException) { }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested) { }
            return result;
        }

        internal static bool IsSentenceEcho(string source, string? result)
        {
            if (!string.Equals(source.Trim(), result?.Trim(), StringComparison.Ordinal)) return false;
            var words = System.Text.RegularExpressions.Regex.Matches(source, @"[A-Za-z']+");
            return words.Count >= 2 && (words.Any(w => w.Length > 1 && char.IsLower(w.Value[0])) || source.TrimEnd().EndsWith('?'));
        }

        public async Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default)
        {
            // İngilizce olmayan satırlar (Rusça, Almanca, Fransızca… dil paketleri) kaynak dili otomatik algılanarak çevrilir.
            var foreign = new List<int>();
            for (int i = 0; i < englishTexts.Count; i++)
                if (ForeignLanguageDetector.IsLikelyNonEnglish(englishTexts[i])) foreign.Add(i);
            if (foreign.Count == 0)
                return await RetryEchoesAsync(englishTexts, await TranslateBatchWithModeAsync(englishTexts, EngineMode, ct), ct);
            // Parçanın çoğu yabancı dilse (dil paketi / yabancı mod), kısa satırlar ("Schwert", "Меч") da aynı dilden sayılır:
            // tek başına dili anlaşılmaz, ama yanındaki satırların diliyle birlikte doğru çevrilir.
            if (foreign.Count * 100 >= englishTexts.Count * 40)
                for (int i = 0; i < englishTexts.Count; i++)
                    if (!foreign.Contains(i) && englishTexts[i].Any(char.IsLetter) &&
                        englishTexts[i].IndexOfAny(new[] { 'ı', 'İ', 'ş', 'Ş', 'ğ', 'Ğ' }) < 0)
                        foreign.Add(i);

            var result = new string[englishTexts.Count];
            var englishIdx = Enumerable.Range(0, englishTexts.Count).Except(foreign).ToList();
            if (englishIdx.Count > 0)
            {
                var part = await TranslateBatchWithModeAsync(englishIdx.Select(i => englishTexts[i]).ToList(), EngineMode, ct);
                for (int k = 0; k < englishIdx.Count; k++) result[englishIdx[k]] = k < part.Count ? part[k] : englishTexts[englishIdx[k]];
            }
            foreach (int i in foreign)
            {
                ct.ThrowIfCancellationRequested();
                string translated = string.Empty;
                // 1) Bing, kaynak dili otomatik algılayarak
                ForcedSourceLang.Value = "auto-detect";
                try
                {
                    var b = await TranslateBatchWithModeAsync(new[] { englishTexts[i] }, TranslationEngineMode.BingOnly, ct);
                    if (b.Count == 1 && !string.IsNullOrWhiteSpace(b[0]) && !string.Equals(b[0], englishTexts[i], StringComparison.Ordinal)) translated = b[0];
                }
                catch (HttpRequestException) { }
                catch (InvalidOperationException) { }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested) { }
                finally { ForcedSourceLang.Value = null; }
                if (!string.IsNullOrWhiteSpace(translated)) { result[i] = translated; continue; }
                // 2) Google, kaynak dili otomatik
                try { translated = await TranslateViaGoogleSingleAsync(englishTexts[i], "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=tr&dt=t", ct); }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested) { }
                if (!string.IsNullOrWhiteSpace(translated) && !string.Equals(translated, englishTexts[i], StringComparison.Ordinal)) { result[i] = translated; continue; }
                // 3) Son çare: önce İngilizceye (kaynak dil otomatik), sonra İngilizceden Türkçeye; anlam yanındaki çeviriyle birlikte korunur.
                try
                {
                    ForcedSourceLang.Value = "auto-detect"; ForcedTargetLang.Value = "en";
                    string pivot = string.Empty;
                    try
                    {
                        var p = await TranslateBatchWithModeAsync(new[] { englishTexts[i] }, TranslationEngineMode.BingOnly, ct);
                        if (p.Count == 1) pivot = p[0];
                    }
                    finally { ForcedSourceLang.Value = null; ForcedTargetLang.Value = null; }
                    if (!string.IsNullOrWhiteSpace(pivot) && !string.Equals(pivot, englishTexts[i], StringComparison.Ordinal))
                    {
                        var tr = await TranslateBatchWithModeAsync(new[] { pivot }, EngineMode, ct);
                        if (tr.Count == 1 && !string.IsNullOrWhiteSpace(tr[0])) translated = tr[0];
                    }
                }
                catch (HttpRequestException) { }
                catch (InvalidOperationException) { }
                catch (TaskCanceledException) when (!ct.IsCancellationRequested) { }
                result[i] = string.IsNullOrWhiteSpace(translated) ? englishTexts[i] : translated;
            }
            return result.ToList();
        }

        public async Task<string> TranslateWithModeAsync(string englishText, TranslationEngineMode mode, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(englishText))
                return englishText;

            var batchRes = await TranslateBatchWithModeAsync(new[] { englishText }, mode, ct);
            if (batchRes.Count == 1 && TranslationQualityGuard.IsCleanApiPayload(batchRes[0]))
                return batchRes[0];

            throw new InvalidOperationException("Çeviri motorları şu anda geçici limite ulaştı; lütfen birazdan tekrar deneyin.");
        }

        public async Task<List<string>> TranslateBatchWithModeAsync(
            IReadOnlyList<string> englishTexts,
            TranslationEngineMode mode,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (englishTexts.Count == 0)
                return new List<string>();

            if (mode == TranslationEngineMode.GoogleCloudOnly)
                return await TryGoogleCloudBatchAsync(englishTexts, _googleCloudApiKey, ct)
                    ?? throw new InvalidOperationException("Google Cloud Translation kullanılamıyor. Anahtarı, bağlantıyı ve kotayı kontrol edin.");
            if (mode == TranslationEngineMode.AzureTranslatorOnly)
                return await TryAzureTranslatorBatchAsync(englishTexts, _azureTranslatorApiKey, _azureTranslatorRegion, ct)
                    ?? throw new InvalidOperationException("Azure Translator kullanılamıyor. Anahtarı, bölgeyi, bağlantıyı ve kotayı kontrol edin.");
            if (mode == TranslationEngineMode.DeepLOnly)
                return await TryDeepLOfficialBatchAsync(englishTexts, ct)
                    ?? throw new InvalidOperationException("DeepL kullanılamıyor. Anahtarı, bağlantıyı ve kotayı kontrol edin.");

            // Auto mode must never generate paid usage: DeepL is used only after explicit selection.
            // Kullanıcı kendi DeepL anahtarını girdiyse (açık izin) otomatik modda da kullanılır; kota dolunca sağlıklı sayılmaz ve diğer motorlara geçilir.
            bool useDeepL = mode is TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.AutoMultiEngine && HasHealthyDeepLKey;
            bool allowBing = mode is TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.BingOnly;
            bool allowGoogle = mode is TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.GoogleOnly or TranslationEngineMode.LingvaAndMyMemory;
            bool allowMyMemory = mode is TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.LingvaAndMyMemory;

            // 1. Official DeepL API v2 when configured & prioritized
            if (useDeepL)
            {
                var dlRes = await TryDeepLOfficialBatchAsync(englishTexts, ct);
                if (dlRes != null) return dlRes;
            }

            // Otomatik mod: kullanıcı anahtar girdiyse Google Cloud / Azure da dahil edilir; anahtar yoksa atlanır.
            if (mode == TranslationEngineMode.AutoMultiEngine)
            {
                if (!string.IsNullOrWhiteSpace(_googleCloudApiKey))
                {
                    var gcRes = await TryGoogleCloudBatchAsync(englishTexts, _googleCloudApiKey, ct);
                    if (gcRes != null) return gcRes;
                }
                if (!string.IsNullOrWhiteSpace(_azureTranslatorApiKey))
                {
                    var azRes = await TryAzureTranslatorBatchAsync(englishTexts, _azureTranslatorApiKey, _azureTranslatorRegion, ct);
                    if (azRes != null) return azRes;
                }
            }

            // 2. Load-balanced alternation across Bing LLM Pool & Google Clients5 Native Array in Hybrid mode
            //    so neither endpoint receives 100% of burst traffic alone!
            // Ölçüm (docs/CEVIRI_MOTORU_TESTI.md): Clients5 ~12 satır/sn, Bing ~2 satır/sn. Clients5 sağlıklı ve
            // yavaşlatılmamışken önce o denenir; yalnızca Google kısıtlama (pacing) altındayken yük Bing ile paylaşılır.
            bool preferBingFirst = ShouldPreferBingFirst(mode, allowBing, allowGoogle);

            if (preferBingFirst)
            {
                var bRes = await TryBingHtmlBatchAsync(englishTexts, ct);
                if (bRes != null) return bRes;
            }

            // 3. Google Clients5 Chrome Native Multi-q POST JSON Array (zero delimiters!)
            if (allowGoogle && IsClients5Healthy && mode != TranslationEngineMode.BingOnly)
            {
                var c5Res = await TryGoogleClients5BatchAsync(englishTexts, mode, ct);
                if (c5Res != null) return c5Res;
            }

            // 4. Bing Web LLM Pool fallback if Google Clients5 didn't fire or failed
            if (allowBing && !preferBingFirst)
            {
                var bRes = await TryBingHtmlBatchAsync(englishTexts, ct);
                if (bRes != null) return bRes;
            }

            // 5. Optional DeepL secondary (if in AutoMultiEngine with key present)
            if (useDeepL && mode == TranslationEngineMode.AutoMultiEngine)
            {
                var dlRes = await TryDeepLOfficialBatchAsync(englishTexts, ct);
                if (dlRes != null) return dlRes;
            }

            // 6. Independent Google AT & GTX mirrors (newline-joined fast batches)
            if (allowGoogle)
            {
                if (IsGoogleAtHealthy)
                {
                    var atRes = await TryGoogleNewlineBatchAsync(
                        englishTexts,
                        "https://translate.google.com/translate_a/single?client=at&sl=en&tl=tr&dt=t",
                        isGtxEndpoint: false,
                        ct);
                    if (atRes != null) return atRes;
                }

                if (IsGoogleGtxHealthy)
                {
                    var gtxRes = await TryGoogleNewlineBatchAsync(
                        englishTexts,
                        "https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=tr&dt=t",
                        isGtxEndpoint: true,
                        ct);
                    if (gtxRes != null) return gtxRes;

                    bool noSentinelCollision = englishTexts.All(t => !t.Contains("===999===", StringComparison.Ordinal));
                    int totalWithDelims = englishTexts.Sum(t => t.Length + 11);
                    if (noSentinelCollision && totalWithDelims < 2400)
                    {
                        var delimRes = await TryGoogleDelimitedBatchAsync(englishTexts, ct);
                        if (delimRes != null) return delimRes;
                    }
                }
            }

            // 7. Compact MyMemory batch fallback
            if (allowMyMemory && IsMyMemoryHealthy && englishTexts.Count <= 6)
            {
                bool noSentCol = englishTexts.All(t => !t.Contains("===999===", StringComparison.Ordinal));
                int totalChars = englishTexts.Sum(t => t.Length + 11);
                if (noSentCol && totalChars < 420)
                {
                    try
                    {
                        string joined = string.Join(" | ===999=== | ", englishTexts);
                        string translatedJoined = await TranslateViaMyMemorySingleAsync(joined, ct);
                        var parts = Regex.Split(translatedJoined, @"\s*\|\s*===\s*999\s*===\s*\|\s*|===\s*999\s*===")
                            .Select(p => p.Trim())
                            .Where(p => TranslationQualityGuard.IsCleanApiPayload(p))
                            .ToList();

                        if (parts.Count == englishTexts.Count)
                        {
                            Interlocked.Add(ref _myMemoryHits, parts.Count);
                            return parts;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests || hex.StatusCode == HttpStatusCode.Forbidden)
                    {
                        SetExponentialCooldown(ref _myMemoryCooldownUntilTicks, ref _myMemoryFailureCount, 5, 120);
                    }
                    catch { SetExponentialCooldown(ref _myMemoryCooldownUntilTicks, ref _myMemoryFailureCount, 5, 120); }
                }
            }

            // 8. Binary split cleanly if multi-item batch failed (never crash whole batch!)
            if (englishTexts.Count >= 4)
            {
                int mid = englishTexts.Count / 2;
                // Failed batches can recurse down to individual strings. Keep the split
                // sequential so endpoint failures do not multiply concurrent requests.
                var left = await TranslateBatchWithModeAsync(englishTexts.Take(mid).ToList(), mode, ct);
                var right = await TranslateBatchWithModeAsync(englishTexts.Skip(mid).ToList(), mode, ct);
                var merged = new List<string>(left.Count + right.Count);
                merged.AddRange(left);
                merged.AddRange(right);
                return merged;
            }

            // 9. Single-item resilient fallback chain across EVERY available healthy endpoint
            var singleResults = new List<string>(englishTexts.Count);
            foreach (string item in englishTexts)
            {
                ct.ThrowIfCancellationRequested();
                singleResults.Add(await TranslateSingleResilientAsync(item, mode, ct));
            }
            return singleResults;
        }

        internal bool ShouldPreferBingFirst(TranslationEngineMode mode, bool allowBing, bool allowGoogle)
        {
            if (mode == TranslationEngineMode.BingOnly) return true;
            if (!allowBing || !allowGoogle) return false;
            if (!IsClients5Healthy) return true;
            if (Volatile.Read(ref _clients5IntervalMs) <= 0) return false;
            return (Interlocked.Increment(ref _hybridCursor) & 1) == 0;
        }

        /// <summary>Test kancası: Clients5 kısıtlama/hata durumunu taklit eder.</summary>
        internal void SimulateClients5FailureForTest(bool throttled) => Clients5Failed(throttled);

        public async Task<List<string>> TranslateBatchWithContextAsync(IReadOnlyList<string> englishTexts, TranslationEngineMode mode, string context, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            string safeContext = context.Length > 8000 ? context[..8000] : context;
            if (mode == TranslationEngineMode.DeepLOnly)
                return await TryDeepLOfficialBatchAsync(englishTexts, ct, safeContext)
                    ?? throw new InvalidOperationException("DeepL bağlamsal isteği başarısız; çeviri tamamlanmadı.");
            if (mode == TranslationEngineMode.DeepLAndHybrid)
            {
                var result = await TryDeepLOfficialBatchAsync(englishTexts, ct, safeContext);
                if (result != null) return result;
                return await TranslateBatchWithModeAsync(englishTexts, TranslationEngineMode.AutoMultiEngine, ct);
            }

            // Google, Bing and MyMemory receive no synthetic context parameter.
            return await TranslateBatchWithModeAsync(englishTexts, mode, ct);
        }

        private async Task<string> TranslateSingleResilientAsync(string text, TranslationEngineMode mode, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text;

            bool allowDeepL = mode is TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.DeepLOnly;
            bool allowGoogle = mode is TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.GoogleOnly or TranslationEngineMode.LingvaAndMyMemory;
            bool allowBing = mode is TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.BingOnly;
            bool allowMyMemory = mode is TranslationEngineMode.AutoMultiEngine or TranslationEngineMode.DeepLAndHybrid or TranslationEngineMode.LingvaAndMyMemory;

            if (allowDeepL && HasHealthyDeepLKey)
            {
                var dl = await TryDeepLOfficialBatchAsync(new[] { text }, ct);
                if (dl != null && dl.Count == 1 && TranslationQualityGuard.IsCleanApiPayload(dl[0]))
                    return dl[0];
            }

            if (allowGoogle && IsClients5Healthy)
            {
                try
                {
                    var c5 = await TranslateViaGoogleClients5Async(new[] { text }, ct);
                    if (c5 != null && c5.Count == 1 && TranslationQualityGuard.IsCleanApiPayload(c5[0]))
                    {
                        Interlocked.Increment(ref _clients5Hits);
                        Interlocked.Exchange(ref _clients5FailureCount, 0);
                        return c5[0];
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests || hex.StatusCode == HttpStatusCode.Forbidden)
                {
                    Clients5Failed(throttled: true);
                }
                catch { Clients5Failed(throttled: false); }
            }

            var slot = allowBing ? NextAvailableBingSlot() : null;
            if (slot != null)
            {
                try
                {
                    string b = await TranslateViaBingChunkedAsync(text, slot, ct);
                    if (TranslationQualityGuard.IsCleanApiPayload(b))
                    {
                        Interlocked.Increment(ref _bingHits);
                        return b;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    slot.SetExponentialCooldown();
                }
                catch { slot.SetExponentialCooldown(); }
            }

            if (allowGoogle && IsGoogleAtHealthy)
            {
                try
                {
                    string gat = await TranslateViaGoogleSingleAsync(text, "https://translate.google.com/translate_a/single?client=at&sl=en&tl=tr&dt=t", ct);
                    if (TranslationQualityGuard.IsCleanApiPayload(gat))
                    {
                        Interlocked.Increment(ref _googleMirrorHits);
                        return gat;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    SetExponentialCooldown(ref _googleAtCooldownUntilTicks, ref _googleAtFailureCount);
                }
                catch { SetExponentialCooldown(ref _googleAtCooldownUntilTicks, ref _googleAtFailureCount); }
            }

            if (allowMyMemory && IsMyMemoryHealthy)
            {
                try
                {
                    string mm = await TranslateViaMyMemoryChunkedAsync(text, ct);
                    if (TranslationQualityGuard.IsCleanApiPayload(mm))
                    {
                        Interlocked.Increment(ref _myMemoryHits);
                        return mm;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch { SetExponentialCooldown(ref _myMemoryCooldownUntilTicks, ref _myMemoryFailureCount, 5, 120); }
            }

            throw new InvalidOperationException($"Tüm çeviri motorları meşgul (metin uzunluğu: {text.Length}).");
        }

        private async Task<List<string>?> TryGoogleCloudBatchAsync(IReadOnlyList<string> texts, string? apiKey, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(apiKey) || texts.Count == 0 || texts.Count > 50 || texts.Sum(t => t.Length) > 4600 ||
                DateTime.UtcNow.Ticks < Interlocked.Read(ref _googleCloudCooldownUntilTicks)) return null;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "https://translation.googleapis.com/language/translate/v2");
                req.Headers.TryAddWithoutValidation("X-Goog-Api-Key", apiKey);
                req.Content = new StringContent(JsonSerializer.Serialize(new { q = texts, source = "en", target = "tr", format = "text" }), Encoding.UTF8, "application/json");
                using var resp = await SendWithLimitsAsync(_googleCloudRequestGate, () => _http.SendAsync(req, ct), ct);
                if (!resp.IsSuccessStatusCode)
                {
                    if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500 ||
                        resp.StatusCode == HttpStatusCode.Unauthorized || resp.StatusCode == HttpStatusCode.Forbidden)
                        SetExponentialCooldown(ref _googleCloudCooldownUntilTicks, ref _googleCloudFailureCount);
                    return null;
                }
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                if (!doc.RootElement.TryGetProperty("data", out var data) || !data.TryGetProperty("translations", out var translations) ||
                    translations.ValueKind != JsonValueKind.Array || translations.GetArrayLength() != texts.Count)
                {
                    SetExponentialCooldown(ref _googleCloudCooldownUntilTicks, ref _googleCloudFailureCount);
                    return null;
                }
                var output = translations.EnumerateArray()
                    .Select(item => item.TryGetProperty("translatedText", out var value) ? WebUtility.HtmlDecode(value.GetString() ?? string.Empty).Trim() : string.Empty)
                    .ToList();
                if (output.Any(t => !TranslationQualityGuard.IsCleanApiPayload(t)))
                {
                    SetExponentialCooldown(ref _googleCloudCooldownUntilTicks, ref _googleCloudFailureCount);
                    return null;
                }
                Interlocked.Add(ref _googleCloudHits, output.Count);
                Interlocked.Exchange(ref _googleCloudFailureCount, 0);
                return output;
            }
            catch (OperationCanceledException) { throw; }
            catch { SetExponentialCooldown(ref _googleCloudCooldownUntilTicks, ref _googleCloudFailureCount); return null; }
        }

        private async Task<List<string>?> TryAzureTranslatorBatchAsync(IReadOnlyList<string> texts, string? apiKey, string? region, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(apiKey) || texts.Count == 0 || texts.Count > 50 || texts.Sum(t => t.Length) > 4600 ||
                DateTime.UtcNow.Ticks < Interlocked.Read(ref _azureCooldownUntilTicks)) return null;
            try
            {
                const string url = "https://api.cognitive.microsofttranslator.com/translate?api-version=2026-06-06";
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", apiKey);
                if (!string.IsNullOrWhiteSpace(region)) req.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Region", region);
                var inputs = texts.Select(text => new
                {
                    text,
                    language = "en",
                    targets = new[] { new { language = "tr" } }
                });
                req.Content = new StringContent(JsonSerializer.Serialize(new { inputs }), Encoding.UTF8, "application/json");
                using var resp = await SendWithLimitsAsync(_azureRequestGate, () => _http.SendAsync(req, ct), ct);
                if (!resp.IsSuccessStatusCode)
                {
                    if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode >= 500 ||
                        resp.StatusCode == HttpStatusCode.Unauthorized || resp.StatusCode == HttpStatusCode.Forbidden)
                        SetExponentialCooldown(ref _azureCooldownUntilTicks, ref _azureFailureCount);
                    return null;
                }
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                if (!doc.RootElement.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != texts.Count)
                {
                    SetExponentialCooldown(ref _azureCooldownUntilTicks, ref _azureFailureCount);
                    return null;
                }
                var output = new List<string>(texts.Count);
                foreach (var item in value.EnumerateArray())
                {
                    if (!item.TryGetProperty("translations", out var translations) || translations.ValueKind != JsonValueKind.Array ||
                        translations.GetArrayLength() != 1 || !translations[0].TryGetProperty("text", out var text))
                    {
                        SetExponentialCooldown(ref _azureCooldownUntilTicks, ref _azureFailureCount);
                        return null;
                    }
                    output.Add((text.GetString() ?? string.Empty).Trim());
                }
                if (output.Any(t => !TranslationQualityGuard.IsCleanApiPayload(t)))
                {
                    SetExponentialCooldown(ref _azureCooldownUntilTicks, ref _azureFailureCount);
                    return null;
                }
                Interlocked.Add(ref _azureHits, output.Count);
                Interlocked.Exchange(ref _azureFailureCount, 0);
                return output;
            }
            catch (OperationCanceledException) { throw; }
            catch { SetExponentialCooldown(ref _azureCooldownUntilTicks, ref _azureFailureCount); return null; }
        }

        private async Task<List<string>?> TryDeepLOfficialBatchAsync(IReadOnlyList<string> texts, CancellationToken ct, string? context = null)
        {
            if (!HasHealthyDeepLKey || texts.Count == 0 || texts.Count > 50)
                return null;

            string key = _deepLApiKey!;
            string url = key.EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
                ? "https://api-free.deepl.com/v2/translate"
                : "https://api.deepl.com/v2/translate";

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("DeepL-Auth-Key", key);
                object payloadObj = context == null
                    ? new { text = texts, source_lang = "EN", target_lang = "TR" }
                    : new { text = texts, source_lang = "EN", target_lang = "TR", context };
                string jsonBody = JsonSerializer.Serialize(payloadObj);
                req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using var resp = await SendWithLimitsAsync(_deepLRequestGate, () => _http.SendAsync(req, ct), ct);
                if (resp.StatusCode == HttpStatusCode.TooManyRequests || (int)resp.StatusCode == 456 || resp.StatusCode == HttpStatusCode.Forbidden)
                {
                    // 456 = aylık kota dolu: saatlerce boşuna denemeyip diğer motorlara geç (1 saat sonra tekrar bak).
                    if ((int)resp.StatusCode == 456)
                        Interlocked.Exchange(ref _deepLCooldownUntilTicks, DateTime.UtcNow.AddHours(1).Ticks);
                    else
                        SetExponentialCooldown(ref _deepLCooldownUntilTicks, ref _deepLFailureCount, 5, 120);
                    return null;
                }
                resp.EnsureSuccessStatusCode();

                string respJson = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(respJson);
                if (doc.RootElement.TryGetProperty("translations", out var arr) &&
                    arr.ValueKind == JsonValueKind.Array &&
                    arr.GetArrayLength() == texts.Count)
                {
                    var outList = new List<string>(texts.Count);
                    foreach (var el in arr.EnumerateArray())
                    {
                        string tr = el.TryGetProperty("text", out var tProp) ? (tProp.GetString() ?? string.Empty).Trim() : string.Empty;
                        if (!TranslationQualityGuard.IsCleanApiPayload(tr))
                        {
                            SetExponentialCooldown(ref _deepLCooldownUntilTicks, ref _deepLFailureCount, 5, 120);
                            return null;
                        }
                        outList.Add(tr);
                    }
                    Interlocked.Add(ref _deepLHits, outList.Count);
                    Interlocked.Exchange(ref _deepLFailureCount, 0);
                    return outList;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                SetExponentialCooldown(ref _deepLCooldownUntilTicks, ref _deepLFailureCount, 5, 120);
            }
            return null;
        }

        private async Task<List<string>?> TryGoogleClients5BatchAsync(IReadOnlyList<string> texts, TranslationEngineMode mode, CancellationToken ct)
        {
            if (texts.Count == 0 || texts.Count > 64)
                return null;
            int totalChars = texts.Sum(t => t.Length);
            if (totalChars > 5000)
            {
                DiagLog?.Invoke($"clients5 skipped: batch too large items={texts.Count} chars={totalChars}");
                return null;
            }

            try
            {
                var res = await TranslateViaGoogleClients5Async(texts, ct);
                if (res != null && res.Count == texts.Count)
                {
                    var bad = new List<int>();
                    for (int i = 0; i < res.Count; i++)
                    {
                        if (!string.IsNullOrWhiteSpace(texts[i]) && !TranslationQualityGuard.IsCleanApiPayload(res[i]))
                            bad.Add(i);
                    }

                    if (bad.Count == 0)
                    {
                        Interlocked.Add(ref _clients5Hits, res.Count);
                        Interlocked.Exchange(ref _clients5FailureCount, 0);
                        return res;
                    }

                    // One unusable answer must not discard the other 63: keep the clean ones and send only the
                    // bad ones down the normal engine chain (each retry is a strictly smaller batch).
                    DiagLog?.Invoke($"clients5 unclean {bad.Count}/{texts.Count}: '{Snip(texts[bad[0]])}' => '{Snip(res[bad[0]])}'");
                    if (bad.Count < texts.Count)
                    {
                        var redo = await TranslateBatchWithModeAsync(bad.Select(i => texts[i]).ToList(), mode, ct);
                        if (redo.Count == bad.Count)
                        {
                            for (int k = 0; k < bad.Count; k++) res[bad[k]] = redo[k];
                            Interlocked.Add(ref _clients5Hits, texts.Count - bad.Count);
                            Interlocked.Exchange(ref _clients5FailureCount, 0);
                            return res;
                        }
                    }
                    return null;
                }
                DiagLog?.Invoke($"clients5 unexpected response shape items={texts.Count} got={(res == null ? "null" : res.Count.ToString())}");
            }
            catch (OperationCanceledException) { throw; }
            catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests || hex.StatusCode == HttpStatusCode.Forbidden)
            {
                DiagLog?.Invoke($"clients5 batch HTTP {(int?)hex.StatusCode} items={texts.Count} chars={texts.Sum(t => t.Length)} failures={_clients5FailureCount + 1} paceMs={_clients5IntervalMs}");
                Clients5Failed(throttled: true);
            }
            catch (Exception ex)
            {
                DiagLog?.Invoke($"clients5 batch {ex.GetType().Name}: {ex.Message} items={texts.Count} chars={texts.Sum(t => t.Length)} failures={_clients5FailureCount + 1}");
                Clients5Failed(throttled: false);
            }
            return null;
        }

        // ── Adaptive pacing for clients5 ─────────────────────────────────────────────────────────
        // Without pacing, every worker fires the instant a cooldown ends, trips the limit again and the
        // cooldown doubles up to its maximum, leaving traffic on slow Bing. Instead: after a throttle
        // answer, space request starts out (interval doubles up to 3 s); it relaxes after steady success.
        private long _clients5NextSlotTicks;
        private int _clients5IntervalMs;
        internal int Clients5PaceMsForTest => Volatile.Read(ref _clients5IntervalMs);
        private int _clients5SuccessStreak;

        private async Task PaceClients5Async(CancellationToken ct)
        {
            int interval = Volatile.Read(ref _clients5IntervalMs);
            if (interval <= 0) return;
            long step = interval * TimeSpan.TicksPerMillisecond;
            long mine;
            while (true)
            {
                long cur = Interlocked.Read(ref _clients5NextSlotTicks);
                long start = Math.Max(cur, DateTime.UtcNow.Ticks);
                if (Interlocked.CompareExchange(ref _clients5NextSlotTicks, start + step, cur) == cur) { mine = start; break; }
            }
            long wait = mine - DateTime.UtcNow.Ticks;
            if (wait > 0) await Task.Delay(TimeSpan.FromTicks(wait), ct);
        }

        private void Clients5RequestSucceeded()
        {
            if (Volatile.Read(ref _clients5IntervalMs) <= 0) return;
            if (Interlocked.Increment(ref _clients5SuccessStreak) < 20) return;
            Interlocked.Exchange(ref _clients5SuccessStreak, 0);
            int cur = Volatile.Read(ref _clients5IntervalMs);
            int next = cur * 3 / 4;
            Interlocked.Exchange(ref _clients5IntervalMs, next < 100 ? 0 : next);
        }

        private void Clients5Failed(bool throttled)
        {
            if (throttled)
            {
                int cur = Volatile.Read(ref _clients5IntervalMs);
                Interlocked.Exchange(ref _clients5IntervalMs, cur <= 0 ? 250 : Math.Min(3000, cur * 2));
                Interlocked.Exchange(ref _clients5SuccessStreak, 0);
            }
            // Max cooldown 20 s (was 60 s): pacing now limits the retry rate, so long idle waits only push
            // traffic onto the much slower Bing path.
            SetExponentialCooldown(ref _clients5CooldownUntilTicks, ref _clients5FailureCount, 2, 20);
        }

        /// <summary>Diagnostics hook (live tests): receives engine failure reasons. Null in production.</summary>
        internal static Action<string>? DiagLog;

        private static string Snip(string? s) =>
            s == null ? "<null>" : (s.Length > 60 ? s.Substring(0, 60) : s).Replace("\r", " ").Replace("\n", " ");

        private async Task<List<string>?> TranslateViaGoogleClients5Async(IReadOnlyList<string> texts, CancellationToken ct)
        {
            const string url = "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=en&tl=tr";
            var formPairs = new List<KeyValuePair<string, string>>(texts.Count);
            foreach (string t in texts)
                formPairs.Add(new KeyValuePair<string, string>("q", string.IsNullOrEmpty(t) ? " " : t));

            using var content = new FormUrlEncodedContent(formPairs);
            await PaceClients5Async(ct);
            using var resp = await SendWithLimitsAsync(_googleRequestGate, () => _http.PostAsync(url, content, ct), ct);
            resp.EnsureSuccessStatusCode();
            Clients5RequestSucceeded();
            string json = await resp.Content.ReadAsStringAsync(ct);

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() != texts.Count)
                return null;

            var list = new List<string>(texts.Count);
            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                if (elem.ValueKind == JsonValueKind.String)
                {
                    list.Add((elem.GetString() ?? string.Empty).Trim());
                }
                else if (elem.ValueKind == JsonValueKind.Array && elem.GetArrayLength() > 0)
                {
                    list.Add((elem[0].GetString() ?? string.Empty).Trim());
                }
                else
                {
                    return null;
                }
            }
            return list;
        }

        private async Task<List<string>?> TryGoogleNewlineBatchAsync(
            IReadOnlyList<string> englishTexts,
            string endpointUrl,
            bool isGtxEndpoint,
            CancellationToken ct)
        {
            var singleLines = new string[englishTexts.Count];
            int totalChars = 0;
            for (int i = 0; i < englishTexts.Count; i++)
            {
                string s = englishTexts[i].Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
                if (s.Length == 0) s = " ";
                singleLines[i] = s;
                totalChars += s.Length + 1;
            }

            if (totalChars > 4800)
                return null;

            try
            {
                string payload = string.Join('\n', singleLines);
                string translated = await TranslateViaGoogleSingleAsync(payload, endpointUrl, ct);
                if (!TranslationQualityGuard.IsCleanApiPayload(translated))
                    return null;

                string[] lines = translated.TrimEnd('\r', '\n').Split('\n');
                if (lines.Length == englishTexts.Count)
                {
                    for (int i = 0; i < lines.Length; i++)
                    {
                        lines[i] = lines[i].Trim();
                        if ((string.IsNullOrWhiteSpace(lines[i]) && !string.IsNullOrWhiteSpace(englishTexts[i])) ||
                            !TranslationQualityGuard.IsCleanApiPayload(lines[i]))
                            return null;
                    }
                    Interlocked.Add(ref _googleMirrorHits, lines.Length);
                    if (isGtxEndpoint) Interlocked.Exchange(ref _googleGtxFailureCount, 0);
                    else Interlocked.Exchange(ref _googleAtFailureCount, 0);
                    return lines.ToList();
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests || hex.StatusCode == HttpStatusCode.Forbidden)
            {
                if (isGtxEndpoint)
                    SetExponentialCooldown(ref _googleGtxCooldownUntilTicks, ref _googleGtxFailureCount, 5, 120);
                else
                    SetExponentialCooldown(ref _googleAtCooldownUntilTicks, ref _googleAtFailureCount, 5, 120);
            }
            catch
            {
                if (isGtxEndpoint) SetExponentialCooldown(ref _googleGtxCooldownUntilTicks, ref _googleGtxFailureCount, 5, 120);
                else SetExponentialCooldown(ref _googleAtCooldownUntilTicks, ref _googleAtFailureCount, 5, 120);
            }

            return null;
        }

        private async Task<List<string>?> TryGoogleDelimitedBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct)
        {
            try
            {
                string joined = string.Join(BatchDelimiter, englishTexts);
                string translatedJoined = await TranslateViaGoogleSingleAsync(
                    joined,
                    "https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=tr&dt=t",
                    ct);
                var parts = BatchSplitRx.Split(translatedJoined)
                    .Select(p => p.Trim())
                    .Where(p => TranslationQualityGuard.IsCleanApiPayload(p))
                    .ToList();

                if (parts.Count == englishTexts.Count)
                {
                    Interlocked.Add(ref _googleMirrorHits, parts.Count);
                    Interlocked.Exchange(ref _googleGtxFailureCount, 0);
                    return parts;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests)
            {
                SetExponentialCooldown(ref _googleGtxCooldownUntilTicks, ref _googleGtxFailureCount, 5, 120);
            }
            catch { SetExponentialCooldown(ref _googleGtxCooldownUntilTicks, ref _googleGtxFailureCount, 5, 120); }

            return null;
        }

        private async Task<List<string>?> TryBingHtmlBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct)
        {
            var sbHtml = new StringBuilder(980);
            for (int i = 0; i < englishTexts.Count; i++)
            {
                if (i > 0) sbHtml.Append('\n');
                sbHtml.Append($"<i>{i}</i>{WebUtility.HtmlEncode(englishTexts[i])}");
                if (sbHtml.Length > 970) return null;
            }

            string encodedPayload = sbHtml.ToString();
            var slot = NextAvailableBingSlot();
            if (slot == null) return null;

            try
            {
                string translatedHtml = await TranslateViaBingSingleAsync(encodedPayload, slot, ct, textType: "html");
                var matches = Regex.Matches(translatedHtml, @"<i>\s*(\d+)\s*</i>(.*?)(?=<i>\s*\d+\s*</i>|$)", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (matches.Count == englishTexts.Count)
                {
                    var mapped = new string[englishTexts.Count];
                    bool valid = true;
                    foreach (Match m in matches)
                    {
                        if (!int.TryParse(m.Groups[1].Value, out int idx) || idx < 0 || idx >= englishTexts.Count)
                        {
                            valid = false;
                            break;
                        }
                        string rawSegment = WebUtility.HtmlDecode(m.Groups[2].Value);
                        rawSegment = Regex.Replace(rawSegment, @"<br\s*/?>|</?p>", string.Empty, RegexOptions.IgnoreCase).Trim();
                        if (!TranslationQualityGuard.IsCleanApiPayload(rawSegment))
                        {
                            valid = false;
                            break;
                        }
                        mapped[idx] = rawSegment;
                    }

                    if (valid)
                    {
                        Interlocked.Add(ref _bingHits, mapped.Length);
                        return mapped.ToList();
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (HttpRequestException hex) when (hex.StatusCode == HttpStatusCode.TooManyRequests)
            {
                slot.SetExponentialCooldown();
            }
                catch { slot.SetExponentialCooldown(); }

            return null;
        }

        private async Task EnsureBingTokenAsync(BingSessionSlot slot, CancellationToken ct)
        {
            if (slot.Key != null && slot.Token != null && DateTime.UtcNow < slot.ExpiresUtc)
                return;

            await slot.TokenLock.WaitAsync(ct);
            try
            {
                if (slot.Key != null && slot.Token != null && DateTime.UtcNow < slot.ExpiresUtc)
                    return;

                using var resp = await SendWithLimitsAsync(_bingRequestGate, () => slot.Client.GetAsync("https://www.bing.com/translator", ct), ct);
                resp.EnsureSuccessStatusCode();
                string html = await resp.Content.ReadAsStringAsync(ct);

                var m = Regex.Match(html, @"params_AbusePreventionHelper\s*=\s*\[(\d+),""([^""]+)""");
                if (!m.Success)
                {
                    slot.SetExponentialCooldown();
                    throw new InvalidOperationException("Bing Translator oturumu alınamadı.");
                }

                slot.Key = m.Groups[1].Value;
                slot.Token = m.Groups[2].Value;
                var mIg = Regex.Match(html, @"IG:""([^""]+)""");
                slot.Ig = mIg.Success ? mIg.Groups[1].Value : string.Empty;
                var mIid = Regex.Match(html, @"data-iid=""([^""]+)""");
                slot.Iid = mIid.Success ? mIid.Groups[1].Value : "translator.5023";
                slot.ExpiresUtc = DateTime.UtcNow.AddMinutes(8);
            }
            finally
            {
                slot.TokenLock.Release();
            }
        }

        private async Task<string> TranslateViaBingChunkedAsync(string text, BingSessionSlot slot, CancellationToken ct)
        {
            if (text.Length <= 960)
                return await TranslateViaBingSingleAsync(text, slot, ct);

            var chunks = SplitIntoMaxChunks(text, 910).Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
            if (chunks.Count == 1)
                return await TranslateViaBingSingleAsync(chunks[0], slot, ct);

            var results = new string[chunks.Count];
            await TranslationPipeline.RunBoundedBatchesAsync(
                chunks.Select((chunk, index) => (chunk, index)),
                BingChunkConcurrencyLimit,
                async (item, token) =>
                {
                    var chunkSlot = NextAvailableBingSlot() ?? slot;
                    results[item.index] = await TranslateViaBingSingleAsync(item.chunk, chunkSlot, token);
                }, ct);
            return string.Join(" ", results);
        }

        private async Task<string> TranslateViaBingSingleAsync(string text, BingSessionSlot slot, CancellationToken ct, string? textType = null)
        {
            await EnsureBingTokenAsync(slot, ct);
            string url = $"https://www.bing.com/ttranslatev3?isVertical=1&IG={Uri.EscapeDataString(slot.Ig)}&IID={Uri.EscapeDataString(slot.Iid)}.1";

            var form = new List<KeyValuePair<string, string>>
            {
                new("fromLang", ForcedSourceLang.Value ?? "en"),
                new("to", ForcedTargetLang.Value ?? "tr"),
                new("text", text),
                new("token", slot.Token!),
                new("key", slot.Key!)
            };
            if (!string.IsNullOrEmpty(textType))
                form.Add(new("textType", textType));

            using var content = new FormUrlEncodedContent(form);
            using var resp = await SendWithLimitsAsync(_bingRequestGate, () => slot.Client.PostAsync(url, content, ct), ct);
            resp.EnsureSuccessStatusCode();
            slot.ResetFailures();
            string json = await resp.Content.ReadAsStringAsync(ct);

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
            {
                var first = doc.RootElement[0];
                if (first.TryGetProperty("translations", out var trArr) &&
                    trArr.ValueKind == JsonValueKind.Array &&
                    trArr.GetArrayLength() > 0 &&
                    trArr[0].TryGetProperty("text", out var txtProp))
                {
                    return txtProp.GetString() ?? string.Empty;
                }
            }

            slot.ExpiresUtc = DateTime.MinValue;
            return string.Empty;
        }

        private async Task<string> TranslateViaGoogleSingleAsync(string text, string endpointUrl, CancellationToken ct)
        {
            using var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("q", text)
            });

            using var resp = await SendWithLimitsAsync(_googleRequestGate, () => _http.PostAsync(endpointUrl, content, ct), ct);
            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync(ct);

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
                return string.Empty;

            var sb = new StringBuilder();
            var sentences = doc.RootElement[0];
            if (sentences.ValueKind == JsonValueKind.Array)
            {
                foreach (var seg in sentences.EnumerateArray())
                {
                    if (seg.ValueKind == JsonValueKind.Array && seg.GetArrayLength() > 0 &&
                        seg[0].ValueKind == JsonValueKind.String)
                    {
                        sb.Append(seg[0].GetString());
                    }
                }
            }

            return sb.ToString();
        }

        private async Task<string> TranslateViaMyMemoryChunkedAsync(string text, CancellationToken ct)
        {
            if (text.Length <= 450)
                return await TranslateViaMyMemorySingleAsync(text, ct);

            var chunks = SplitIntoMaxChunks(text, 420);
            var sb = new StringBuilder();
            foreach (string chunk in chunks)
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(chunk)) continue;
                string tr = await TranslateViaMyMemorySingleAsync(chunk, ct);
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(tr);
            }
            return sb.ToString();
        }

        private async Task<string> TranslateViaMyMemorySingleAsync(string text, CancellationToken ct)
        {
            if (!TryReserveMyMemoryCharacters(text.Length))
                throw new InvalidOperationException("MyMemory anonim günlük 5.000 karakter sınırına ulaşıldı.");
            string url = $"https://api.mymemory.translated.net/get?q={Uri.EscapeDataString(text)}&langpair=en|tr";
            using var resp = await SendWithLimitsAsync(_myMemoryRequestGate, () => _http.GetAsync(url, ct), ct);
            resp.EnsureSuccessStatusCode();
            string json = await resp.Content.ReadAsStringAsync(ct);

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("responseData", out var rd) &&
                rd.TryGetProperty("translatedText", out var tt) &&
                tt.ValueKind == JsonValueKind.String)
            {
                string decoded = WebUtility.HtmlDecode(tt.GetString() ?? string.Empty);
                Interlocked.Exchange(ref _myMemoryFailureCount, 0);
                return TranslationQualityGuard.IsCleanApiPayload(decoded) ? decoded : string.Empty;
            }

            return string.Empty;
        }

        private bool TryReserveMyMemoryCharacters(int characterCount)
        {
            if (_myMemoryQuotaReservation != null)
                return _myMemoryQuotaReservation(characterCount);
            lock (_myMemoryQuotaSync)
            {
                DateTime today = DateTime.UtcNow.Date;
                if (today != _myMemoryQuotaUtcDate)
                {
                    _myMemoryQuotaUtcDate = today;
                    _myMemoryCharactersReservedToday = 0;
                }
                if (characterCount < 0 || _myMemoryCharactersReservedToday + characterCount > MyMemoryAnonymousDailyCharacterLimit)
                    return false;
                _myMemoryCharactersReservedToday += characterCount;
                return true;
            }
        }

        private static List<string> SplitIntoMaxChunks(string text, int maxLen)
        {
            var result = new List<string>();
            var sentences = Regex.Split(text, @"(?<=[\.\!\?\n])\s+");
            var current = new StringBuilder();

            foreach (string s in sentences)
            {
                if (s.Length > maxLen)
                {
                    if (current.Length > 0)
                    {
                        result.Add(current.ToString());
                        current.Clear();
                    }
                    for (int i = 0; i < s.Length; i += maxLen)
                        result.Add(s.Substring(i, Math.Min(maxLen, s.Length - i)));
                    continue;
                }

                if (current.Length + s.Length + 1 > maxLen && current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }

                if (current.Length > 0) current.Append(' ');
                current.Append(s);
            }

            if (current.Length > 0)
                result.Add(current.ToString());

            return result;
        }

        private async Task<HttpResponseMessage> SendWithLimitsAsync(
            SemaphoreSlim providerGate,
            Func<Task<HttpResponseMessage>> send,
            CancellationToken ct)
        {
            await providerGate.WaitAsync(ct);
            try
            {
                await _globalRequestGate.WaitAsync(ct);
                try { return await send(); }
                finally { _globalRequestGate.Release(); }
            }
            finally { providerGate.Release(); }
        }

        public void Dispose()
        {
            foreach (var slot in _bingPool)
                slot.Dispose();
            _globalRequestGate.Dispose();
            _bingRequestGate.Dispose();
            _googleRequestGate.Dispose();
            _deepLRequestGate.Dispose();
            _myMemoryRequestGate.Dispose();
            _http.Dispose();
        }
    }
}
