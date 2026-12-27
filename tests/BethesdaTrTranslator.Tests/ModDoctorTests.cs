using System.IO.Compression;
using System.Text;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;

namespace BethesdaTrTranslator.Tests
{
    public sealed class ModDoctorTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_doktor_" + Guid.NewGuid().ToString("N"));
        private string Data => Path.Combine(_root, "Data");
        public ModDoctorTests() => Directory.CreateDirectory(Data);
        public void Dispose() => Directory.Delete(_root, true);

        private static byte[] Field(string name, uint id) => Encoding.ASCII.GetBytes(name).Concat(BitConverter.GetBytes((ushort)4)).Concat(BitConverter.GetBytes(id)).ToArray();
        private static byte[] Record(string type, uint id, byte[] body, bool packed = false)
        {
            if (packed)
            {
                var m = new MemoryStream();
                m.Write(BitConverter.GetBytes(body.Length));
                using (var z = new ZLibStream(m, CompressionLevel.Optimal, true)) z.Write(body);
                body = m.ToArray();
            }
            return Encoding.ASCII.GetBytes(type).Concat(BitConverter.GetBytes(body.Length)).Concat(BitConverter.GetBytes(packed ? 0x40000u : 0u)).Concat(BitConverter.GetBytes(id)).Concat(new byte[8]).Concat(body).ToArray();
        }

        private void Plugin(string name, string[] masters, params byte[][] records)
        {
            var head = masters.SelectMany(m => Encoding.ASCII.GetBytes("MAST").Concat(BitConverter.GetBytes((ushort)(m.Length + 1))).Concat(Encoding.ASCII.GetBytes(m + "\0"))).ToArray();
            File.WriteAllBytes(Path.Combine(Data, name), Record("TES4", 0, head).Concat(records.SelectMany(r => r)).ToArray());
        }

        [Fact]
        public void RefusedLoaderPluginIsNamedOnceAndOnlyWhileInstalled()
        {
            string plugins = Path.Combine(Data, "SKSE", "Plugins"); Directory.CreateDirectory(plugins);
            File.WriteAllText(Path.Combine(plugins, "Eski.dll"), "");
            const string bad = "plugin Eski.dll (00000001 Eski 01000001) must be recompiled for new address library 0 (handle 0)";
            var lines = new[] { bad, bad, bad.Replace("Eski.dll", "Silinen.dll"), "plugin Iyi.dll (00000001 Iyi 01000000) loaded correctly (handle 1)" };
            Assert.Contains("Eski.dll", Assert.Single(ModDoctor.ReadLoader(lines, plugins)).Title);
        }

        [Fact]
        public void OldExtenderScriptsAndTwoPerkModsAreReported()
        {
            static byte[] Dll(long built) { var b = new byte[256]; b[60] = 128; BitConverter.GetBytes((uint)built).CopyTo(b, 136); return b; }
            static byte[] Pex(long built) => new byte[] { 0xFA, 0x57, 0xC0, 0xDE, 3, 2, 0, 1 }.Concat(BitConverter.GetBytes(built).Reverse()).Concat(new byte[8]).ToArray();
            string scripts = Path.Combine(Data, "Scripts"); Directory.CreateDirectory(scripts);
            File.WriteAllBytes(Path.Combine(_root, "skse64_1_7_104.dll"), Dll(1787845315));
            File.WriteAllBytes(Path.Combine(scripts, "SKSE.pex"), Pex(1593642298));
            Assert.Equal(ProblemLevel.Critical, ModDoctor.ScriptMismatch(GameType.SkyrimSE, _root)!.Level);
            File.WriteAllBytes(Path.Combine(scripts, "SKSE.pex"), Pex(1787849430));
            Assert.Null(ModDoctor.ScriptMismatch(GameType.SkyrimSE, _root));

            string local = Path.Combine(_root, "yerel");
            Links("Adamant.esp", "Ordinator - Perks of Skyrim.esp");
            Assert.Single(ModDoctor.PerkMods(GameType.SkyrimSE, _root, local));
            Links("Ordinator - Perks of Skyrim.esp");
            Assert.Empty(ModDoctor.PerkMods(GameType.SkyrimSE, _root, local));
            File.AppendAllText(Path.Combine(local, "Skyrim Special Edition", "plugins.txt"), "\nGTS Spells Addon - Adamant Patch.esp\n");
            Assert.Equal("GTS Spells Addon - Adamant Patch.esp", Assert.Single(ConflictScanner.SwitchedOff(GameType.SkyrimSE, local)));
        }

        [Fact]
        public void TwoBodiesAndMissingPhysicsAreReported()
        {
            Links("3BBB.esp", "BHUNP3BBB.esp");
            foreach (string p in new[] { "3BBB.esp", "BHUNP3BBB.esp" }) Plugin(p, Array.Empty<string>());
            string local = Path.Combine(_root, "yerel"), plugins = Path.Combine(Data, "SKSE", "Plugins");
            Assert.Equal(2, ModDoctor.BodyMods(GameType.SkyrimSE, _root, local).Count);
            Directory.CreateDirectory(plugins); File.WriteAllText(Path.Combine(plugins, "hdtsmp64.dll"), "");
            Assert.Single(ModDoctor.BodyMods(GameType.SkyrimSE, _root, local));
            Links("3BBB.esp");
            Assert.Empty(ModDoctor.BodyMods(GameType.SkyrimSE, _root, local));
        }

