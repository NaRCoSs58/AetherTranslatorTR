using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    public sealed class LiveSkyrimVerificationTests
    {
        private readonly ITestOutputHelper _out;

        public LiveSkyrimVerificationTests(ITestOutputHelper output) => _out = output;

        [Fact]
        [Trait("Category", "Live")]
        public async Task VerifyRealInstalledSkyrim_Scan_SwfFontPatch_LiveOnline_And_ModPackage()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_TESTS"), "1", StringComparison.Ordinal))
            {
                _out.WriteLine("Live Skyrim verification is opt-in. Set AETHER_RUN_LIVE_TESTS=1 to run it.");
                return;
            }

            var detected = GameDetector.AutoDetectAll();
            _out.WriteLine($"AutoDetected games count: {detected.Count}");
            foreach (var g in detected)
                _out.WriteLine($"  - {g.Profile?.DisplayName} @ {g.InstallPath} | Edition={g.EditionLabel} | CC={g.CreationClubCount} ({g.DetectionSource})");

            var skyrim = detected.FirstOrDefault(g => g.Profile?.GameType == GameType.SkyrimSE);
            if (skyrim == null || !skyrim.Found || skyrim.Profile == null)
            {
                _out.WriteLine("Skyrim SE is not installed on this machine; live verification skipped.");
                return;
            }
            Assert.False(string.IsNullOrWhiteSpace(skyrim.GameVersion));

            var plugins = PluginScanner.ScanPlugins(skyrim.Profile, skyrim.InstallPath);
            Assert.NotEmpty(plugins);
            _out.WriteLine($"Scanned plugins count: {plugins.Count}");
            _out.WriteLine($"  BaseGame: {plugins.Count(p => p.Category == PluginCategory.BaseGame)}");
            _out.WriteLine($"  OfficialDLC: {plugins.Count(p => p.Category == PluginCategory.OfficialDlc)}");
            _out.WriteLine($"  CreationClub: {plugins.Count(p => p.Category == PluginCategory.CreationClub)}");
            _out.WriteLine($"  Mods: {plugins.Count(p => p.Category == PluginCategory.Mod)}");

            // Benchmark FULL 83-plugin scan & analysis speed!
            var swScan = System.Diagnostics.Stopwatch.StartNew();
            var fullWorkspace = PluginScanner.ExtractAllTranslatableText(
                skyrim.Profile,
                skyrim.InstallPath,
                plugins,
                forceUtf8: true);
            swScan.Stop();
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedDefault();

            int instantGlossaryAndPhraseHits = fullWorkspace.Entries
                .Count(e => SmartSkyrimPhraseEngine.TryTranslate(e.OriginalText, glossary, out _));
            _out.WriteLine($"FULL 83-PLUGIN SCAN TIME: {swScan.Elapsed.TotalSeconds:0.00}s | Total strings: {fullWorkspace.Entries.Count:N0} | Instant RAM Glossary+Template hits: {instantGlossaryAndPhraseHits:N0}");

            // Keep 2 small CC plugins for fast mod packaging smoke output below
            var samplePlugins = plugins
                .Where(p => p.Category == PluginCategory.CreationClub)
                .Take(2)
                .ToList();
            if (samplePlugins.Count == 0)
                samplePlugins = plugins.Take(1).ToList();

            var workspace = PluginScanner.ExtractAllTranslatableText(
                skyrim.Profile,
                skyrim.InstallPath,
                samplePlugins,
                forceUtf8: true);

            _out.WriteLine($"Sample extracted ({string.Join(", ", samplePlugins.Select(p => p.FileName))}): {workspace.Entries.Count}");
            _out.WriteLine($"Real fonts_en.swf found: {workspace.OriginalFontSwfBytes != null} ({workspace.OriginalFontSwfBytes?.Length ?? 0} bytes) from {workspace.FontSourceArchive}");

            // Test real fonts_en.swf Turkish glyph injection!
            if (workspace.OriginalFontSwfBytes != null)
            {
                var (patchedSwf, fontReport) = SwfTurkishFontPatcher.PatchTurkishGlyphs(workspace.OriginalFontSwfBytes);
                _out.WriteLine($"Real fonts_en.swf patch report: WasModified={fontReport.WasModified}, FontsInspected={fontReport.FontsInspected}, FontsPatched={fontReport.FontsPatched}, GlyphsInjected={fontReport.GlyphsInjected}, Msg={fontReport.Message}");
                Assert.True(fontReport.FontsInspected > 0);
            }

            // Test live online translator + glossary + ContentAnalyzer on up to 5 real extracted lines + 1 Dovahzul shout check
            using var online = new KeylessOnlineTranslator();
            bool isOnline = await online.CheckInternetAsync();
            _out.WriteLine($"Live internet check: {isOnline}");
            if (!isOnline)
            {
                _out.WriteLine("Live verification stopped: no supported translation endpoint responded.");
                return;
            }

            var realSamples = workspace.Entries
                .Where(e => ContentAnalyzer.Classify(e, true) == ContentDisposition.Translate && e.OriginalText.Length < 90)
                .Take(320)
                .ToList();

            if (realSamples.Count > 0)
            {
                var swBatch = System.Diagnostics.Stopwatch.StartNew();
                var batches = new List<List<TranslatableEntry>>();
                var cur = new List<TranslatableEntry>();
                int curChars = 0;
                foreach (var item in realSamples)
                {
                    if (cur.Count >= 90 || (cur.Count > 0 && curChars + item.OriginalText.Length + 2 > 3600))
                    {
                        batches.Add(cur);
                        cur = new List<TranslatableEntry>();
                        curChars = 0;
                    }
                    cur.Add(item);
                    curChars += item.OriginalText.Length + 2;
                }
                if (cur.Count > 0) batches.Add(cur);

                var batchTasks = batches.Select(async b =>
                {
                    var masked = b.Select(s => TagProtector.Mask(s.OriginalText)).ToList();
                    var translatedRaw = await online.TranslateBatchAsync(masked.Select(m => m.MaskedText).ToList());
                    return (b, masked, translatedRaw);
                });
                var results = await Task.WhenAll(batchTasks);
                swBatch.Stop();
                double rate = realSamples.Count / Math.Max(0.1, swBatch.Elapsed.TotalSeconds);
                _out.WriteLine($"{realSamples.Count}-string high-speed batch translation time ({batches.Count} batches): {swBatch.ElapsedMilliseconds} ms (~{rate:0.0} str/s)");

                var first = results[0];
                for (int i = 0; i < Math.Min(5, first.b.Count); i++)
                {
                    string restored = TagProtector.Restore(first.translatedRaw[i], first.masked[i].Tokens);
                    restored = glossary.ApplyPostTranslationConsistency(first.b[i].OriginalText, restored);
                    _out.WriteLine($"  REAL_TR [{first.b[i].PluginFileName}] '{first.b[i].OriginalText}' => '{restored}'");
                    Assert.False(string.IsNullOrWhiteSpace(restored));
                    Assert.True(TagProtector.ValidateTagParity(first.b[i].OriginalText, restored));
                }
            }

            // Pick diverse real Skyrim.esm + CC samples (dialogues, quests, books, items) to inspect live Turkish quality!
            var diverseSamples = fullWorkspace.Entries
                .Where(e => ContentAnalyzer.Classify(e, true) == ContentDisposition.Translate &&
                            e.OriginalText.Length >= 18 && e.OriginalText.Length <= 140 &&
                            !SmartSkyrimPhraseEngine.TryTranslate(e.OriginalText, glossary, out _))
                .GroupBy(e => e.RecordType.Split(':')[0])
                .Select(g => g.First())
                .Take(10)
                .ToList();

            if (diverseSamples.Count > 0)
            {
                // Split safely into <= 840-char batches just like TranslationPipeline does
                var qBatches = new List<List<TranslatableEntry>>();
                var qCur = new List<TranslatableEntry>();
                int qChars = 0;
                foreach (var item in diverseSamples)
                {
                    if (qCur.Count >= 20 || (qCur.Count > 0 && qChars + item.OriginalText.Length + 10 > 820))
                    {
                        qBatches.Add(qCur);
                        qCur = new List<TranslatableEntry>();
                        qChars = 0;
                    }
                    qCur.Add(item);
                    qChars += item.OriginalText.Length + 10;
                }
                if (qCur.Count > 0) qBatches.Add(qCur);

                _out.WriteLine("=== LIVE SKYRIM SE QUALITY SHOWCASE (DIVERSE RECORD TYPES) ===");
                foreach (var qb in qBatches)
                {
                    var masked = qb.Select(s => TagProtector.Mask(s.OriginalText)).ToList();
                    var trList = await online.TranslateBatchAsync(masked.Select(m => m.MaskedText).ToList());
                    for (int i = 0; i < qb.Count; i++)
                    {
                        string restored = TagProtector.Restore(trList[i], masked[i].Tokens);
                        _ = TranslationQualityGuard.Evaluate(qb[i].OriginalText, restored, glossary, out restored);
                        _out.WriteLine($"  [{qb[i].PluginFileName} | {qb[i].RecordType}]");
                        _out.WriteLine($"    EN: {qb[i].OriginalText}");
                        _out.WriteLine($"    TR: {restored}");
                        Assert.True(TagProtector.ValidateTagParity(qb[i].OriginalText, restored));
                    }
                }
            }

            // Package a real mod in a temporary folder without changing the live game.
            string testOutRoot = Path.Combine(Path.GetTempPath(), $"AetherLiveModOutput_{Guid.NewGuid():N}");
            try
            {
            Directory.CreateDirectory(testOutRoot);

            foreach (var entry in workspace.Entries)
            {
                if (ContentAnalyzer.Classify(entry, true) != ContentDisposition.Translate)
                {
                    entry.TranslatedText = entry.OriginalText;
                    entry.Status = TranslationEntryStatus.SkippedUntouched;
                }
                else if (glossary.TryExactMatch(entry.OriginalText, out string gTr))
                {
                    entry.TranslatedText = gTr;
                    entry.Status = TranslationEntryStatus.GlossaryMatched;
                }
                else
                {
                    entry.TranslatedText = entry.OriginalText; // Keep smoke mod safe/fast without 1000-line wait
                    entry.Status = TranslationEntryStatus.Translated;
                }
            }

            var deploy = PatchInstaller.Deploy(
                skyrim.Profile,
                skyrim.InstallPath,
                workspace,
                samplePlugins,
                new TranslationOptions
                {
                    InstallMode = InstallMode.ModExport,
                    OutputDirectory = testOutRoot,
                    ModName = "Skyrim_Test_Mod_TR",
                    CreateZipArchive = true,
                    PatchTurkishFontGlyphs = true
                });

            _out.WriteLine($"Mod test output created: {deploy.OutputFolder} | ZIP={deploy.ZipPath}");
            Assert.True(Directory.Exists(deploy.OutputFolder));
            Assert.True(File.Exists(deploy.ZipPath));

            var gameTest = GameCompatibilityTester.VerifyDeployment(skyrim.Profile, skyrim.InstallPath, deploy, new TranslationOptions
            {
                PatchTurkishFontGlyphs = true,
                ForceUtf8 = true
            });
            _out.WriteLine($"GameCompatibilityTest: Passed={gameTest.Passed} | {gameTest.Summary}");
            Assert.True(gameTest.Passed);

            // Benchmark & verify multi-engine live resilience (Clients5 JSON Array + Bing Web LLM + Fallout/Skyrim Quality Guard)
            var multiSamples = new[]
            {
                "Burns the target for <mag> points over <dur> seconds.",
                "Press $Use to repair T-60 Power Armor at the station.",
                "Locate the Overseer's Holotape inside Vault 111.",
                "Acquire 250 Bottlecaps for the Brotherhood of Steel scout."
            };
            var maskedMulti = multiSamples.Select(TagProtector.Mask).ToList();

            var gRes = await online.TranslateBatchWithModeAsync(
                maskedMulti.Select(m => m.MaskedText).ToList(),
                TranslationEngineMode.GoogleOnly);
            Assert.Equal(multiSamples.Length, gRes.Count);

            var bRes = await online.TranslateBatchWithModeAsync(
                maskedMulti.Select(m => m.MaskedText).ToList(),
                TranslationEngineMode.BingOnly);
            Assert.Equal(multiSamples.Length, bRes.Count);

            var foGlossary = new TurkishGlossary();
            foGlossary.LoadEmbeddedForFamily(GameFamily.Fallout4);
            for (int i = 0; i < multiSamples.Length; i++)
            {
                string rg = TagProtector.Restore(gRes[i], maskedMulti[i].Tokens);
                var vg = TranslationQualityGuard.Evaluate(multiSamples[i], rg, foGlossary, GameFamily.Fallout4, out rg);
                string rb = TagProtector.Restore(bRes[i], maskedMulti[i].Tokens);
                var vb = TranslationQualityGuard.Evaluate(multiSamples[i], rb, foGlossary, GameFamily.Fallout4, out rb);

                _out.WriteLine($"LIVE ENGINE BENCHMARK [{i}]:");
                _out.WriteLine($"  EN: {multiSamples[i]}");
                _out.WriteLine($"  Clients5: {rg} ({vg})");
                _out.WriteLine($"  BingLLM : {rb} ({vb})");
                Assert.True(TagProtector.ValidateTagParity(multiSamples[i], rg));
                Assert.True(TagProtector.ValidateTagParity(multiSamples[i], rb));
            }
            _out.WriteLine($"Telemetry: {online.GetTelemetrySummary()}");
            }
            finally
            {
                if (Directory.Exists(testOutRoot))
                    Directory.Delete(testOutRoot, recursive: true);
            }
        }
    }
}
