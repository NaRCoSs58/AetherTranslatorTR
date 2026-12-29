using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests;

/// <summary>Mod çevirilerini oyuna dokunmadan hazır paket klasörüne üretir (kurmaz).</summary>
public sealed class LiveModStageTests
{
    [Theory]
    [InlineData(GameType.SkyrimSE)]
    [InlineData(GameType.Fallout4)]
    public async Task Stage(GameType gameType)
    {
        string? outDir = Environment.GetEnvironmentVariable("AETHER_LIVE_OUT");
        if (Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_STAGE") != "1" || string.IsNullOrEmpty(outDir)) return;

        var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == gameType && g.Found);
        Assert.NotNull(game);
        var profile = game!.Profile!;
        var family = GameCatalog.GetFamily(gameType);

        // Yalnız çevrilen satırların geçtiği eklentiler + menü/betik metni taşıyan mod klasörleri.
        var wanted = File.ReadLines(Path.Combine(outDir, $"mod_kalan_{gameType}.jsonl"), Encoding.UTF8)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => { using var d = JsonDocument.Parse(l); return (Plugin: d.RootElement.GetProperty("plugin").GetString()!, En: d.RootElement.GetProperty("en").GetString()!); })
            .ToList();
        var translated = Lines(Path.Combine(outDir, $"mod_cevrilen_{gameType}.jsonl")).ToHashSet(StringComparer.Ordinal);
        var names = wanted.Where(w => translated.Contains(w.En)).Select(w => w.Plugin).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool HasText(string? dir) => !string.IsNullOrEmpty(dir) &&
            new[] { @"Interface\Translations", "MCM", "Scripts", @"F4SE\Plugins", @"SKSE\Plugins" }.Any(s =>
                Directory.Exists(Path.Combine(dir, s)) &&
                Directory.EnumerateFiles(Path.Combine(dir, s), "*", SearchOption.AllDirectories)
                    .Any(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".pex", StringComparison.OrdinalIgnoreCase)));

        var mods = PluginScanner.ScanPlugins(profile, game.InstallPath)
            .Where(p => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory))
            .Where(p => names.Contains(p.FileName) || HasText(p.SourceDirectory)).ToList();
        foreach (var m in mods) m.Selected = true;

        string staging = Path.Combine(outDir, "hazir_paket", gameType.ToString());
        var options = new TranslationOptions
        {
            InstallMode = InstallMode.ModManager,
            LanguageStrategy = LanguageDeploymentStrategy.ReplaceEnglishFiles,
            TargetGameFamily = family,
            OutputDirectory = staging,
            AddToManager = string.Empty,
            ModName = $"AetherTR Mod Ceviri {gameType}",
            CreateZipArchive = false,
            PatchTurkishFontGlyphs = false,
            UseInstalledGameTexts = true,
            SkipSkyrimDragonLanguage = family == GameFamily.Skyrim,
            CreateBackupBeforeDirectInstall = true,
            BackupSavesBeforeDirectInstall = false,
            ForceUtf8 = false,
            ChunkCount = 4,
            MaxConcurrency = 4,
        };

        var glossary = new TurkishGlossary();
        glossary.LoadEmbeddedForFamily(family);
        // Programın belleği değişmesin diye kopyası kullanılır.
        string cacheCopy = Path.Combine(outDir, $"stage_cache_{gameType}.db");
        File.Copy(GameDataIsolation.GetTranslationCachePath(gameType, game.InstallPath), cacheCopy, true);
        using var cache = new TranslationCacheDb(cacheCopy);

        // Hazırlama sırasında altyazı ayarı ini dosyalarına yazıyor; eski hâlleri geri konur.
        string docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games");
        var inis = Directory.Exists(docs)
            ? new[] { "Skyrim Special Edition", "Fallout4" }
                .Select(d => Path.Combine(docs, d)).Where(Directory.Exists)
                .SelectMany(d => Directory.GetFiles(d, "*.ini*"))
                .ToDictionary(f => f, File.ReadAllBytes)
            : new Dictionary<string, byte[]>();

        PipelineResult result;
        var restored = new List<string>();
        try
        {
            result = await new TranslationPipeline(glossary, cache, new Echo())
                .RunAsync(profile, game.InstallPath, mods, options, null, default);
        }
        finally
        {
            foreach (var (path, bytes) in inis)
            {
                if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) continue;
                File.WriteAllBytes(path, bytes);
                restored.Add(Path.GetFileName(path));
            }
        }

        File.WriteAllText(Path.Combine(outDir, $"mod_hazirlama_{gameType}.txt"),
            $"mod={mods.Count} klasor={result.Deployment?.OutputFolder}\nini_geri={string.Join(",", restored)}\n",
            Encoding.UTF8);
    }

    /// <summary>Çevrimdışı: bellekte olmayan satır olduğu gibi kalır.</summary>
    private sealed class Echo : IOnlineTranslator
    {
        public TranslationEngineMode EngineMode { get; set; }
        public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<string> TranslateAsync(string englishText, CancellationToken ct = default) => Task.FromResult(englishText);
        public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default) => Task.FromResult(englishTexts.ToList());
    }

    private static IEnumerable<string> Lines(string path)
    {
        foreach (var line in File.ReadLines(path, Encoding.UTF8))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var doc = JsonDocument.Parse(line);
            yield return doc.RootElement.GetProperty("en").GetString()!;
        }
    }
}
