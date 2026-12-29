using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests;

/// <summary>Modlarda gerçekten çevrilmemiş benzersiz satırları ve hazır karşılığı olanları dışa aktarır (salt okunur).</summary>
public class LiveModExportTests
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Theory]
    [InlineData(GameType.SkyrimSE)]
    [InlineData(GameType.Fallout4)]
    public void ExportMods(GameType gameType)
    {
        string? outDir = Environment.GetEnvironmentVariable("AETHER_LIVE_OUT");
        if (outDir is null || Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_TESTS") != "1") return;

        var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == gameType && g.Found);
        Assert.NotNull(game);
        var profile = game!.Profile!;
        var mods = PluginScanner.ScanPlugins(profile, game.InstallPath)
            .Where(p => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory)).ToList();
        foreach (var m in mods) m.Selected = true;
        var ws = PluginScanner.ExtractAllTranslatableText(profile, game.InstallPath, mods, forceUtf8: true);

        var family = GameCatalog.GetFamily(gameType);
        var options = new TranslationOptions { TargetGameFamily = family };
        GamebryoUiText.ActiveFamily.Value = family;
        var glossary = new TurkishGlossary();
        glossary.LoadEmbeddedForFamily(family);
        bool skipDragon = family == GameFamily.Skyrim;

        var counts = new SortedDictionary<string, int>();
        void Count(string key) => counts[key] = counts.GetValueOrDefault(key) + 1;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var candidates = new List<TranslatableEntry>();
        var done = new List<(string En, string Tr, string Src)>();
        foreach (var e in ws.Entries)
        {
            string s = e.OriginalText ?? string.Empty;
            if (s.Count(char.IsLetter) < 2) { Count("0 yazisiz"); continue; }
            if (TurkishTextHeuristics.LooksTurkish(s)) { Count("1 zaten turkce"); continue; }
            if (!seen.Add(s)) { Count("2 yinelenen"); continue; }
            if (!GamebryoUiText.TryGetCurated(e, out string curated))
            {
                var d = ContentAnalyzer.Classify(e, skipDragon, family);
                if (d != ContentDisposition.Translate || TranslationQualityGuard.IsNonProseSource(s)) { Count("3 kod/ejderha dili"); continue; }
            }
            else { done.Add((s, curated, "sozluk")); continue; }
            if (CharacterNameGuard.ShouldKeepOriginal(e, options, glossary)) { Count("4 ozel ad"); continue; }
            if (glossary.TryExactMatch(s, out string g)) { done.Add((s, g, "sozluk")); continue; }
            candidates.Add(e);
        }

        using var cache = new TranslationCacheDb(GameDataIsolation.GetTranslationCachePath(gameType, game.InstallPath));
        var sources = candidates.Select(e => e.OriginalText).ToList();
        var reference = cache.LoadReference(sources);
        var cached = cache.LoadForSourcesWithOlderScopes(sources, TranslationContextProfile.CacheScope(options),
            TranslationContextProfile.CacheScopePrefix(options));
        var gameTexts = InstalledTableRefresher.LoadGameTexts(profile, game.InstallPath);

        var need = new List<TranslatableEntry>();
        foreach (var e in candidates)
        {
            string s = e.OriginalText;
            if (reference.TryGetValue(s, out var r)) done.Add((s, r, "yama"));
            else if (cached.TryGetValue(s, out var c)) done.Add((s, c, "onbellek"));
            else if (gameTexts.TryGetValue(s, out var t)) done.Add((s, t, "oyun"));
            else need.Add(e);
        }

        // Sezgi Türkçe harfsiz Türkçeyi ("Ak5C Susturucu") kaçırır: kelimeler bu makinedeki TR ve EN metinlerle tartılır.
        static IEnumerable<string> Words(string s) =>
            System.Text.RegularExpressions.Regex.Matches(s, @"\p{L}{3,}").Select(m => m.Value.ToLowerInvariant());
        static Dictionary<string, int> Vocab(IEnumerable<string> texts)
        {
            var v = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var w in texts.SelectMany(Words)) v[w] = v.GetValueOrDefault(w) + 1;
            return v;
        }
        var trVocab = Vocab(ws.Entries.Select(e => e.OriginalText ?? string.Empty).Where(TurkishTextHeuristics.LooksTurkish)
            .Concat(done.Select(d => d.Tr)).Concat(gameTexts.Values));
        var enVocab = Vocab(done.Where(d => d.En != d.Tr).Select(d => d.En).Concat(gameTexts.Keys));
        bool ProbablyTurkish(string s)
        {
            int tr = 0, en = 0, total = 0;
            foreach (var w in Words(s))
            {
                total++;
                int t = trVocab.GetValueOrDefault(w), n = enVocab.GetValueOrDefault(w);
                if (t >= 3 && t > 3 * n) tr++;
                else if (n >= 3 && n > t) en++;
            }
            return total > 0 && tr > 0 && en == 0 && tr * 2 >= total;
        }
        var turkish = need.Where(e => ProbablyTurkish(e.OriginalText)).ToList();
        need = need.Where(e => !ProbablyTurkish(e.OriginalText)).ToList();
        counts["1 zaten turkce (kelime)"] = turkish.Count;

        var utf8 = new UTF8Encoding(false);
        File.WriteAllLines(Path.Combine(outDir, $"mod_turkce_sayilan_{gameType}.txt"),
            turkish.Select(e => e.OriginalText.ReplaceLineEndings(" ")), utf8);
        File.WriteAllLines(Path.Combine(outDir, $"mod_kalan_{gameType}.jsonl"), need.Select(e => JsonSerializer.Serialize(
            new { plugin = e.PluginFileName, kind = e.SourceKind.ToString(), rec = e.RecordType, sub = e.SubrecordType, edid = e.EditorId, en = e.OriginalText }, Json)), utf8);
        File.WriteAllLines(Path.Combine(outDir, $"mod_hazir_{gameType}.jsonl"),
            done.Select(d => JsonSerializer.Serialize(new { en = d.En, tr = d.Tr, src = d.Src }, Json)), utf8);

        var summary = counts.Select(kv => $"{kv.Key}\t{kv.Value}")
            .Concat(done.GroupBy(d => d.Src).Select(x => $"5 hazir {x.Key}\t{x.Count()}"))
            .Append($"6 kalan\t{need.Count}").Append($"toplam kayit\t{ws.Entries.Count}");
        File.WriteAllLines(Path.Combine(outDir, $"mod_sayim_{gameType}.txt"), summary, utf8);
    }
}
