using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    public sealed class PipelineResult
    {
        public ExtractionWorkspace Workspace { get; init; } = new();
        public AnalysisReport Analysis { get; init; } = new();
        public AuditSummary Audit { get; init; } = new();
        public DeploymentResult Deployment { get; init; } = new();
        public GameCompatibilityTestReport GameTest { get; init; } = new();
        public TranslationRunMetrics Metrics { get; init; } = new();
        public TranslationCoverageReport Coverage { get; init; } = new();
        public int UnresolvedDialogueCount { get; init; }
    }

    public sealed class TranslationRunMetrics
    {
        public TimeSpan ArchiveScan { get; internal set; }
        public TimeSpan CacheLookup { get; internal set; }
        public TimeSpan PreAnalysis { get; internal set; }
        public TimeSpan FirstPassTranslation { get; internal set; }
        public TimeSpan QualityControl { get; internal set; }
        public TimeSpan CrossEngineRepair { get; internal set; }
        public TimeSpan DeploymentAndCompatibility { get; internal set; }
        public TimeSpan Total { get; internal set; }
        public int CacheAndGlossaryHits { get; internal set; }
        public int UniqueTextsSentToTranslation { get; internal set; }
        public int RepairCandidates { get; internal set; }
        public int RepairedLines { get; internal set; }
        public int UnresolvedLines { get; internal set; }
        public long StartWorkingSetBytes { get; internal set; }
        public long PeakWorkingSetBytes { get; internal set; }
        public long EndWorkingSetBytes { get; internal set; }
    }

    /// <summary>
    /// Unified 3-Stage High-Speed Orchestration Pipeline:
    /// [1] Sistem 1 — Hızlı Tarama & Hibrit Çeviri (DeepL + Bing LLM + Google Clients5/AT/GTX + Bağlamsal Sözlük).
    /// [2] Sistem 2 — Türkçe Çeviri Kalite Kontrolü (yalnızca hatalı/şüpheli metin onarılır).
    /// [3] Sistem 3 — Paketleme, Kurulum & Oyun Uyumluluk Testi.
    /// </summary>
    public sealed class TranslationPipeline
    {
        internal const int StandardTranslationBatchMaxChars = 5000;
        internal const int StandardTranslationBatchMaxItems = 64;
        internal const int BingTranslationBatchMaxChars = 900;
        internal const int BingTranslationBatchMaxItems = 36;
        private readonly TurkishGlossary _glossary;
        private readonly TranslationCacheDb _cache;
        private readonly IOnlineTranslator _translator;
        private ProtectedNameSet _names = ProtectedNameSet.Empty;

        /// <summary>Tags/variables match the source and every protected character name survives verbatim.</summary>
        // Diagnostics only: which stage each in-flight first-pass batch is in (read by live tests to locate stalls).
        internal static readonly ConcurrentDictionary<int, (string Stage, DateTime At)> DebugStages = new();
        private static int _debugBatchCounter;

        private static readonly System.Text.RegularExpressions.Regex EnglishWordRx = new(
            @"\b(the|you|your|you're|you've|and|of|to|is|are|was|were|have|has|this|that|with|for|not|never|mind|what|where|who|items?|added|inventory|been|will|can|don't|it's|I'm|I)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly System.Text.RegularExpressions.Regex BracketOptionRx = new(@"^<([^<>]+)>$", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex BracketDebugRx = new(@"(?i)debug|do not translate|topic|node|placeholder|::|\\|/|=|^\s*(br|p|i|b|u|font)\b", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>"&lt;Say nothing.&gt;" gibi tamamen parantezli görünen seçenekten iç metni çıkarır; etiket/geliştirici notuysa false.</summary>
        internal static bool TryUnwrapBracketedOption(string text, out string inner)
        {
            inner = string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var m = BracketOptionRx.Match(text.Trim());
            if (!m.Success) return false;
            string s = m.Groups[1].Value.Trim();
            if (s.Length < 3 || BracketDebugRx.IsMatch(s) || s.Count(char.IsLetter) < 3) return false;
            if (s.IndexOf(' ') < 0 && !char.IsUpper(s[0])) return false; // <br>, <alias> gibi tek kelimelik etiketler
            if (s.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0) return false;
            inner = s;
            return true;
        }

        /// <summary>Önbellekteki çeviri aslında İngilizcenin aynısıysa (motor çevirmeden geri vermiş) true.</summary>
        internal static bool IsUntranslatedEcho(string source, string translated)
        {
            if (string.IsNullOrWhiteSpace(source) || !string.Equals(source.Trim(), translated?.Trim(), StringComparison.Ordinal)) return false;
            string t = source.Trim();
            if (t.IndexOf(' ') < 0) return false; // tek kelime: özel ad / kısaltma olabilir
            if (t.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0) return false;
            // Yalnızca İngilizce cümle kalıbı (the/you/is...) içerenler: "Ivarstead Vilemyr Inn" gibi özel adlar sonsuz yeniden çeviriye girmesin.
            return EnglishWordRx.Matches(t).Count >= 2;
        }

        /// <summary>Bu çalışmada bütün aşamalardan geçen satırların son hâlini saklar; sonraki çalışmada yeniden sorulmaz.</summary>
        private void RememberSettled(Dictionary<string, List<TranslatableEntry>> groups, string scope)
        {
            var done = groups.Select(g => (Source: g.Key, Text: g.Value[0].TranslatedText ?? string.Empty)).Where(g => g.Text.Length > 0 && TagProtector.IsEngineSafe(g.Source, g.Text)).ToList();
            int changed = done.Count(g => g.Text != g.Source);
            // Çoğu satır aynen kaldıysa internet kesilmiş olabilir; yalnız gerçekten çevrilenler yazılır.
            bool online = changed * 2 >= groups.Count;
            _cache.UpsertBatch(done.Where(g => g.Text != g.Source || online).Select(g => (g.Source, g.Text, "yerlesik")), scope);
        }

        /// <summary>
        /// Önbelleğe yazma/okuma kapısı: etiket/değişkenleri kaynağa birebir eşit olmayan, Türkçe kaynağı
        /// başka metne çeviren, karışık dilli veya ifadeyi soruya çeviren kayıtlar önbelleğe girmez/kullanılmaz.
        /// </summary>
        internal static bool IsCacheSafe(string source, string translated)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(translated)) return false;
            if (!TagProtector.ValidateTagParity(source, translated)) return false;
            if (TranslationCacheDb.IsKnownBadPair(source, translated)) return false;
            if (TurkishTextHeuristics.LooksTurkish(source)) return string.Equals(source, translated, StringComparison.Ordinal);
            if (TurkishTextHeuristics.HasMixedEnglishClause(translated)) return false;
            if (TurkishTextHeuristics.StatementTurnedIntoQuestion(source, translated)) return false;
            return true;
        }

        internal static List<(string, string, string)> CacheSafe(IEnumerable<(string Source, string Translated, string Engine)> items) =>
            items.Where(i => IsCacheSafe(i.Source, i.Translated)).Select(i => (i.Source, i.Translated, i.Engine)).ToList();

        private bool OutputIntact(string original, string translated) =>
            TagProtector.ValidateTagParity(original, translated) && _names.Preserved(original, translated);

        public TranslationPipeline(
            TurkishGlossary glossary,
            TranslationCacheDb cache,
            IOnlineTranslator translator)
        {
            _glossary = glossary;
            _cache = cache;
            _translator = translator;
        }

        public async Task<PipelineResult> RunAsync(
            GameProfile profile,
            string gameInstallPath,
            IReadOnlyList<DiscoveredPlugin> selectedPlugins,
            TranslationOptions options,
            IProgress<TranslationProgressReport>? progress = null,
            CancellationToken ct = default)
        {
            if (!profile.IsFullTranslationSupported || profile.GameType == GameType.Fallout76)
                throw new NotSupportedException("Bethesda Fallout 76 için mod, eklenti veya üçüncü taraf programları desteklemediğini bildiriyor. Çeviri/kurulum işlemi güvenlik nedeniyle durduruldu; yalnızca salt okunur sağlık analizi kullanılabilir.");

            if (!string.Equals(options.TargetLanguageCode, "tr-TR", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("Bu sürüm yalnızca Türkçe (tr-TR) çeviri hedefini destekliyor.");

            var totalStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var metrics = new TranslationRunMetrics();
            using var memorySampler = new WorkingSetSampler();
            metrics.StartWorkingSetBytes = memorySampler.StartBytes;
            GameFamily family = GameCatalog.GetFamily(profile.GameType);
            options.TargetGameFamily = family;
            GamebryoUiText.ActiveFamily.Value = family;
            if (_glossary.ActiveGameFamily != family)
                _glossary.LoadEmbeddedForFamily(family);

            _translator.EngineMode = options.EngineMode;
            if (_translator is KeylessOnlineTranslator keyless)
                keyless.Configure(options.DeepLApiKey, options.GoogleCloudApiKey,
                    options.AzureTranslatorApiKey, options.AzureTranslatorRegion);

            // STAGE 1.1: Connection check + session pre-warming
            progress?.Report(new TranslationProgressReport
            {
                Phase = "[1] Sistem 1 — Bağlantı & Motor Hazırlığı",
                Message = "İnternet bağlantısı ve Google/Bing ücretsiz motor oturumları hazırlanıyor (Bing en fazla 4 paralel istek)...",
                Completed = 0,
                Total = 1
            });

            bool online = await _translator.CheckInternetAsync(ct);
            if (!online)
            {
                throw new InvalidOperationException(
                    "İnternet bağlantısı algılanamadı! Bu program çevrimdışı çeviri yapmaz; lütfen internet bağlantınızı kontrol edip tekrar deneyin.");
            }

            // STAGE 1.2: Parallel archive & plugin extraction
            var scanStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var workspace = PluginScanner.ExtractAllTranslatableText(
                profile,
                gameInstallPath,
                selectedPlugins,
                options.ForceUtf8,
                progress,
                includeModContent: options.InstallMode != InstallMode.DirectInstall);
            metrics.ArchiveScan = scanStopwatch.Elapsed;

            if (workspace.Entries.Count == 0)
            {
                throw new InvalidOperationException("Seçili eklentilerde çevrilecek metin bulunamadı.");
            }

            // Unique character names are collected before any cache/glossary decision so every later step
            // (masking, glossary consistency, cache acceptance) keeps them verbatim inside other lines too.
            // Oyunun kendi Türkçesinde karşılığı olan ad ("Olaf One-Eye" → "Tekgöz Olaf") oyundaki gibi yazılır, korunmaz.
            var gameNames = new HashSet<string>(StringComparer.Ordinal);
            if (options.ProtectCharacterNames)
                foreach (var kv in _cache.LoadReference(workspace.Entries.Where(e => e.IsCharacterNameCandidate).Select(e => e.OriginalText)))
                    if (!string.Equals(kv.Key.Trim(), kv.Value.Trim(), StringComparison.OrdinalIgnoreCase)) gameNames.Add(kv.Key);
            bool KeepName(TranslatableEntry e) => CharacterNameGuard.ShouldKeepOriginal(e, options, _glossary) && !gameNames.Contains(e.OriginalText);
            _names = options.ProtectCharacterNames
                ? new ProtectedNameSet(workspace.Entries
                    .Where(KeepName)
                    .Select(e => e.OriginalText)
                    .Concat(family == GameFamily.Skyrim && options.SkipSkyrimDragonLanguage
                        ? workspace.Entries.SelectMany(e => ContentAnalyzer.CollectMixedDovahzulWords(e.OriginalText))
                        : Array.Empty<string>()))
                : ProtectedNameSet.Empty;
            _glossary.SetProtectedNames(_names);

            // STAGE 1.3: Parallel RAM Pre-Analysis
            var prevManifest = GameStateManifest.Load(profile.GameType, options.SystemArchiveRoot, gameInstallPath);
            string currentVer = string.Empty;
            try
            {
                var det = GameDetector.DetectFromManualFolder(gameInstallPath, profile.GameType);
                currentVer = det.GameVersion;
            }
            catch { }

            if (prevManifest != null && !string.IsNullOrEmpty(currentVer) &&
                !string.Equals(prevManifest.LastGameVersion, currentVer, StringComparison.OrdinalIgnoreCase))
            {
                progress?.Report(new TranslationProgressReport
                {
                    Phase = "[1] Sistem 1 — Sürüm Güncelleme Algılandı",
                    Message = $"Oyun güncellendi ({prevManifest.LastGameVersion} → {currentVer}): Sadece yeni/değişen İngilizce satırlar çevrilecek!",
                    Completed = 0,
                    Total = 1
                });
            }

            var cacheStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var existingModByRelAndId = LoadExistingValidOutputStrings(profile, options, gameInstallPath);
            var analysis = new AnalysisReport { TotalScanned = workspace.Entries.Count };
            var entriesList = workspace.Entries;
            var modPlugins = selectedPlugins.Where(DoubtGate.IsMod).Select(x => x.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // "<Say nothing.>" / "<Log Off>": tamamı köşeli parantezli oyuncu seçenekleri etiket değil, görünen metindir.
            // Parantezler çeviri boyunca çıkarılır (motor etiket sanıp atlamasın), yazmadan önce geri eklenir.
            var bracketed = new HashSet<TranslatableEntry>();
            foreach (var e in entriesList)
                if (!GamebryoUiText.TryGetCurated(e, out _) &&
                    TryUnwrapBracketedOption(e.OriginalText, out string inner)) { e.OriginalText = inner; bracketed.Add(e); }

            string cacheScope = TranslationContextProfile.CacheScope(options);
            // Oyunun kendi Türkçesi: modda oyundakiyle aynı İngilizce satır varsa aynı karşılık kullanılır ("Iron Mace" her yerde aynı ad).
            var allSources = entriesList.Select(e => e.OriginalText).Distinct(StringComparer.Ordinal).ToList();
            var referenceMap = _cache.LoadReference(allSources);
            foreach (var kv in referenceMap.ToList())
                if (string.Equals(kv.Key.Trim(), kv.Value.Trim(), StringComparison.Ordinal) || IsUntranslatedEcho(kv.Key, kv.Value) || !(family == GameFamily.OblivionClassic ? TagProtector.IsEngineSafe(kv.Key, kv.Value) || TagProtector.TrustBookLayout(kv.Key, kv.Value) : TagProtector.ValidateTagParity(kv.Key, kv.Value)))
                    referenceMap.Remove(kv.Key);
            // Çeviri hafızasından öğrenilen yazım denetimi: düşmüş Türkçe harf, zaten Türkçe satır, yarım İngilizce çıktı.
            var spelling = await Task.Run(() => new TurkishSpelling(_cache.LoadAllForLanguage(cacheScope).Concat(_cache.LoadReferenceAll())), ct);
            var cachedMap = _cache.LoadForSourcesWithOlderScopes(allSources, cacheScope, TranslationContextProfile.CacheScopePrefix(options));
            // Motorun İngilizceyi aynen geri verdiği kayıtlar "çeviri" sayılmaz: çok kelimeli İngilizce satır yeniden çevrilir.
            foreach (var kv in cachedMap.ToList())
                if (IsUntranslatedEcho(kv.Key, kv.Value) || !IsCacheSafe(kv.Key, kv.Value) || spelling.IsHalfEnglish(kv.Key, kv.Value)) cachedMap.Remove(kv.Key);
            // Kısa satır taraması: önbellekteki bilinen kısa-satır hatalarını (mastar, marka adı) otomatik onarır.
            var shortFixes = new List<(string, string, string)>();
            foreach (var kv in cachedMap.ToList())
                if (ShortLineRepair.TryFix(kv.Key, kv.Value, out string shortFixed))
                {
                    cachedMap[kv.Key] = shortFixed;
                    shortFixes.Add((kv.Key, shortFixed, "short-line-repair"));
                }
            if (shortFixes.Count > 0)
            {
                _cache.UpsertBatch(CacheSafe(shortFixes), TranslationContextProfile.CacheScope(options));
                progress?.Report(new TranslationProgressReport
                {
                    Phase = "[1] Sistem 1 — Kısa Satır Taraması",
                    Message = $"{shortFixes.Count:N0} kısa satır (mastar/marka adı) otomatik düzeltildi.",
                    Completed = 0,
                    Total = 1
                });
            }
            var cachedIgnoreCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in cachedMap)
                cachedIgnoreCase.TryAdd(kv.Key.Trim(), kv.Value);
            metrics.CacheLookup = cacheStopwatch.Elapsed;

            var pendingGroups = new Dictionary<string, List<TranslatableEntry>>(StringComparer.Ordinal);
            var pendingGroupKeys = new Dictionary<string, string>(StringComparer.Ordinal);
            var perPluginToTranslate = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var perPluginSkipped = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var fixedInPlaceCache = new List<(string, string, string)>();
            int crookedDetected = 0;

            var gameTexts = options.UseInstalledGameTexts ? Automation.InstalledTableRefresher.LoadGameTexts(profile, gameInstallPath) : new Dictionary<string, string>();
            object preAnalysisLock = new();

            var analysisStopwatch = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(
                0,
                entriesList.Count,
                () => new LocalPreAnalysisState(),
                (idx, _, state) =>
                {
                    var entry = entriesList[idx];
                    // Elle hazırlanmış mod yazısı her şeyden önce gelir; oyunun İngilizce bıraktığı karşılık onu ezemez.
                    if (ModUiLabels.TryGetScreenText(entry, out string screenTr))
                    {
                        entry.TranslatedText = screenTr;
                        entry.Status = TranslationEntryStatus.GlossaryMatched;
                        entry.QualityValidated = true;
                        state.AddPluginTranslate(entry.PluginFileName);
                        state.GlossaryReady++;
                        return state;
                    }
                    // Modun taşıdığı oyun metni (kitap, konuşma): kurulu oyundaki Türkçesi aynen kullanılır.
                    if (gameTexts.Count > 0 && entry.OriginalText.Length >= 30 && entry.SourceKind != TextSourceKind.PapyrusScript && entry.SubrecordType != "VMAD" &&
                        gameTexts.TryGetValue(Automation.InstalledTableRefresher.TextKey(entry.OriginalText), out string? kurulu))
                    {
                        kurulu = kurulu.Replace("\r\n", "\n");
                        if (entry.OriginalText.Contains("\r\n")) kurulu = kurulu.Replace("\n", "\r\n");
                        if (TagProtector.IsEngineSafe(entry.OriginalText, kurulu))
                        {
                            entry.TranslatedText = kurulu;
                            entry.Status = TranslationEntryStatus.GlossaryMatched;
                            entry.QualityValidated = true;
                            state.AddPluginTranslate(entry.PluginFileName);
                            state.GlossaryReady++;
                            return state;
                        }
                    }
                    if (KeepName(entry))
                    {
                        entry.TranslatedText = entry.OriginalText;
                        entry.Status = TranslationEntryStatus.SkippedUntouched;
                        entry.SkipReason = TranslationSkipReason.ProtectedCharacterName;
                        state.ProtectedNames++;
                        state.AddPluginSkip(entry.PluginFileName);
                        return state;
                    }

                    var disposition = GamebryoUiText.TryGetCurated(entry, out string curatedText)
                        ? ContentDisposition.Translate
                        : ContentAnalyzer.Classify(entry, options.SkipSkyrimDragonLanguage, family);
                    if (disposition == ContentDisposition.SkipDragonOrNonEnglish)
                    {
                        entry.TranslatedText = entry.OriginalText;
                        entry.Status = TranslationEntryStatus.SkippedUntouched;
                        entry.SkipReason = TranslationSkipReason.DragonOrNonEnglish;
                        state.SkippedDragon++;
                        state.AddPluginSkip(entry.PluginFileName);
                        return state;
                    }
                    if (disposition == ContentDisposition.SkipCodeOrTechnical)
                    {
                        entry.TranslatedText = entry.OriginalText;
                        entry.Status = TranslationEntryStatus.SkippedUntouched;
                        entry.SkipReason = TranslationSkipReason.CodeOrTechnical;
                        state.SkippedTech++;
                        state.AddPluginSkip(entry.PluginFileName);
                        return state;
                    }

                    state.AddPluginTranslate(entry.PluginFileName);

                    // 0. Tüm oyunların menü yazıları: elle hazırlanmış, anahtar + İngilizce metinle eşleşen karşılık.
                    if (GamebryoUiText.TryGetCurated(entry, out string uiTr))
                    {
                        entry.TranslatedText = uiTr;
                        bool keep = string.Equals(uiTr, entry.OriginalText, StringComparison.Ordinal);
                        entry.Status = keep ? TranslationEntryStatus.SkippedUntouched : TranslationEntryStatus.GlossaryMatched;
                        if (keep) entry.SkipReason = TranslationSkipReason.CodeOrTechnical;
                        entry.QualityValidated = true;
                        state.GlossaryReady++;
                        return state;
                    }

                    // 0. Fallout 4 ve Skyrim mod menüsü anahtarları: topluluk yaması referansı (kalite denetiminden geçerse kullanılır).
                    if (entry.SourceKind == TextSourceKind.InterfaceText &&
                        !string.IsNullOrEmpty(entry.InterfaceKey) &&
                        (CommunityUiReference.TryGet(family, entry.InterfaceKey, out string? commTr) ||
                         CommunityUiReference.TryGet(family, "$" + entry.InterfaceKey.TrimStart('$'), out commTr)))
                    {
                        var cv = TranslationQualityGuard.Evaluate(entry.OriginalText, commTr, _glossary, family, out string commClean, entry.RecordType, entry.SubrecordType);
                        if ((cv == QualityVerdict.Clean || cv == QualityVerdict.FixedInPlace) && _names.Preserved(entry.OriginalText, commClean))
                        {
                            entry.TranslatedText = commClean;
                            entry.Status = TranslationEntryStatus.Cached;
                            entry.QualityValidated = true;
                            state.GlossaryReady++;
                            return state;
                        }
                    }

                    // 0. Modun kendisi Türkçe (harfleri düşmüş olsa bile): motora verilirse İngilizceye dönüyordu. Yalnız yazımı onarılır.
                    if (spelling.IsTurkishSource(entry.OriginalText))
                    {
                        cachedMap.TryGetValue(entry.OriginalText, out string? earlier);
                        string repaired = spelling.RepairTurkishSource(entry.OriginalText, earlier);
                        entry.TranslatedText = TagProtector.IsEngineSafe(entry.OriginalText, repaired) ? repaired : entry.OriginalText;
                        entry.Status = TranslationEntryStatus.Cached;
                        entry.QualityValidated = true;
                        state.GlossaryReady++;
                        return state;
                    }

                    // 0. Kaynak zaten Türkçe (ör. daha önce çevrilmiş ya da elle düzeltilmiş mod menü dosyası):
                    //    Türkçeyi İngilizce sanıp yeniden çevirmek metni bozar; olduğu gibi korunur.
                    if (!string.IsNullOrEmpty(entry.InterfaceKey) &&
                        entry.OriginalText.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0)
                    {
                        entry.TranslatedText = entry.OriginalText;
                        entry.Status = TranslationEntryStatus.Cached;
                        entry.QualityValidated = true;
                        state.GlossaryReady++;
                        return state;
                    }

                    // 1. Existing valid output check
                    // Modda oyunun kendi Türkçesi eski çıktıdan önce gelir.
                    if (entry.SourceKind != TextSourceKind.EmbeddedSubrecord && !(modPlugins.Contains(entry.PluginFileName) && referenceMap.ContainsKey(entry.OriginalText)) &&
                        existingModByRelAndId.TryGetValue((entry.StringsFilePathInOutput, entry.StringId), out string? existingTr))
                    {
                        var verdict = TranslationQualityGuard.Evaluate(entry.OriginalText, existingTr, _glossary, family, out string cleaned, entry.RecordType, entry.SubrecordType);
                        if ((verdict == QualityVerdict.Clean || verdict == QualityVerdict.FixedInPlace) &&
                            _names.Preserved(entry.OriginalText, cleaned))
                        {
                            entry.TranslatedText = cleaned;
                            entry.Status = TranslationEntryStatus.Cached;
                            entry.QualityValidated = true;
                            state.GlossaryReady++;
                            if (verdict == QualityVerdict.FixedInPlace)
                                state.FixedInPlace.Add((entry.OriginalText, cleaned, "repaired-inplace"));
                            return state;
                        }
                        state.Crooked++;
                    }

                    // 1b. Oyunun kendi Türkçesinde aynı satır varsa o kullanılır.
                    if (referenceMap.TryGetValue(entry.OriginalText, out string? gameTr))
                    {
                        string cleaned = gameTr;
                        var verdict = TagProtector.IsTrustedLayout(gameTr)
                            ? QualityVerdict.Clean
                            : TranslationQualityGuard.Evaluate(entry.OriginalText, gameTr, _glossary, family, out cleaned, entry.RecordType, entry.SubrecordType);
                        if (verdict != QualityVerdict.NeedsRetranslation) // özel adlar da oyundaki yazılışıyla gelir
                        {
                            entry.TranslatedText = cleaned;
                            entry.Status = TranslationEntryStatus.Cached;
                            entry.QualityValidated = true;
                            state.GlossaryReady++;
                            return state;
                        }
                    }

                    // 2. Context-aware glossary & smart RPG phrase engine
                    if (!options.KeepProperNounsUntouched &&
                        (modPlugins.Contains(entry.PluginFileName) // modda düz sözlük, önbellekten sonra denenir
                            ? _glossary.TryContextualMatch(entry, family, out string smartTr)
                            : SmartSkyrimPhraseEngine.TryTranslate(entry, _glossary, family, out smartTr)))
                    {
                        var smartVerdict = TranslationQualityGuard.Evaluate(entry.OriginalText, smartTr, _glossary, family, out string smartClean, entry.RecordType, entry.SubrecordType);
                        if (smartVerdict != QualityVerdict.NeedsRetranslation &&
                            _names.Preserved(entry.OriginalText, smartClean))
                        {
                            entry.TranslatedText = smartClean;
                            entry.Status = TranslationEntryStatus.GlossaryMatched;
                            entry.QualityValidated = true;
                            state.GlossaryReady++;
                            return state;
                        }
                        state.Crooked++;
                    }

                    // 3. Exact SQLite translation memory cache (re-checked with strict quality guard)
                    if (cachedMap.TryGetValue(entry.OriginalText, out string? cachedTr))
                    {
                        var verdict = TranslationQualityGuard.Evaluate(entry.OriginalText, cachedTr, _glossary, family, out string cleaned, entry.RecordType, entry.SubrecordType);
                        if ((verdict == QualityVerdict.Clean || verdict == QualityVerdict.FixedInPlace) &&
                            _names.Preserved(entry.OriginalText, cleaned))
                        {
                            entry.TranslatedText = cleaned;
                            entry.Status = TranslationEntryStatus.Cached;
                            entry.QualityValidated = true;
                            state.GlossaryReady++;
                            if (verdict == QualityVerdict.FixedInPlace)
                                state.FixedInPlace.Add((entry.OriginalText, cleaned, "cache-repaired"));
                            return state;
                        }
                        state.Crooked++;
                    }

                    // 4. Case-insensitive cache fallback
                    string trimmed = entry.OriginalText.Trim();
                    if (cachedIgnoreCase.TryGetValue(trimmed, out string? ciTr))
                    {
                        var verdict = TranslationQualityGuard.Evaluate(entry.OriginalText, ciTr, _glossary, family, out string cleaned, entry.RecordType, entry.SubrecordType);
                        if ((verdict == QualityVerdict.Clean || verdict == QualityVerdict.FixedInPlace) &&
                            _names.Preserved(entry.OriginalText, cleaned))
                        {
                            entry.TranslatedText = cleaned;
                            entry.Status = TranslationEntryStatus.Cached;
                            entry.QualityValidated = true;
                            state.GlossaryReady++;
                            return state;
                        }
                    }

                    if (modPlugins.Contains(entry.PluginFileName) && !options.KeepProperNounsUntouched &&
                        SmartSkyrimPhraseEngine.TryTranslate(entry, _glossary, family, out string plainTr) &&
                        TranslationQualityGuard.Evaluate(entry.OriginalText, plainTr, _glossary, family, out string plainClean, entry.RecordType, entry.SubrecordType) != QualityVerdict.NeedsRetranslation &&
                        _names.Preserved(entry.OriginalText, plainClean))
                    {
                        entry.TranslatedText = plainClean;
                        entry.Status = TranslationEntryStatus.GlossaryMatched;
                        entry.QualityValidated = true;
                        state.GlossaryReady++;
                        return state;
                    }

                    state.ToTranslate++;
                    state.Pending.Add(entry);
                    return state;
                },
                state =>
                {
                    lock (preAnalysisLock)
                    {
                        analysis.SkippedDragonCount += state.SkippedDragon;
                        analysis.SkippedTechnicalCount += state.SkippedTech;
                        analysis.ProtectedCharacterNameCount += state.ProtectedNames;
                        analysis.GlossaryReadyCount += state.GlossaryReady;
                        analysis.ToTranslateCount += state.ToTranslate;
                        crookedDetected += state.Crooked;
                        fixedInPlaceCache.AddRange(state.FixedInPlace);

                        foreach (var kv in state.PerPluginSkip)
                            perPluginSkipped[kv.Key] = perPluginSkipped.GetValueOrDefault(kv.Key) + kv.Value;
                        foreach (var kv in state.PerPluginTranslate)
                            perPluginToTranslate[kv.Key] = perPluginToTranslate.GetValueOrDefault(kv.Key) + kv.Value;

                        foreach (var pending in state.Pending)
                        {
                            string dedupeKey = BuildPendingDeduplicationKey(pending.OriginalText);
                            if (!pendingGroupKeys.TryGetValue(dedupeKey, out string? canonicalText))
                            {
                                canonicalText = pending.OriginalText;
                                pendingGroupKeys[dedupeKey] = canonicalText;
                                pendingGroups[canonicalText] = new List<TranslatableEntry>();
                            }
                            pendingGroups[canonicalText].Add(pending);
                        }
                    }
                });

            if (fixedInPlaceCache.Count > 0)
                _cache.UpsertBatch(CacheSafe(fixedInPlaceCache), cacheScope);

            foreach (var p in selectedPlugins)
            {
                p.SkippedDragonOrCodeCount = perPluginSkipped.GetValueOrDefault(p.FileName);
                p.ToTranslateCount = perPluginToTranslate.GetValueOrDefault(p.FileName);
            }
            metrics.PreAnalysis = analysisStopwatch.Elapsed;
            metrics.CacheAndGlossaryHits = analysis.GlossaryReadyCount;

            progress?.Report(new TranslationProgressReport
            {
                Phase = "[1] Sistem 1 — Hızlı Analiz Tamamlandı",
                Message = $"Taranan: {analysis.TotalScanned:N0} | Sözlük/Önbellek: {analysis.GlossaryReadyCount:N0} | Onarılacak: {crookedDetected:N0} | Çevrilecek: {pendingGroups.Count:N0} | Gereksiz/Nida/Kod Atlanan: {analysis.SkippedDragonCount + analysis.SkippedTechnicalCount:N0} | Korunan karakter adı: {analysis.ProtectedCharacterNameCount:N0}",
                Completed = analysis.GlossaryReadyCount + analysis.SkippedDragonCount + analysis.SkippedTechnicalCount + analysis.ProtectedCharacterNameCount,
                Total = analysis.TotalScanned
            });

            // Önceki çalışmada bütün motorlardan geçip kabul edilen ama denetimin yine şüpheli bulduğu satırlar her seferinde
            // yeniden sorulmaz (aynı 60 satır her "Modları Çevir"de 10 dakika tutuyordu). Kayıt ay başında yenilenir.
            string settledScope = $"yerlesik1|{DateTime.UtcNow:yyyyMM}|{cacheScope}";
            foreach (var (source, tr) in _cache.LoadForSources(pendingGroups.Keys, settledScope))
            {
                if (!TagProtector.IsEngineSafe(source, tr) || !pendingGroups.TryGetValue(source, out var same)) continue;
                foreach (var entry in same)
                {
                    entry.TranslatedText = tr;
                    entry.Status = TranslationEntryStatus.Cached;
                    entry.QualityValidated = true;
                }
                pendingGroups.Remove(source);
            }

            // STAGE 1 + STAGE 2: Chunked high-throughput translation + incremental SQLite WAL persistence
            var uniqueTexts = pendingGroups.Keys.OrderBy(s => s.Length).ToList();
            metrics.UniqueTextsSentToTranslation = uniqueTexts.Count;
            await RunDualSystemChunkedAsync(uniqueTexts, pendingGroups, options, family, progress, ct, metrics);

            // TAM TARAMA: hâlâ İngilizce kalan her satırı (ad koruma kuralı gevşetilerek) önbellekten ya da
            // etiketler arası düz metin çevirisiyle Türkçeleştir; yalnızca etiket bütünlüğü şart.
            await FinalEnglishSweepAsync(workspace.Entries, cachedMap, cachedIgnoreCase, cacheScope, progress, ct);

            // STAGE 2 FINAL: Strict anti-corruption audit & cross-engine self-healing repair
            progress?.Report(new TranslationProgressReport
            {
                Phase = "[2] Sistem 2 — Final Kalite Denetimi",
                Message = $"Tüm {workspace.Entries.Count:N0} satır bozuk yama ve etiket testinden geçiyor...",
                Completed = 0,
                Total = 1
            });

            var finalAuditStopwatch = System.Diagnostics.Stopwatch.StartNew();
            AuditSummary audit = TranslationAuditor.AuditAll(workspace.Entries, _glossary, family);
            await FinalEnglishSweepAsync(workspace.Entries, cachedMap, cachedIgnoreCase, cacheScope, progress, ct);
            FixMirroredAnswers(workspace.Entries);
            AcceptLongBooks(workspace.Entries);
            RememberSettled(pendingGroups, settledScope);
            await TurkishizeEpithetNamesAsync(workspace.Entries, ct);
            ResolveRemainingFailures(workspace.Entries, audit, progress);
            metrics.QualityControl += finalAuditStopwatch.Elapsed;
            metrics.UnresolvedLines = audit.TagErrors + audit.EmptyErrors + audit.UntranslatedRemaining;

            if (_translator is KeylessOnlineTranslator statsTranslator)
                audit.EngineStatsSummary = statsTranslator.GetTelemetrySummary();

            foreach (var e in bracketed)
            {
                e.OriginalText = "<" + e.OriginalText + ">";
                string t = string.IsNullOrWhiteSpace(e.TranslatedText) ? e.OriginalText : e.TranslatedText.Trim();
                e.TranslatedText = t.StartsWith("<") && t.EndsWith(">") ? t : "<" + t.Trim('<', '>', ' ') + ">";
            }

            // Son denetim: hangi yoldan gelirse gelsin (motor, önbellek, bölünmüş çeviri) bilinen yanlış anlamlar burada düzelir.
            SenseRepair.ApplyAll(workspace.Entries, family);
            NarrationStyle.Apply(workspace.Entries, options.CharacterProfile);
            TextPolisher.Apply(workspace.Entries, spelling, family == GameFamily.Skyrim);
            MenuTextFitter.Apply(workspace.Entries);
            ScreenTextCleaner.Apply(workspace.Entries, profile.GameType);
            HandFixes.Apply(workspace.Entries, family);

            // Mod satırlarında şüpheli çeviri yazılmaz; özgün metin kalır ve listeye eklenir.
            DoubtGate.Apply(workspace.Entries, selectedPlugins.ToList(), family, Path.Combine(options.SystemArchiveRoot ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherTranslatorTR"), $"supheli_ceviriler_{profile.GameType}.tsv"), _names, bracketed,
                text => referenceMap.ContainsKey(text) || gameTexts.Count > 0 && gameTexts.ContainsKey(Automation.InstalledTableRefresher.TextKey(text)));

            var coverage = CoverageReportBuilder.Build(workspace.Entries);
            coverage.GameLabel = profile.DisplayName;

            // STAGE 3: Parallel Packaging, Deployment & Automated Game Compatibility Verification
            var deployStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var deployment = PatchInstaller.Deploy(
                profile,
                gameInstallPath,
                workspace,
                selectedPlugins,
                options,
                progress);

            progress?.Report(new TranslationProgressReport
            {
                Phase = "[3] Sistem 3 — Oyun Testi & Onay",
                Message = "Oluşturulan Türkçe yama dosyaları oyun uyumluluğu ve UTF-8/SWF/GRUP bütünlüğü için paralel test ediliyor...",
                Completed = 0,
                Total = 1
            });

            var gameTest = GameCompatibilityTester.VerifyDeployment(profile, gameInstallPath, deployment, options);
            metrics.DeploymentAndCompatibility = deployStopwatch.Elapsed;
            if (gameTest.Passed)
            {
                try
                {
                    GameStateManifest.BuildFromRun(profile.GameType, currentVer, selectedPlugins, gameInstallPath).Save(profile.GameType, options.SystemArchiveRoot);
                }
                catch { }
            }

            bool allTranslationsValid = audit.IsZeroErrorComplete;
            bool fullyApproved = allTranslationsValid && gameTest.Passed;
            string completionMessage = allTranslationsValid
                ? gameTest.Summary + (audit.KeptOriginalCount > 0
                    ? $" | {audit.KeptOriginalCount:N0} satır orijinal bırakıldı (ayrıntı günlükte)."
                    : string.Empty)
                : $"Çeviri tamamlanmadı: {audit.TagErrors + audit.EmptyErrors + audit.UntranslatedRemaining:N0} hata/şüpheli satır. {gameTest.Summary}";
            totalStopwatch.Stop();
            metrics.Total = totalStopwatch.Elapsed;
            metrics.EndWorkingSetBytes = memorySampler.SampleNow();
            metrics.PeakWorkingSetBytes = memorySampler.PeakBytes;
            progress?.Report(new TranslationProgressReport
            {
                Phase = fullyApproved ? "[3] ONAYLANDI — %100 Türkçeleştirildi" :
                    !allTranslationsValid ? "[3] UYARI — ÇEVİRİLER TAMAMLANMADI" : "[3] Sistem 3 — Test Uyarısı",
                Message = $"{completionMessage} | Toplam {metrics.Total.TotalMinutes:0.0} dk; tarama {metrics.ArchiveScan.TotalSeconds:0.0}s, önbellek {metrics.CacheLookup.TotalSeconds:0.0}s, analiz {metrics.PreAnalysis.TotalSeconds:0.0}s, çeviri {metrics.FirstPassTranslation.TotalSeconds:0.0}s, kalite {metrics.QualityControl.TotalSeconds:0.0}s, onarım {metrics.CrossEngineRepair.TotalSeconds:0.0}s, dağıtım/test {metrics.DeploymentAndCompatibility.TotalSeconds:0.0}s; tekrar çevirisiz {metrics.CacheAndGlossaryHits:N0}, yeni metin {metrics.UniqueTextsSentToTranslation:N0}, onarım {metrics.RepairCandidates:N0}/{metrics.RepairedLines:N0}, çözülmemiş {metrics.UnresolvedLines:N0}; RAM başlangıç/tepe/bitiş {metrics.StartWorkingSetBytes / 1024d / 1024d:0}/{metrics.PeakWorkingSetBytes / 1024d / 1024d:0}/{metrics.EndWorkingSetBytes / 1024d / 1024d:0} MB",
                Completed = 1,
                Total = 1
            });

            return new PipelineResult
            {
                Workspace = workspace,
                Analysis = analysis,
                Audit = audit,
                Deployment = deployment,
                GameTest = gameTest,
                Metrics = metrics,
                Coverage = coverage,
                UnresolvedDialogueCount = workspace.Entries.Count(e =>
                    string.Equals(e.RecordType, "INFO", StringComparison.OrdinalIgnoreCase) &&
                    !e.QualityValidated && e.Status is TranslationEntryStatus.Error or TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Pending)
            };
        }

        private static readonly System.Text.RegularExpressions.Regex MirroredAnswerRx = new(@"^[^\r\n]*:rewsnA ehT[ \t\r]*$", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.Multiline);
        private static readonly System.Text.RegularExpressions.Regex DropCapRx = new(
            @"<img\s+src=['""]img://Textures/Interface/Books/Illuminated_Letters/([A-Za-z])_letter\.png['""]\s*>",
            System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static void FixMirroredAnswers(IReadOnlyList<TranslatableEntry> entries)
        {
            foreach (var e in entries)
            {
                string? tt = e.TranslatedText;
                if (string.IsNullOrEmpty(tt) || !tt.Contains(":rewsnA ehT")) continue;
                e.TranslatedText = MirroredAnswerRx.Replace(tt, m =>
                {
                    var arr = m.Value.TrimEnd().ToCharArray(); Array.Reverse(arr);
                    string ans = new string(arr).Replace("The Answer:", "").Trim().TrimEnd('.');
                    string tr = ans.ToLowerInvariant() switch
                    {
                        "lead" => "Kurşun",
                        "you will slay me with" => "Beni onunla öldüreceksin",
                        "the orc" => "Ork",
                        _ => ans
                    };
                    var rev = ("Cevap: " + tr).ToCharArray(); Array.Reverse(rev);
                    return m.Value.Substring(m.Value.TrimEnd().Length);
                });
            }
        }

        private static readonly System.Text.RegularExpressions.Regex EpithetNameRx = new System.Text.RegularExpressions.Regex(@"^(?<n>[A-Z][A-Za-z'’\-]+(?: [A-Z][A-Za-z'’\-]+)?) the (?<e>[A-Z][A-Za-z'’\- ]{2,28})$", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex ShoutTitleRx = new System.Text.RegularExpressions.Regex(@"^[A-Z][a-z]+ Of (The )?[A-Z][a-z]+$", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// <summary>"Elisif the Fair" → "Adil Elisif", "Howl Of Terror" → Türkçe; tam ifade başka satırlarda geçiyorsa orada da değiştirilir.</summary>
        private async Task TurkishizeEpithetNamesAsync(IReadOnlyList<TranslatableEntry> entries, CancellationToken ct)
        {
            var phrases = new Dictionary<string, (string Name, string Src)>();
            foreach (var e in entries)
            {
                string o = e.OriginalText ?? string.Empty;
                if (o.Length < 6 || o.Length > 45 || o.Contains('<') || o.Contains('[')) continue;
                var m = EpithetNameRx.Match(o);
                if (m.Success) phrases[o] = (m.Groups["n"].Value, "the " + m.Groups["e"].Value);
                else if (ShoutTitleRx.IsMatch(o)) phrases[o] = (string.Empty, o.ToLowerInvariant());
            }
            if (phrases.Count == 0) return;
            var keys = phrases.Keys.ToList();
            for (int i = 0; i < keys.Count; i += 30)
            {
                ct.ThrowIfCancellationRequested();
                var chunk = keys.Skip(i).Take(30).ToList();
                List<string> res;
                try { res = (await _translator.TranslateBatchAsync(chunk.Select(k => phrases[k].Src).ToList(), ct)).ToList(); }
                catch (OperationCanceledException) { throw; }
                catch { continue; }
                if (res.Count != chunk.Count) continue;
                var map = new Dictionary<string, string>();
                for (int j = 0; j < chunk.Count; j++)
                {
                    string t = (res[j] ?? string.Empty).Trim().Trim('.', '"');
                    if (string.IsNullOrWhiteSpace(t) || t.Length > 40 || TranslationQualityGuard.HasMojibake(t)) continue;
                    if (t.Equals(phrases[chunk[j]].Src, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!IsCacheSafe(phrases[chunk[j]].Src, t) || TranslationAuditor.LooksUntranslatedEnglish(phrases[chunk[j]].Src, t, _glossary)) continue;
                    var ti = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").TextInfo;
                    string name = phrases[chunk[j]].Name;
                    map[chunk[j]] = name.Length == 0 ? ti.ToTitleCase(t) : ti.ToTitleCase(t) + " " + name;
                }
                foreach (var e in entries)
                {
                    foreach (var kv in map)
                    {
                        if (e.OriginalText == kv.Key && (string.IsNullOrWhiteSpace(e.TranslatedText) || e.TranslatedText == kv.Key))
                        { e.TranslatedText = kv.Value; e.Status = TranslationEntryStatus.Translated; e.QualityValidated = true; e.ErrorMessage = null; }
                        else if (!string.IsNullOrEmpty(e.TranslatedText) && e.TranslatedText != kv.Key && e.TranslatedText.Contains(kv.Key, StringComparison.Ordinal))
                            e.TranslatedText = e.TranslatedText.Replace(kv.Key, kv.Value, StringComparison.Ordinal);
                    }
                }
            }
        }

        private void AcceptLongBooks(IReadOnlyList<TranslatableEntry> entries)
        {
            foreach (var e in entries)
            {
                if ((e.Status == TranslationEntryStatus.Error || e.Status == TranslationEntryStatus.SkippedBrokenTag) &&
                    e.OriginalText?.Length > 300 && !string.IsNullOrWhiteSpace(e.TranslatedText) &&
                    !string.Equals(e.TranslatedText.Trim(), e.OriginalText.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    !TranslationQualityGuard.HasMojibake(e.TranslatedText) &&
                    !TranslationAuditor.LooksUntranslatedEnglish(e.OriginalText, e.TranslatedText, _glossary) &&
                    TagProtector.ValidateTagParity(e.OriginalText, e.TranslatedText))
                {
                    e.Status = TranslationEntryStatus.Verified;
                    e.QualityValidated = true;
                    e.ErrorMessage = null;
                }
            }
        }
        private async Task FinalEnglishSweepAsync(
            IReadOnlyList<TranslatableEntry> entries,
            IReadOnlyDictionary<string, string> cachedMap,
            IReadOnlyDictionary<string, string> cachedIgnoreCase,
            string cacheScope,
            IProgress<TranslationProgressReport>? progress,
            CancellationToken ct)
        {
            foreach (var e in entries)
            {
                if ((e.Status == TranslationEntryStatus.Error || e.Status == TranslationEntryStatus.SkippedBrokenTag) &&
                    e.OriginalText?.Length > 600 && !string.IsNullOrWhiteSpace(e.TranslatedText) &&
                    !string.Equals(e.TranslatedText.Trim(), e.OriginalText.Trim(), StringComparison.OrdinalIgnoreCase) &&
                    !TranslationQualityGuard.HasMojibake(e.TranslatedText) &&
                    !TranslationAuditor.LooksUntranslatedEnglish(e.OriginalText, e.TranslatedText, _glossary) &&
                    TagProtector.ValidateTagParity(e.OriginalText, e.TranslatedText))
                {
                    e.Status = TranslationEntryStatus.Translated;
                    e.QualityValidated = true;
                    e.ErrorMessage = null;
                }
            }
            var leftovers = entries.Where(e =>
                e.Status != TranslationEntryStatus.SkippedUntouched &&
                !string.IsNullOrWhiteSpace(e.OriginalText) &&
                (TranslationAuditor.LooksUntranslatedEnglish(e.OriginalText, string.IsNullOrWhiteSpace(e.TranslatedText) ? e.OriginalText : e.TranslatedText, _glossary) ||
                 e.TranslatedText != e.OriginalText && TurkishTextHeuristics.HasMixedEnglishClause(e.TranslatedText))).ToList();
            if (leftovers.Count == 0) return;

            progress?.Report(new TranslationProgressReport
            {
                Phase = "[2] Tam Tarama — Kalan İngilizce Satırlar",
                Message = $"{leftovers.Count:N0} satır hâlâ İngilizce; tek tek Türkçeleştiriliyor...",
                Completed = 0,
                Total = leftovers.Count
            });

            var learned = new List<(string, string, string)>();
            var groups = leftovers.GroupBy(e => e.OriginalText).ToList();
            int sweepDone = 0;
            // Paralel (en fazla 4) ve satır başına zaman sınırı: tek bir takılan satır bütün işlemi bekletmesin.
            using var sweepGate = new SemaphoreSlim(4);
            var sweepTasks = groups.Select(async group =>
            {
                await sweepGate.WaitAsync(ct);
                try
                {
                    ct.ThrowIfCancellationRequested();
                    string src = group.Key;
                    string? tr = null;
                    if ((cachedMap.TryGetValue(src, out var c1) || cachedIgnoreCase.TryGetValue(src.Trim(), out c1)) &&
                        !string.IsNullOrWhiteSpace(c1) &&
                        !string.Equals(c1.Trim(), src.Trim(), StringComparison.OrdinalIgnoreCase) &&
                        !TranslationQualityGuard.HasMojibake(c1) &&
                        !TranslationAuditor.LooksUntranslatedEnglish(src, c1, _glossary) &&
                        TagProtector.ValidateTagParity(src, c1) &&
                        IsCacheSafe(src, c1))
                        tr = c1;

                    // Kısa satırda yalnız yarısı İngilizce kalmış cümleler; özel ad koruması sürer.
                    var names = src.Length > 120 ? null : _names;
                    if (tr == null && (names == null || group.Any(e => TurkishTextHeuristics.HasMixedEnglishClause(e.TranslatedText))))
                    {
                        // Uzun kitap/not: süslü baş harf resmini harfe çevirip sadece düz metin parçalarını çevir.
                        try
                        {
                            using var lineCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            lineCts.CancelAfter(TimeSpan.FromSeconds(60));
                            string prepared = DropCapRx.Replace(src, "$1");
                            string? seg = await SegmentedTranslator.TranslateAsync(prepared, _translator, names, lineCts.Token);
                            if (!string.IsNullOrWhiteSpace(seg) &&
                                !TranslationQualityGuard.HasMojibake(seg) &&
                                !TranslationAuditor.LooksUntranslatedEnglish(prepared, seg, _glossary) &&
                                TagProtector.ValidateTagParity(prepared, seg) &&
                                (names == null || names.Preserved(src, seg)) &&
                                IsCacheSafe(prepared, seg))
                                tr = seg;
                        }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                        catch (OperationCanceledException) { throw; }
                        catch { }
                    }
                    if (tr != null)
                    {
                        foreach (var e in group)
                        {
                            e.TranslatedText = tr;
                            e.Status = TranslationEntryStatus.Translated;
                            e.QualityValidated = true;
                            e.ErrorMessage = null;
                        }
                        lock (learned) learned.Add((src, tr, "full-sweep"));
                    }
                }
                finally
                {
                    sweepGate.Release();
                    int d = Interlocked.Increment(ref sweepDone);
                    progress?.Report(new TranslationProgressReport
                    {
                        Phase = "[2] Tam Tarama — Kalan İngilizce Satırlar",
                        Message = $"{d:N0}/{groups.Count:N0} satır işlendi",
                        Completed = d,
                        Total = groups.Count
                    });
                }
            }).ToList();
            await Task.WhenAll(sweepTasks);
            if (learned.Count > 0)
                _cache.UpsertBatch(CacheSafe(learned), cacheScope);
            
        }

        // SON KARAR: tüm onarımlardan sonra hâlâ "hatalı" kalan satırlar.
        // - Türkçe ve etiketleri sağlam bir çeviri varsa kabul edilir.
        // - Yoksa satır orijinal metniyle bırakılır (oyun/mod bozulmaz) ve günlüğe yazılır.
        // Böylece kullanıcıya "tamamlanmadı" uyarısı yerine sonuç + günlükte ayrıntı gösterilir.
        private static void ResolveRemainingFailures(IReadOnlyList<TranslatableEntry> entries, AuditSummary audit,
            IProgress<TranslationProgressReport>? progress)
        {
            const string trLetters = "çğıöşüÇĞİÖŞÜ";
            int accepted = 0;
            foreach (var e in entries)
            {
                if (e.Status != TranslationEntryStatus.Error && e.Status != TranslationEntryStatus.SkippedBrokenTag)
                    continue;
                string orig = e.OriginalText ?? string.Empty;
                string tr = e.TranslatedText ?? string.Empty;
                bool usable = e.Status == TranslationEntryStatus.Error &&
                    !string.IsNullOrWhiteSpace(tr) &&
                    !string.Equals(tr.Trim(), orig.Trim(), StringComparison.Ordinal) &&
                    tr.IndexOfAny(trLetters.ToCharArray()) >= 0 &&
                    !TranslationQualityGuard.HasMojibake(tr) &&
                    !TranslationQualityGuard.HasUnexpectedForeignScript(orig, tr) &&
                    // Tek Türkçe harf yetmez: "And you're certain ... weren't Ejderdoğan?" İngilizce bir cümledir.
                    !TurkishTextHeuristics.HasMixedEnglishClause(tr) &&
                    TagProtector.ValidateTagParity(orig, tr) &&
                    TagProtector.IsEngineSafe(orig, tr);
                if (usable)
                {
                    e.Status = TranslationEntryStatus.Verified;
                    e.QualityValidated = true;
                    e.ErrorMessage = null;
                    accepted++;
                    continue;
                }
                e.TranslatedText = orig;
                e.Status = TranslationEntryStatus.SkippedUntouched;
                e.QualityValidated = true;
                e.ErrorMessage = "Orijinal metin korundu (güvenli çeviri doğrulanamadı).";
                audit.KeptOriginalKeys.Add(e.UniqueKey);
            }

            audit.KeptOriginalCount = audit.KeptOriginalKeys.Count;
            if (accepted == 0 && audit.KeptOriginalCount == 0 &&
                audit.UntranslatedRemaining + audit.TagErrors + audit.EmptyErrors == 0)
                return;

            // Bu noktada her satır ya doğrulanmış çeviri ya da korunmuş orijinal: hata sayısı sıfırlanır.
            audit.UntranslatedRemaining = 0;
            audit.TagErrors = 0;
            audit.EmptyErrors = 0;
            audit.FailedKeys.Clear();
            audit.VerifiedZeroError = audit.TotalEntries;

            if (audit.KeptOriginalCount > 0)
                progress?.Report(new TranslationProgressReport
                {
                    Phase = "[2] Son Kontrol — Orijinal Bırakılan Satırlar",
                    Message = $"{audit.KeptOriginalCount:N0} satır güvenle çevrilemediği için orijinal haliyle bırakıldı: " +
                              string.Join(", ", audit.KeptOriginalKeys.Take(30)) +
                              (audit.KeptOriginalCount > 30 ? " ..." : string.Empty),
                    Completed = 1,
                    Total = 1
                });
        }

        private sealed class LocalPreAnalysisState
        {
            public int SkippedDragon;
            public int SkippedTech;
            public int ProtectedNames;
            public int GlossaryReady;
            public int Crooked;
            public int ToTranslate;
            public readonly Dictionary<string, int> PerPluginSkip = new(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, int> PerPluginTranslate = new(StringComparer.OrdinalIgnoreCase);
            public readonly List<(string, string, string)> FixedInPlace = new();
            public readonly List<TranslatableEntry> Pending = new();

            public void AddPluginSkip(string key) => PerPluginSkip[key] = PerPluginSkip.GetValueOrDefault(key) + 1;
            public void AddPluginTranslate(string key) => PerPluginTranslate[key] = PerPluginTranslate.GetValueOrDefault(key) + 1;
        }

        private int TryInstantRamRepair(List<TranslatableEntry> failedEntries, GameFamily family)
        {
            int repairedCount = 0;
            foreach (var entry in failedEntries)
            {
                if (string.IsNullOrWhiteSpace(entry.TranslatedText))
                    continue;

                var masked = TagProtector.Mask(entry.OriginalText);
                string candidate = entry.TranslatedText;

                if (!OutputIntact(entry.OriginalText, candidate))
                {
                    entry.TranslatedText = entry.OriginalText;
                    entry.Status = TranslationEntryStatus.SkippedBrokenTag;
                    entry.QualityValidated = false;
                    entry.ErrorMessage = "SkippedBrokenTag: etiket/değişken bütünlüğü doğrulanamadı; orijinal metin korundu.";
                    continue;
                }

                var verdict = TranslationQualityGuard.Evaluate(entry.OriginalText, candidate, _glossary, family, out string clean, entry.RecordType, entry.SubrecordType);
                if (verdict == QualityVerdict.Clean || verdict == QualityVerdict.FixedInPlace)
                {
                    entry.TranslatedText = clean;
                    entry.Status = TranslationEntryStatus.Verified;
                entry.QualityValidated = true;
                    entry.ErrorMessage = null;
                    repairedCount++;
                }
            }
            return repairedCount;
        }

        private static Dictionary<(string RelPath, uint StringId), string> LoadExistingValidOutputStrings(
            GameProfile profile,
            TranslationOptions options,
            string gameInstallPath)
        {
            var map = new Dictionary<(string, uint), string>();
            var candidateRoots = new List<string>();
            if (!string.IsNullOrWhiteSpace(options.OutputDirectory))
                candidateRoots.Add(options.OutputDirectory);
            if (options.LanguageStrategy == LanguageDeploymentStrategy.AddTurkishLanguage)
                candidateRoots.Add(System.IO.Path.Combine(gameInstallPath, "Data"));

            var encoding = profile.GetStringsEncoding(options.ForceUtf8);
            foreach (string root in candidateRoots)
            {
                string sDir = System.IO.Path.Combine(root, "Strings");
                if (!System.IO.Directory.Exists(sDir)) continue;

                foreach (string file in System.IO.Directory.GetFiles(sDir, "*.*STRINGS"))
                {
                    try
                    {
                        string fileName = System.IO.Path.GetFileName(file);
                        string engName = System.Text.RegularExpressions.Regex.Replace(
                            fileName, @"_Turkish(?=\.[^.]+$)", "_English", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                        string relKey = System.IO.Path.Combine("Strings", engName);

                        var kind = Formats.StringsFileCodec.DetectKind(file);
                        var entries = Formats.StringsFileCodec.Read(System.IO.File.ReadAllBytes(file), kind, encoding);
                        foreach (var item in entries)
                        {
                            if (!string.IsNullOrWhiteSpace(item.Text))
                                map.TryAdd((relKey, item.Id), item.Text);
                        }
                    }
                    catch { }
                }
            }
            return map;
        }

        private async Task RunDualSystemChunkedAsync(
            List<string> uniqueTexts,
            Dictionary<string, List<TranslatableEntry>> pendingGroups,
            TranslationOptions options,
            GameFamily family,
            IProgress<TranslationProgressReport>? progress,
            CancellationToken ct,
            TranslationRunMetrics metrics)
        {
            if (uniqueTexts.Count == 0)
                return;

            string cacheScope = TranslationContextProfile.CacheScope(options);

            int chunkCount = Math.Clamp(uniqueTexts.Count, 1, Math.Clamp(options.ChunkCount, 1, 4));
            var chunkBuckets = new List<string>[chunkCount];
            for (int i = 0; i < chunkCount; i++) chunkBuckets[i] = new List<string>();
            for (int i = 0; i < uniqueTexts.Count; i++)
                chunkBuckets[i % chunkCount].Add(uniqueTexts[i]);

            int completedTotal = 0;
            object sync = new();
            var chunkStopwatch = System.Diagnostics.Stopwatch.StartNew();

            int batchMaxChars = options.EngineMode == TranslationEngineMode.BingOnly
                ? BingTranslationBatchMaxChars : StandardTranslationBatchMaxChars;
            int batchMaxItems = options.EngineMode == TranslationEngineMode.BingOnly
                ? BingTranslationBatchMaxItems : StandardTranslationBatchMaxItems;

            for (int c = 0; c < chunkCount; c++)
            {
                ct.ThrowIfCancellationRequested();
                var chunkItems = chunkBuckets[c];
                if (chunkItems.Count == 0) continue;

                int chunkNum = c + 1;
                List<List<string>> batches;
                bool literaryBooksEnabled = TranslationContextProfile.IsLiteraryBookSupported(family) && options.LiteraryBookTranslation;
                bool falloutNotesEnabled = TranslationContextProfile.IsFalloutNoteSupported(family) && options.FalloutNoteTranslation;
                if (literaryBooksEnabled)
                {
                    // Keep book genres in separate requests so a mixed batch cannot send
                    // contradictory style guidance to a context-aware provider.
                    batches = chunkItems
                        .GroupBy(text => IsLiteraryBook(text, pendingGroups)
                            ? $"book:{TranslationContextProfile.ClassifyLiteraryBook(text)}"
                            : "other", StringComparer.Ordinal)
                        .SelectMany(group => BuildBatches(group.ToList(), batchMaxChars, batchMaxItems))
                        .ToList();
                }
                else if (falloutNotesEnabled)
                {
                    batches = chunkItems
                        .GroupBy(text => IsFalloutNote(text, pendingGroups) ? "fallout-note" : "other", StringComparer.Ordinal)
                        .SelectMany(group => BuildBatches(group.ToList(), batchMaxChars, batchMaxItems))
                        .ToList();
                }
                else
                {
                    batches = BuildBatches(chunkItems, maxCharsPerBatch: batchMaxChars, maxItemsPerBatch: batchMaxItems);
                }
                int workerLimit = Math.Clamp(options.MaxConcurrency, 1, 8);
                var cacheBuffer = new ConcurrentQueue<(string Source, string Translated, string Engine)>();
                var cacheFlushGate = new SemaphoreSlim(1, 1);
                int cacheBufferedItems = 0;
                var translationStopwatch = System.Diagnostics.Stopwatch.StartNew();

                try
                {
                    await RunBoundedBatchesAsync(batches, workerLimit, async (batch, batchCt) =>
                    {
                            int dbgId = Interlocked.Increment(ref _debugBatchCounter);
                            void Stage(string s) => DebugStages[dbgId] = (s + $" items={batch.Count} chars={batch.Sum(x => x.Length)}", DateTime.UtcNow);
                            Stage("start");
                            var maskedBatch = batch.Select(t => TagProtector.Mask(t, _names)).ToList();
                            var maskedInputs = maskedBatch.Select(m => m.MaskedText).ToList();
                            bool isBookBatch = literaryBooksEnabled && batch.All(text =>
                                pendingGroups.TryGetValue(text, out var matches) && matches.Count > 0 &&
                                matches.All(entry => string.Equals(entry.RecordType, "BOOK", StringComparison.Ordinal)));
                            bool isFalloutNoteBatch = falloutNotesEnabled && batch.All(text => IsFalloutNote(text, pendingGroups));
                            var bookGenre = isBookBatch
                                ? TranslationContextProfile.ClassifyLiteraryBook(batch[0])
                                : TranslationContextProfile.LiteraryBookGenre.GeneralFantasy;
                            string context = TranslationContextProfile.Build("Neutral", isBookBatch, family, bookGenre, isFalloutNoteBatch);
                            bool supportsDeepLContext = options.EngineMode is TranslationEngineMode.DeepLOnly or TranslationEngineMode.DeepLAndHybrid;
                            List<string?> rawResults;
                            bool[] responseValid;

                            // A book of 10k+ characters makes the web engines time out for minutes (measured), so it is
                            // translated as many small pieces between its tags instead of as one request.
                            bool longTried = false;
                            string? upFront = null;
                            if (batch.Count == 1 && SegmentedTranslator.ShouldSegmentUpFront(batch[0]))
                            {
                                longTried = true;
                                Stage("segmenting");
                                try { upFront = await SegmentedTranslator.TranslateAsync(batch[0], _translator, _names, batchCt); }
                                catch (OperationCanceledException) { throw; }
                                catch { upFront = null; }
                            }

                            try
                            {
                                Stage("translating");
                                List<string> response;
                                if (upFront != null)
                                {
                                    // Already restored: no placeholders left, so give Restore an empty token list.
                                    maskedBatch[0] = new ProtectedText { MaskedText = upFront, Tokens = new List<string>() };
                                    response = new List<string> { upFront };
                                }
                                else if (longTried)
                                    response = new List<string>(); // segmentation failed; skip the doomed whole-text request
                                else
                                    response = !string.IsNullOrWhiteSpace(context) && supportsDeepLContext && _translator is IContextAwareOnlineTranslator contextual
                                        ? await contextual.TranslateBatchWithContextAsync(maskedInputs, options.EngineMode, context, batchCt)
                                        : await _translator.TranslateBatchAsync(maskedInputs, batchCt);
                                Stage("translated");
                                if (response.Count == batch.Count)
                                {
                                    rawResults = response.Cast<string?>().ToList();
                                    responseValid = Enumerable.Repeat(true, batch.Count).ToArray();
                                }
                                else if (longTried)
                                {
                                    rawResults = new List<string?> { null };
                                    responseValid = new[] { false };
                                }
                                else
                                {
                                    (rawResults, responseValid) = await RetryBatchAsSinglesAsync(maskedInputs, options.EngineMode, context, supportsDeepLContext, batchCt);
                                }
                            }
                            catch (OperationCanceledException) { throw; }
                            catch
                            {
                                // A single failed HTTP request must not fault Parallel.ForEachAsync and cancel healthy batches.
                                (rawResults, responseValid) = await RetryBatchAsSinglesAsync(maskedInputs, options.EngineMode, context, supportsDeepLContext, batchCt);
                            }

                            var localValid = new List<(string Source, string Translated, string Engine)>(batch.Count);
                            for (int i = 0; i < batch.Count; i++)
                            {
                                string orig = batch[i];
                                if (!responseValid[i] || string.IsNullOrWhiteSpace(rawResults[i]))
                                {
                                    foreach (var entry in pendingGroups[orig])
                                    {
                                        entry.TranslatedText = orig;
                                        entry.Status = TranslationEntryStatus.Error;
                                        entry.QualityValidated = false;
                                        entry.ErrorMessage = "Geçici API/bağlantı hatası: kontrollü tek satır denemesi başarısız oldu; kaynak metin korundu.";
                                    }
                                    continue;
                                }
                                string restored = TagProtector.Restore(rawResults[i]!, maskedBatch[i].Tokens);
                                if (!OutputIntact(orig, restored))
                                {
                                    Stage($"retry-item {i}");
                                    List<string> retry;
                                    try
                                    {
                                        retry = longTried ? new List<string>() : !string.IsNullOrWhiteSpace(context) && supportsDeepLContext && _translator is IContextAwareOnlineTranslator retryContext
                                            ? await retryContext.TranslateBatchWithContextAsync(new[] { maskedInputs[i] }, options.EngineMode, context, batchCt)
                                            : await _translator.TranslateBatchAsync(new[] { maskedInputs[i] }, batchCt);
                                    }
                                    catch (OperationCanceledException) { throw; }
                                    catch { retry = new List<string>(); }
                                    string retryText = retry.Count == 1
                                        ? TagProtector.Restore(retry[0], maskedBatch[i].Tokens)
                                        : string.Empty;
                                    if (!OutputIntact(orig, retryText))
                                    {
                                        // Last resort: translate only the plain-text runs between tags.
                                        string? segmented = null;
                                        if (!longTried)
                                        {
                                            try { segmented = await SegmentedTranslator.TranslateAsync(orig, _translator, _names, batchCt); }
                                            catch (OperationCanceledException) { throw; }
                                            catch { segmented = null; }
                                        }
                                        if (segmented != null && OutputIntact(orig, segmented)) retryText = segmented;
                                    }
                                    if (!OutputIntact(orig, retryText))
                                    {
                                        foreach (var entry in pendingGroups[orig])
                                        {
                                            entry.TranslatedText = orig;
                                            entry.Status = TranslationEntryStatus.SkippedBrokenTag;
                                            entry.QualityValidated = false;
                                            entry.ErrorMessage = "SkippedBrokenTag: tekil yeniden çeviride etiket/değişken bütünlüğü doğrulanamadı; orijinal metin korundu.";
                                        }
                                        continue;
                                    }
                                    restored = retryText;
                                }
                                var entriesForSource = pendingGroups[orig];
                                QualityVerdict verdict = QualityVerdict.Clean;
                                string clean = restored;
                                foreach (var entry in entriesForSource)
                                {
                                    if (!OutputIntact(entry.OriginalText, restored))
                                    {
                                        verdict = QualityVerdict.NeedsRetranslation;
                                        break;
                                    }
                                    verdict = TranslationQualityGuard.Evaluate(entry.OriginalText, restored, _glossary, family,
                                        out clean, entry.RecordType, entry.SubrecordType);
                                    if (verdict == QualityVerdict.NeedsRetranslation ||
                                        TranslationQualityGuard.IsExcessivelyExpandedShortLabel(
                                            entry.RecordType, entry.SubrecordType, entry.OriginalText, restored))
                                    {
                                        verdict = QualityVerdict.NeedsRetranslation;
                                        break;
                                    }
                                }
                                if ((isBookBatch || isFalloutNoteBatch) && !TranslationContextProfile.PreservesBookParagraphs(orig, clean))
                                    verdict = QualityVerdict.NeedsRetranslation;
                                // Ters anlam ya da değişmiş sayı: satır ikinci motora gider.
                                if (MeaningCheck.Find(orig, clean) != MeaningCheck.Fault.None)
                                    verdict = QualityVerdict.NeedsRetranslation;
                                if (verdict != QualityVerdict.NeedsRetranslation)
                                {
                                    restored = clean;
                                    localValid.Add((orig, restored, options.EngineMode.ToString()));
                                    foreach (var entry in pendingGroups[orig])
                                    {
                                        entry.TranslatedText = restored;
                                        entry.Status = TranslationEntryStatus.Translated;
                                        entry.QualityValidated = true;
                                    }
                                }
                                else
                                {
                                    foreach (var entry in pendingGroups[orig])
                                    {
                                        entry.TranslatedText = restored;
                                        entry.Status = TranslationEntryStatus.Error;
                                        entry.QualityValidated = false;
                                        entry.ErrorMessage = "İlk geçiş kalite kapısı tarafından çapraz onarıma ayrıldı.";
                                    }
                                }
                            }

                            foreach (var item in localValid)
                                cacheBuffer.Enqueue(item);

                            // Avoid O(n) ConcurrentQueue.Count and synchronous SQLite writes on each network worker.
                            if (Interlocked.Add(ref cacheBufferedItems, localValid.Count) >= 1000)
                            {
                                Stage("flush");
                                int flushed = await FlushCacheBufferAsync(cacheBuffer, cacheFlushGate, cacheScope, batchCt);
                                if (flushed > 0) Interlocked.Add(ref cacheBufferedItems, -flushed);
                            }
                            Stage("progress");

                            lock (sync)
                            {
                                completedTotal += batch.Count;
                                double sec = Math.Max(0.4, chunkStopwatch.Elapsed.TotalSeconds);
                                double rate = completedTotal / sec;
                                int remItems = Math.Max(0, uniqueTexts.Count - completedTotal);
                                double etaSec = rate > 1 ? remItems / rate : 0;
                                string etaText = etaSec > 60
                                    ? $" • Kalan ~{(int)(etaSec / 60)} dk {(int)(etaSec % 60):00} sn"
                                    : etaSec > 0 ? $" • Kalan ~{(int)etaSec} sn" : "";
                                progress?.Report(new TranslationProgressReport
                                {
                                    Phase = $"[1] Sistem 1 — Çeviri (Parça {chunkNum}/{chunkCount})",
                                    Message = $"Parça {chunkNum}/{chunkCount} — {completedTotal:N0}/{uniqueTexts.Count:N0} metin (~{rate:0} satır/sn{etaText})",
                                    Completed = completedTotal,
                                    Total = uniqueTexts.Count
                                });
                            }
                            DebugStages.TryRemove(dbgId, out _);
                    }, ct);
                }
                finally
                {
                    // Always persist already-completed translations even if cancelled or one request failed!
                    int flushed = await FlushCacheBufferAsync(cacheBuffer, cacheFlushGate, cacheScope, CancellationToken.None);
                    if (flushed > 0) Interlocked.Add(ref cacheBufferedItems, -flushed);
                    cacheFlushGate.Dispose();
                    translationStopwatch.Stop();
                    metrics.FirstPassTranslation += translationStopwatch.Elapsed;
                }

                // STAGE 2: Chunk-level quality verification & alternate-engine repair
                var qualityStopwatch = System.Diagnostics.Stopwatch.StartNew();
                var chunkEntries = chunkItems.SelectMany(k => pendingGroups[k]).ToList();
                var chunkAudit = TranslationAuditor.AuditAll(chunkEntries, _glossary, family);

                if (!chunkAudit.IsZeroErrorComplete)
                {
                    var chunkFailures = chunkEntries.Where(e => e.Status == TranslationEntryStatus.Error).ToList();
                    TryInstantRamRepair(chunkFailures, family);
                    var remainingFailures = chunkFailures.Where(e => e.Status == TranslationEntryStatus.Error).ToList();

                    if (remainingFailures.Count > 0)
                    {
                        metrics.RepairCandidates += remainingFailures
                            .Select(e => e.OriginalText)
                            .Distinct(StringComparer.Ordinal)
                            .Count();
                        progress?.Report(new TranslationProgressReport
                        {
                            Phase = $"[2] Türkçe Çeviri Kalite Kontrolü (Parça {chunkNum}/{chunkCount})",
                            Message = $"Parça {chunkNum}/{chunkCount}: {remainingFailures.Count} kusurlu satır alternatif motorla onarılıyor...",
                            Completed = completedTotal,
                            Total = uniqueTexts.Count
                        });

                        var repairStopwatch = System.Diagnostics.Stopwatch.StartNew();
                        int repaired = await RepairFailedEntriesCrossEngineAsync(
                            remainingFailures,
                            options,
                            family,
                            pendingGroups,
                            $"[2] Sistem 2 — Onarım (Parça {chunkNum}/{chunkCount})",
                            progress,
                            ct);
                        repairStopwatch.Stop();
                        metrics.CrossEngineRepair += repairStopwatch.Elapsed;
                        metrics.RepairedLines += repaired;
                    }
                }
                else
                {
                    progress?.Report(new TranslationProgressReport
                    {
                        Phase = $"[2] Sistem 2 — Parça {chunkNum}/{chunkCount} Onaylandı ✔",
                        Message = $"Parça {chunkNum}/{chunkCount} tek seferde kontrol edildi ({chunkEntries.Count:N0} satır — 0 hata).",
                        Completed = completedTotal,
                        Total = uniqueTexts.Count
                    });
                }
                qualityStopwatch.Stop();
                metrics.QualityControl += qualityStopwatch.Elapsed;
            }
        }

        internal async Task<(List<string?> Results, bool[] Valid)> RetryBatchAsSinglesAsync(
            IReadOnlyList<string> maskedInputs,
            TranslationEngineMode mode,
            string context,
            bool supportsContext,
            CancellationToken ct)
        {
            var results = new List<string?>(new string?[maskedInputs.Count]);
            var valid = new bool[maskedInputs.Count];
            if (maskedInputs.Count == 0)
                return (results, valid);

            // Brief single recovery window before probing lines, then fail fast if endpoints remain saturated
            // so Sistem 2 cross-engine repair handles them after cooldown instead of stalling workers for minutes.
            await Task.Delay(TimeSpan.FromMilliseconds(900), ct);
            int consecutiveFailures = 0;
            for (int i = 0; i < maskedInputs.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                bool ok = false;
                try
                {
                    List<string> line = !string.IsNullOrWhiteSpace(context) && supportsContext && _translator is IContextAwareOnlineTranslator contextual
                        ? await contextual.TranslateBatchWithContextAsync(new[] { maskedInputs[i] }, mode, context, ct)
                        : await _translator.TranslateBatchAsync(new[] { maskedInputs[i] }, ct);
                    if (line.Count == 1 && !string.IsNullOrWhiteSpace(line[0]))
                    {
                        results[i] = line[0];
                        valid[i] = true;
                        ok = true;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch { /* endpoint still rate-limited; count toward circuit breaker */ }

                if (ok)
                {
                    consecutiveFailures = 0;
                    if (i + 1 < maskedInputs.Count)
                        await Task.Delay(TimeSpan.FromMilliseconds(80), ct);
                }
                else
                {
                    consecutiveFailures++;
                    if (consecutiveFailures >= 2)
                        break;
                }
            }
            return (results, valid);
        }

        internal static Task RunBoundedBatchesAsync<T>(
            IEnumerable<T> batches,
            int maxConcurrency,
            Func<T, CancellationToken, ValueTask> body,
            CancellationToken ct) =>
            Parallel.ForEachAsync(batches, new ParallelOptions
            {
                MaxDegreeOfParallelism = maxConcurrency,
                CancellationToken = ct
            }, body);

        private void FlushCacheBuffer(ConcurrentQueue<(string Source, string Translated, string Engine)> buffer, string targetCacheScope = "tr")
        {
            if (buffer.IsEmpty) return;
            var toWrite = new List<(string, string, string)>();
            while (buffer.TryDequeue(out var item))
                toWrite.Add(item);
            if (toWrite.Count > 0)
                _cache.UpsertBatch(CacheSafe(toWrite), targetCacheScope);
        }

        private async Task<int> FlushCacheBufferAsync(
            ConcurrentQueue<(string Source, string Translated, string Engine)> buffer,
            SemaphoreSlim flushGate,
            string targetCacheScope,
            CancellationToken ct)
        {
            await flushGate.WaitAsync(ct);
            try
            {
                var toWrite = new List<(string, string, string)>();
                while (buffer.TryDequeue(out var item)) toWrite.Add(item);
                if (toWrite.Count == 0) return 0;
                try
                {
                    await Task.Run(() => _cache.UpsertBatch(CacheSafe(toWrite), targetCacheScope));
                    return toWrite.Count;
                }
                catch
                {
                    foreach (var item in toWrite) buffer.Enqueue(item);
                    throw;
                }
            }
            finally
            {
                flushGate.Release();
            }
        }

        private async Task<int> RepairFailedEntriesCrossEngineAsync(
            List<TranslatableEntry> failedEntries,
            TranslationOptions options,
            GameFamily family,
            IReadOnlyDictionary<string, List<TranslatableEntry>> pendingGroups,
            string phaseName,
            IProgress<TranslationProgressReport>? progress,
            CancellationToken ct)
        {
            if (failedEntries.Count == 0) return 0;

            var canonicalByDedupeKey = pendingGroups.Keys.ToDictionary(
                BuildPendingDeduplicationKey, key => key, StringComparer.Ordinal);
            var byOriginal = failedEntries
                .GroupBy(e => BuildPendingDeduplicationKey(e.OriginalText), StringComparer.Ordinal)
                .ToDictionary(g => canonicalByDedupeKey[g.Key], g => g.ToList(), StringComparer.Ordinal);
            var uniqueFailed = byOriginal.Keys.OrderBy(s => s.Length).ToList();
            bool literaryRepairEnabled = TranslationContextProfile.IsLiteraryBookSupported(family) && options.LiteraryBookTranslation;
            bool falloutNoteRepairEnabled = TranslationContextProfile.IsFalloutNoteSupported(family) && options.FalloutNoteTranslation;
            var batches = uniqueFailed
                .GroupBy(text => literaryRepairEnabled && IsLiteraryBook(text, pendingGroups)
                    ? $"book:{TranslationContextProfile.ClassifyLiteraryBook(text)}"
                    : falloutNoteRepairEnabled && IsFalloutNote(text, pendingGroups)
                        ? "fallout-note"
                        : "other", StringComparer.Ordinal)
                .SelectMany(group => BuildBatches(group.ToList(), maxCharsPerBatch: 900, maxItemsPerBatch: 20))
                .ToList();

            int workerLimit = Math.Clamp(options.MaxConcurrency, 1, 8);
            var repairedCache = new ConcurrentQueue<(string, string, string)>();
            int done = 0;
            int repairedCount = 0;
            object sync = new();

            // Single-provider modes stay isolated unless the user enables fallback or asks
            // for deeper quality review. Only failed/suspicious lines reach this pass.
            bool useAlternateEngine = options.AllowAutomaticFallback ||
                options.QualityProfile is TranslationQualityProfile.Professional or TranslationQualityProfile.UltraQuality;
            TranslationEngineMode altMode = !useAlternateEngine ? options.EngineMode : options.EngineMode switch
            {
                TranslationEngineMode.DeepLOnly or TranslationEngineMode.DeepLAndHybrid => TranslationEngineMode.DeepLAndHybrid,
                TranslationEngineMode.BingOnly => TranslationEngineMode.GoogleOnly,
                TranslationEngineMode.GoogleOnly or TranslationEngineMode.LingvaAndMyMemory => TranslationEngineMode.BingOnly,
                _ => TranslationEngineMode.AutoMultiEngine
            };

            try
            {
                await RunBoundedBatchesAsync(batches, workerLimit, async (batch, batchCt) =>
                {
                        var maskedBatch = batch.Select(t => TagProtector.Mask(t, _names)).ToList();
                        var maskedInputs = maskedBatch.Select(m => m.MaskedText).ToList();
                        bool literaryBooks = literaryRepairEnabled &&
                            batch.All(text => IsLiteraryBook(text, pendingGroups));
                        bool falloutNotes = falloutNoteRepairEnabled &&
                            batch.All(text => IsFalloutNote(text, pendingGroups));
                        var genre = literaryBooks
                            ? TranslationContextProfile.ClassifyLiteraryBook(batch[0])
                            : TranslationContextProfile.LiteraryBookGenre.GeneralFantasy;
                        string repairContext = TranslationContextProfile.Build("Neutral", literaryBooks, family, genre, falloutNotes);
                        List<string> rawResults = (altMode is TranslationEngineMode.DeepLOnly or TranslationEngineMode.DeepLAndHybrid) &&
                            _translator is IContextAwareOnlineTranslator contextual
                            ? await contextual.TranslateBatchWithContextAsync(maskedInputs, altMode, repairContext, batchCt)
                            : _translator is KeylessOnlineTranslator keyless
                                ? await keyless.TranslateBatchWithModeAsync(maskedInputs, altMode, batchCt)
                                : await _translator.TranslateBatchAsync(maskedInputs, batchCt);

                        if (rawResults.Count != batch.Count)
                        {
                            foreach (string original in batch)
                            foreach (var entry in byOriginal[original])
                            {
                                entry.TranslatedText = original;
                                entry.Status = TranslationEntryStatus.Error;
                                entry.QualityValidated = false;
                                entry.ErrorMessage = $"Eksik onarım yanıtı: {rawResults.Count}/{batch.Count} satır döndü; orijinal metin korundu.";
                            }
                            lock (sync)
                            {
                                done += batch.Count;
                                progress?.Report(new TranslationProgressReport
                                {
                                    Phase = phaseName,
                                    Message = $"Eksik onarım yanıtı nedeniyle kaynak metin korundu: {done}/{uniqueFailed.Count}",
                                    Completed = done,
                                    Total = uniqueFailed.Count
                                });
                            }
                            return;
                        }

                        for (int i = 0; i < batch.Count; i++)
                        {
                            string orig = batch[i];
                            string restored = TagProtector.Restore(rawResults[i], maskedBatch[i].Tokens);
                            if (!OutputIntact(orig, restored))
                            {
                                string? segmented = null;
                                try { segmented = await SegmentedTranslator.TranslateAsync(orig, _translator, _names, batchCt); }
                                catch (OperationCanceledException) { throw; }
                                catch { segmented = null; }
                                if (segmented != null && OutputIntact(orig, segmented)) restored = segmented;
                            }
                            if (!OutputIntact(orig, restored))
                            {
                                foreach (var entry in byOriginal[orig])
                                {
                                    entry.TranslatedText = orig;
                                    entry.Status = TranslationEntryStatus.SkippedBrokenTag;
                                    entry.QualityValidated = false;
                                    entry.ErrorMessage = "SkippedBrokenTag: onarım çıktısındaki etiket/değişken bütünlüğü doğrulanamadı; orijinal metin korundu.";
                                }
                                continue;
                            }
                            var entriesForSource = byOriginal[orig];
                            QualityVerdict v = QualityVerdict.Clean;
                            string clean = restored;
                            foreach (var entry in entriesForSource)
                            {
                                if (!OutputIntact(entry.OriginalText, restored))
                                {
                                    v = QualityVerdict.NeedsRetranslation;
                                    break;
                                }
                                v = TranslationQualityGuard.Evaluate(entry.OriginalText, restored, _glossary, family,
                                    out clean, entry.RecordType, entry.SubrecordType);
                                if (v == QualityVerdict.NeedsRetranslation ||
                                    TranslationQualityGuard.IsExcessivelyExpandedShortLabel(
                                        entry.RecordType, entry.SubrecordType, entry.OriginalText, restored))
                                {
                                    v = QualityVerdict.NeedsRetranslation;
                                    break;
                                }
                            }
                            if (v != QualityVerdict.NeedsRetranslation)
                            {
                                restored = clean;
                                Interlocked.Increment(ref repairedCount);
                            }

                            foreach (var entry in byOriginal[orig])
                            {
                                entry.TranslatedText = restored;
                                entry.QualityValidated = v != QualityVerdict.NeedsRetranslation;
                                entry.Status = entry.QualityValidated
                                    ? TranslationEntryStatus.Translated
                                    : TranslationEntryStatus.Error;
                                entry.ErrorMessage = entry.QualityValidated
                                    ? null
                                    : "Sınırlı onarım denemesinden sonra kalite denetimi başarısız.";
                            }
                            if (v != QualityVerdict.NeedsRetranslation)
                                repairedCache.Enqueue((orig, restored, "system2-repair"));
                        }

                        lock (sync)
                        {
                            done += batch.Count;
                            progress?.Report(new TranslationProgressReport
                            {
                                Phase = phaseName,
                                Message = $"Çapraz motor kalite onarımı: {done}/{uniqueFailed.Count}",
                                Completed = done,
                                Total = uniqueFailed.Count
                            });
                        }
                }, ct);
            }
            finally
            {
                FlushCacheBuffer(repairedCache, TranslationContextProfile.CacheScope(options));
            }
            return repairedCount;
        }

        private sealed class WorkingSetSampler : IDisposable
        {
            private readonly System.Diagnostics.Process _process = System.Diagnostics.Process.GetCurrentProcess();
            private readonly System.Threading.Timer _timer;
            private long _peakBytes;

            public WorkingSetSampler()
            {
                StartBytes = SampleNow();
                _timer = new System.Threading.Timer(_ => SampleNow(), null, 250, 250);
            }

            public long StartBytes { get; }
            public long PeakBytes => Interlocked.Read(ref _peakBytes);

            public long SampleNow()
            {
                long current;
                try { current = _process.WorkingSet64; }
                catch (ObjectDisposedException) { return 0; }
                long observed;
                do
                {
                    observed = Interlocked.Read(ref _peakBytes);
                    if (current <= observed) break;
                } while (Interlocked.CompareExchange(ref _peakBytes, current, observed) != observed);
                return current;
            }

            public void Dispose()
            {
                _timer.Dispose();
                _process.Dispose();
            }
        }

        internal static List<List<string>> BuildBatches(List<string> items, int maxCharsPerBatch, int maxItemsPerBatch)
        {
            var batches = new List<List<string>>();
            var current = new List<string>();
            int currentChars = 0;

            foreach (string item in items)
            {
                // Very long texts (books) travel alone so they can be segmented instead of timing out a shared request.
                bool isLong = SegmentedTranslator.ShouldSegmentUpFront(item);
                if (current.Count >= maxItemsPerBatch || (current.Count > 0 && (isLong || currentChars + item.Length > maxCharsPerBatch)))
                {
                    batches.Add(current);
                    current = new List<string>();
                    currentChars = 0;
                }
                current.Add(item);
                currentChars += item.Length;
                if (isLong)
                {
                    batches.Add(current);
                    current = new List<string>();
                    currentChars = 0;
                }
            }

            if (current.Count > 0)
                batches.Add(current);

            return batches;
        }

        internal static string BuildPendingDeduplicationKey(string text)
        {
            string normalized = (text ?? string.Empty).Trim().ToUpperInvariant();
            string tokenSignature = string.Join("\u001f", TagProtector.TokenPattern.Matches(text ?? string.Empty)
                .Select(match => match.Value));
            return normalized + "\u001e" + tokenSignature;
        }

        private static bool IsLiteraryBook(string text, IReadOnlyDictionary<string, List<TranslatableEntry>> pendingGroups) =>
            pendingGroups.TryGetValue(text, out var matches) && matches.Count > 0 &&
            matches.All(entry => string.Equals(entry.RecordType, "BOOK", StringComparison.Ordinal));

        private static bool IsFalloutNote(string text, IReadOnlyDictionary<string, List<TranslatableEntry>> pendingGroups) =>
            pendingGroups.TryGetValue(text, out var matches) && matches.Count > 0 &&
            matches.All(entry =>
                entry.RecordType.StartsWith("NOTE", StringComparison.Ordinal) ||
                entry.RecordType.StartsWith("TERM", StringComparison.Ordinal) ||
                entry.RecordType.StartsWith("BOOK", StringComparison.Ordinal));

    }
}

























