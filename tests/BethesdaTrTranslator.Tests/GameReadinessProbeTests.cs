using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>
    /// Opt-in, network-free readiness probe (AETHER_READINESS=1, optional AETHER_READINESS_GAME=SkyrimSE|Fallout4|Fallout3|FalloutNV|OblivionClassic).
    /// For every installed game: scan -> extract -> full pipeline with a deterministic fake translator into a TEMP mod folder
    /// -> re-read the produced files with the real codecs and compare with what was written -> prove the game folder is untouched.
    /// Writes a per-game report to %TEMP%\aether_readiness. Never writes into the game folder.
    /// </summary>
    public sealed class GameReadinessProbeTests
    {
        private const string Marker = "Şğı ";
        private readonly ITestOutputHelper _out;
        public GameReadinessProbeTests(ITestOutputHelper output) => _out = output;

        private sealed class FakeTurkish : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string t, CancellationToken ct = default) => Task.FromResult(Marker + t);
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> t, CancellationToken ct = default) =>
                Task.FromResult(t.Select(x => Marker + x).ToList());
        }

        private static string Short(string? s) => s == null ? "" : (s.Length > 90 ? s.Substring(0, 90) + "…" : s).Replace("\r", "").Replace("\n", "\\n");

        private static List<(string Path, long Size, long Ticks)> Snapshot(string root) =>
            Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(f => { var i = new FileInfo(f); return (f, i.Length, i.LastWriteTimeUtc.Ticks); })
                .OrderBy(x => x.f, StringComparer.OrdinalIgnoreCase).ToList();

        [Fact]
        [Trait("Category", "Live")]
        public void ListFontAssets()
        {
            if (Environment.GetEnvironmentVariable("AETHER_READINESS") != "1") return;
            foreach (var game in GameDetector.AutoDetectAll().Where(g => g.Found && g.Profile != null))
            {
                string data = Path.Combine(game.InstallPath, "Data");
                if (!Directory.Exists(data)) continue;
                _out.WriteLine($"=== {game.Profile!.GameType} fontArchive={game.Profile.FontArchiveName}");
                foreach (string ini in Directory.GetFiles(game.InstallPath, "*.ini"))
                    foreach (string l in File.ReadAllLines(ini).Where(l => l.Contains("Font", StringComparison.OrdinalIgnoreCase)))
                        _out.WriteLine($"  {Path.GetFileName(ini)}: {l}");
                foreach (string loose in Directory.EnumerateFiles(data, "*.*", SearchOption.AllDirectories).Where(f => f.Contains("font", StringComparison.OrdinalIgnoreCase)))
                    _out.WriteLine("  LOOSE " + loose.Substring(data.Length));
                foreach (string arch in Directory.GetFiles(data, "*" + game.Profile.ArchiveExtension))
                {
                    try
                    {
                        using var r = BethesdaTrTranslator.Core.Formats.ArchiveFactory.Open(arch);
                        foreach (var f in r.Files.Where(f => f.VirtualPath.Contains("font", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (!f.VirtualPath.EndsWith(".fnt", StringComparison.OrdinalIgnoreCase)) continue;
                            string texPath = f.VirtualPath.Substring(0, f.VirtualPath.Length - 4) + "_0_lod_a.tex";
                            if (!r.Contains(texPath)) { _out.WriteLine($"  {f.VirtualPath}: tex YOK"); continue; }
                            byte[] fnt = r.ReadFile(f.VirtualPath), tex = r.ReadFile(texPath);
                            var res = BethesdaTrTranslator.Core.Fonts.BitmapFontTurkishPatcher.Patch(fnt, tex);
                            bool ok = res.Success && BethesdaTrTranslator.Core.Fonts.BitmapFontTurkishPatcher.Verify(res.Fnt, res.Tex, out string vm);
                            if (!res.Success && res.Message.Contains("0x69"))
                            {
                                var img = BethesdaTrTranslator.Core.Fonts.BitmapTexture.Read(tex).CropGlyph(BethesdaTrTranslator.Core.Fonts.BitmapFont.Read(fnt).Glyphs[0x69])!;
                                for (int y = 0; y < img.Height; y++)
                                {
                                    var sb = new StringBuilder();
                                    for (int x = 0; x < img.Width; x++) { int pi = (y * img.Width + x) * 4; int al = img.Pixels[pi + 3] == 0 ? 0 : Math.Max(img.Pixels[pi], Math.Max(img.Pixels[pi + 1], img.Pixels[pi + 2])); sb.Append(al == 0 ? '.' : al < 64 ? ':' : al < 160 ? 'o' : '#'); }
                                    _out.WriteLine("   I " + sb);
                                }
                            }
                            _out.WriteLine($"  FNT {Path.GetFileName(arch)} :: {f.VirtualPath} fnt={fnt.Length} tex={tex.Length} patch={res.Success} verify={ok} :: {res.Message}");
                        }
                    }
                    catch (Exception ex) { _out.WriteLine($"  {Path.GetFileName(arch)} !! {ex.Message}"); }
                }
            }
        }

        [Fact]
        [Trait("Category", "Live")]
        public async Task ProbeInstalledGames()
        {
            if (Environment.GetEnvironmentVariable("AETHER_READINESS") != "1") { _out.WriteLine("Opt-in: AETHER_READINESS=1"); return; }
            string? only = Environment.GetEnvironmentVariable("AETHER_READINESS_GAME");
            string reportDir = Path.Combine(Path.GetTempPath(), "aether_readiness");
            Directory.CreateDirectory(reportDir);

            var games = GameDetector.AutoDetectAll()
                .Where(g => g.Found && g.Profile != null && g.Profile.IsFullTranslationSupported && g.Profile.GameType != GameType.Fallout76)
                .Where(g => only == null || g.Profile!.GameType.ToString() == only)
                .ToList();
            Assert.NotEmpty(games);

            foreach (var game in games)
            {
                var profile = game.Profile!;
                string name = profile.GameType.ToString();
                var rep = new List<string>();
                void Log(string s) { rep.Add(s); _out.WriteLine(s); }
                string modsRoot = Path.Combine(Path.GetTempPath(), "aether_ready_mods_" + name);
                string work = Path.Combine(Path.GetTempPath(), "aether_ready_work_" + name);
                foreach (var d in new[] { modsRoot, work }) if (Directory.Exists(d)) Directory.Delete(d, true);
                string outDir = Path.Combine(modsRoot, "AetherOut");
                Directory.CreateDirectory(outDir); Directory.CreateDirectory(work);
                try
                {
                    Log($"=== {name} @ {game.InstallPath}");
                    var before = Snapshot(game.InstallPath);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var all = PluginScanner.ScanPlugins(profile, game.InstallPath);
                    Log($"plugins={all.Count} ({string.Join(", ", all.GroupBy(p => p.Category).Select(g => g.Key + "=" + g.Count()))}) scan={sw.Elapsed.TotalSeconds:0.0}s");
                    foreach (var p in all) p.Selected = true;
                    var fam = GameCatalog.GetFamily(profile.GameType);
                    var glossary = new TurkishGlossary();
                    glossary.LoadEmbeddedForFamily(fam);
                    using var cache = new TranslationCacheDb(Path.Combine(work, "cache.db"));
                    var pipeline = new TranslationPipeline(glossary, cache, new FakeTurkish());
                    sw.Restart();
                    var res = await pipeline.RunAsync(profile, game.InstallPath, all, new TranslationOptions
                    {
                        InstallMode = InstallMode.ModManager,
                        OutputDirectory = outDir,
                        SystemArchiveRoot = Path.Combine(work, "archive"),
                        ModName = "ReadyProbe",
                        CreateZipArchive = false,
                        PatchTurkishFontGlyphs = true,
                        ForceUtf8 = false, // same as the app: Skyrim SE/FO4 UTF-8, FO3/NV/Oblivion CP1254
                        EngineMode = TranslationEngineMode.AutoMultiEngine
                    }, null);
                    var a = res.Audit; var c = res.Coverage.Total;
                    Log($"pipeline={sw.Elapsed.TotalSeconds:0.0}s entries={a.TotalEntries} verified={a.VerifiedZeroError} glossary={a.GlossaryMatched} remaining={a.UntranslatedRemaining} tagErrors={a.TagErrors} empty={a.EmptyErrors}");
                    Log($"coverage translatable={c.TranslatableTotal} translated={c.Translated} unchanged={c.VerifiedUnchanged} names={c.ProtectedCharacterNames} tech={c.SkippedTechnical} nonEnglish={c.SkippedDragonOrNonEnglish} brokenTag={c.BrokenTag} failed={c.Failed} => {c.TranslatableCoveragePercent}%");
                    Log($"sources: {string.Join(", ", res.Workspace.Entries.GroupBy(e => e.SourceKind).Select(g => g.Key + "=" + g.Count()))}");
                    foreach (var g in res.Workspace.Entries.GroupBy(e => e.RecordType.Split(' ')[0] + ":" + e.SubrecordType).OrderByDescending(g => g.Count()).Take(45))
                        Log($"  REC {g.Key} x{g.Count()} e.g. '{Short(g.First().OriginalText)}'");
                    if (res.Deployment.BitmapFonts != null)
                        Log($"bitmapFonts patched={res.Deployment.BitmapFonts.Patched} notes=[{string.Join(" | ", res.Deployment.BitmapFonts.Notes)}]");
                    Log($"deploy: out={res.Deployment.OutputFolder} stringsFiles={res.Deployment.StringsFilesWritten} pluginsRebuilt={res.Deployment.PluginsRebuilt} font={(res.Deployment.FontReport == null ? "none" : "modified=" + res.Deployment.FontReport.WasModified)}");
                    Log($"gameTest passed={res.GameTest.Passed} :: {res.GameTest.Summary}");
                    foreach (var f in Directory.GetFiles(outDir, "*", SearchOption.AllDirectories).Take(40))
                        Log($"  OUT {f.Substring(outDir.Length)} {new FileInfo(f).Length:N0}");

                    // Independent re-read of what was written, using the real extractor on the produced mod.
                    var reread = PluginScanner.ScanPlugins(profile, game.InstallPath, new[] { modsRoot })
                        .Where(p => p.SourceDirectory != null && p.SourceDirectory.StartsWith(modsRoot, StringComparison.OrdinalIgnoreCase)).ToList();
                    foreach (var p in reread) p.Selected = true;
                    var ws2 = PluginScanner.ExtractAllTranslatableText(profile, game.InstallPath, reread, forceUtf8: true);
                    int marked = ws2.Entries.Count(e => e.OriginalText.StartsWith(Marker.TrimEnd(), StringComparison.Ordinal));
                    var srcTranslated = res.Workspace.Entries.Count(e => e.TranslatedText != null && e.TranslatedText.StartsWith(Marker.TrimEnd(), StringComparison.Ordinal));
                    Log($"re-read: outputPlugins={reread.Count} entries={ws2.Entries.Count} withMarker={marked} (pipeline wrote {srcTranslated} marker lines)");

                    // Localized games: every string id of every source table must exist in the written table with the expected text.
                    var enc = profile.GetStringsEncoding(false); // what the app writes with
                    int missingIds = 0, wrongText = 0, checkedIds = 0, missingFiles = 0;
                    foreach (var grp in res.Workspace.Entries.Where(e => e.SourceKind is TextSourceKind.StringsFile or TextSourceKind.DlStringsFile or TextSourceKind.IlStringsFile)
                                 .GroupBy(e => e.StringsFilePathInOutput, StringComparer.OrdinalIgnoreCase))
                    {
                        string f = Path.Combine(res.Deployment.OutputFolder, grp.Key);
                        if (!File.Exists(f)) { missingFiles++; if (missingFiles <= 3) Log("  missing strings file " + grp.Key); continue; }
                        var map = new Dictionary<uint, string>();
                        foreach (var s in BethesdaTrTranslator.Core.Formats.StringsFileCodec.Read(File.ReadAllBytes(f), BethesdaTrTranslator.Core.Formats.StringsFileCodec.DetectKind(f), enc))
                            map[s.Id] = s.Text;
                        foreach (var e in grp)
                        {
                            checkedIds++;
                            if (!map.TryGetValue(e.StringId, out var got)) { missingIds++; continue; }
                            string expect = string.IsNullOrEmpty(e.TranslatedText) ? e.OriginalText : e.TranslatedText;
                            if (!string.Equals(got, expect, StringComparison.Ordinal) && !string.Equals(got, e.OriginalText, StringComparison.Ordinal))
                            { wrongText++; if (wrongText <= 3) Log($"  text mismatch {grp.Key}#{e.StringId}: '{Short(got)}' vs '{Short(expect)}'"); }
                        }
                    }
                    // Non-localized games: re-extract every rewritten plugin and compare each text slot with what was written.
                    int pChecked = 0, pMissing = 0, pWrong = 0, pTurkish = 0, pMissingFiles = 0;
                    foreach (var grp in res.Workspace.Entries.Where(e => e.SourceKind == TextSourceKind.EmbeddedSubrecord)
                                 .GroupBy(e => e.PluginFileName, StringComparer.OrdinalIgnoreCase))
                    {
                        string pf = Path.Combine(res.Deployment.OutputFolder, grp.Key);
                        if (!File.Exists(pf)) { pMissingFiles++; continue; }
                        var map = BethesdaTrTranslator.Core.Formats.PluginRecordCodec.Extract(pf, enc, profile.GameType).EmbeddedEntries
                            .GroupBy(e => e.UniqueKey).ToDictionary(g => g.Key, g => g.First().OriginalText);
                        foreach (var e in grp)
                        {
                            pChecked++;
                            if (!map.TryGetValue(e.UniqueKey, out var got)) { pMissing++; if (pMissing <= 3) Log($"  slot missing {e.UniqueKey}"); continue; }
                            bool ok = e.QualityValidated && e.Status is not (TranslationEntryStatus.SkippedBrokenTag or TranslationEntryStatus.Error) && !string.IsNullOrEmpty(e.TranslatedText);
                            string expect = ok ? e.TranslatedText : e.OriginalText;
                            if (!string.Equals(got, expect, StringComparison.Ordinal) && !string.Equals(got, e.OriginalText, StringComparison.Ordinal))
                            { pWrong++; if (pWrong <= 3) Log($"  slot text mismatch {e.UniqueKey}: '{Short(got)}' vs '{Short(expect)}'"); }
                            if (got.IndexOfAny("şğıİŞĞ".ToCharArray()) >= 0) pTurkish++;
                        }
                    }
                    Log($"plugin round-trip: checked={pChecked} missingSlots={pMissing} wrongText={pWrong} turkishCharsReadBack={pTurkish} missingFiles={pMissingFiles}");
                    Log($"strings round-trip: checked={checkedIds} missingIds={missingIds} wrongText={wrongText} missingFiles={missingFiles}");

                    foreach (var g in res.Workspace.Entries.Where(e => e.Status == TranslationEntryStatus.Error || e.Status == TranslationEntryStatus.Pending || !string.IsNullOrEmpty(e.ErrorMessage))
                                 .GroupBy(e => (e.ErrorMessage ?? e.Status.ToString()).Split(':')[0]).OrderByDescending(g => g.Count()).Take(8))
                    {
                        Log($"  ERR x{g.Count()} {g.Key}");
                        foreach (var e in g.Take(2)) Log($"      [{e.SourceKind}/{e.RecordType}] {Short(e.OriginalText)} => {Short(e.TranslatedText)}");
                    }

                    var after = Snapshot(game.InstallPath);
                    bool untouched = before.SequenceEqual(after);
                    Log($"gameFolderUntouched={untouched} files={after.Count}");
                    Assert.True(untouched, name + ": game folder changed!");
                    Assert.True(res.GameTest.Passed, name + ": compatibility test failed");
                }
                catch (Exception ex)
                {
                    Log("FAIL " + ex.GetType().Name + ": " + ex.Message);
                    File.WriteAllLines(Path.Combine(reportDir, name + ".txt"), rep);
                    throw;
                }
                finally
                {
                    File.WriteAllLines(Path.Combine(reportDir, name + ".txt"), rep);
                    foreach (var d in new[] { modsRoot, work }) try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (IOException) { }
                }
            }
        }
    }
}
