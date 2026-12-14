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

        /// <summary>Diagnostic: hammer the engine with real Skyrim lines (like the pipeline does) and log throughput + in-flight batch ages.</summary>
        [Fact]
        [Trait("Category", "Live")]
        public async Task StressTranslator_LogsThroughputAndStalls()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("AETHER_RUN_LIVE_STRESS"), "1", StringComparison.Ordinal)) return;
            var skyrim = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Profile?.GameType == GameType.SkyrimSE && g.Found);
            if (skyrim?.Profile == null) return;
            var all = PluginScanner.ScanPlugins(skyrim.Profile, skyrim.InstallPath);
            foreach (var p in all) p.Selected = true;
            var ws = PluginScanner.ExtractAllTranslatableText(skyrim.Profile, skyrim.InstallPath, all, forceUtf8: true);
            var texts = ws.Entries.Select(e => e.OriginalText).Where(t => !string.IsNullOrWhiteSpace(t) && t.Any(char.IsLetter)).Distinct().OrderBy(t => t.Length).ToList();
            int limit = int.TryParse(Environment.GetEnvironmentVariable("AETHER_STRESS_LINES"), out int n) ? n : 40000;
            int skip = int.TryParse(Environment.GetEnvironmentVariable("AETHER_STRESS_SKIP"), out int sk) ? sk : 0;
            texts = texts.Skip(skip).Take(limit).ToList();
            var batches = TranslationPipeline.BuildBatches(texts.Select(t => TagProtector.Mask(t).MaskedText).ToList(),
                TranslationPipeline.StandardTranslationBatchMaxChars, TranslationPipeline.StandardTranslationBatchMaxItems);
            string log = Path.Combine(Path.GetTempPath(), "aether_live", "stress.log");
            File.WriteAllText(log, $"lines={texts.Count} batches={batches.Count}{Environment.NewLine}");
            using var translator = new KeylessOnlineTranslator();
            var inflight = new System.Collections.Concurrent.ConcurrentDictionary<int, (DateTime Start, int Items, int Chars)>();
            int doneBatches = 0, doneLines = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(8));
            var monitor = Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    await Task.Delay(5000);
                    var ages = inflight.Values.Select(v => (int)(DateTime.UtcNow - v.Start).TotalSeconds).OrderByDescending(x => x).Take(4);
                    File.AppendAllText(log, $"[{clock.Elapsed:mm\\:ss}] batches={doneBatches}/{batches.Count} lines={doneLines} inflight={inflight.Count} oldest={string.Join(",", ages)}s | {translator.GetTelemetrySummary()}{Environment.NewLine}");
                }
            });
            int next = -1;
            var workers = Enumerable.Range(0, 8).Select(w => Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    int i = System.Threading.Interlocked.Increment(ref next);
                    if (i >= batches.Count) return;
                    inflight[i] = (DateTime.UtcNow, batches[i].Count, batches[i].Sum(s => s.Length));
                    try { var r = await translator.TranslateBatchAsync(batches[i], cts.Token); System.Threading.Interlocked.Add(ref doneLines, r.Count); }
                    catch (Exception ex) { File.AppendAllText(log, $"batch {i} failed: {ex.GetType().Name} {ex.Message}{Environment.NewLine}"); }
                    finally { inflight.TryRemove(i, out _); System.Threading.Interlocked.Increment(ref doneBatches); }
                }
            })).ToArray();
            try { await Task.WhenAll(workers); } catch (OperationCanceledException) { }
            cts.Cancel();
            File.AppendAllText(log, $"END {clock.Elapsed:mm\\:ss} batches={doneBatches}/{batches.Count} lines={doneLines}{Environment.NewLine}");
        }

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
            bool full = budget <= 0; // AETHER_TRIAL_LINES=0 → every installed plugin (long run, persistent cache + progress log)
            string liveDir = Path.Combine(Path.GetTempPath(), "aether_live");
            Directory.CreateDirectory(liveDir);
            string progressLog = Path.Combine(liveDir, "full_progress.log");
            // Pick small plugins (smallest extraction first) until the line budget is reached.
            var sized = full ? new System.Collections.Generic.List<(DiscoveredPlugin Plugin, int Count)>() : all.Where(p => p.Category == PluginCategory.CreationClub || p.Category == PluginCategory.OfficialDlc)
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
            if (full) chosen.AddRange(all);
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
                // Full run: persistent cache so an interrupted run resumes instead of re-sending everything.
                using var cache = new TranslationCacheDb(full ? Path.Combine(liveDir, "cache_full.db") : Path.Combine(work, "cache.db"));
                using var translator = new KeylessOnlineTranslator();
                var pipeline = new TranslationPipeline(glossary, cache, translator);
                var phases = new System.Collections.Generic.List<string>();
                var runClock = System.Diagnostics.Stopwatch.StartNew();
                string lastLogged = "";
                var progress = new Progress<TranslationProgressReport>(r =>
                {
                    string line = $"{r.Phase} | {r.Message}";
                    lock (phases)
                    {
                        phases.Add(line);
                        if (full && line != lastLogged)
                        {
                            lastLogged = line;
                            try { File.AppendAllText(progressLog, $"[{runClock.Elapsed:hh\\:mm\\:ss}] {line}{Environment.NewLine}"); } catch (IOException) { }
                        }
                    }
                });

                if (full)
                    KeylessOnlineTranslator.DiagLog = msg =>
                    {
                        try { lock (phases) File.AppendAllText(progressLog, $"DIAG [{runClock.Elapsed:hh\\:mm\\:ss}] {msg}{Environment.NewLine}"); } catch (IOException) { }
                    };
                var sw = System.Diagnostics.Stopwatch.StartNew();
                using var heartbeatCts = new System.Threading.CancellationTokenSource();
                if (full)
                    _ = Task.Run(async () =>
                    {
                        while (!heartbeatCts.IsCancellationRequested)
                        {
                            try { await Task.Delay(10000, heartbeatCts.Token); } catch (OperationCanceledException) { return; }
                            System.Threading.ThreadPool.GetAvailableThreads(out int availW, out _);
                            System.Threading.ThreadPool.GetMaxThreads(out int maxW, out _);
                            try
                            {
                                File.AppendAllText(progressLog,
                                    $"HB [{runClock.Elapsed:hh\\:mm\\:ss}] threads={System.Threading.ThreadPool.ThreadCount} busy={maxW - availW} pending={System.Threading.ThreadPool.PendingWorkItemCount} | {translator.GetTelemetrySummary()}{Environment.NewLine}" +
                                    string.Concat(TranslationPipeline.DebugStages.OrderBy(kv => kv.Value.At).Take(10).Select(kv => $"   stage#{kv.Key}: {kv.Value.Stage} age={(DateTime.UtcNow - kv.Value.At).TotalSeconds:0}s{Environment.NewLine}")));
                            }
                            catch (IOException) { }
                        }
                    });
                var res = await pipeline.RunAsync(skyrim.Profile, skyrim.InstallPath, all, new TranslationOptions
                {
                    // AETHER_TRIAL_DIRECT=1 (with a full run) installs straight into the game Data folder (backup + uninstaller).
                    InstallMode = full && Environment.GetEnvironmentVariable("AETHER_TRIAL_DIRECT") == "1" ? InstallMode.DirectInstall : InstallMode.ModManager,
                    OutputDirectory = modOut,
                    SystemArchiveRoot = Path.Combine(work, "archive"),
                    ModName = full ? "Aether Turkce Yama" : "TrialMod",
                    // A full run is meant for the in-game test: ship the Turkish-glyph font and a Vortex/MO2 installable zip.
                    CreateZipArchive = full,
                    PatchTurkishFontGlyphs = full
                }, progress);
                sw.Stop();
                heartbeatCts.Cancel();

                var a = res.Audit; var c = res.Coverage.Total;
                _out.WriteLine($"time={sw.Elapsed.TotalSeconds:0.0}s entries={a.TotalEntries} verified={a.VerifiedZeroError} glossary={a.GlossaryMatched} cache={a.CacheMatched} online={a.OnlineTranslated} untranslatedRemaining={a.UntranslatedRemaining} tagErrors={a.TagErrors} empty={a.EmptyErrors} repaired={a.RepairedCount}");
                _out.WriteLine($"coverage: translatable={c.TranslatableTotal} translated={c.Translated} unchanged={c.VerifiedUnchanged} names={c.ProtectedCharacterNames} tech={c.SkippedTechnical} dragon={c.SkippedDragonOrNonEnglish} brokenTag={c.BrokenTag} failed={c.Failed} => {c.TranslatableCoveragePercent}%");
                _out.WriteLine($"engine: {a.EngineStatsSummary}");
                _out.WriteLine($"metrics: first-pass={res.Metrics.FirstPassTranslation.TotalSeconds:0.0}s repair={res.Metrics.CrossEngineRepair.TotalSeconds:0.0}s unique-sent={res.Metrics.UniqueTextsSentToTranslation} unresolved={res.Metrics.UnresolvedLines} gameTest={res.GameTest.Passed}");
                foreach (var p in phases.TakeLast(6)) _out.WriteLine("phase: " + p);
                if (full)
                    File.AppendAllText(progressLog,
                        $"DONE time={sw.Elapsed.TotalMinutes:0.0}min entries={a.TotalEntries} verified={a.VerifiedZeroError} glossary={a.GlossaryMatched} cache={a.CacheMatched} untranslatedRemaining={a.UntranslatedRemaining} tagErrors={a.TagErrors}{Environment.NewLine}" +
                        $"DONE coverage {c.TranslatableCoveragePercent}% translated={c.Translated} unchanged={c.VerifiedUnchanged} names={c.ProtectedCharacterNames} brokenTag={c.BrokenTag} failed={c.Failed}{Environment.NewLine}" +
                        $"DONE engine: {a.EngineStatsSummary}{Environment.NewLine}DONE metrics: first-pass={res.Metrics.FirstPassTranslation.TotalSeconds:0}s repair={res.Metrics.CrossEngineRepair.TotalSeconds:0}s unique-sent={res.Metrics.UniqueTextsSentToTranslation} unresolved={res.Metrics.UnresolvedLines} gameTest={res.GameTest.Passed}{Environment.NewLine}" +
                        $"DONE output: {modOut}{Environment.NewLine}");

                string dir = liveDir;
                var dump = res.Workspace.Entries.Select(e => new
                {
                    rec = e.RecordType.Split(' ')[0], src = e.SourceKind.ToString(), status = e.Status.ToString(), skip = e.SkipReason.ToString(),
                    en = e.OriginalText, tr = e.TranslatedText, err = e.ErrorMessage
                });
                string dumpName = full ? "full.json" : "trial.json";
                File.WriteAllText(Path.Combine(dir, dumpName),
                    JsonSerializer.Serialize(dump, new JsonSerializerOptions { WriteIndented = !full, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
                _out.WriteLine("dump: " + Path.Combine(dir, dumpName));
                Assert.True(a.TotalEntries > 0);
            }
            finally
            {
                // Full run keeps its temp mod output for inspection (path is logged); the small trial cleans up.
                foreach (string d in full ? new[] { work } : new[] { modOut, work })
                    if (Directory.Exists(d)) try { Directory.Delete(d, recursive: true); } catch (IOException) { }
            }
        }
    }
}
