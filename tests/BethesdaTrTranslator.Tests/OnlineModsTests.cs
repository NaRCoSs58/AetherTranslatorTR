using System;
using System.Collections.Generic;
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
    public sealed class OnlineModsTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_fo76mod_" + Guid.NewGuid().ToString("N"));
        private string Mods => Path.Combine(_root, "Mods");
        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private string Put(string mod, string file, byte[] bytes)
        {
            string path = Path.Combine(Mods, mod, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
            return path;
        }
        private static byte[] Menu(string text) => Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray();
        private string Verdict(string mod) => OnlineMods.Decide(mod, Path.Combine(Mods, mod)).Verdict;

        [Fact]
        public void ReadsQuickConfigurationListWithoutModOrganizer()
        {
            Put("Acik", "a.nif", new byte[1]); Put("Kapali", "a.nif", new byte[1]);
            File.WriteAllText(Path.Combine(Mods, "managed.xml"), "<ManagedMods>" + string.Concat(new[] { ("Acik", "true"), ("Kapali", "false"), ("Silinmis", "true"), (@"..\..\Disari", "true") }
                .Select(m => $"<Mod><Title>{m.Item1}</Title><Folder>{m.Item1}</Folder><DiskState><Current isDeployed=\"true\"/><Pending isEnabled=\"{m.Item2}\"/></DiskState></Mod>")) + "</ManagedMods>");
            Assert.Equal("Acik", Assert.Single(OnlineMods.Discover(_root, false, _root)).Name);
            Assert.Equal(2, OnlineMods.Discover(_root, true, _root).Count);
            Assert.DoesNotContain(ModManagerLocator.Discover(GameCatalog.Fallout76, _root), m => m.Manager == "MO2");
            Directory.CreateDirectory(Path.Combine(_root, "Data"));
            File.WriteAllBytes(Path.Combine(_root, "Data", "NW.esm"), new byte[4]); // oyunun kendi dosyası mod sayılmaz
            Assert.Empty(ModManagerLocator.DiscoverDataMods(GameCatalog.Fallout76, _root));
        }

        [Theory]
        [InlineData("FasterReload_-_Noclip_[unknowncheats.me]_")]
        [InlineData("A_BurningSpringsAbraxoBriefcaseESP")]
        [InlineData("A_DragonFFR")]
        [InlineData("OPGuns")]
        [InlineData("A_999Gatling")]
        [InlineData("InstantReloads")]
        public void CheatsAreSkippedEvenWithText(string name)
        {
            Put(name, @"interface\translate_en.txt", Menu("$A\tHello there\r\n"));
            Assert.StartsWith("HİLE", Verdict(name));
        }

        [Theory]
        [InlineData("Better Inventory")]
        [InlineData("Chat Mod")]
        [InlineData("Operations Tracker")]
        [InlineData("Response Timer")]
        [InlineData("Cheat Sheet Map")]
        public void HelpersAreTranslated(string name)
        {
            Put(name, @"interface\translate_en.txt", Menu("$A\tHello there\r\n"));
            Assert.Equal("ÇEVRİLECEK", Verdict(name));
        }

        [Fact]
        public void ValueTablesAndGameTablesAreLeftAlone()
        {
            Put("Loot", @"misc\curvetables\json\a.json", new byte[2]);
            Put("Names", @"strings\seventysix_en.strings", new byte[8]);
            Put("Menu", @"interface\terminalmenu.swf", new byte[8]);
            Put("Model", @"meshes\a.nif", new byte[8]);
            Assert.StartsWith("HİLE", Verdict("Loot"));
            Assert.Equal("OYUN METNİ", Verdict("Names"));
            Assert.Equal("AYRI YAZISI YOK", Verdict("Menu"));
            Assert.Equal("YAZI YOK", Verdict("Model"));
        }

        [Fact]
        public async Task TranslatesLooseAndPackedTextAndRestoresIt()
        {
            string loose = Put("Yardimci", @"interface\translate_en.txt", Menu("$OPEN\tOpen the bag\r\n$KEEP\t[E]\r\n"));
            byte[] picture = Enumerable.Range(0, 500).Select(i => (byte)(i * 7)).ToArray();
            string pack = Put("Yardimci", "yardimci.ba2", Ba2Writer.Write(new[] { (@"interface\ek_en.txt", Menu("$CLOSE\tClose the bag\r\n")), (@"interface\a.swf", picture) }));
            byte[] before = File.ReadAllBytes(pack), beforeLoose = File.ReadAllBytes(loose);
            var mod = new ManagedMod { Manager = OnlineMods.Manager, Name = "Yardimci", Directory = Path.Combine(Mods, "Yardimci") };
            Task<List<string>> Translate(IReadOnlyList<string> texts) => Task.FromResult(texts.Select(t => t.StartsWith("Open") ? "Çantayı aç" : "Çantayı kapat").ToList());

            var (targets, lines) = await OnlineMods.PrepareAsync(mod, Path.Combine(_root, "is"), new TurkishGlossary(), Translate);
            Assert.Equal((2, 2), (targets.Count, lines));
            Assert.Equal(before, File.ReadAllBytes(pack)); // hazırlık modun dosyasına yazmaz

            var result = ModInPlaceWriter.Apply(targets, Path.Combine(_root, "yedek"), GameType.Fallout76);
            Assert.Equal(2, result.Replaced);
            Assert.Contains("$OPEN\tÇantayı aç\r\n$KEEP\t[E]", Encoding.Unicode.GetString(File.ReadAllBytes(loose)));
            using (var archive = ArchiveFactory.Open(pack))
            {
                Assert.Contains("Çantayı kapat", Encoding.Unicode.GetString(archive.ReadFile(@"interface\ek_en.txt")));
                Assert.Equal(picture, archive.ReadFile(@"interface\a.swf"));
            }
            Assert.Equal("ZATEN TÜRKÇE", Verdict("Yardimci"));

            ModInPlaceWriter.Restore(result.BackupDirectory);
            Assert.Equal(before, File.ReadAllBytes(pack));
            Assert.Equal(beforeLoose, File.ReadAllBytes(loose));
        }

        [Fact]
        public async Task CheatFilesAreNeverPrepared()
        {
            Put("Noclip", @"interface\translate_en.txt", Menu("$A\tHello there\r\n"));
            var mod = new ManagedMod { Name = "Noclip", Directory = Path.Combine(Mods, "Noclip") };
            var (targets, _) = await OnlineMods.PrepareAsync(mod, Path.Combine(_root, "is"), new TurkishGlossary(), t => Task.FromResult(t.ToList()));
            Assert.Empty(targets);
        }
    }
}
