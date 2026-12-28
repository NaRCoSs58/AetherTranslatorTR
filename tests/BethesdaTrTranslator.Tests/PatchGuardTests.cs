using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class PatchGuardTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "PatchGuard_" + Guid.NewGuid().ToString("N"));
        private readonly DateTime _date = new(2011, 5, 1, 12, 0, 0, DateTimeKind.Utc);
        private string Game => Path.Combine(_root, "Game");
        private string Data => Path.Combine(Game, "Data");
        private string App => Path.Combine(_root, "App");
        private string Local => Path.Combine(_root, "Local");

        public PatchGuardTests() { Directory.CreateDirectory(Data); Directory.CreateDirectory(App); }
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private PatchGuardReport Sync(GameProfile p, bool running = false, bool deep = false, TimeSpan settle = default, Func<bool>? pause = null) =>
            PatchGuard.Sync(new[] { (p, Game) }, App, deep, settle, pause, isRunning: _ => running, localAppData: Local);

        private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
        private static byte[] Table(params string[] lines) =>
            StringsFileCodec.Write(lines.Select((l, i) => new StringsEntry { Id = (uint)i + 1, Text = l }).ToList(), StringsFileKind.Strings, new UTF8Encoding(false));
        private static readonly byte[] Tr = Table("Hayır, şimdi değil.", "Lütfen kaydet."), En = Table("No, not now.", "Please save.");

        private void Put(string path, byte[] bytes) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllBytes(path, bytes); }

        private string BaseManifest(string id, DateTime created, params (string Rel, byte[] Original, byte[] Installed)[] files)
        {
            string dir = Path.Combine(BackupManager.GetBackupRoot(Game), id);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "backup_manifest.json"), JsonSerializer.Serialize(new BackupManifest
            {
                BackupId = id, CreatedUtc = created, GameInstallPath = Game, GameType = "SkyrimSE",
                Files = files.Select(f => new BackupFileRecord { RelativeDataPath = f.Rel, InstalledSha256 = Sha(f.Installed), TrustedSourceSha256 = Sha(f.Original), TrustedSourceLanguage = "en" }).ToList()
            }));
            return dir;
        }

        private string ModManifest(string name, params (string Target, byte[]? Original, byte[] New)[] files)
        {
            string dir = Path.Combine(App, "ModBackups", name);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "manifest.json"), JsonSerializer.Serialize(files.Select(f =>
                new { f.Target, OriginalSha = f.Original == null ? "" : Sha(f.Original), NewSha = Sha(f.New), Created = f.Original == null })));
            return dir;
        }

        [Fact]
        public void BaseTables_ComeBack_WhenPurgedOrOverwritten_WithoutAnyManager()
        {
            string rel = @"Strings\Skyrim_English.STRINGS", file = Path.Combine(Data, rel);
            Put(Path.Combine(Data, "Skyrim.esm"), new byte[] { 1 });
            Put(file, Tr);
            BaseManifest("20260101_000000_000", DateTime.UtcNow.AddDays(-1), (rel, En, Tr));
            Assert.Equal(1, Sync(GameCatalog.SkyrimSE).Saved);

            File.Delete(file);
            Assert.Single(Sync(GameCatalog.SkyrimSE).Restored);
            Assert.Equal(Tr, File.ReadAllBytes(file));

            File.WriteAllBytes(file, En);
            Sync(GameCatalog.SkyrimSE);
            Assert.Equal(Tr, File.ReadAllBytes(file));

            File.WriteAllBytes(file, Table("Another mod's English table", "with other lines")); // unknown but not Turkish
            Sync(GameCatalog.SkyrimSE);
            Assert.Equal(Tr, File.ReadAllBytes(file));

            byte[] other = Table("Hayır, şimdi olmaz.", "Lütfen oyun kaydını seç."); // another Turkish patch is respected
            File.WriteAllBytes(file, other);
            Assert.Empty(Sync(GameCatalog.SkyrimSE).Restored);
            Assert.Equal(other, File.ReadAllBytes(file));
        }

        [Fact]
        public void NothingIsWritten_WhileGameRuns_OrTranslationRuns_OrManagerIsStillDeploying()
        {
            string rel = @"Strings\Skyrim_English.STRINGS", file = Path.Combine(Data, rel);
            Put(Path.Combine(Data, "Skyrim.esm"), new byte[] { 1 });
            Put(file, Tr);
            BaseManifest("20260101_000000_000", DateTime.UtcNow.AddDays(-1), (rel, En, Tr));
            Sync(GameCatalog.SkyrimSE);
            File.WriteAllBytes(file, En);
            Assert.Empty(Sync(GameCatalog.SkyrimSE, running: true).Restored);
            Assert.Empty(Sync(GameCatalog.SkyrimSE, pause: () => true).Restored);
            Assert.Empty(Sync(GameCatalog.SkyrimSE, settle: TimeSpan.FromSeconds(1)).Restored);
            Assert.Equal(En, File.ReadAllBytes(file));
            Thread.Sleep(1100);
            Assert.Single(Sync(GameCatalog.SkyrimSE, settle: TimeSpan.FromSeconds(1)).Restored);
        }

        [Fact]
        public void DataAndStagingCopies_OfOneModFile_ExpectTheSameNewestTurkish()
        {
            string data = Path.Combine(Data, "Scrap.esp"), staging = Path.Combine(_root, "Staging", "Scrap", "Scrap.esp");
            byte[] older = Table("Hayır, şimdi olmaz.", "Lütfen oyunu kaydet.");
            Put(data, older);
            Put(staging, older);
            ModManifest("20260101_000000_000", (data, En, Tr));
            ModManifest("20260102_000000_000", (data, En, older));
            Sync(GameCatalog.SkyrimSE); // koruma Data için eski sürümün kopyasını alır

            ModManifest("20260103_000000_000", (staging, En, Tr));
            File.WriteAllBytes(data, Tr);
            File.WriteAllBytes(staging, Tr);
            Sync(GameCatalog.SkyrimSE);
            Sync(GameCatalog.SkyrimSE);
            Assert.Equal(Tr, File.ReadAllBytes(data));
            Assert.Equal(Tr, File.ReadAllBytes(staging));
        }

        [Fact]
        public void PatchRemovedByTheUser_StaysRemoved_UntilInstalledAgain()
        {
            string rel = @"Strings\Skyrim_English.STRINGS", file = Path.Combine(Data, rel);
            Put(Path.Combine(Data, "Skyrim.esm"), new byte[] { 1 });
            Put(file, Tr);
            BaseManifest("20260101_000000_000", DateTime.UtcNow.AddDays(-1), (rel, En, Tr));
            Sync(GameCatalog.SkyrimSE);
            string trusted = Path.Combine(BackupManager.GetBackupRoot(Game), "20260101_000000_000", "TrustedOriginal", "Data", rel);
            Put(trusted, En);
            var uninstall = BackupManager.UninstallTurkishPatchDetailed(Game);
            Assert.True(string.IsNullOrEmpty(uninstall.Error), uninstall.Error);
            Assert.False(File.Exists(file));
            Assert.Empty(Sync(GameCatalog.SkyrimSE, deep: true).Restored);
            Assert.False(File.Exists(file));

            Put(file, Tr);
            BaseManifest("20270101_000000_000", DateTime.UtcNow.AddMinutes(1), (rel, En, Tr));
            Sync(GameCatalog.SkyrimSE);
            File.Delete(file);
            Assert.Single(Sync(GameCatalog.SkyrimSE).Restored);
        }

        [Fact]
        public void ModRedeployedInEnglish_IsTurkishAgain_UpdatedOrRemovedModIsLeftAlone()
        {
            string esp = Path.Combine(Data, "Mod.esp"), menu = Path.Combine(Data, "Interface", "Translations", "Mod_english.txt"), gone = Path.Combine(Data, "Gone.esp");
            byte[] en = { 1, 1 }, tr = { 2, 2, 2 }, text = { 7, 7, 7 };
            Put(esp, tr); Put(menu, text); Put(gone, tr);
            ModManifest("20260101_000000_000", (esp, en, tr), (menu, null, text), (gone, en, tr));
            Sync(GameCatalog.SkyrimSE);

            File.WriteAllBytes(esp, en); File.SetLastWriteTimeUtc(esp, _date);
            File.Delete(menu); File.Delete(gone);
            Assert.Equal(2, Sync(GameCatalog.SkyrimSE).Restored.Count);
            Assert.Equal(tr, File.ReadAllBytes(esp));
            Assert.Equal(_date, File.GetLastWriteTimeUtc(esp));
            Assert.Equal(text, File.ReadAllBytes(menu));
            Assert.False(File.Exists(gone));

            File.WriteAllBytes(esp, new byte[] { 9, 9, 9, 9 }); // mod update
            Assert.Empty(Sync(GameCatalog.SkyrimSE).Restored);

            File.Delete(esp); File.Delete(menu); // whole mod removed: its menu text does not come back either
            Assert.Empty(Sync(GameCatalog.SkyrimSE, deep: true).Restored);
        }

        [Fact]
        public void ModsPutBackOnPurpose_StayOriginal()
        {
            string esp = Path.Combine(Data, "Mod.esp");
            byte[] en = { 1, 1 }, tr = { 2, 2, 2 };
            Put(esp, tr);
            string dir = ModManifest("20260101_000000_000", (esp, en, tr));
            Sync(GameCatalog.SkyrimSE);
            ModInPlaceWriter.Restore(dir);
            File.WriteAllBytes(esp, en);
            Assert.Empty(Sync(GameCatalog.SkyrimSE, deep: true).Restored);
            Assert.Equal(en, File.ReadAllBytes(esp));
        }

        [Fact]
        public void CrashDuringWrite_IsRepaired()
        {
            string esp = Path.Combine(Data, "Mod.esp");
            byte[] en = { 1, 1 }, tr = { 2, 2, 2 };
            Put(esp, tr);
            ModManifest("20260101_000000_000", (esp, en, tr));
            Sync(GameCatalog.SkyrimSE);
            string state = Path.Combine(App, "PatchGuard", "durum.json");
            File.WriteAllText(state, File.ReadAllText(state).Replace("\"Writing\":false", "\"Writing\":true"));
            File.WriteAllBytes(esp, new byte[] { 2 });
            Assert.Single(Sync(GameCatalog.SkyrimSE).Restored);
            Assert.Equal(tr, File.ReadAllBytes(esp));
        }

        [Fact]
        public void NewVegas_SteamCheckAndPluginList_AreRepaired_DateAndLaterCorrectionsKept()
        {
            string output = Path.Combine(_root, "Out"), esm = Path.Combine(Data, "FalloutNV.esm");
            Put(esm, new byte[] { 1, 1 }); File.SetLastWriteTimeUtc(esm, _date);
            Put(Path.Combine(output, "FalloutNV.esm"), new byte[] { 2, 2 });
            Put(Path.Combine(output, GamebryoUiText.PluginName), new byte[] { 3 });
            Put(Path.Combine(output, "menus", "a.xml"), new byte[] { 4 });
            string list = Path.Combine(Local, "FalloutNV", "plugins.txt");
            Put(list, Encoding.Latin1.GetBytes("FalloutNV.esm\r\n"));
            var r = PluginGameInstaller.Install(output, Game, App, game: GameType.FalloutNV, localAppData: Local);
            Assert.True(r.Success, r.Error);
            // Our own later correction is still recognised as ours.
            File.WriteAllBytes(esm, new byte[] { 5, 5, 5 }); File.SetLastWriteTimeUtc(esm, _date);
            PatchGuard.RecordRewrite(App, esm, new byte[] { 2, 2 }, new byte[] { 5, 5, 5 });
            Sync(GameCatalog.FalloutNV);

            File.WriteAllBytes(esm, new byte[] { 1, 1 });                 // Steam put the English file back
            File.Delete(Path.Combine(Data, "menus", "a.xml"));
            File.WriteAllText(list, "FalloutNV.esm\r\nOther.esp\r\n");    // Vortex rewrote the list
            Assert.Equal(2, Sync(GameCatalog.FalloutNV).Restored.Count);
            Assert.Equal(new byte[] { 5, 5, 5 }, File.ReadAllBytes(esm));
            Assert.Equal(_date, File.GetLastWriteTimeUtc(esm));
            Assert.Contains(GamebryoUiText.PluginName, File.ReadAllText(list));
            Assert.Contains("Other.esp", File.ReadAllText(list));

            PluginGameInstaller.Restore(r.BackupDirectory);
            Assert.Equal(new byte[] { 1, 1 }, File.ReadAllBytes(esm));
            Assert.Empty(Sync(GameCatalog.FalloutNV, deep: true).Restored);
        }

        [Fact]
        public void Fallout76_TurkishTable_FollowsQuickConfiguration()
        {
            string file = Path.Combine(Data, "strings", "seventysix_en.strings"), list = Path.Combine(Game, "Mods", "managed.xml");
            void Qc(bool enabled) => Put(list, Encoding.UTF8.GetBytes("<ManagedMods enabled=\"true\" nwmode=\"false\"><Mod><DiskState><Current isDeployed=\"true\"><InstalledLooseFiles>" +
                "<File path=\".\\strings\\seventysix_en.strings\" /></InstalledLooseFiles></Current><Pending isEnabled=\"" + (enabled ? "true" : "false") + "\" /></DiskState></Mod></ManagedMods>"));
            Qc(true);
            Put(file, Tr);
            Assert.Equal(1, Sync(GameCatalog.Fallout76).Saved);
            File.WriteAllBytes(file, En);
            Assert.Empty(Sync(GameCatalog.Fallout76, running: true).Restored);
            Assert.Single(Sync(GameCatalog.Fallout76).Restored);
            File.Delete(file);
            Assert.Single(Sync(GameCatalog.Fallout76).Restored);
            Assert.Equal(Tr, File.ReadAllBytes(file));

            File.Delete(file); Qc(false); // switched off in Quick Configuration
            Assert.Empty(Sync(GameCatalog.Fallout76).Restored);
            Assert.False(File.Exists(file));
        }
    }
}
