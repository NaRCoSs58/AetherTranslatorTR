using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class CheckedLanguageFilesTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_denetim_" + Guid.NewGuid().ToString("N"));
        private string Data => Path.Combine(_root, "Data");
        private string Tr => Path.Combine(Data, "Interface", "Translations");
        private string Backups => Path.Combine(_root, "ModBackups");
        private static readonly byte[] English = Encoding.Unicode.GetBytes("$a\tBack\r\n"), Turkish = Encoding.Unicode.GetBytes("$a\tGeri\r\n");

        public CheckedLanguageFilesTests()
        {
            Directory.CreateDirectory(Tr);
            Directory.CreateDirectory(Path.Combine(Data, "OStim", "integrity"));
            File.WriteAllBytes(Path.Combine(Data, "OStim", "integrity", "translations"), new byte[32]);
            File.WriteAllBytes(Path.Combine(Data, "OStim.esp"), new byte[4]);
            File.WriteAllBytes(Path.Combine(Tr, "ONav_ENGLISH.txt"), English);
        }
        public void Dispose() => Directory.Delete(_root, true);

        [Fact]
        public void OnlyFilesTheModChecksAreSpared()
        {
            Assert.True(CheckedLanguageFiles.IsChecked(Path.Combine(Tr, "ONav_ENGLISH.txt")));
            Assert.False(CheckedLanguageFiles.IsChecked(Path.Combine(Tr, "SkyUI_SE_ENGLISH.txt")));
            File.Delete(Path.Combine(Data, "OStim", "integrity", "translations"));
            Assert.False(CheckedLanguageFiles.IsChecked(Path.Combine(Tr, "ONav_ENGLISH.txt")));
        }

        [Fact]
        public void LeftoverScanReadsTheTurkishFileInsteadOfTheCheckedOne()
        {
            File.WriteAllBytes(Path.Combine(Tr, "AetherTR_ONav_ENGLISH.txt"), new byte[] { 0xFF, 0xFE }.Concat(Turkish).ToArray());
            Assert.Equal("Geri", Core.Translation.RemainingEnglishScanner.LooseInterface(Data)[@"Interface\Translations\ONav_ENGLISH.txt|$a"]);
        }

        [Fact]
        public void TurkishFileIsReadBeforeTheEnglishOne() => // mod ilk bulduğu karşılığı kullanır, klasör ada göre okunur
            Assert.True(string.Compare(Path.GetFileName(CheckedLanguageFiles.TurkishPath("ONav_ENGLISH.txt")), "ONav_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) < 0);

        [Fact]
        public void PlanWritesBesideTheCheckedFile()
        {
            string mod = Path.Combine(_root, "mod"), output = Path.Combine(_root, "out");
            foreach (string d in new[] { mod, output }) Directory.CreateDirectory(Path.Combine(d, "Interface", "Translations"));
            File.WriteAllBytes(Path.Combine(mod, "Interface", "Translations", "ONav_ENGLISH.txt"), English);
            File.WriteAllBytes(Path.Combine(output, "Interface", "Translations", "ONav_ENGLISH.txt"), Turkish);
            var plugin = new DiscoveredPlugin { FileName = "OStim.esp", FilePath = Path.Combine(Data, "OStim.esp"), SourceDirectory = mod };
            var t = Assert.Single(ModInPlaceWriter.Plan(new[] { plugin }, output, Data));
            Assert.Equal(Path.Combine(Tr, "AetherTR_ONav_ENGLISH.txt"), t.TargetPath);
            ModInPlaceWriter.Apply(new[] { t }, Backups, GameType.SkyrimSE);
            Assert.Equal(English, File.ReadAllBytes(Path.Combine(Tr, "ONav_ENGLISH.txt")));
            Assert.Equal(Turkish, File.ReadAllBytes(t.TargetPath));
        }

        [Fact]
        public void OldOverwriteIsUndoneAndGuardLeavesItAlone()
        {
            string file = Path.Combine(Tr, "ONav_ENGLISH.txt"), output = Path.Combine(_root, "tr.txt");
            File.WriteAllBytes(output, Turkish);
            ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = file, OwnerPlugin = Path.Combine(Data, "OStim.esp") } }, Backups, GameType.SkyrimSE);
            Assert.Equal(Turkish, File.ReadAllBytes(file));
            Assert.Equal(1, CheckedLanguageFiles.Repair(Data, Backups, GameType.SkyrimSE));
            Assert.Equal(English, File.ReadAllBytes(file));
            Assert.Equal(Turkish, File.ReadAllBytes(CheckedLanguageFiles.TurkishPath(file)));
            Assert.Equal(0, CheckedLanguageFiles.Repair(Data, Backups, GameType.SkyrimSE));

            var games = new[] { (new GameProfile { GameType = GameType.SkyrimSE, DisplayName = "Skyrim" }, _root) };
            for (int i = 0; i < 2; i++) PatchGuard.Sync(games, _root, deep: true, isRunning: _ => false, localAppData: _root);
            Assert.Equal(English, File.ReadAllBytes(file));
        }
    }
}
