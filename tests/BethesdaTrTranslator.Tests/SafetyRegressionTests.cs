using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public sealed class SafetyRegressionTests
{
    [Fact]
    public void CorruptTranslationCache_FallsBackToSessionMemoryCache()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherCacheRecovery_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "broken.db");
        File.WriteAllText(path, "not a sqlite database");
        try
        {
            using var cache = new TranslationCacheDb(path);
            Assert.False(string.IsNullOrWhiteSpace(cache.RecoveryWarning));
            cache.UpsertBatch(new[] { ("Source", "Kaynak", "test") });
            Assert.Equal(1, cache.GetEntryCount());
            Assert.Equal("Kaynak", cache.LoadAllForLanguage()["Source"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(GameType.SkyrimLE, false)]
    [InlineData(GameType.SkyrimVR, true)]
    [InlineData(GameType.OblivionRemastered, true)]
    [InlineData(GameType.Fallout3, false)]
    [InlineData(GameType.FalloutNV, false)]
    [InlineData(GameType.OblivionClassic, false)]
    [InlineData(GameType.SkyrimSE, true)]
    [InlineData(GameType.Fallout4, true)]
    public void UiSelectedEncoding_UsesGameProfileDefaults(GameType gameType, bool utf8)
    {
        Encoding encoding = GameCatalog.GetByType(gameType).GetStringsEncoding(forceUtf8: false);
        Assert.Equal(utf8 ? 65001 : 1254, encoding.CodePage);
        const string sample = "Çağrı Şöleni";
        Assert.Equal(sample, encoding.GetString(encoding.GetBytes(sample)));
    }

    [Fact]
    public void ShortHudLabels_RejectExtremeExpansionWithoutDamagingOriginal()
    {
        const string source = "Map";
        string longTranslation = new string('ç', 110);
        Assert.True(TranslationQualityGuard.IsExcessivelyExpandedShortLabel("GMST", "FULL", source, longTranslation));
        Assert.True(TranslationQualityGuard.IsExcessivelyExpandedShortLabel("MESG", "SHRT", source, longTranslation));
        Assert.False(TranslationQualityGuard.IsExcessivelyExpandedShortLabel("BOOK", "DESC", source, longTranslation));

        var verdict = TranslationQualityGuard.Evaluate(source, longTranslation, new TurkishGlossary(),
            GameFamily.Skyrim, out _, "GMST", "FULL");
        Assert.Equal(QualityVerdict.NeedsRetranslation, verdict);
    }

    [Theory]
    [InlineData("NOTE", "FULL", true)]
    [InlineData("NOTE", "TNAM", true)]
    [InlineData("TERM", "ITXT", true)]
    [InlineData("NOTE", "DATA", false)]
    [InlineData("TERM", "DATA", false)]
    public void FalloutNoteWhitelist_ExcludesBinaryFields(string recordType, string subrecordType, bool translatable)
    {
        bool accepted = RecordSubrecordRules.TryGetTextSourceKind(recordType, subrecordType, null, out _);
        Assert.Equal(translatable, accepted);
    }

    [Fact]
    public void TranslationBatches_RespectPayloadAndItemLimits()
    {
        var sources = Enumerable.Range(0, 180).Select(i => $"Vault door {i:D3} " + new string('x', i % 90)).ToList();
        var batches = TranslationPipeline.BuildBatches(sources,
            TranslationPipeline.StandardTranslationBatchMaxChars,
            TranslationPipeline.StandardTranslationBatchMaxItems);

        Assert.Equal(sources.Count, batches.Sum(batch => batch.Count));
        Assert.All(batches, batch =>
        {
            Assert.InRange(batch.Count, 1, TranslationPipeline.StandardTranslationBatchMaxItems);
            Assert.True(batch.Sum(text => text.Length) <= TranslationPipeline.StandardTranslationBatchMaxChars);
        });
    }

    [Fact]
    public void PendingTranslationDeduplication_NormalizesCaseAndOuterWhitespaceButKeepsTokensDistinct()
    {
        Assert.Equal(
            TranslationPipeline.BuildPendingDeduplicationKey("Open the door"),
            TranslationPipeline.BuildPendingDeduplicationKey("  OPEN THE DOOR  "));
        Assert.NotEqual(
            TranslationPipeline.BuildPendingDeduplicationKey("Open $Global"),
            TranslationPipeline.BuildPendingDeduplicationKey("Open $global"));
    }

    [Fact]
    public void TranslationAuditor_CatchesShortEverydayUntranslatedDialogues_PreservesProperNouns()
    {
        var glossary = new TurkishGlossary();
        glossary.LoadEmbeddedDefault();

        Assert.True(TranslationAuditor.LooksUntranslatedEnglish("No way!", "No way!", glossary));
        Assert.True(TranslationAuditor.LooksUntranslatedEnglish("Good luck.", "Good luck.", glossary));
        Assert.True(TranslationAuditor.LooksUntranslatedEnglish("Stay here.", "Stay here.", glossary));
        Assert.True(TranslationAuditor.LooksUntranslatedEnglish("Never mind.", "Never mind.", glossary));

        Assert.False(TranslationAuditor.LooksUntranslatedEnglish("Jarl Balgruuf", "Jarl Balgruuf", glossary));
        Assert.False(TranslationAuditor.LooksUntranslatedEnglish("Pip-Boy 3000", "Pip-Boy 3000", glossary));
    }

    [Fact]
    public void CreationClubSupport_IsScopedStrictlyToSkyrimAndFallout4_NotOlderOrUnsupportedGames()
    {
        Assert.True(GameCatalog.SkyrimSE.SupportsCreationClub);
        Assert.True(GameCatalog.SkyrimVR.SupportsCreationClub);
        Assert.True(GameCatalog.Fallout4.SupportsCreationClub);
        Assert.True(GameCatalog.Fallout4VR.SupportsCreationClub);

        Assert.False(GameCatalog.SkyrimLE.SupportsCreationClub);
        Assert.False(GameCatalog.Fallout3.SupportsCreationClub);
        Assert.False(GameCatalog.FalloutNV.SupportsCreationClub);
        Assert.False(GameCatalog.OblivionClassic.SupportsCreationClub);
        Assert.False(GameCatalog.OblivionRemastered.SupportsCreationClub);
        Assert.False(GameCatalog.Fallout76.SupportsCreationClub);

        string root = Path.Combine(Path.GetTempPath(), "aether_cc_scope_" + Guid.NewGuid().ToString("N"));
        try
        {
            string data = Path.Combine(root, "Data");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(root, "Skyrim.ccc"), "ccCustom.esl\n");
            byte[] minimalTes4 = new byte[24];
            minimalTes4[0] = (byte)'T';
            minimalTes4[1] = (byte)'E';
            minimalTes4[2] = (byte)'S';
            minimalTes4[3] = (byte)'4';
            File.WriteAllBytes(Path.Combine(data, "ccCustom.esl"), minimalTes4);
            File.WriteAllBytes(Path.Combine(root, "FalloutNV.exe"), new byte[16]);

            var fnvDetected = GameDetector.DetectFromManualFolder(root, GameType.FalloutNV);
            Assert.Equal(0, fnvDetected.CreationClubCount);
            var fnvPlugins = PluginScanner.ScanPlugins(GameCatalog.FalloutNV, root);
            Assert.Contains(fnvPlugins, p => p.FileName == "ccCustom.esl" && p.Category == PluginCategory.Mod);

            var f4Plugins = PluginScanner.ScanPlugins(GameCatalog.Fallout4, root);
            Assert.Contains(f4Plugins, p => p.FileName == "ccCustom.esl" && p.Category == PluginCategory.CreationClub);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task RetryBatchAsSinglesAsync_BreaksFastWhenEndpointsStaySaturated()
    {
        var glossary = new TurkishGlossary();
        glossary.LoadEmbeddedDefault();
        string cachePath = Path.Combine(Path.GetTempPath(), "aether_fastbreak_" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using var cache = new TranslationCacheDb(cachePath);
            var failing = new CountingFailingTranslator();
            var pipeline = new TranslationPipeline(glossary, cache, failing);
            var inputs = Enumerable.Range(0, 20).Select(i => $"Line {i}").ToList();

            var (_, valid) = await pipeline.RetryBatchAsSinglesAsync(
                inputs, TranslationEngineMode.AutoMultiEngine, string.Empty, false, CancellationToken.None);

            Assert.All(valid, v => Assert.False(v));
            Assert.Equal(2, failing.Calls);
        }
        finally
        {
            if (File.Exists(cachePath)) File.Delete(cachePath);
        }
    }

    [Fact]
    public void RecordSubrecordRules_CoverCreaturesBirthsignsSkillsAndIgnoreCreaNam1TexturePaths()
    {
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("CREA", "FULL", "SuperMutant", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("MSTT", "FULL", "TerminalObj", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("BSGN", "FULL", "Warrior", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("BSGN", "DESC", "Warrior", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("SGST", "FULL", "Sigil", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("SKIL", "DESC", "Alchemy", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("SKIL", "ANAM", "Alchemy", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("SKIL", "MNAM", "Alchemy", out _));

        // Oblivion CREA:NAM1 holds .dds decal paths, NOT dialogue; only INFO:NAM1 is dialogue.
        Assert.False(RecordSubrecordRules.TryGetTextSourceKind("CREA", "NAM1", "WillOWisp", out _));
        Assert.True(RecordSubrecordRules.TryGetTextSourceKind("INFO", "NAM1", null, out var infoKind));
        Assert.Equal(TextSourceKind.IlStringsFile, infoKind);

        Assert.Equal(string.Empty, GameCatalog.Fallout3.FontSwfRelativePath);
        Assert.Equal(string.Empty, GameCatalog.FalloutNV.FontSwfRelativePath);
    }

    private sealed class CountingFailingTranslator : IOnlineTranslator
    {
        public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
        public int Calls { get; private set; }
        public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
        public Task<string> TranslateAsync(string englishText, CancellationToken ct = default) =>
            throw new InvalidOperationException("saturated");
        public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default)
        {
            Calls++;
            throw new InvalidOperationException("saturated");
        }
    }
}
