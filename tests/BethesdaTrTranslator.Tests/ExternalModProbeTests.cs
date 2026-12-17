using System;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;
using Xunit.Abstractions;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>
    /// Opt-in read-only probe (AETHER_MOD_PROBE=&lt;mods folder&gt;, AETHER_MOD_PROBE_GAME=SkyrimSE...). Scans the folder as an
    /// extra mod source against the real installed game and prints what the extractor finds. Writes nothing.
    /// </summary>
    public sealed class ExternalModProbeTests
    {
        private readonly ITestOutputHelper _out;
        public ExternalModProbeTests(ITestOutputHelper output) => _out = output;

        [Fact]
        [Trait("Category", "Live")]
        public async System.Threading.Tasks.Task Probe_ExternalModFolder()
        {
            string? dir = Environment.GetEnvironmentVariable("AETHER_MOD_PROBE");
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) { _out.WriteLine("Opt-in: AETHER_MOD_PROBE=<folder>"); return; }
            string gameName = Environment.GetEnvironmentVariable("AETHER_MOD_PROBE_GAME") ?? "SkyrimSE";
            var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Found && g.Profile != null && g.Profile.GameType.ToString() == gameName);
            if (game?.Profile == null) { _out.WriteLine("Game not found: " + gameName); return; }

            var all = PluginScanner.ScanPlugins(game.Profile, game.InstallPath, new[] { dir });
            var mods = all.Where(p => p.SourceDirectory != null && p.SourceDirectory.StartsWith(dir, StringComparison.OrdinalIgnoreCase)).ToList();
            _out.WriteLine($"Mod eklentileri: {mods.Count}");
            foreach (var m in mods)
                _out.WriteLine($"  {m.FileName} localized={m.IsLocalized} archives=[{string.Join(", ", m.LinkedArchivePaths.Select(Path.GetFileName))}] src={m.SourceLabel}");

            var ws = PluginScanner.ExtractAllTranslatableText(game.Profile, game.InstallPath, mods, forceUtf8: true);
            var byKind = ws.Entries.GroupBy(e => (e.PluginFileName, e.SourceKind)).OrderBy(g => g.Key.PluginFileName);
            foreach (var g in byKind)
                _out.WriteLine($"  {g.Key.PluginFileName} / {g.Key.SourceKind}: {g.Count()}");
            foreach (var g in ws.Entries.Where(e => e.SourceKind == TextSourceKind.InterfaceText || e.SourceKind == TextSourceKind.PapyrusScript).GroupBy(e => e.StringsFilePathInOutput))
                _out.WriteLine($"## {g.Key}: {g.Count()}");
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "skyui_dump.txt"), ws.Entries.Where(e => e.StringsFilePathInOutput.Contains("skyui", StringComparison.OrdinalIgnoreCase)).Select(e => e.InterfaceKey + "	" + e.OriginalText.Replace("\n", "\\n")));
            var fam = GameCatalog.GetFamily(game.Profile.GameType);
            foreach (var grp in ws.Entries.GroupBy(e => e.SourceKind))
            {
                var disp = grp.GroupBy(e => BethesdaTrTranslator.Core.Translation.ContentAnalyzer.Classify(e, true, fam)).Select(x => $"{x.Key}={x.Count()}");
                _out.WriteLine($"== {grp.Key}: {string.Join(", ", disp)}");
                foreach (var e in grp.Take(25))
                    _out.WriteLine($"    [{BethesdaTrTranslator.Core.Translation.ContentAnalyzer.Classify(e, true, fam)}] {e.PluginFileName} | {e.InterfaceKey} | {e.OriginalText.Replace("\n", "\\n")}");
            }
            if (Environment.GetEnvironmentVariable("AETHER_MOD_PROBE_LIVE") == "1")
            {
                foreach (var p in all) p.Selected = mods.Contains(p);
                string work = Path.Combine(Path.GetTempPath(), "aether_modprobe_work_" + Guid.NewGuid().ToString("N"));
                string outDir = Path.Combine(Path.GetTempPath(), "aether_modprobe_out");
                if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                Directory.CreateDirectory(work);
                var glossary = new BethesdaTrTranslator.Core.Translation.TurkishGlossary();
                glossary.LoadEmbeddedForFamily(fam);
                using var cache = new BethesdaTrTranslator.Core.Translation.TranslationCacheDb(Path.Combine(work, "cache.db"));
                using var translator = new BethesdaTrTranslator.Core.Translation.KeylessOnlineTranslator();
                var pipeline = new BethesdaTrTranslator.Core.Translation.TranslationPipeline(glossary, cache, translator);
                var res = await pipeline.RunAsync(game.Profile, game.InstallPath, all, new TranslationOptions
                {
                    InstallMode = InstallMode.ModManager, OutputDirectory = outDir, SystemArchiveRoot = Path.Combine(work, "archive"),
                    ModName = "ProbeMod", CreateZipArchive = true, PatchTurkishFontGlyphs = false
                }, null);
                var a = res.Audit;
                _out.WriteLine($"RUN entries={a.TotalEntries} verified={a.VerifiedZeroError} glossary={a.GlossaryMatched} online={a.OnlineTranslated} remaining={a.UntranslatedRemaining} tagErrors={a.TagErrors} gameTest={res.GameTest.Passed}");
                foreach (var file in Directory.GetFiles(outDir, "*", SearchOption.AllDirectories))
                    _out.WriteLine("OUT " + file.Substring(outDir.Length) + " " + new FileInfo(file).Length);
                File.WriteAllLines(Path.Combine(Path.GetTempPath(), "skyui_pairs.txt"), res.Workspace.Entries.Select(e => e.SourceKind + "\t" + e.Status + "\t" + e.OriginalText.Replace("\n", "\\n") + "\t=>\t" + e.TranslatedText.Replace("\n", "\\n")));
            }
        }
    }
}