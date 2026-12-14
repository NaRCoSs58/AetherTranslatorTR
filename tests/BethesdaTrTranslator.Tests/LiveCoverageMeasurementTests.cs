using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>
    /// Opt-in, network-free measurement on the real installed game (AETHER_RUN_LIVE_TESTS=1).
    /// Mirrors the pipeline's pre-translation decisions (name guard, content analyzer, glossary/phrase engine)
    /// and writes a JSON dump with samples of every skipped category to AETHER_LIVE_OUT (default %TEMP%\aether_live).
    /// </summary>
    public sealed class LiveCoverageMeasurementTests
    {
        private readonly ITestOutputHelper _out;
        public LiveCoverageMeasurementTests(ITestOutputHelper output) => _out = output;

        [Fact]
        [Trait("Category", "Live")]
        public void MeasureRealSkyrimExtractionWithoutNetwork()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_TESTS"), "1", StringComparison.Ordinal))
            {
                _out.WriteLine("Opt-in: set AETHER_RUN_LIVE_TESTS=1.");
                return;
            }

            var skyrim = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == GameType.SkyrimSE && g.Found);
            if (skyrim?.Profile == null) { _out.WriteLine("Skyrim SE not found."); return; }

            var plugins = PluginScanner.ScanPlugins(skyrim.Profile, skyrim.InstallPath);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var ws = PluginScanner.ExtractAllTranslatableText(skyrim.Profile, skyrim.InstallPath, plugins, forceUtf8: true);
            _out.WriteLine($"plugins={plugins.Count} extracted={ws.Entries.Count:N0} in {sw.Elapsed.TotalSeconds:0.0}s; scripts with text={ws.OriginalScriptBytes.Count}");

            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
            var options = new TranslationOptions();
            var names = new ProtectedNameSet(ws.Entries.Where(e => CharacterNameGuard.ShouldKeepOriginal(e, options, glossary)).Select(e => e.OriginalText));

            foreach (var e in ws.Entries)
            {
                if (CharacterNameGuard.ShouldKeepOriginal(e, options, glossary))
                {
                    e.SkipReason = TranslationSkipReason.ProtectedCharacterName;
                    e.Status = TranslationEntryStatus.SkippedUntouched;
                    e.TranslatedText = e.OriginalText;
                    continue;
                }
                var d = ContentAnalyzer.Classify(e, options.SkipSkyrimDragonLanguage, GameFamily.Skyrim);
                if (d == ContentDisposition.SkipDragonOrNonEnglish) { e.SkipReason = TranslationSkipReason.DragonOrNonEnglish; e.Status = TranslationEntryStatus.SkippedUntouched; e.TranslatedText = e.OriginalText; continue; }
                if (d == ContentDisposition.SkipCodeOrTechnical) { e.SkipReason = TranslationSkipReason.CodeOrTechnical; e.Status = TranslationEntryStatus.SkippedUntouched; e.TranslatedText = e.OriginalText; continue; }
                if (SmartSkyrimPhraseEngine.TryTranslate(e, glossary, GameFamily.Skyrim, out string tr))
                {
                    e.TranslatedText = tr; e.Status = TranslationEntryStatus.Verified; e.QualityValidated = true;
                }
                else e.Status = TranslationEntryStatus.Pending; // would go to the online engine
            }

            var report = CoverageReportBuilder.Build(ws.Entries);
            int pending = ws.Entries.Count(e => e.Status == TranslationEntryStatus.Pending);
            int unique = ws.Entries.Where(e => e.Status == TranslationEntryStatus.Pending).Select(e => e.OriginalText).Distinct().Count();
            _out.WriteLine($"TOTAL={report.Total.Total:N0} glossaryOrPhrase={report.Total.Translated + report.Total.VerifiedUnchanged:N0} protectedNames={report.Total.ProtectedCharacterNames:N0} dragon={report.Total.SkippedDragonOrNonEnglish:N0} technical={report.Total.SkippedTechnical:N0} toTranslateOnline={pending:N0} (unique {unique:N0}) protectedNameSet={names.Names.Count:N0}");
            foreach (var kv in report.BySource) _out.WriteLine($"  source {kv.Key,-10} total={kv.Value.Total,8:N0} tech={kv.Value.SkippedTechnical,6:N0} dragon={kv.Value.SkippedDragonOrNonEnglish,6:N0} names={kv.Value.ProtectedCharacterNames,6:N0}");
            foreach (var kv in report.ByRecordType.OrderByDescending(k => k.Value.Total).Take(25))
                _out.WriteLine($"  record {kv.Key,-14} total={kv.Value.Total,8:N0} tech={kv.Value.SkippedTechnical,6:N0} dragon={kv.Value.SkippedDragonOrNonEnglish,6:N0} names={kv.Value.ProtectedCharacterNames,6:N0}");

            string dir = Environment.GetEnvironmentVariable("AETHER_LIVE_OUT") ?? Path.Combine(Path.GetTempPath(), "aether_live");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "skyrim_coverage.json"), report.ToJson());

            // Larger samples for review: every skipped category, plus a few thousand pending lines grouped by record type.
            var dump = new
            {
                technical = ws.Entries.Where(e => e.SkipReason == TranslationSkipReason.CodeOrTechnical).Select(e => new { e.RecordType, e.OriginalText }).Take(1500),
                dragon = ws.Entries.Where(e => e.SkipReason == TranslationSkipReason.DragonOrNonEnglish).Select(e => new { e.RecordType, e.OriginalText }).Take(800),
                names = ws.Entries.Where(e => e.SkipReason == TranslationSkipReason.ProtectedCharacterName).Select(e => new { e.RecordType, e.OriginalText }).Take(800),
                namesGenericKept = ws.Entries.Where(e => e.IsCharacterNameCandidate && e.SkipReason == TranslationSkipReason.None).Select(e => new { e.RecordType, e.OriginalText }).Take(800),
                unmapped = ws.Entries.Where(e => e.RecordType is "STRINGS" or "DLSTRINGS" or "ILSTRINGS").Select(e => new { e.RecordType, e.PluginFileName, e.OriginalText }),
                pex = ws.Entries.Where(e => e.SourceKind == TextSourceKind.PapyrusScript).Select(e => new { e.StringsFilePathInOutput, e.OriginalText }),
                pendingShort =ws.Entries.Where(e => e.Status == TranslationEntryStatus.Pending && e.OriginalText.Length < 40).GroupBy(e => e.RecordType.Split(' ')[0]).SelectMany(g => g.Take(25)).Select(e => new { e.RecordType, e.OriginalText })
            };
            File.WriteAllText(Path.Combine(dir, "skyrim_samples.json"),
                JsonSerializer.Serialize(dump, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            _out.WriteLine("dump: " + dir);
            Assert.True(ws.Entries.Count > 0);
        }
    }
}
