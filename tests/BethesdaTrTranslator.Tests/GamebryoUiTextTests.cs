using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Fallout 3 / New Vegas / Oblivion menü yazıları ve mod seçiminde atlanan metinler.</summary>
    public class GamebryoUiTextTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_ui_" + Guid.NewGuid().ToString("N"));
        private readonly Encoding _enc;

        public GamebryoUiTextTests()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            _enc = Encoding.GetEncoding(1254);
            Directory.CreateDirectory(_root);
        }

        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private string Dir(params string[] parts)
        {
            string d = Path.Combine(new[] { _root }.Concat(parts).ToArray());
            Directory.CreateDirectory(d);
            return d;
        }

        [Theory]
        [InlineData(GameType.Fallout3)]
        [InlineData(GameType.FalloutNV)]
        [InlineData(GameType.OblivionClassic)]
        public void Plugin_RoundTrips_TurkishLetters(GameType game)
        {
            var map = new Dictionary<string, string> { ["sContinue"] = "Devam Et", ["sTest"] = "İıŞşĞğ ÇçÖöÜü" };
            string data = Dir("Data");
            File.WriteAllBytes(Path.Combine(data, GamebryoUiText.PluginName), GamebryoUiText.BuildPlugin(game, map, _enc));
            var read = GamebryoUiText.ReadExistingPlugin(data, game, _enc);
            Assert.Equal(2, read.Count);
            Assert.Equal("Devam Et", read["sContinue"]);
            Assert.Equal("İıŞşĞğ ÇçÖöÜü", read["sTest"]);
        }

        [Fact]
        public void Curated_NeedsKeyAndExactEnglish()
        {
            var (id, en) = LiveSample();
            if (id == null) return; // oyun kurulu değil
            Assert.True(GamebryoUiText.TryGetCurated(id, en!, out string tr));
            Assert.False(string.IsNullOrWhiteSpace(tr));
            Assert.False(GamebryoUiText.TryGetCurated(id, en + " changed", out _));
            Assert.False(GamebryoUiText.TryGetCurated("sNoSuchSetting", en!, out _));
        }

        private static (string?, string?) LiveSample()
        {
            foreach (var (g, path) in Installed())
                foreach (var kv in GamebryoUiText.ReadExeDefaults(path, g))
                    if (GamebryoUiText.TryGetCurated(kv.Key, kv.Value, out _)) return (kv.Key, kv.Value);
            return (null, null);
        }

        private static IEnumerable<(GameType, string)> Installed()
        {
            foreach (var (g, id) in new[] { (GameType.FalloutNV, "Fallout New Vegas"), (GameType.Fallout3, "Fallout 3 goty"), (GameType.OblivionClassic, "Oblivion") })
                foreach (string drive in DriveInfo.GetDrives().Where(d => d.IsReady).Select(d => d.RootDirectory.FullName))
                    foreach (string lib in new[] { @"SteamLibrary\steamapps\common", @"Program Files (x86)\Steam\steamapps\common", @"Steam\steamapps\common" })
                    {
                        string p = Path.Combine(drive, lib, id);
                        if (Directory.Exists(p)) yield return (g, p);
                    }
        }

        [Fact]
        public void Curated_CoversInstalledGamesAndKeepsPlaceholders()
        {
            var ph = new System.Text.RegularExpressions.Regex(@"%[-+0-9.]*[a-zA-Z%]|&[-\w]+;");
            foreach (var (g, path) in Installed())
            {
                var all = GamebryoUiText.ReadExeDefaults(path, g);
                if (all.Count == 0) continue;
                var missing = all.Where(k => !GamebryoUiText.TryGetCurated(k.Key, k.Value, out _)).Select(k => k.Key).ToList();
                Assert.True(missing.Count < all.Count * 0.5, $"{g}: {missing.Count}/{all.Count} karşılıksız");
                foreach (var kv in all)
                    if (GamebryoUiText.TryGetCurated(kv.Key, kv.Value, out string tr))
                    {
                        Assert.Equal(ph.Matches(kv.Value).Select(m => m.Value).OrderBy(x => x), ph.Matches(tr).Select(m => m.Value).OrderBy(x => x));
                        Assert.Equal(tr, _enc.GetString(_enc.GetBytes(tr)));
                    }
            }
        }

        private static byte[] SyntheticExe()
        {
            // Küçük 32 bit PE: .text içinde "push değer; push ad", .rdata içinde metinler.
            byte[] b = new byte[0x600];
            b[0] = (byte)'M'; b[1] = (byte)'Z'; b[0x3C] = 0x80;
            b[0x80] = (byte)'P'; b[0x81] = (byte)'E';
            void W(int at, uint v) => BitConverter.GetBytes(v).CopyTo(b, at);
            b[0x86] = 2; b[0x94] = 0xE0; b[0x98] = 0x0B; b[0x99] = 1;
            W(0x80 + 52, 0x400000);
            void Sec(int i, string n, uint va, uint raw)
            {
                int q = 0x98 + 0xE0 + i * 40;
                Encoding.ASCII.GetBytes(n).CopyTo(b, q);
                W(q + 12, va); W(q + 16, 0x200); W(q + 20, raw);
            }
            Sec(0, ".text", 0x1000, 0x200); Sec(1, ".rdata", 0x2000, 0x400);
            Encoding.ASCII.GetBytes("sContinue\0").CopyTo(b, 0x400);
            Encoding.ASCII.GetBytes("Continue\0").CopyTo(b, 0x440);
            b[0x210] = 0x68; W(0x211, 0x402040); b[0x215] = 0x68; W(0x216, 0x402000);
            return b;
        }

        [Fact]
        public void ExeDefaults_AreReadFromPushPairs() =>
            Assert.Equal("Continue", GamebryoUiText.ReadDefaults(SyntheticExe())["sContinue"]);

        /// <summary>Uçtan uca: exe metni ve strings.xml taranır, çevrilir, çıktı klasörüne eklenti + menü dosyası yazılır.</summary>
        [Fact]
        public async Task Pipeline_WritesUiPluginAndOblivionMenuFile()
        {
            string game = Dir("obl"), data = Dir("obl", "Data"), menus = Dir("obl", "Data", "menus"), output = Path.Combine(_root, "obl_out");
            File.WriteAllBytes(Path.Combine(game, "Oblivion.exe"), SyntheticExe());
            File.WriteAllBytes(Path.Combine(data, "Oblivion.esm"), GamebryoUiText.BuildPlugin(GameType.OblivionClassic, new Dictionary<string, string> { ["sOtherText"] = "Enter the house" }, _enc));
            File.WriteAllText(Path.Combine(menus, "strings.xml"), "<rect>\r\n<_continue> Continue </_continue>\r\n</rect>");
            var profile = GameCatalog.GetByType(GameType.OblivionClassic);
            var plugins = PluginScanner.ScanPlugins(profile, game);
            var glossary = new BethesdaTrTranslator.Core.Translation.TurkishGlossary();
            using var cache = new BethesdaTrTranslator.Core.Translation.TranslationCacheDb(Path.Combine(_root, "c.db"));
            var pipeline = new BethesdaTrTranslator.Core.Translation.TranslationPipeline(glossary, cache, new HouseTranslator());
            var res = await pipeline.RunAsync(profile, game, plugins, new TranslationOptions
            {
                InstallMode = InstallMode.ModManager, OutputDirectory = output, ModName = "Obl", CreateZipArchive = false,
                PatchTurkishFontGlyphs = false, ForceUtf8 = false, TargetGameFamily = GameFamily.OblivionClassic
            });
            Assert.Equal(0, res.Coverage.Total.Failed);
            Assert.Equal("Devam Et", GamebryoUiText.ReadExistingPlugin(output, GameType.OblivionClassic, _enc)["sContinue"]);
            Assert.Contains("<_continue> Devam Et </_continue>", _enc.GetString(File.ReadAllBytes(Path.Combine(output, "menus", "strings.xml"))));
        }

        private sealed class HouseTranslator : BethesdaTrTranslator.Core.Translation.IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public Task<bool> CheckInternetAsync(System.Threading.CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string englishText, System.Threading.CancellationToken ct = default) => Task.FromResult("Eve gir");
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, System.Threading.CancellationToken ct = default) =>
                Task.FromResult(englishTexts.Select(_ => "Eve gir").ToList());
        }

        [Fact]
        public void OblivionStringsXml_OnlyTextChanges()
        {
            string xml = "<!-- not -->\r\n<rect name=\"Strings\">\r\n\t<_continue> Continue </_continue>\r\n\t<_exit> Exit </_exit>\r\n</rect>";
            byte[] src = _enc.GetBytes(xml);
            var lines = GamebryoUiText.ReadStringsXml(src, _enc);
            Assert.Equal(new[] { "_continue", "_exit" }, lines.Select(l => l.Name));
            string outXml = _enc.GetString(GamebryoUiText.WriteStringsXml(src, new Dictionary<int, string> { [1] = "Çıkış" }, _enc));
            Assert.Equal(xml.Replace(" Exit ", " Çıkış "), outXml);
        }

        [Theory]
        [InlineData("REFR", "XATO")]
        [InlineData("ACTI", "XATO")]
        [InlineData("WEAP", "VANM")]
        [InlineData("DIAL", "TDUM")]
        [InlineData("KYWD", "FULL")]
        public void NewVisibleFields_AreTranslatable(string rec, string sub) =>
            Assert.True(RecordSubrecordRules.IsRelevantRecordType(rec) && RecordSubrecordRules.TryGetTextSourceKind(rec, sub, null, out _));

        [Fact]
        public void Install_CopiesOblivionFonts_ActivatesUiPlugin_AndBacksUpList()
        {
            string game = Dir("game"), data = Dir("game", "Data"), output = Dir("out"), local = Dir("local"), app = Dir("app");
            File.WriteAllText(Path.Combine(data, "FalloutNV.esm"), "x");
            Directory.CreateDirectory(Path.Combine(output, "fonts"));
            File.WriteAllText(Path.Combine(output, "fonts", "a.fnt"), "font");
            File.WriteAllBytes(Path.Combine(output, GamebryoUiText.PluginName), GamebryoUiText.BuildPlugin(GameType.FalloutNV, new Dictionary<string, string> { ["sX1y2"] = "Çıkış" }, _enc));
            Directory.CreateDirectory(Path.Combine(local, "FalloutNV"));
            string list = Path.Combine(local, "FalloutNV", "plugins.txt");
            File.WriteAllText(list, "FalloutNV.esm");
            var r = PluginGameInstaller.Install(output, game, app, null, GameType.FalloutNV, local);
            Assert.True(r.Success, r.Error);
            Assert.True(File.Exists(Path.Combine(data, "fonts", "a.fnt")));
            Assert.Equal(new[] { "FalloutNV.esm", GamebryoUiText.PluginName }, File.ReadAllLines(list));
            Assert.Equal("FalloutNV.esm", File.ReadAllText(Path.Combine(r.BackupDirectory, "plugins.txt")));
            Assert.True(File.GetLastWriteTimeUtc(Path.Combine(data, GamebryoUiText.PluginName)) > File.GetLastWriteTimeUtc(Path.Combine(data, "FalloutNV.esm")));
            Assert.True(PluginGameInstaller.Install(output, game, app + "2", null, GameType.FalloutNV, local).Success);
            Assert.Equal(2, File.ReadAllLines(list).Length); // iki kez eklenmez
        }

        // ------------------------------------------------------------ mod seçimi

        [Fact]
        public void PluginlessMenuMod_IsTranslated_AndWrittenBackToItsOwnFile()
        {
            string mod = Dir("mods", "Cool HUD"), tr = Dir("mods", "Cool HUD", "Interface", "Translations");
            string own = Path.Combine(tr, "CoolHud_english.txt");
            File.WriteAllText(own, "$Exit\tExit\r\n", Encoding.Unicode);
            Assert.True(ModTranslationAdvisor.Decide(ModMetadata.Read(mod, null), null, GameType.SkyrimSE).ShouldTranslate);

            string outTr = Dir("out", "Interface", "Translations");
            File.WriteAllText(Path.Combine(outTr, "CoolHud_english.txt"), "$Exit\tÇıkış\r\n", Encoding.Unicode);
            var plan = ModInPlaceWriter.Plan(new[] { new DiscoveredPlugin { FilePath = own, FileName = "CoolHud_english.txt", SourceDirectory = mod } },
                Path.Combine(_root, "out"), Dir("game", "Data"));
            Assert.Equal(own, Assert.Single(plan).TargetPath);
        }

        [Theory]
        [InlineData("Presets - ENB and ReShade", true)]
        [InlineData("Utilities", false)]
        public void CategoryAlone_NeverHidesEnglishText(string category, bool nonText)
        {
            string dir = Dir("mods", "X");
            string esp = Path.Combine(dir, "x.esp");
            File.WriteAllBytes(esp, GamebryoUiText.BuildPlugin(GameType.FalloutNV, new Dictionary<string, string> { ["sCoolName"] = "Drink from the bottle" }, _enc));
            var meta = new ModMetadata { Category = category, IsNonTextCategory = nonText, PluginFiles = new[] { esp } };
            Assert.True(ModTranslationAdvisor.Decide(meta, null, GameType.FalloutNV).ShouldTranslate);
        }

        [Fact]
        public void HalfTranslatedMod_IsNotTreatedAsTurkish()
        {
            var lines = Enumerable.Repeat("Bu bir kılıç", 10).Concat(new[] { "Sword of the King", "You have found the key", "Open with this key" })
                .Select(s => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(s))).ToList();
            Assert.Equal(ModTextLanguage.English, ModTranslationAdvisor.Classify(lines).Language);
        }
    }
}
