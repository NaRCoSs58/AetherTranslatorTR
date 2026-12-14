using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>
    /// Opt-in end-to-end trial over the real internet (AETHER_RUN_LIVE_TRANSLATE=1). Runs the real pipeline on a few
    /// small installed plugins and writes ONLY to a temporary mod folder; game files are never touched.
    /// AETHER_TRIAL_LINES caps the plugin selection (default 350 lines).
    /// </summary>
    public sealed class LiveTranslationTrialTests
    {
        private readonly ITestOutputHelper _out;
        public LiveTranslationTrialTests(ITestOutputHelper output) => _out = output;

        [Fact]
        [Trait("Category", "Live")]
        public async Task TranslateASmallRealSample_EndToEnd()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_TRANSLATE"), "1", StringComparison.Ordinal))
            {
                _out.WriteLine("Opt-in: set AETHER_RUN_LIVE_TRANSLATE=1.");
                return;
            }

            var skyrim = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == GameType.SkyrimSE && g.Found);
            if (skyrim?.Profile == null) { _out.WriteLine("Skyrim SE not found."); return; }
            int budget = int.TryParse(Environment.GetEnvironmentVariable("AETHER_TRIAL_LINES"), out int b) ? b : 350;

            var all = PluginScanner.ScanPlugins(skyrim.Profile, skyrim.InstallPath);
            // Pick small plugins (smallest extraction first) until the line budget is reached.
            var sized = all.Where(p => p.Category == PluginCategory.CreationClub || p.Category == PluginCategory.OfficialDlc)
                .Select(p =>
                {
                    var ws = PluginScanner.ExtractAllTranslatableText(skyrim.Profile, skyrim.InstallPath, new[] { p }, forceUtf8: true);
                    return (Plugin: p, Count: ws.Entries.Count(e => e.SourceKind != TextSourceKind.InterfaceText && e.SourceKind != TextSourceKind.PapyrusScript));
                })
                .Where(x => x.Count >= 15)
                .OrderBy(x => x.Count)
                .ToList();
            var chosen = new System.Collections.Generic.List<DiscoveredPlugin>();
            int total = 0;
            foreach (var x in sized)
            {
                if (total + x.Count > budget) continue;
                chosen.Add(x.Plugin); total += x.Count;
            }
            Assert.NotEmpty(chosen);
            foreach (var p in all) p.Selected = chosen.Contains(p);
            _out.WriteLine($"trial plugins ({chosen.Count}, ~{total} plugin lines): {string.Join(", ", chosen.Select(p => p.FileName))}");

            string modOut = Path.Combine(Path.GetTempPath(), "aether_trial_" + Guid.NewGuid().ToString("N"));
            string work = Path.Combine(Path.GetTempPath(), "aether_trial_work_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                var glossary = new TurkishGlossary();
                glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
                using var cache = new TranslationCacheDb(Path.Combine(work, "cache.db"));
                using var translator = new KeylessOnlineTranslator();
                var pipeline = new TranslationPipeline(glossary, cache, translator);
                var phases = new System.Collections.Generic.List<string>();
                var progress = new Progress<TranslationProgressReport>(r => { lock (phases) phases.Add($"{r.Phase} | {r.Message}"); });

                var sw = System.Diagnostics.Stopwatch.StartNew();
                var res = await pipeline.RunAsync(skyrim.Profile, skyrim.InstallPath, all, new TranslationOptions
                {
                    InstallMode = InstallMode.ModManager,
                    OutputDirectory = modOut,
                    SystemArchiveRoot = Path.Combine(work, "archive"),
                    ModName = "TrialMod",
                    CreateZipArchive = false,
                    PatchTurkishFontGlyphs = false
                }, progress);
                sw.Stop();

                var a = res.Audit; var c = res.Coverage.Total;
                _out.WriteLine($"time={sw.Elapsed.TotalSeconds:0.0}s entries={a.TotalEntries} verified={a.VerifiedZeroError} glossary={a.GlossaryMatched} cache={a.CacheMatched} online={a.OnlineTranslated} untranslatedRemaining={a.UntranslatedRemaining} tagErrors={a.TagErrors} empty={a.EmptyErrors} repaired={a.RepairedCount}");
                _out.WriteLine($"coverage: translatable={c.TranslatableTotal} translated={c.Translated} unchanged={c.VerifiedUnchanged} names={c.ProtectedCharacterNames} tech={c.SkippedTechnical} dragon={c.SkippedDragonOrNonEnglish} brokenTag={c.BrokenTag} failed={c.Failed} => {c.TranslatableCoveragePercent}%");
                _out.WriteLine($"engine: {a.EngineStatsSummary}");
                _out.WriteLine($"metrics: first-pass={res.Metrics.FirstPassTranslation.TotalSeconds:0.0}s repair={res.Metrics.CrossEngineRepair.TotalSeconds:0.0}s unique-sent={res.Metrics.UniqueTextsSentToTranslation} unresolved={res.Metrics.UnresolvedLines} gameTest={res.GameTest.Passed}");
                foreach (var p in phases.TakeLast(6)) _out.WriteLine("phase: " + p);

                string dir = Path.Combine(Path.GetTempPath(), "aether_live");
                Directory.CreateDirectory(dir);
                var dump = res.Workspace.Entries.Select(e => new
                {
                    rec = e.RecordType.Split(' ')[0], src = e.SourceKind.ToString(), status = e.Status.ToString(), skip = e.SkipReason.ToString(),
                    en = e.OriginalText, tr = e.TranslatedText, err = e.ErrorMessage
                });
                File.WriteAllText(Path.Combine(dir, "trial.json"),
                    JsonSerializer.Serialize(dump, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
                _out.WriteLine("dump: " + Path.Combine(dir, "trial.json"));
                Assert.True(a.TotalEntries > 0);
            }
            finally
            {
                foreach (string d in new[] { modOut, work })
                    if (Directory.Exists(d)) try { Directory.Delete(d, recursive: true); } catch (IOException) { }
            }
        }
    }
}
