using System;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class FileConflictsTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aether_cakisma_" + Guid.NewGuid().ToString("N"));
        public void Dispose() => Directory.Delete(_dir, true);

        private ManagedMod Mod(string name, string list, params (string File, string Text)[] files)
        {
            string folder = Path.Combine(_dir, "mods", name);
            foreach (var (file, text) in files)
            {
                string path = Path.Combine(folder, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text);
            }
            return new ManagedMod { Manager = list.Length > 0 ? "MO2" : "Vortex", Name = name, Directory = folder, ModListPath = list };
        }

        [Fact]
        public void Vortex_WinnerComesFromDeployment_SameContentIsIgnored()
        {
            var a = Mod("A", "", (@"Scripts\x.pex", "1"), (@"Textures\t.dds", "aa"));
            var b = Mod("B", "", (@"Scripts\x.pex", "2"), (@"Textures\t.dds", "aa"));
            var d = new ModManagerLocator.VortexDeployment();
            d.FileSources[@"Scripts\x.pex"] = "B";
            d.FileSources[@"Textures\t.dds"] = "B";
            var only = Assert.Single(FileConflicts.Find(new[] { a, b }, d));
            Assert.Equal(("B", "A"), (only.Winner, only.Loser));
            Assert.Equal(1, only.Kinds["betik"]);
            Assert.Equal(ProblemLevel.Warning, FileConflicts.Describe(new[] { only })[0].Level);
        }

        [Fact]
        public void Mo2_UpperModWins_TranslationCopyIsNotAConflict()
        {
            Directory.CreateDirectory(_dir);
            string list = Path.Combine(_dir, "modlist.txt");
            File.WriteAllLines(list, new[] { "# MO2", "+A Türkçe", "+A", "+B" });
            var mods = new[] { Mod("B", list, (@"Textures\t.dds", "b")), Mod("A", list, (@"Textures\t.dds", "a"), ("a.esp", "en")), Mod("A Türkçe", list, ("a.esp", "tr")) };
            var only = Assert.Single(FileConflicts.Find(mods, new ModManagerLocator.VortexDeployment()));
            Assert.Equal(("A", "B"), (only.Winner, only.Loser));
            Assert.Equal(ProblemLevel.Information, FileConflicts.Describe(new[] { only })[0].Level);
        }
    }
}
