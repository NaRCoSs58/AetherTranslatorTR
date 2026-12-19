using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Fallout 4 side of the mod translation system: domain, categories, framework skips, plugin header safety.</summary>
    public class Fo4ModSystemTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_fo4mod_" + Guid.NewGuid().ToString("N"));
        public Fo4ModSystemTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private string FoMod(string name, string domain = "fallout4")
        {
            string dir = Path.Combine(_root, "Vortex", domain, "mods", name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        // ------------------------------------------------------------ domain / urls

        [Theory]
        [InlineData(@"C:\Users\x\AppData\Roaming\Vortex\fallout4\mods\Mod", "fallout4")]
        [InlineData(@"C:\ProgramData\vortex\fallout4vr\mods\Mod", "fallout4vr")]
        [InlineData(@"D:\Games\Fallout 4\Data\Mod.esp", "fallout4")]
        [InlineData(@"C:\Users\x\AppData\Roaming\Vortex\skyrimse\mods\Mod", "skyrimse")]
        [InlineData(@"C:\Somewhere\Else\Mod.esp", "skyrimse")]
        public void InferGameDomain_FromPath(string path, string expected) =>
            Assert.Equal(expected, ModMetadata.InferGameDomain(path));

        [Fact]
        public void InferGameDomain_FromModOrganizerIni()
        {
            string inst = Path.Combine(_root, "MO2Fo4");
            Directory.CreateDirectory(Path.Combine(inst, "mods", "A"));
            File.WriteAllText(Path.Combine(inst, "ModOrganizer.ini"), "[General]\ngameName=Fallout 4\n");
            Assert.Equal("fallout4", ModMetadata.InferGameDomain(Path.Combine(inst, "mods", "A")));
        }

        [Fact]
        public void NexusUrl_UsesFallout4Site()
        {
            Assert.Equal("https://www.nexusmods.com/fallout4/mods/123", new ModMetadata { NexusId = 123, GameDomain = "fallout4" }.NexusUrl);
            Assert.Equal("https://www.nexusmods.com/skyrimspecialedition/mods/5", new ModMetadata { NexusId = 5 }.NexusUrl);
        }

        // ------------------------------------------------------------ categories

        [Fact]
        public void Fo4_NeverReadsSkyrimIdAsName()
        {
            Assert.Equal(string.Empty, NexusCategoryTable.EnglishName(82, "fallout4"));
            Assert.Equal("Modders Resources", NexusCategoryTable.EnglishName(82));
            Assert.Equal("Yerleşimler", NexusCategoryTable.TurkishName(0, "Settlements", "fallout4"));
            // Skyrim id 43 (Save Games) is NOT a non-text category in Fallout 4 unless the name says so.
            Assert.False(NexusCategoryTable.IsNonTextCategory(43, "Weapons", "fallout4"));
            Assert.True(NexusCategoryTable.IsNonTextCategory(0, "Presets - ENB and ReShade", "fallout4"));
        }

        [Fact]
        public void Fo4_GuessesSettlementsWeaponsAndQuests()
        {
            Assert.Equal("Yerleşimler", NexusCategoryTable.TurkishName(NexusCategoryTable.Guess("Sanctuary Settlement Prefab Pack", "fallout4"), string.Empty, "fallout4"));
            Assert.Equal("Güç Zırhı", NexusCategoryTable.TurkishName(NexusCategoryTable.Guess("Raider Power Armor", "fallout4"), string.Empty, "fallout4"));
            Assert.Equal("Silahlar", NexusCategoryTable.TurkishName(NexusCategoryTable.Guess("Plasma Rifle Pack", "fallout4"), string.Empty, "fallout4"));
            Assert.True(NexusCategoryTable.Guess("Some quest", "fallout4") >= 9000);
        }

        [Fact]
        public void Fo4_VortexRecordCategoryNameIsUsed_AndUnknownIdIsNotMisread()
        {
            string dir = FoMod("Sim Settlements 2-1-1");
            File.WriteAllBytes(Path.Combine(dir, "SimSettlements.esp"), Tes4(0.95f, 0));
            var info = new VortexModInfo { Id = "Sim Settlements 2-1-1", Name = "Sim Settlements 2", NexusModId = 1, CategoryId = 82, CategoryName = "Settlements" };
            var meta = ModMetadata.Read(dir, info);
            Assert.Equal("fallout4", meta.GameDomain);
            Assert.Equal("Settlements", meta.Category);
            Assert.Equal("Yerleşimler", meta.CategoryLabel);
            Assert.Equal("https://www.nexusmods.com/fallout4/mods/1", meta.SourceUrl);

            // Id 82 without a stored name must NOT turn into Skyrim's "Modders Resources" (which would skip the mod).
            var noName = ModMetadata.Read(dir, new VortexModInfo { Id = "x", Name = "Weapon Pack", NexusModId = 2, CategoryId = 82 });
            Assert.Equal(string.Empty, noName.Category);
        }

        [Fact]
        public void Fo4_Mo2NumericCategoryWithoutName_FallsBackToGuess()
        {
            string dir = FoMod("Plasma Rifle Pack");
            File.WriteAllText(Path.Combine(dir, "meta.ini"), "[General]\nmodid=77\ncategory=\"5,\"\n");
            var meta = ModMetadata.Read(dir, null);
            Assert.True(meta.CategoryIsGuess);
            Assert.Equal("Silahlar", meta.CategoryLabel);
        }

        // ------------------------------------------------------------ framework / skip decisions

        [Theory]
        [InlineData("F4SE - Fallout 4 Script Extender")]
        [InlineData("Buffout 4")]
        [InlineData("Buffout 4 NG")]
        [InlineData("X-Cell")]
        [InlineData("High FPS Physics Fix")]
        [InlineData("Baka ScrapHeap")]
        [InlineData("Achievements Mod Enabler")]
        [InlineData("F4SE Plugin Preloader")]
        public void Fo4_FrameworksAreNeverTranslated(string folder)
        {
            string dir = FoMod(folder);
            File.WriteAllBytes(Path.Combine(dir, "x.esp"), Tes4(0.95f, 0));
            var meta = ModMetadata.Read(dir, null);
            Assert.True(meta.IsFramework, folder);
            Assert.False(ModTranslationAdvisor.Decide(meta, null, GameType.Fallout4).ShouldTranslate);
        }

        [Fact]
        public void Fo4_F4seDllOnlyMod_HasNoPlugin_AndIsSkipped()
        {
            string dir = FoMod("Some DLL Tweak");
            Directory.CreateDirectory(Path.Combine(dir, "F4SE", "Plugins"));
            File.WriteAllText(Path.Combine(dir, "F4SE", "Plugins", "tweak.dll"), "MZ");
            var d = ModTranslationAdvisor.Decide(ModMetadata.Read(dir, null), null, GameType.Fallout4);
            Assert.False(d.ShouldTranslate);
            Assert.Equal("EKLENTİ YOK", d.Verdict);
        }

        [Fact]
        public void Fo4_TextureOnlyAndEnbMods_AreSkipped()
        {
            string dir = FoMod("Better Textures");
            Directory.CreateDirectory(Path.Combine(dir, "Textures"));
            Assert.False(ModTranslationAdvisor.Decide(ModMetadata.Read(dir, null), null, GameType.Fallout4).ShouldTranslate);

            var enb = new ModMetadata
            {
                GameDomain = "fallout4", Category = "Presets - ENB and ReShade", IsNonTextCategory = true,
                PluginFiles = new[] { @"C:\x\a.esp" }
            };
            Assert.False(ModTranslationAdvisor.Decide(enb, null, GameType.Fallout4).ShouldTranslate);
        }

        [Fact]
        public void Fo4_UtilitiesByName_IsToolButSkyrimId39IsNotAppliedToFo4()
        {
            var tool = new ModMetadata { GameDomain = "fallout4", Category = "Utilities", CategoryId = 3, PluginFiles = new[] { @"C:\x\a.esp" } };
            Assert.False(ModTranslationAdvisor.Decide(tool, null, GameType.Fallout4).ShouldTranslate);

            // Fallout 4 category id 39 (unrelated to Skyrim "Utilities") with a content name must not skip.
            string dir = FoMod("Content");
            string esp = Path.Combine(dir, "Content.esp");
            File.WriteAllBytes(esp, Tes4(0.95f, 0));
            var content = new ModMetadata { GameDomain = "fallout4", Category = "Weapons", CategoryId = 39, PluginFiles = new[] { esp } };
            Assert.NotEqual("ARAÇ / KAYNAK — ÇEVRİLMEZ", ModTranslationAdvisor.Decide(content, null, GameType.Fallout4).Verdict);
        }

        [Fact]
        public void Fo4_Ba2WithoutText_IsNotAnInterfaceTextSource_UnreadableIsAssumedText()
        {
            string bad = Path.Combine(_root, "Broken - Main.ba2");
            File.WriteAllText(bad, "not a ba2");
            Assert.True(ModTranslationAdvisor.Ba2HasTextFiles(bad)); // unreadable => try translating
        }

        [Fact]
        public void Fo4_MeshOnlyArchiveBesideTextlessPlugin_IsNoText()
        {
            string dir = FoMod("Meshes Only");
            string esp = Path.Combine(dir, "MeshesOnly.esp");
            File.WriteAllBytes(esp, Tes4(0.95f, 0));
            Assert.False(ModTranslationAdvisor.Decide(ModMetadata.Read(dir, null), null, GameType.Fallout4).ShouldTranslate);
        }

        [Fact]
        public void Fo4_TranslationAndOfficialFilesAreSkipped()
        {
            string dir = FoMod("Fallout 4 Turkce Yama");
            File.WriteAllBytes(Path.Combine(dir, "tr.esp"), Tes4(0.95f, 0));
            Assert.False(ModTranslationAdvisor.Decide(ModMetadata.Read(dir, null), null, GameType.Fallout4).ShouldTranslate);
            Assert.False(ModTranslationAdvisor.Decide(new ModMetadata { PluginFiles = new[] { @"C:\x\_ResourcePack.esl" } }, null, GameType.Fallout4).ShouldTranslate);
        }

        // ------------------------------------------------------------ plugin header safety (ModInPlaceWriter)

        private static byte[] Tes4(float hedr, uint flags, string author = "A", params string[] masters)
        {
            var sub = new List<byte>();
            void Sub(string type, byte[] data)
            {
                sub.AddRange(Encoding.ASCII.GetBytes(type));
                sub.AddRange(BitConverter.GetBytes((ushort)data.Length));
                sub.AddRange(data);
            }
            Sub("HEDR", BitConverter.GetBytes(hedr).Concat(BitConverter.GetBytes(0)).Concat(BitConverter.GetBytes(0x800u)).ToArray());
            Sub("CNAM", Encoding.ASCII.GetBytes(author + "\0"));
            foreach (string m in masters)
            {
                Sub("MAST", Encoding.ASCII.GetBytes(m + "\0"));
                Sub("DATA", new byte[8]);
            }
            var rec = new List<byte>();
            rec.AddRange(Encoding.ASCII.GetBytes("TES4"));
            rec.AddRange(BitConverter.GetBytes((uint)sub.Count));
            rec.AddRange(BitConverter.GetBytes(flags));
            rec.AddRange(BitConverter.GetBytes(0u));      // form id
            rec.AddRange(BitConverter.GetBytes(0u));      // vc info
            rec.AddRange(BitConverter.GetBytes((ushort)131)); // form version (FO4)
            rec.AddRange(BitConverter.GetBytes((ushort)0));
            rec.AddRange(sub);
            return rec.ToArray();
        }

        private ModInPlaceResult Write(byte[] original, byte[] translated, out string target)
        {
            string dir = Path.Combine(_root, "w" + Guid.NewGuid().ToString("N")[..6]);
            Directory.CreateDirectory(dir);
            target = Path.Combine(dir, "Mod.esp");
            string output = Path.Combine(dir, "out.esp");
            File.WriteAllBytes(target, original);
            File.WriteAllBytes(output, translated);
            return ModInPlaceWriter.Apply(
                new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = target, IsPlugin = true } },
                Path.Combine(dir, "backup"), GameType.Fallout4);
        }

        [Fact]
        public void Writer_AcceptsSameHeaderWithNewText_AndBacksUp()
        {
            var r = Write(Tes4(0.95f, 0x200, "Author", "Fallout4.esm"), Tes4(0.95f, 0x200, "Yazar", "Fallout4.esm"), out string target);
            Assert.Equal(1, r.Replaced);
            Assert.True(Directory.GetFiles(r.BackupDirectory, "*Mod.esp").Length == 1);
            Assert.Contains("Yazar", Encoding.ASCII.GetString(File.ReadAllBytes(target)));
        }

        [Fact]
        public void Writer_RejectsChangedHedrVersion()
        {
            var r = Write(Tes4(0.95f, 0, "A", "Fallout4.esm"), Tes4(1.0f, 0, "B", "Fallout4.esm"), out string target);
            Assert.Equal(0, r.Replaced);
            Assert.Equal(1, r.Skipped);
            Assert.Equal(0.95f, BitConverter.ToSingle(File.ReadAllBytes(target), 24 + 6), 3);
        }

        [Fact]
        public void Writer_RejectsDroppedEslFlag_AndChangedMasters()
        {
            var esl = Write(Tes4(0.95f, 0x200, "A", "Fallout4.esm"), Tes4(0.95f, 0, "B", "Fallout4.esm"), out _);
            Assert.Equal(0, esl.Replaced);
            var masters = Write(Tes4(0.95f, 0, "A", "Fallout4.esm"), Tes4(0.95f, 0, "B", "Fallout4.esm", "DLCRobot.esm"), out _);
            Assert.Equal(0, masters.Replaced);
        }
    }
}
