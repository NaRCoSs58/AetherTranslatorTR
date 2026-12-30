using System.Text;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class LanguageLayerTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_katman_" + Guid.NewGuid().ToString("N"));
        private string Data => Path.Combine(_root, "Data");
        private string Tr => Path.Combine(Data, "Interface", "Translations");
        private string Backups => Path.Combine(_root, "ModBackups");
        private string List => Path.Combine(_root, "Skyrim Special Edition", "plugins.txt");

        public LanguageLayerTests()
        {
            foreach (string d in new[] { Tr, Path.Combine(Data, "OStim", "integrity"), Path.GetDirectoryName(List)!, Path.Combine(Backups, "b1") }) Directory.CreateDirectory(d);
            File.WriteAllBytes(Path.Combine(Data, "OStim", "integrity", "translations"), new byte[32]);
            foreach (string p in new[] { "Kapali.esp", "Arsivli.esp", "Metinli.esp", "Bos.esp", "OStim.esp" }) File.WriteAllBytes(Path.Combine(Data, p), new byte[4]);
            File.WriteAllBytes(Path.Combine(Data, "Arsivli.bsa"), new byte[4]);
            Write("Metinli_ENGLISH.txt", "$x\tX\r\n");
            Write("OStim_ENGLISH.txt", "$ostim_header_freecam\tFree Camera\r\n$ostim_new\tNew {}\r\n$ostim_old\tOld\r\n");
            Write("ONav_ENGLISH.txt", "$n\thold {{}}s hand\r\n");
            File.WriteAllText(List, "# not\r\nKapali.esp\r\n*Arsivli.esp\r\n*Metinli.esp\r\n*Bos.esp\r\n*OStim.esp\r\n");
            File.WriteAllText(Path.Combine(Backups, "b1", ModInPlaceWriter.ManifestName), "[{\"Target\":\"OStim_ENGLISH.txt\"}]");
        }
        public void Dispose() => Directory.Delete(_root, true);

        private void Write(string name, string text) => File.WriteAllBytes(Path.Combine(Tr, name), Utf16(text));
        private static byte[] Utf16(string text) => new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(text)).ToArray();
        private string Read(string name) => Encoding.Unicode.GetString(File.ReadAllBytes(Path.Combine(Tr, name)), 2, (int)new FileInfo(Path.Combine(Tr, name)).Length - 2);
        private int Apply() => LanguageLayer.Apply(Data, Backups, GameType.SkyrimSE, _root, force: true);

        [Fact]
        public void MenuTextGoesToThePluginReadBeforeTheModAndEnglishStays()
        {
            byte[] english = File.ReadAllBytes(Path.Combine(Tr, "OStim_ENGLISH.txt"));
            Write("AetherTR_OStim_ENGLISH.txt", "$ostim_header_freecam\tÜcretsiz Kamera\r\n$ostim_new\tYeni\r\n$ostim_old\tEski\r\n");
            Assert.True(Apply() > 0);
            string menu = Read("Bos_ENGLISH.txt");
            Assert.StartsWith(LanguageLayer.Marker, menu);
            Assert.Contains("$ostim_header_freecam\tSerbest Kamera", menu); // elle yazılmış karşılık önce gelir
            Assert.Contains("$ostim_new\tNew {}", menu);                     // alanı düşmüş çeviri kullanılmaz
            Assert.Contains("$ostim_old\tEski", menu);
            Assert.Contains("elini tut: {{}}", Read("AetherTR_ONav_ENGLISH.txt"));
            Assert.Equal(english, File.ReadAllBytes(Path.Combine(Tr, "OStim_ENGLISH.txt")));
            Assert.Equal(0, Apply());
        }

        [Fact]
        public void LayerFollowsTheLoadOrderAndGoesAwayWithTheTranslation()
        {
            Apply();
            File.WriteAllText(List, "*OStim.esp\r\n*Bos.esp\r\n");
            Apply();
            Assert.False(File.Exists(Path.Combine(Tr, "Bos_ENGLISH.txt")));
            File.WriteAllText(List, "*Bos.esp\r\n*OStim.esp\r\n");
            Apply();
            Assert.True(File.Exists(Path.Combine(Tr, "Bos_ENGLISH.txt")));
            PatchGuard.MarkReleased(Path.Combine(Backups, "b1"));
            Apply();
            Assert.False(File.Exists(Path.Combine(Tr, "Bos_ENGLISH.txt")));
            Assert.False(File.Exists(Path.Combine(Tr, "AetherTR_OStim_ENGLISH.txt")));
            Assert.True(File.Exists(Path.Combine(Tr, "Metinli_ENGLISH.txt")));
        }

        [Fact]
        public void RouteIsDecidedFromTheModFolder()
        {
            string mod = Path.Combine(_root, "mod"), texts = Path.Combine(mod, "Interface", "Translations"), file = Path.Combine(texts, "Yeni_ENGLISH.txt");
            Directory.CreateDirectory(texts);
            File.WriteAllBytes(file, Utf16("$a\tBack\r\n"));
            Assert.Equal(TurkishRouteKind.InPlace, TurkishRoute.Decide(mod, GameType.SkyrimSE).Kind);
            File.WriteAllBytes(Path.Combine(texts, "Yeni_TURKISH.txt"), Utf16("$a\tGeri\r\n"));
            Assert.Equal(TurkishRouteKind.ShippedTurkish, TurkishRoute.Decide(mod, GameType.SkyrimSE).Kind);
            File.WriteAllText(Path.Combine(mod, "checksums.txt"), "0a1b Interface/Translations/Yeni_ENGLISH.txt");
            Assert.Equal(TurkishRouteKind.SeparateFile, TurkishRoute.Decide(mod, GameType.SkyrimSE).Kind);
            Assert.Equal(TurkishRouteKind.LeaveEnglish, TurkishRoute.Decide(mod, GameType.Fallout4).Kind);
        }

        [Fact]
        public void ShippedTurkishWinsOnlyWhereItIsReallyTranslated()
        {
            byte[] r = TurkishRoute.WithShipped(Utf16("$a\tSırt\r\n$b\tAç\r\n"), Utf16("$a\tBack\r\n$b\tOpen\r\n"), Utf16("$a\tGeri\r\n$b\tOpen\r\n"));
            Assert.Equal(new[] { "Geri", "Aç" }, InterfaceTextCodec.Read(r).Lines.Where(l => l.Key != null).Select(l => l.Value));
        }

        [Theory]
        [InlineData("ONav_ENGLISH.txt", "hold your leg ({{}})", "bacağını tut ({{}})")]
        [InlineData("OScenes_ENGLISH.txt", "Sitting On Bed (left) [MF]", "Yatakta Oturma (sol) [MF]")]
        [InlineData("OStat_ENGLISH.txt", "unique handjobs given", "elle tatmin, yapılan (farklı kişi)")]
        public void SuffixesAreBuiltFromTheRootLine(string file, string english, string turkish) => Assert.Equal(turkish, ModTexts.Find(file, null, english));

        [Fact]
        public void JsonLanguageFileIsAddedAndSelected()
        {
            string mod = Path.Combine(Data, "SKSE", "Plugins", "OStimAnchorAlign");
            Directory.CreateDirectory(Path.Combine(mod, "lang"));
            File.WriteAllText(Path.Combine(mod, "lang", "_template.json"), "{\"language\":\"\",\"gameLanguage\":\"\",\"strings\":{\"Wolf\":\"Wolf\",\"Pause\":\"Pause\"}}");
            File.WriteAllText(mod + ".ini", "[General]\r\niLanguage = 0\r\nsLanguageFile =\r\nbHeelAware = 1\r\n");
            Assert.Single(ModLanguageFiles.Apply(_root));
            Assert.Contains("\"Wolf\": \"Kurt\"", File.ReadAllText(Path.Combine(mod, "lang", "turkish.json")));
            Assert.Equal("[General]\r\niLanguage = 3\r\nsLanguageFile = turkish\r\nbHeelAware = 1\r\n", File.ReadAllText(mod + ".ini"));
            Assert.Empty(ModLanguageFiles.Apply(_root));
        }
    }
}