        private List<ModProblem> Links(params string[] active)
        {
            Directory.CreateDirectory(Path.Combine(_root, "yerel", "Skyrim Special Edition"));
            File.WriteAllLines(Path.Combine(_root, "yerel", "Skyrim Special Edition", "plugins.txt"), active.Select(a => "*" + a));
            return ModDoctor.BrokenLinks(GameType.SkyrimSE, _root, Path.Combine(_root, "yerel"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MissingRaceIsFoundAndLaterPatchClearsIt(bool packed)
        {
            Plugin("Skyrim.esm", Array.Empty<string>(), Record("RACE", 0x1000, Array.Empty<byte>()));
            Plugin("Irk.esp", new[] { "Skyrim.esm" }, Record("RACE", 0x01000900, Array.Empty<byte>()));
            Plugin("Mod.esp", new[] { "Skyrim.esm", "Irk.esp" },
                Record("NPC_", 0x02000801, Field("RNAM", 0x1000), packed),
                Record("NPC_", 0x02000802, Field("RNAM", 0x01000900), packed),
                Record("NPC_", 0x02000803, Field("RNAM", 0x01000999), packed));
            var p = Assert.Single(Links("Irk.esp", "Mod.esp"));
            Assert.Equal(ProblemLevel.Critical, p.Level);
            Assert.Equal("Mod.esp: Irk.esp içinde olmayan ırk", p.Title);
            Assert.Contains("000999", p.Detail);

            Plugin("Yama.esp", new[] { "Skyrim.esm", "Irk.esp", "Mod.esp" }, Record("NPC_", 0x02000803, Field("RNAM", 0x1000)));
            Assert.Empty(Links("Irk.esp", "Mod.esp", "Yama.esp"));
        }

        [Fact]
        public void CrashLogNamesFirstModFile()
        {
            string log = "Skyrim SSE v1.6.1170\nUnhandled exception \"EXCEPTION_ACCESS_VIOLATION\" at 0x7FF6 SkyrimSE.exe+0CB748B\n\nPROBABLE CALL STACK:\n\t[0] 0x7FF6 SkyrimSE.exe+0CB748B\n\t[1] 0x7FFA KERNELBASE.dll+001\n\t[2] 0x7FFA GuzelMod.dll+0012AB\n\nREGISTERS:\n\tRAX (Character*) \"Lydia\" File: \"Takipci.esp\"\n\tRBX File: \"Skyrim.esm\"\n\nPLUGINS:\n\t[00] Baska.esp\n";
            var p = ModDoctor.ReadCrash(log, new DateTime(2026, 12, 25, 20, 0, 0));
            Assert.Contains("GuzelMod.dll", p.Detail);
            Assert.Contains("Takipci.esp", p.Detail);
            Assert.DoesNotContain("KERNELBASE", p.Detail);
            Assert.DoesNotContain("Baska.esp", p.Detail);
        }

        [Fact]
        public void LagReportShortAnswerIsReadInAnyLanguage() =>
            Assert.Equal("Betikler rahatça yetişiyor. En büyüğü: X.", ModDoctor.ReadLag("RAPOR\r\n\r\n1. KISA CEVAP\r\nBetikler rahatça yetişiyor.\r\nEn büyüğü: X.\r\n\r\n2. BEKLEME\r\nbaşka"));

        [Fact]
        public void LanguageFileIsFilledAndOtherLanguageChoiceStays()
        {
            string mod = Path.Combine(Data, "SKSE", "Plugins", "ScriptLagRecorder"), lang = Path.Combine(mod, "lang");
            Directory.CreateDirectory(lang);
            File.WriteAllText(Path.Combine(lang, "template.txt"), "language \"\"\n\n# x\nen \"Language\"\ntr \"\"\n\nen \"{:.1f} s\"\ntr \"\"\n");
            File.WriteAllText(mod + ".ini", "; not\r\nRecord=1\r\nDllTime=1\r\n");
            Assert.Equal(new[] { "ScriptLagRecorder" }, ModLanguageFiles.Apply(_root));
            Assert.Equal("language \"Türkçe\"\n# AetherTranslatorTR\n\n# x\nen \"Language\"\ntr \"Dil\"\n\nen \"{:.1f} s\"\ntr \"{:.1f} sn\"\n", File.ReadAllText(Path.Combine(lang, "tr.txt")));
            Assert.EndsWith("DllTime=1\r\nLanguage=tr\r\n", File.ReadAllText(mod + ".ini"));
            Assert.Empty(ModLanguageFiles.Apply(_root));
            File.WriteAllText(mod + ".ini", "Language=de\r\n");
            Assert.Empty(ModLanguageFiles.Apply(_root));
            File.WriteAllText(mod + ".ini", "Language=en\r\n");
            Assert.Single(ModLanguageFiles.Apply(_root));
            Assert.Equal("Language=tr\r\n", File.ReadAllText(mod + ".ini"));
        }
    }
}