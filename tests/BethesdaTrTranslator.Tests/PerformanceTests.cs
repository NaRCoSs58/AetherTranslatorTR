using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class PerformanceTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_perf_" + Guid.NewGuid().ToString("N"));
        private string Docs => Path.Combine(_root, "belgeler");
        private string App => Path.Combine(_root, "uygulama");
        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private string Put(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Encoding.Latin1.GetBytes(text));
            return path;
        }

        [Fact]
        public void PresetIsWrittenBackOnlyWhenAnotherProgramChangedMostOfIt()
        {
            string Text(string shadow, string objects) => $"[General]\r\nuLargeRefLODGridSize=11\r\n[Display]\r\niShadowMapResolution={shadow}\r\nfShadowDistance=10000.0000\r\niVolumetricLightingQuality=2\r\n[LOD]\r\nfLODFadeOutMultObjects={objects}\r\n";
            string file = Put(GraphicsTuner.FileFor(GameType.SkyrimSE, Docs)!, Text("4096", "30.0000"));
            Assert.Equal(5, GraphicsTuner.Keep(GameType.SkyrimSE, GraphicsPreset.Balanced, App, Docs));
            string now = File.ReadAllText(file);
            Assert.Contains("uLargeRefLODGridSize=5", now);
            Assert.Contains("iShadowMapResolution=2048", now);
            File.WriteAllText(file, now.Replace("=2048", "=4096")); // kullanıcının tek satırlık değişikliği
            Assert.Equal(0, GraphicsTuner.Keep(GameType.SkyrimSE, GraphicsPreset.Balanced, App, Docs));
        }

        [Fact]
        public void GraphicsSettingsChangeOnlyKnownLinesAndComeBack()
        {
            string before = "[Display]\r\niMaxAnisotropy=8\r\nsNot=\xFE\xFD\xF0 ; yorum\r\n\r\n[Launcher]\r\niMaxAnisotropy=16\r\n";
            string file = Put(GraphicsTuner.FileFor(GameType.SkyrimSE, Docs)!, before);
            Assert.Equal(1, GraphicsTuner.Apply(GameType.SkyrimSE, GraphicsPreset.Smooth, App, Docs));
            Assert.Equal(before.Replace("[Display]\r\niMaxAnisotropy=8", "[Display]\r\niMaxAnisotropy=4"), Encoding.Latin1.GetString(File.ReadAllBytes(file)));
            Assert.Equal(1, GraphicsTuner.Apply(GameType.SkyrimSE, GraphicsPreset.Balanced, App, Docs)); // ilk yedek korunur
            Assert.Equal(1, GraphicsTuner.Restore(GameType.SkyrimSE, App, Docs));
            Assert.Equal(before, Encoding.Latin1.GetString(File.ReadAllBytes(file)));
            Assert.False(GraphicsTuner.HasBackup(GameType.SkyrimSE, App));
        }

        [Theory]
        [InlineData(4, false)]
        [InlineData(8, null)]
        public void TexturePackFollowsVideoMemory(int gb, bool? expected)
        {
            string install = Path.Combine(_root, "Fallout 4"), pack = Put(Path.Combine(install, "Data", "DLCUltraHighResolution - Textures01.ba2"), "HD"), own = Put(Path.Combine(install, "Data", "Fallout4 - Textures1.ba2"), "SD");
            HardwareInfo Pc(int g) => new() { Gpus = new[] { new GpuInfo("NVIDIA GeForce RTX", 0x10DE, (long)g << 30, 0, "") } };
            Assert.Equal(expected, TexturePack.Plan(GameType.Fallout4, install, Pc(gb)));
            Assert.Null(TexturePack.Plan(GameType.SkyrimSE, install, Pc(gb)));
            Assert.True(TexturePack.Set(GameType.Fallout4, install, on: false));
            Assert.False(File.Exists(pack));
            Assert.True(File.Exists(own));
            Assert.Null(TexturePack.Plan(GameType.Fallout4, install, Pc(4)));
            Assert.Equal(true, TexturePack.Plan(GameType.Fallout4, install, Pc(8)));
            Assert.True(TexturePack.Set(GameType.Fallout4, install, on: true));
            Assert.Equal("HD", File.ReadAllText(pack));
        }

        [Fact]
        public void ManualChoicesAreLimitedToKnownLevels()
        {
            string before = "[Display]\r\niMaxAnisotropy=16\r\nbSAOEnable=1\r\niSize W=1920\r\n";
            string file = Put(GraphicsTuner.FileFor(GameType.SkyrimSE, Docs)!, before);
            Assert.Equal(new[] { "bSAOEnable", "iMaxAnisotropy" }, GraphicsTuner.Options(GameType.SkyrimSE, Docs).Select(o => o.Key));
            var chosen = new System.Collections.Generic.Dictionary<string, string> { ["iMaxAnisotropy"] = "999", ["bSAOEnable"] = "0", ["iSize W"] = "1" };
            Assert.Equal(1, GraphicsTuner.ApplyCustom(GameType.SkyrimSE, chosen, App, Docs));
            Assert.Equal(before.Replace("bSAOEnable=1", "bSAOEnable=0"), Encoding.Latin1.GetString(File.ReadAllBytes(file)));
            Assert.Equal(1, GraphicsTuner.Restore(GameType.SkyrimSE, App, Docs));
            Assert.Equal(before, Encoding.Latin1.GetString(File.ReadAllBytes(file)));
        }

        [Fact]
        public void OnlineGameSettingsAreNeverTouched()
        {
            Assert.False(GraphicsTuner.Supports(GameType.Fallout76));
            Assert.False(SafePoint.Supports(GameType.Fallout76));
            Assert.Empty(GraphicsTuner.Plan(GameType.Fallout76, GraphicsPreset.Smooth, Docs));
        }

        [Theory]
        [InlineData("NVIDIA GeForce RTX 3050 Laptop GPU", 0x10DE, 4.0, 1)]
        [InlineData("NVIDIA GeForce RTX 4090", 0x10DE, 24.0, 3)]
        [InlineData("NVIDIA GeForce GTX 750 Ti", 0x10DE, 2.0, 0)]
        [InlineData("AMD Radeon RX 6700 XT", 0x1002, 12.0, 3)]
        [InlineData("AMD Radeon RX 580", 0x1002, 8.0, 1)]
        [InlineData("Intel(R) Iris(R) Xe Graphics", 0x8086, 0.1, 0)]
        [InlineData("NVIDIA GeForce GTX 1050", 0x10DE, 2.0, 0)]
        [InlineData("NVIDIA GeForce GTX 1650", 0x10DE, 4.0, 1)]
        [InlineData("AMD Radeon RX 6500 XT", 0x1002, 4.0, 1)]
        [InlineData("NVIDIA GeForce RTX 2060", 0x10DE, 6.0, 1)]
        [InlineData("NVIDIA GeForce GTX 1080", 0x10DE, 8.0, 2)]
        [InlineData("AMD Radeon RX 6600", 0x1002, 8.0, 2)]
        [InlineData("NVIDIA GeForce RTX 3060", 0x10DE, 12.0, 3)]
        public void GraphicsCardsAreGraded(string name, uint vendor, double gb, int tier) =>
            Assert.Equal(tier, HardwareInfo.GpuTier(new GpuInfo(name, vendor, (long)(gb * (1L << 30)), 0, "")));

        [Theory]
        [InlineData("NVIDIA GeForce RTX 5060", 8, 2025, 4)]
        [InlineData("NVIDIA GeForce RTX 5060 Laptop GPU", 8, 2025, 3)]
        [InlineData("NVIDIA GeForce RTX 4060", 8, 2022, 4)]
        [InlineData("NVIDIA GeForce RTX 3050 Laptop GPU", 4, 2021, 2)]
        [InlineData("NVIDIA GeForce RTX 3050", 8, 2020, 3)]
        [InlineData("NVIDIA GeForce GTX 970", 4, 2014, 2)]
        [InlineData("AMD Radeon RX 580 Series", 8, 2017, 2)]
        [InlineData("AMD Radeon RX 6600 XT", 8, 2021, 4)]
        [InlineData("AMD Radeon RX 7800 XT", 16, 2022, 5)]
        [InlineData("AMD Radeon RX 9070 XT", 16, 2025, 6)]
        [InlineData("Intel(R) Arc(TM) B580 Graphics", 12, 2024, 4)]
        public void CardModelIsRecognised(string name, int gb, int year, int power)
        {
            var model = GpuCatalog.Identify(new GpuInfo(name, name.StartsWith("Intel") ? 0x8086u : 0x10DEu, (long)gb << 30, 0, ""))!;
            Assert.True(model.Known);
            Assert.Equal((year, power, name.Contains("Laptop")), (model.Year, model.Power, model.Laptop));
        }

        [Fact]
        public void RecommendedSettingsFollowEachPartOfTheComputer()
        {
            Put(GraphicsTuner.FileFor(GameType.SkyrimSE, Docs)!, "[Display]\r\niShadowMapResolution=512\r\n[LOD]\r\nfLODFadeOutMultActors=1.0000\r\n[TerrainManager]\r\nfBlockLevel0Distance=1.0000\r\n");
            string Value(string card, int gb, int width, string key)
            {
                var pc = new HardwareInfo { Cores = 12, Memory = 24L << 30, ScreenWidth = width, ScreenHeight = width * 9 / 16, Gpus = new[] { new GpuInfo(card, 0x10DE, (long)gb << 30, 0, "") } };
                return GraphicsTuner.Plan(GameType.SkyrimSE, GraphicsTuner.Recommend(GameType.SkyrimSE, pc), Docs, pc).Single(c => c.Key == key).After;
            }
            Assert.Equal("25000.0000", Value("NVIDIA GeForce RTX 3050 Laptop GPU", 4, 1920, "fBlockLevel0Distance"));
            Assert.Equal("35000.0000", Value("NVIDIA GeForce RTX 5060", 8, 1920, "fBlockLevel0Distance"));
            Assert.Equal("12.0000", Value("NVIDIA GeForce RTX 3050 Laptop GPU", 4, 1920, "fLODFadeOutMultActors"));
            Assert.Equal("1024", Value("NVIDIA GeForce GTX 1050", 2, 1920, "iShadowMapResolution"));
        }
        [Theory]
        [InlineData(GameType.Fallout4, 4, GraphicsPreset.Balanced)]
        [InlineData(GameType.Fallout4, 6, GraphicsPreset.Balanced)]
        [InlineData(GameType.Fallout4, 8, GraphicsPreset.Quality)]
        [InlineData(GameType.SkyrimSE, 2, GraphicsPreset.Smooth)]
        [InlineData(GameType.SkyrimSE, 4, GraphicsPreset.Balanced)]
        [InlineData(GameType.SkyrimSE, 8, GraphicsPreset.Quality)]
        [InlineData(GameType.SkyrimLE, 2, GraphicsPreset.Balanced)]
        [InlineData(GameType.SkyrimLE, 4, GraphicsPreset.Quality)]
        [InlineData(GameType.Fallout3, 4, GraphicsPreset.Quality)]
        [InlineData(GameType.FalloutNV, 4, GraphicsPreset.Quality)]
        [InlineData(GameType.OblivionClassic, 2, GraphicsPreset.Quality)]
        [InlineData(GameType.Fallout3, 0, GraphicsPreset.Balanced)]
        public void EachGameFollowsItsOwnRequirements(GameType game, int gb, GraphicsPreset expected)
        {
            HardwareInfo Pc(int cores, int width, int height) => new() { Cores = cores, Memory = 16L << 30, ScreenWidth = width, ScreenHeight = height, Gpus = new[] { new GpuInfo("Kart", 0x10DE, ((long)gb << 30) - (gb == 0 ? 0 : 60L << 20), 0, "") } };
            Assert.Equal(expected, GraphicsTuner.Recommend(game, Pc(12, 1920, 1080)));
            Assert.True(GraphicsTuner.Recommend(game, Pc(12, 3840, 2160)) <= expected);
            Assert.Equal(GraphicsPreset.Smooth, GraphicsTuner.Recommend(game, new HardwareInfo { Cores = 1, Memory = 1L << 30, Gpus = Pc(1, 1, 1).Gpus }));
        }

        [Fact]
        public void FramesPassThroughNativeQueueAndAreCounted()
        {
            FrameTrace.Stop();
            for (int i = 0; i <= 600; i++) FrameTrace.Add(4242, 1000 + i / 60.0);
            var stats = FrameTrace.Parse(FrameTrace.ReadLine(1010))[4242];
            Assert.InRange(stats.Fps, 59, 61);
            Assert.InRange(stats.Low1, 59, 61);
            Assert.InRange(stats.SessionLow1, 59, 61);
            Assert.Equal((0, 10), (stats.Stutters, (int)stats.Seconds));
            Assert.Equal("K", FrameTrace.ReadLine(1020)); // oyun durdu
            FrameTrace.Stop();
            Assert.Empty(FrameTrace.Parse("K 1:2 bozuk"));
            Assert.Empty(FrameTrace.Parse("HATA 5"));
        }

        private static PlaySession Session(string label, double? fps, double? low, double stutters = 0) =>
            new(new DateTime(2026, 12, 24), label + "-1", label, 10, fps, low, fps == null ? null : stutters, 80, 90, 30, 70, "Kart");

        [Fact]
        public void LaptopAndDesktopWithTheSameCardNameAreTunedApart()
        {
            string ini = "[Display]\r\nbVolumetricLightingEnable=9\r\nfShadowDistance=9.0000\r\niShadowMapResolution=9\r\nfMeshLODLevel1FadeDist=999999\r\n[LOD]\r\nfLODFadeOutMultActors=9.5000\r\n[TerrainManager]\r\nfTreeLoadDistance=9.0000\r\n";
            Put(GraphicsTuner.FileFor(GameType.Fallout4, Docs)!, ini);
            HardwareInfo Pc(string card, bool laptop, int cores, int fast, bool battery = false) => new() { Cores = cores, FastCores = fast, IsLaptop = laptop, OnBattery = battery, Memory = 24L << 30, ScreenWidth = 1920, ScreenHeight = 1080, Gpus = new[] { new GpuInfo(card, 0x10DE, 4L << 30, 0, "") } };
            Dictionary<string, string> Set(HardwareInfo pc, GraphicsPreset? preset = null) => GraphicsTuner.Plan(GameType.Fallout4, preset ?? GraphicsTuner.Recommend(GameType.Fallout4, pc), Docs, pc).ToDictionary(c => c.Key, c => c.After);
            var laptop = Set(Pc("NVIDIA GeForce RTX 3050 Laptop GPU", true, 12, 4));
            var desktop = Set(Pc("NVIDIA GeForce RTX 3050", false, 6, 6));
            var battery = Set(Pc("NVIDIA GeForce RTX 3050 Laptop GPU", true, 12, 4, battery: true));
            Assert.Equal(("0", "2000.0000", "2048"), (laptop["bVolumetricLightingEnable"], laptop["fShadowDistance"], laptop["iShadowMapResolution"]));
            Assert.Equal(("1", "3000.0000", "2048"), (desktop["bVolumetricLightingEnable"], desktop["fShadowDistance"], desktop["iShadowMapResolution"]));
            Assert.Equal(("0", "1024", "5.0000"), (battery["bVolumetricLightingEnable"], battery["iShadowMapResolution"], battery["fLODFadeOutMultActors"]));
            Assert.Equal("4000.0000", laptop["fMeshLODLevel1FadeDist"]);
            // Elle seçilen ayar da pilde bir basamak iner.
            Assert.Equal("3000.0000", Set(Pc("NVIDIA GeForce RTX 3050 Laptop GPU", true, 12, 4, battery: true), GraphicsPreset.Quality)["fShadowDistance"]);
            Assert.Equal((true, false, null), (HardwareInfo.LaptopChassis(10), HardwareInfo.LaptopChassis(3), HardwareInfo.LaptopChassis(2)));
        }

        private sealed class FakeLimiter : IFrameLimiter
        {
            public uint Value = 90;
            public bool Works = true;
            public uint? Read(string executable) => Value;
            public bool Write(string executable, uint limit) { if (Works) Value = limit; return Works; }
        }

        [Fact]
        public void FrameLockIsOpenedOnlyBehindAWorkingLimit()
        {
            string prefs = Put(GraphicsTuner.FileFor(GameType.Fallout4, Docs)!, "[Display]\r\niPresentInterval=1\r\n"), main = Put(prefs.Replace("Prefs.ini", ".ini"), "[Display]\r\niPresentInterval=1\r\n");
            var pc = new HardwareInfo { RefreshRate = 144, IsLaptop = true };
            var broken = new FakeLimiter { Works = false };
            Assert.False(FramePacing.Apply(GameType.Fallout4, pc, App, Docs, broken));
            Assert.Contains("iPresentInterval=1", File.ReadAllText(prefs));
            Assert.False(FramePacing.IsActive(GameType.Fallout4, App));

            var limiter = new FakeLimiter();
            Assert.True(FramePacing.Apply(GameType.Fallout4, pc, App, Docs, limiter));
            Assert.Equal(60u, limiter.Value);
            Assert.Contains("iPresentInterval=0", File.ReadAllText(prefs));
            Assert.Contains("iPresentInterval=0", File.ReadAllText(main));
            Assert.False(FramePacing.Apply(GameType.Fallout4, pc, App, Docs, limiter));
            Assert.True(FramePacing.Apply(GameType.Fallout4, pc with { OnBattery = true }, App, Docs, limiter));
            Assert.Equal(40u, limiter.Value);
            Assert.True(FramePacing.Restore(GameType.Fallout4, App, Docs, limiter));
            Assert.Equal(90u, limiter.Value); // kullanıcının kendi sınırı
            Assert.Contains("iPresentInterval=1", File.ReadAllText(prefs));
            Assert.Contains("iPresentInterval=1", File.ReadAllText(main));
            Assert.False(FramePacing.Apply(GameType.Fallout76, pc, App, Docs, limiter)); // çevrimiçi oyuna dokunulmaz
        }

        [Fact]
        public void ThisComputerIsRead()
        {
            var pc = HardwareInfo.Detect();
            Assert.InRange(pc.GameCores, 1, pc.Cores);
            Assert.Equal(pc.OnBattery, pc.Now().OnBattery);
            if (!pc.IsLaptop) Assert.False(pc.OnBattery);
        }

        [Fact]
        public void BestSettingFollowsMeasuredPlay()
        {
            var pc = new HardwareInfo { Cores = 8, Memory = 16L << 30, Gpus = new[] { new GpuInfo("Kart", 0x10DE, 4L << 30, 0, "") } };
            GraphicsPreset Best(params PlaySession[] s) => BestSettings.For(GameType.Fallout4, pc, s).Preset;
            Assert.Equal(GraphicsPreset.Balanced, Best());
            Assert.Equal(GraphicsPreset.Balanced, Best(Session("Balanced", null, null)));
            Assert.Equal(GraphicsPreset.Smooth, Best(Session("Balanced", 38, 20)));
            Assert.Equal(GraphicsPreset.Smooth, Best(Session("Balanced", 60, 40, stutters: 9)));
            Assert.Equal(GraphicsPreset.Balanced, Best(Session("Quality", 60, 50))); // yukarı yalnız kullanıcı çıkar
            Assert.Equal(GraphicsPreset.Smooth, Best(Session("Balanced", 38, 20), Session("Smooth", 60, 50)));
            Assert.Equal(GraphicsPreset.Balanced, Best(Session("elle", 20, 10)));
            Assert.Equal(GraphicsPreset.Balanced, Best(Session("Balanced", 38, 20) with { Card = "Eski kart" }));
        }

        [Fact]
        public void SessionsAreSummarisedAndComparedByTheirSettings()
        {
            var start = new DateTime(2026, 12, 24, 20, 0, 0);
            var recorder = new SessionRecorder(("Balanced-1", "Balanced"), new GpuInfo("Kart", 0x10DE, 4L << 30, 0, ""), start);
            recorder.Add(new LoadSample(20, null, 8, 16, 60, null, 2L << 30, null, null, null, null), null);
            recorder.Add(new LoadSample(40, null, 12, 16, 80, null, 4L << 30, null, null, null, null), new FrameStats(60, 50, 16, 58, 42, 10, 300));
            Assert.Null(recorder.Finish(start.AddMinutes(1)));
            var s = recorder.Finish(start.AddMinutes(6))!;
            Assert.Equal((58d, 42d, 2d, 70d, 100d, 30d, 75d), (s.Fps, s.Low1, s.StuttersPerMinute, s.Gpu, s.VideoMemoryPeak, s.Cpu, s.MemoryPeak));

            Assert.Equal((null, null), SessionLog.Compare(SessionLog.Load(GameType.Fallout4, App)));
            foreach (var x in new[] { Session("Quality", 40, 20), s, Session("Balanced", null, null) }) SessionLog.Add(GameType.Fallout4, App, x);
            var (before, after) = SessionLog.Compare(SessionLog.Load(GameType.Fallout4, App));
            Assert.Equal(("Quality", 40d), (before!.Label, before.Fps));
            Assert.Equal(s, after); // aynı ayarın ölçülmüş oturumu yeğlenir
        }

        [Fact]
        public void SafePointBringsBackListAndLostSavesButKeepsNewerSaves()
        {
            string local = Path.Combine(_root, "yerel"), games = Path.Combine(Docs, "My Games", "Skyrim Special Edition");
            string list = Put(Path.Combine(local, "Skyrim Special Edition", "plugins.txt"), "*A.esp");
            string save = Put(Path.Combine(games, "Saves", "kayit1.ess"), "eski"), script = Put(Path.Combine(games, "Saves", "kayit1.skse"), "betik");
            string point = SafePoint.Create(GameType.SkyrimSE, App, Docs, local);
            File.WriteAllText(list, "*B.esp"); File.Delete(script); File.WriteAllText(save, "yeni");
            Assert.Equal(2, SafePoint.Restore(GameType.SkyrimSE, point, Docs, local));
            Assert.Equal("*A.esp", File.ReadAllText(list));
            Assert.Equal("betik", File.ReadAllText(script));
            Assert.Equal("yeni", File.ReadAllText(save));
        }

        private static byte[] Table(params (uint Id, string Text)[] rows) => StringsFileCodec.Write(
            rows.Select(r => new StringsEntry { Id = r.Id, Text = r.Text }).ToList(), StringsFileKind.Strings, new UTF8Encoding(false));

        private static byte[] Archive(string name, byte[] content)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("BTDX")); w.Write(1u); w.Write(Encoding.ASCII.GetBytes("GNRL")); w.Write(1u); w.Write((ulong)(60 + content.Length));
            w.Write(0u); w.Write(Encoding.ASCII.GetBytes("stri")); w.Write(0u); w.Write(0x00100100u); w.Write(60ul); w.Write(0u); w.Write((uint)content.Length); w.Write(0xBAADF00Du);
            w.Write(content);
            w.Write((ushort)name.Length); w.Write(Encoding.ASCII.GetBytes(name));
            w.Flush();
            return ms.ToArray();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OldOnlineTextTableGetsOnlyItsMissingLines(bool loose)
        {
            const string name = "seventysix_en.strings";
            string data = Path.Combine(_root, "Fallout76", "Data"), install = Path.GetDirectoryName(data)!, table = Path.Combine(data, "strings", name), mod = Path.Combine(data, "Mod.ba2");
            Directory.CreateDirectory(Path.Combine(data, "strings"));
            File.WriteAllBytes(Path.Combine(data, "SeventySix - Localization.ba2"), Archive("strings\\" + name, Table((1, "One"), (2, "Two"), (5, "Five"))));
            byte[] old = Table((1, "Bir ğış"), (9, "Mod")), archive = Archive("strings\\" + name, old);
            Assert.Empty(OnlineTextTable.Check(install)); // eski tablo yokken oyununki geçerlidir
            if (loose) File.WriteAllBytes(table, old); else File.WriteAllBytes(mod, archive);

            Assert.Equal(2, Assert.Single(OnlineTextTable.Check(install)).Missing);
            Assert.Equal(2, OnlineTextTable.Repair(install, App));
            Assert.Equal(new[] { "1:Bir ğış", "2:Two", "5:Five", "9:Mod" },
                StringsFileCodec.Read(File.ReadAllBytes(table), StringsFileKind.Strings, new UTF8Encoding(false)).Select(e => $"{e.Id}:{e.Text}"));
            if (!loose) Assert.Equal(archive, File.ReadAllBytes(mod));
            Assert.Equal(0, OnlineTextTable.Repair(install, App));

            Assert.Equal(1, OnlineTextTable.Restore(install, App));
            if (loose) Assert.Equal(old, File.ReadAllBytes(table)); else Assert.False(File.Exists(table));
            Assert.False(OnlineTextTable.HasBackup(App));
        }

        [Fact]
        public void OnlineCoversStayListedAndCanBeTurnedOff()
        {
            string install = Path.Combine(_root, "Fallout76"), list = Path.Combine(install, "Mods", "managed.xml"), store = Path.Combine(App, "Performans", "Fallout76", "turkce", "kapak", "textures", "a.dds"), placed = Path.Combine(install, "Mods", OnlineCovers.Title, "textures", "a.dds");
            Directory.CreateDirectory(Path.GetDirectoryName(list)!); Directory.CreateDirectory(Path.GetDirectoryName(store)!);
            File.WriteAllText(list, "<ManagedMods><Mod guid=\"1\"><Title>Baska</Title></Mod></ManagedMods>"); File.WriteAllBytes(store, new byte[] { 1, 2 });
            var running = BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning;
            try
            {
                BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = _ => true;
                string before = File.ReadAllText(list);
                OnlineCovers.Keep(install, App);
                Assert.True(File.Exists(placed));
                Assert.Equal(before, File.ReadAllText(list)); // program açıkken listesine dokunulmaz
                BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = _ => false;
                Assert.True(OnlineCovers.Keep(install, App));
                Assert.False(OnlineCovers.Keep(install, App));
                var mods = System.Xml.Linq.XDocument.Load(list).Root!.Elements("Mod").ToList();
                Assert.Equal(new[] { "Baska", OnlineCovers.Title }, mods.Select(m => m.Element("Title")!.Value));
                OnlineCovers.Disable(install, App);
                Assert.Contains("isEnabled=\"false\"", File.ReadAllText(list));
            }
            finally { BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = running; }
        }

        [Fact]
        public void OnlineArchiveIsReplacedFollowsUpdatesAndComesBack()
        {
            const string name = "seventysix_en.strings";
            string data = Path.Combine(_root, "common", "Fallout76", "Data"), install = Path.GetDirectoryName(data)!, official = Path.Combine(data, "SeventySix - Localization.ba2"), patch = Path.Combine(_root, "yama.ba2");
            Directory.CreateDirectory(Path.Combine(data, "strings"));
            string InGame() { using var a = ArchiveFactory.Open(official); return string.Join("|", StringsFileCodec.Read(a.ReadFile("strings\\" + name), StringsFileKind.Strings, new UTF8Encoding(false)).Select(e => $"{e.Id}:{e.Text}")); }
            byte[] first = Archive("strings\\" + name, Table((1, "Open the door"), (2, "Old line here"))), second = Archive("strings\\" + name, Table((1, "Open the door"), (3, "New line here")));
            File.WriteAllBytes(official, first);
            File.WriteAllBytes(patch, Archive("strings\\" + name, Table((1, "Kapıyı aç"), (2, "Eski satır"))));
            var running = BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning;
            try
            {
                BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = _ => false;
                OnlineTurkish.Learn(install, App, patch);
                OnlineTurkish.Install(install, App);
                Assert.Equal(first, File.ReadAllBytes(official)); // onay yoksa resmî arşive dokunulmaz
                OnlineTurkish.Install(install, App, replaceArchive: true);
                Assert.Equal("1:Kapıyı aç|2:Eski satır", InGame());
                Assert.Equal(OnlineTurkish.KeepResult.Current, OnlineTurkish.Keep(install, App).Result);
                var again = OnlineTurkish.Install(install, App); // İngilizcesi saklanan özgünden okunur, Türkçe satır İngilizce sanılmaz
                Assert.Empty(again.Waiting);
                Assert.Equal("1:Kapıyı aç|2:Eski satır", InGame());

                File.WriteAllBytes(official, second); // oyun güncellendi
                var renewed = OnlineTurkish.Keep(install, App);
                Assert.Equal(OnlineTurkish.KeepResult.Renewed, renewed.Result);
                Assert.True(renewed.Report!.ArchiveUpdated); // kullanıcı uyarılır
                Assert.Equal("1:Kapıyı aç|3:New line here", InGame());
                OnlineTurkish.Remove(install, App);
                Assert.Equal(second, File.ReadAllBytes(official));
            }
            finally { BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = running; }
        }

        [Fact]
        public void OnlineTurkishFollowsTheGameAndComesOffCleanly()
        {
            const string name = "seventysix_en.strings";
            string data = Path.Combine(_root, "common", "Fallout76", "Data"), install = Path.GetDirectoryName(data)!, table = Path.Combine(data, "strings", name), official = Path.Combine(data, "SeventySix - Localization.ba2");
            string patch = Path.Combine(_root, "SeventySix - Localization yama.ba2"), steam = Path.Combine(_root, "appmanifest_1151340.acf");
            Directory.CreateDirectory(Path.Combine(data, "strings"));
            void Game(params (uint, string)[] rows) => File.WriteAllBytes(official, Archive("strings\\" + name, Table(rows)));
            string Now() => string.Join("|", StringsFileCodec.Read(File.ReadAllBytes(table), StringsFileKind.Strings, new UTF8Encoding(false)).Select(e => $"{e.Id}:{e.Text}"));
            Game((1, "Open the door"), (2, "Heal %.0f points"), (3, "Combat Knife"), (4, "Old line here"), (6, "Water bottle"));
            byte[] before = Table((1, "Open the door"), (2, "Heal %.0f points"), (3, "[Mod] Knife"), (4, "Old line here"), (6, "Water bottle"));
            File.WriteAllBytes(table, before);
            File.WriteAllBytes(patch, Archive("strings\\" + name, Table((1, "Kapıyı aç"), (2, "%0.0f puan iyileş"), (3, "Savaş Bıçağı"), (4, "Eski satır"), (6, "Water bottle"))));
            var running = BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning;
            try
            {
                BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = _ => true;
                OnlineTurkish.Learn(install, App, patch);
                Assert.Throws<IOException>(() => OnlineTurkish.Install(install, App)); // oyun açıkken yazılmaz
                Assert.Equal(before, File.ReadAllBytes(table));
                BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = _ => false;

                byte[] archive = File.ReadAllBytes(official);
                // Bir moddaki eski tablo her kuruluşta oyuna kopyalanır: Türkçesiyle değişir. Satırları tam olan mod tablosu durur.
                string oldMod = Path.Combine(install, "Mods", "Eski", "strings", "seventysix_en.STRINGS"), fullMod = Path.Combine(install, "Mods", "Tam", "strings", name);
                byte[] oldTable = Table((1, "Open the door"), (9, "Gone line")), fullTable = Table((1, "Open the door"), (2, "Heal"), (3, "Mod Knife"), (4, "Old"), (6, "Water"));
                foreach (string m in new[] { oldMod, fullMod }) Directory.CreateDirectory(Path.GetDirectoryName(m)!);
                File.WriteAllBytes(oldMod, oldTable); File.WriteAllBytes(fullMod, fullTable);
                var report = OnlineTurkish.Install(install, App);
                Assert.Equal(File.ReadAllBytes(table), File.ReadAllBytes(oldMod));
                Assert.Equal(fullTable, File.ReadAllBytes(fullMod));
                Assert.Equal("1:Kapıyı aç|2:%0.0f puan iyileş|3:[Mod] Knife|4:Eski satır|6:Water bottle", Now()); // modun satırı durur
                Assert.Equal(new[] { "Water bottle" }, report.Waiting);
                Assert.Equal(archive, File.ReadAllBytes(official));
                Assert.Equal(OnlineTurkish.KeepResult.Current, OnlineTurkish.Keep(install, App).Result);

                // Oyun güncellendi: 2 değişti, 4 kalktı, 5 geldi. Steam bitirmeden dokunulmaz.
                Game((1, "Open the door"), (2, "Heal %.0f points twice"), (3, "Combat Knife"), (5, "New line here"), (6, "Water bottle"));
                File.WriteAllText(steam, "\"AppState\"\n{\n\t\"StateFlags\"\t\t\"1026\"\n}");
                Assert.Equal(OnlineTurkish.KeepResult.Busy, OnlineTurkish.Keep(install, App).Result);
                File.WriteAllText(steam, "\"AppState\"\n{\n\t\"StateFlags\"\t\t\"4\"\n}");
                Assert.Equal(OnlineTurkish.KeepResult.Renewed, OnlineTurkish.Keep(install, App).Result);
                Assert.Equal("1:Kapıyı aç|2:Heal %.0f points twice|3:[Mod] Knife|5:New line here|6:Water bottle", Now());

                // Mod yöneticisi İngilizce dosyayı geri koyarsa Türkçesi yeniden yazılır; kaldırınca ilk dosya döner.
                File.WriteAllBytes(table, before);
                Assert.Equal(OnlineTurkish.KeepResult.Renewed, OnlineTurkish.Keep(install, App).Result);
                Assert.StartsWith("1:Kapıyı aç|", Now());
                Assert.Equal(1, OnlineTurkish.Remove(install, App));
                Assert.Equal(before, File.ReadAllBytes(table));
                Assert.Equal(oldTable, File.ReadAllBytes(oldMod));
                Assert.Equal(OnlineTurkish.KeepResult.NotInstalled, OnlineTurkish.Keep(install, App).Result);
            }
            finally { BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning = running; }
        }

        [Theory]
        [InlineData("Kill the Mothman", "Güveadam'ı Öldür", "Mothman'i Öldür")]
        [InlineData("Vault Door", "Sığnak Kapısı", "Sığınak Kapısı")]
        [InlineData("Explosives weigh 45% less.", "Patlayıcılar %30 daha hafiftir.", null)]
        [InlineData("Find it (<Variable=Dossiers>/5)", "Bul (<Değişken=Dosyalar>/5)", "Bul (<Variable=Dossiers>/5)")]
        [InlineData("You have %.0f <1.Name>.", "0f <1.Name> değerine sahipsiniz.", "%.0f <1.Name> değerine sahipsiniz.")]
        [InlineData("<p align='right'>End</p>", "<p align='doğru' >Son</p>", "<p align='right'>Son</p>")]
        [InlineData("Hold [Jump] to place it", "Yerleştirmek için [Atla] basılı tut", "Yerleştirmek için [Jump] basılı tut")]
        [InlineData("Increase %s?", "Artışlar?", null)]
        [InlineData("You're S.P.E.C.I.A.L.!", "Sen ÖZELsin!", "Sen S.P.E.C.I.A.L.'sin!")]
        [InlineData("SPECIAL NOTES", "ÖZEL NOTLAR", "ÖZEL NOTLAR")]
        public void OnlineTurkishRepairsOrRefusesBrokenLines(string english, string turkish, string? expected) =>
            Assert.Equal(expected, OnlineTurkish.Clean(english, turkish));

        [Fact]
        public void OnlineTurkishLeavesNamesAlone()
        {
            var common = OnlineTurkish.CommonWords(Enumerable.Repeat("a combat knife and a dean, to rob", 5));
            Assert.True(OnlineTurkish.IsName("Mary", common));
            Assert.True(OnlineTurkish.IsName("Rob", common));
            Assert.True(OnlineTurkish.IsName("Dean, Kenneth", common));
            Assert.False(OnlineTurkish.IsName("Combat Knife", common));
            Assert.Equal("Savaş Bıçağı", OnlineTurkish.Capitals("Combat Knife", "savaş bıçağı"));
            Assert.All(OnlineTurkish.HandWritten, h => Assert.NotNull(OnlineTurkish.Clean(h.Key, h.Value)));
        }

        [Theory]
        [InlineData("Taboo Tattoos", "Seküler Dövmeler", "Tabu Dövmeler")]
        [InlineData("Tales of a Junktown Jerky Vendor", "Bir Junktown Jerky Satıcısının Hikayeleri", "Junktown'lı Kuru Et Satıcısının Öyküleri")]
        [InlineData("Holiday Gift", "Tatil Hediyesi", "Yılbaşı Hediyesi")]
        [InlineData("Devil Vault Girl Head", "Şeytan Vault Kız Kafası", "Şeytan Vault Girl Kafası")]
        [InlineData("Lady Liberty Prime Paint", "Lady Liberty Prime Boya", "Lady Liberty Prime Boyası")]
        [InlineData("Red Paint", "Kırmızı Boya", "Kırmızı Boya")]
        [InlineData("Suppressed Barrel", "Bastırılmış Namlu", "Susturuculu Namlu")]
        [InlineData("LMG Vicious .308 Receiver", "LMG Kısır .308 Alıcı", "LMG Vahşi .308 Gövde")]
        [InlineData("Super Sledge Firm Grip Mod", "Süper Kızak Firma Kabza Modu", "Süper Balyoz Sağlam Kabza Modu")]
        [InlineData("I don't think Vault-Tec exists anymore.", "Sığınak-Tec'in artık var olduğunu düşünmüyorum.", "Vault-Tec'in artık var olduğunu düşünmüyorum.")]
        [InlineData("Press [Pipboy] to open your Pip-Boy.", "Pip Boy'unuzu açmak için [Pipboy]'a basın.", "Pip-Boy'unuzu açmak için [Pipboy]'a basın.")]
        [InlineData("Raider Psycho", "Akıncı Psikopat", "Akıncı Psikopat")]
        [InlineData("Craft Psycho", "Psikopat Üret", "Psycho Üret")]
        [InlineData("Wooden Barrel", "Ahşap Varil", "Ahşap Varil")]
        [InlineData("Enclave Turret", "Yerleşim kulesi", "Enclave tareti")]
        public void OnlineTurkishItemNamesUseGameTerms(string english, string wrong, string right)
        {
            Assert.Equal(right, ItemTerms.Fix(english, wrong));
            Assert.Equal(right, ItemTerms.Fix(english, right));
        }

        [Theory]
        [InlineData("You become hungry 30%% slower.", "%30 daha yavaş acıkırsınız.", "%%30 daha yavaş acıkırsınız.")]
        [InlineData("-<mag>% Damage from Robots", "-<mag> Robotlardan Alınan Hasar", "-%<mag> Robotlardan Alınan Hasar")]
        [InlineData("Fallout 1st", "Fallout 1.", "Fallout 1st")]
        [InlineData("Move C.A.M.P.", "K.A.M.P.'ı Taşı", "C.A.M.P.'ı Taşı")]
        [InlineData("Happy Holidays! Emote", "Mutlu Tatiller! ifade", "Mutlu Yıllar! İfadesi")]
        [InlineData("Happy Holidays Frame", "Mutlu Tatiller Çerçeve", "Mutlu Yıllar Çerçevesi")]
        [InlineData("+15% Damage", "+%15 Hasar", "+%15 Hasar")]
        public void OnlineTurkishKeepsPercentSigns(string en, string tr, string expected) => Assert.Equal(expected, ItemTerms.Fix(en, tr));

        [Fact]
        public void OnlineTurkishStimpakKeepsItsName() => Assert.Equal("Stimpak", OnlineTurkish.HandWritten["Stimpak"]);

        [Fact]
        public void OnlineTurkishMenuLinesAreConsistent()
        {
            Assert.True(OnlineTurkish.MenuLines.Value.Count > 900);
            static string Fields(string s) => string.Join("|", System.Text.RegularExpressions.Regex.Matches(s, @"\{[^{}]*\}").Select(m => m.Value).OrderBy(v => v));
            Assert.All(OnlineTurkish.MenuLines.Value, h => { Assert.False(string.IsNullOrWhiteSpace(h.Value)); Assert.Equal(Fields(h.Key), Fields(h.Value)); });
            Assert.Equal("ANA MENÜYE DÖN", OnlineTurkish.MenuHand("QUIT TO MAIN MENU"));
            Assert.Equal("Ana Menüye Dön", OnlineTurkish.MenuHand("Quit to Main Menu"));
            Assert.Null(OnlineTurkish.Clean("{time}s left", "{zaman}s kaldı"));
            Assert.Equal("Eşyayı C.A.M.P.'ınıza koyun [{1}]", MenuTerms.Unify("Öğeyi C.A.M.P.'inize koyun [ {1} ]"));
        }

        [Fact]
        public void WrittenArchiveIsReadBack()
        {
            byte[] big = Encoding.ASCII.GetBytes(new string('a', 5000)), small = { 1, 2, 3 };
            string file = Path.Combine(_root, "paket.ba2");
            Directory.CreateDirectory(_root);
            File.WriteAllBytes(file, Ba2Writer.Write(new[] { (@"interface\translate_en.txt", big), (@"programs\x.swf", small) }));
            using var archive = ArchiveFactory.Open(file);
            Assert.Equal(big, archive.ReadFile(@"interface\translate_en.txt"));
            Assert.Equal(small, archive.ReadFile(@"programs\x.swf"));
        }
    }
}
