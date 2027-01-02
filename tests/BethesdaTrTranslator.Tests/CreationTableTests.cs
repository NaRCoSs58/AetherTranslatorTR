using System.Text.Json;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class CreationTableTests
    {
        private sealed class Fixed : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string englishText, CancellationToken ct = default) =>
                Task.FromResult("Eski fener sessizce köprünün ötesinde yanıyor.");
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> texts, CancellationToken ct = default) =>
                Task.FromResult(texts.Select(_ => "Eski fener sessizce köprünün ötesinde yanıyor.").ToList());
        }

        [Fact]
        public async Task NewCreationGetsTurkishTableAndUninstallRemovesIt()
        {
            string root = Path.Combine(Path.GetTempPath(), "cc_" + Guid.NewGuid().ToString("N"));
            string data = Path.Combine(root, "Data"), app = Path.Combine(root, "app");
            Directory.CreateDirectory(Path.Combine(data, "Strings"));
            Directory.CreateDirectory(app);
            try
            {
                var profile = GameCatalog.GetByType(GameType.Fallout4);
                var enc = profile.GetStringsEncoding(false);
                byte[] table = StringsFileCodec.Write(new List<StringsEntry> { new() { Id = 1, Text = "The old lantern is still burning beyond the bridge." } }, StringsFileKind.Strings, enc);
                File.WriteAllText(Path.Combine(data, "ccTest.esl"), "x");
                File.WriteAllBytes(Path.Combine(data, "ccTest - Main.ba2"), Ba2Writer.Write(new[] { (@"Strings\ccTest_en.strings", table) }));

                var manifest = new BackupManifest { BackupId = "b1", GameInstallPath = root, CreatedUtc = DateTime.UtcNow };
                manifest.Files.Add(new BackupFileRecord { RelativeDataPath = @"Strings\Fallout4_en.strings" });
                string folder = Path.Combine(BackupManager.GetBackupRoot(root), "b1");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "backup_manifest.json"), JsonSerializer.Serialize(manifest));

                string written = Path.Combine(data, "Strings", "ccTest_en.strings");
                Assert.True(InstalledTableRefresher.IsNeeded(profile, root, app));
                var report = await InstalledTableRefresher.RunAsync(profile, root, new TurkishGlossary(),
                    new TranslationCacheDb(Path.Combine(app, "c.db")), new Fixed(), "test", app, write: true, CancellationToken.None);

                Assert.Equal(1, report.Files);
                Assert.Contains("fener", StringsFileCodec.Read(File.ReadAllBytes(written), StringsFileKind.Strings, enc)[0].Text);
                Assert.False(InstalledTableRefresher.IsNeeded(profile, root, app));
                BackupManager.RestoreBackup(BackupManager.ListBackups(root)[0]);
                Assert.False(File.Exists(written));
            }
            finally { try { Directory.Delete(root, true); } catch (IOException) { } }
        }
    }
}
