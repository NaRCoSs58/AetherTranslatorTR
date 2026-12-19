using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>
    /// Opt-in read-only dry run (AETHER_MOD_DRYRUN=1): lists every installed mod (Vortex / MO2 / Data) with source,
    /// category, language and the translate decision, plus the in-place write plan. Writes only to %TEMP%.
    /// </summary>
    public sealed class ModDryRunTests
    {
        [Fact]
        [Trait("Category", "Live")]
        public void DryRun_InstalledMods()
        {
            if (Environment.GetEnvironmentVariable("AETHER_MOD_DRYRUN") != "1") return;
            var game = GameDetector.AutoDetectAll().FirstOrDefault(g => g.Found && g.Profile != null && g.Profile.GameType.ToString() == "SkyrimSE");
            if (game?.Profile == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("KUTUPHANE\tYonetici\tEtkin\tMod\tKaynak\tNexusId\tKategori\tYazar\tSurum\tDil\tSatir\tKarar\tGerekce");
            var mods = ModManagerLocator.Discover(game.Profile, game.InstallPath, includeDisabled: true)
                .Concat(ModManagerLocator.DiscoverDataMods(game.Profile, game.InstallPath));
            foreach (var m in mods)
            {
                var meta = m.PluginPath.Length > 0 ? ModMetadata.ReadLoosePlugin(m.PluginPath) : ModMetadata.Read(m.Directory);
                var d = ModTranslationAdvisor.Decide(meta, null, game.Profile.GameType);
                sb.AppendLine(string.Join("\t", "LIB", m.Manager, m.Enabled, meta.Name, meta.SourceLabel, meta.NexusId,
                    meta.CategoryLabel + (meta.CategoryIsGuess ? " (tahmin)" : ""), meta.Author, meta.Version, d.LanguageLabel, d.TextLines, d.Verdict, d.Reason));
            }
            sb.AppendLine();
            sb.AppendLine("TARAMA\tEklenti\tKaynak\tSecili\tNot\tStaging");
            var plugins = PluginScanner.ScanPlugins(game.Profile, game.InstallPath);
            foreach (var p in plugins.Where(p => p.Category == BethesdaTrTranslator.Core.Models.PluginCategory.Mod || p.SourceDirectory != null))
                sb.AppendLine(string.Join("\t", "SCAN", p.FileName, p.SourceLabel, p.Selected, p.ModNote, p.StagingFilePath ?? ""));

            // Write plan against a fake output folder (copies of the plugins) — nothing is applied.
            string fakeOut = Path.Combine(Path.GetTempPath(), "aether_mod_dryrun_out");
            Directory.CreateDirectory(fakeOut);
            var selected = plugins.Where(p => p.Selected && (p.Category == BethesdaTrTranslator.Core.Models.PluginCategory.Mod || p.SourceDirectory != null)).ToList();
            foreach (var p in selected) File.Copy(p.FilePath, Path.Combine(fakeOut, p.FileName), true);
            var plan = ModInPlaceWriter.Plan(selected, fakeOut, Path.Combine(game.InstallPath, "Data"));
            sb.AppendLine();
            sb.AppendLine("PLAN\tHedef\tBaglantili kopyalar");
            foreach (var t in plan) sb.AppendLine($"PLAN\t{t.TargetPath}\t{string.Join(" | ", t.LinkedCopies)}");
            // What the extractor would read for the selected mods (read-only).
            var ws = PluginScanner.ExtractAllTranslatableText(game.Profile, game.InstallPath, selected, false);
            sb.AppendLine();
            foreach (var g in ws.Entries.GroupBy(e => e.SourceKind + " " + (e.StringsFilePathInOutput ?? e.PluginFileName)).OrderBy(g => g.Key))
                sb.AppendLine($"EXTRACT\t{g.Key}\t{g.Count()}\t{string.Join(" | ", g.Take(3).Select(e => e.OriginalText.Replace('\n', ' ')))}");
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_mod_dryrun.tsv"), sb.ToString(), Encoding.UTF8);
        }
    }
}
