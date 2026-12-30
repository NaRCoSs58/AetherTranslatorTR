using System.Text;
using BethesdaTrTranslator.Core.Deployment.Health;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class SaveProtectionTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "koruma_" + Guid.NewGuid().ToString("N"));

        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private string Folder(params string[] parts)
        {
            string path = Path.Combine(parts.Prepend(_root).ToArray());
            Directory.CreateDirectory(path);
            return path;
        }

        [Fact]
        public void AutomaticBackupSkipsUnchangedSavesAndNeverDeletesManualOnes()
        {
            string game = Folder("oyun"), app = Folder("uygulama"), saves = Folder("My Games", "Skyrim Special Edition", "Saves"), save = Path.Combine(saves, "a.ess");
            SaveBackupManifest? Auto() => SaveSafetyService.AutoBackup(GameType.SkyrimSE, game, app, _root, keep: 2);
            Assert.Null(Auto()); // kayıt yokken hata da yedek de yok

            File.WriteAllText(save, "1");
            var manual = SaveSafetyService.CreateBackup(GameType.SkyrimSE, game, app, _root);
            Assert.Null(Auto()); // elle alınan yedekten beri değişmedi

            var made = new List<string>();
            for (int i = 2; i <= 5; i++)
            {
                Thread.Sleep(5); // yedek adı milisaniyedir
                File.WriteAllText(save, new string('x', i));
                made.Add(Auto()!.BackupId);
                Assert.Null(Auto());
            }
            var left = SaveSafetyService.ListBackups(GameType.SkyrimSE, game, app).Select(m => m.BackupId).ToList();
            Assert.Equal(new[] { made[3], made[2], manual.BackupId }, left);
        }

        private static byte[] NewVegas(params string[] plugins)
        {
            using var m = new MemoryStream(); using var w = new BinaryWriter(m);
            void Bar() => w.Write((byte)'|');
            void Field(string s) { w.Write((ushort)s.Length); Bar(); w.Write(Encoding.ASCII.GetBytes(s)); Bar(); }
            w.Write(Encoding.ASCII.GetBytes("FO3SAVEGAME")); w.Write(0); w.Write(48); Bar(); w.Write(new byte[64]); Bar();
            w.Write(2); Bar(); w.Write(2); Bar(); w.Write(1); Bar();
            Field("Kurye"); Field("Avare"); w.Write(7); Bar(); Field("Goodsprings"); Field("001.00.00");
            int header = (int)m.Position - 15;
            w.Write(new byte[2 * 2 * 3]);
            w.Write((byte)27); w.Write(2 + plugins.Sum(p => p.Length + 4)); w.Write((byte)plugins.Length); Bar();
            foreach (string p in plugins) Field(p);
            w.Seek(11, SeekOrigin.Begin); w.Write(header);
            return m.ToArray();
        }

        private static byte[] Oblivion(params string[] plugins)
        {
            using var m = new MemoryStream(); using var w = new BinaryWriter(m);
            void Short(string s) { w.Write((byte)(s.Length + 1)); w.Write(Encoding.ASCII.GetBytes(s)); w.Write((byte)0); }
            w.Write(Encoding.ASCII.GetBytes("TES4SAVEGAME")); w.Write(new byte[30]);
            Short("Kahraman"); w.Write((ushort)3); Short("Cheydinhal"); w.Write(0f); w.Write(1000);
            int size = (int)m.Position - 38;
            w.Write((byte)plugins.Length);
            foreach (string p in plugins) { w.Write((byte)p.Length); w.Write(Encoding.ASCII.GetBytes(p)); }
            w.Seek(34, SeekOrigin.Begin); w.Write(size);
            return m.ToArray();
        }

        [Theory]
        [InlineData(GameType.FalloutNV, "FalloutNV", "a.fos", "FalloutNV.esm")]
        [InlineData(GameType.OblivionClassic, "Oblivion", "a.ess", "Oblivion.esm")]
        public void OlderGamesReportClosedAndDeletedPlugins(GameType game, string folder, string file, string master)
        {
            byte[] save = game == GameType.FalloutNV ? NewVegas(master, "Kapali.esp", "Silinmis.esp") : Oblivion(master, "Kapali.esp", "Silinmis.esp");
            Assert.Equal(new[] { master, "Kapali.esp", "Silinmis.esp" }, SaveFacts.Read(save, DateTime.Now)!.Plugins);

            string data = Folder("Data"), list = Path.Combine(Folder(folder), "plugins.txt");
            File.WriteAllBytes(Path.Combine(Folder("My Games", folder, "Saves"), file), save);
            foreach (string p in new[] { master, "Kapali.esp" }) File.WriteAllText(Path.Combine(data, p), "");
            File.WriteAllText(list, "# liste\r\n" + master + "\r\n");
            string note = LaunchCheck.SaveWarning(game, _root, _root, _root)!;
            Assert.Contains("Kapalı: Kapali.", note);
            Assert.Contains("Silinmiş: Silinmis.", note);

            File.WriteAllText(list, master + "\r\nKapali.esp\r\nSilinmis.esp\r\n"); // eski oyunlarda yıldız yoktur
            File.WriteAllText(Path.Combine(data, "Silinmis.esp"), "");
            Assert.Null(LaunchCheck.SaveWarning(game, _root, _root, _root));
        }
    }
}
