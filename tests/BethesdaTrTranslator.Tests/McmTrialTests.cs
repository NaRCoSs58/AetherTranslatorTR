using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class McmTrialTests
    {
        [Fact]
        [Trait("Category", "Live")]
        public async Task McmTrial_TranslatesMenuLabels_WritesOnlyTemp()
        {
            if (Environment.GetEnvironmentVariable("AETHER_MCM_TRIAL") != "1" && Environment.GetEnvironmentVariable("AETHER_FO4_MODTRIAL") != "1") return;
            bool fo4 = Environment.GetEnvironmentVariable("AETHER_FO4_MODTRIAL") == "1";
            var skyrim = GameDetector.AutoDetectAll().First(g => g.Found && g.Profile != null && g.Profile.GameType == (fo4 ? GameType.Fallout4 : GameType.SkyrimSE));
            var all = PluginScanner.ScanPlugins(skyrim.Profile, skyrim.InstallPath);
            var pick = all.Where(p => fo4 ? p.Category == PluginCategory.Mod && p.Selected : p.FileName.StartsWith("Ordinator", StringComparison.OrdinalIgnoreCase) ||
                                      p.FileName.StartsWith("Apocalypse", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var p in all) p.Selected = pick.Contains(p);
            string work = Path.Combine(Path.GetTempPath(), "aether_mcm_trial"); if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);
            var log = new StringBuilder();
            var glossary = new TurkishGlossary(); glossary.LoadEmbeddedForFamily(fo4 ? GameFamily.Fallout4 : GameFamily.Skyrim);
            using var cache = new TranslationCacheDb(Path.Combine(work, "cache.db"));
            using var translator = new KeylessOnlineTranslator();
            var pipeline = new TranslationPipeline(glossary, cache, translator);
            string modOut = Path.Combine(work, "out");
            var res = await pipeline.RunAsync(skyrim.Profile, skyrim.InstallPath, pick, new TranslationOptions
            {
                InstallMode = InstallMode.ModManager, OutputDirectory = modOut, SystemArchiveRoot = Path.Combine(work, "archive"),
                ModName = "McmTrial", CreateZipArchive = false, PatchTurkishFontGlyphs = false, SkipSkyrimDragonLanguage = !fo4, TargetGameFamily = fo4 ? GameFamily.Fallout4 : GameFamily.Skyrim
            });
            string folder = res.Deployment.OutputFolder;
            log.AppendLine("output " + folder);
            foreach (string f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Take(40)) log.AppendLine("  " + f.Substring(folder.Length) + " " + new FileInfo(f).Length);
            foreach (string esp in Directory.GetFiles(folder, "*.es?"))
            {
                var r = PluginRecordCodec.Extract(esp, Encoding.UTF8, fo4 ? GameType.Fallout4 : GameType.SkyrimSE);
                var v = r.EmbeddedEntries.Where(e => e.SubrecordType == "VMAD").ToList();
                log.AppendLine($"{Path.GetFileName(esp)} vmad now: {v.Count}");
                foreach (var e in v.Take(12)) log.AppendLine("   " + e.UniqueKey.Split("::").Last() + " => " + e.OriginalText);
            }
            var targets = ModInPlaceWriter.Plan(pick, folder, Path.Combine(work, "FakeData"));
            foreach (var t in targets) log.AppendLine("TARGET " + Path.GetFileName(t.OutputFile) + " -> " + t.TargetPath + " owner=" + Path.GetFileName(t.OwnerPlugin));
            log.AppendLine("audit: " + res.Audit.TotalEntries + " untranslatedRemaining=" + res.Audit.UntranslatedRemaining + " tagErrors=" + res.Audit.TagErrors);
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_mcm_trial.txt"), log.ToString(), Encoding.UTF8);
        }
    }
}

