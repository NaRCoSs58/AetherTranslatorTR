using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class DeployRestoreSafetyTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "DeployRestore_" + Guid.NewGuid().ToString("N"));
        private readonly DateTime _date = new(2011, 5, 1, 12, 0, 0, DateTimeKind.Utc);

        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private (string game, string data, string output, string app) Setup()
        {
            string game = Path.Combine(_root, "Game"), data = Path.Combine(game, "Data");
            string output = Path.Combine(_root, "Out"), app = Path.Combine(_root, "App");
            Directory.CreateDirectory(data); Directory.CreateDirectory(output); Directory.CreateDirectory(app);
            return (game, data, output, app);
        }

        [Fact]
        public void Restore_SkipsPluginUpdatedAfterInstall()
        {
            var (game, data, output, app) = Setup();
            string esp = Path.Combine(data, "CombinedArmsNV.esp");
            File.WriteAllBytes(esp, new byte[] { 1, 1, 1 });
            File.SetLastWriteTimeUtc(esp, _date);
            File.WriteAllBytes(Path.Combine(output, "CombinedArmsNV.esp"), new byte[] { 2, 2, 2 });
            var r = PluginGameInstaller.Install(output, game, app);
            Assert.True(r.Success, r.Error);

            File.WriteAllBytes(esp, new byte[] { 9, 9, 9, 9 }); // Vortex update
            var logs = new List<string>();
            var (n, err) = PluginGameInstaller.Restore(r.BackupDirectory, logs.Add);
            Assert.Equal("", err);
            Assert.Equal(0, n);
            Assert.Equal(new byte[] { 9, 9, 9, 9 }, File.ReadAllBytes(esp));
            Assert.Contains(logs, l => l.Contains("mod güncellenmiş"));
        }

        [Fact]
        public void Restore_RestoresUnchangedInstalledPlugin_WithDate()
        {
            var (game, data, output, app) = Setup();
            string esp = Path.Combine(data, "A.esp");
            File.WriteAllBytes(esp, new byte[] { 1, 1, 1 });
            File.SetLastWriteTimeUtc(esp, _date);
            File.WriteAllBytes(Path.Combine(output, "A.esp"), new byte[] { 2, 2, 2 });
            var r = PluginGameInstaller.Install(output, game, app);
            var (n, _) = PluginGameInstaller.Restore(r.BackupDirectory);
            Assert.Equal(1, n);
            Assert.Equal(new byte[] { 1, 1, 1 }, File.ReadAllBytes(esp));
            Assert.Equal(_date, File.GetLastWriteTimeUtc(esp));
        }

        [Fact]
        public void RestoreEnglish_FallsBackToLaterBackup_AndSkipsTurkishOrUpdated()
        {
            var (game, data, output, app) = Setup();
            string root = Path.Combine(app, "ModBackups");
            string turkish = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 2 }));
            string english = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[] { 1 }));
            void Backup(string name, string file, byte[]? content, string origSha)
            {
                string dir = Path.Combine(root, name);
                Directory.CreateDirectory(Path.Combine(dir, "Data"));
                if (content != null) File.WriteAllBytes(Path.Combine(dir, "Data", file), content);
                File.WriteAllText(Path.Combine(dir, "manifest.json"),
                    "{\"GameDataPath\":" + System.Text.Json.JsonSerializer.Serialize(data) + ",\"Files\":[{\"Path\":\"" + file +
                    "\",\"Existed\":true,\"OriginalLength\":1,\"OriginalWriteUtc\":\"2011-05-01T12:00:00Z\",\"OriginalSha256\":\"" + origSha +
                    "\",\"InstalledSha256\":\"" + turkish + "\"}]}");
            }
            // Oldest backup lacks B.esp copy; oldest C.esp copy is Turkish (equals an installed hash).
            Backup("20200101_000000_plugin_oyun", "B.esp", null, english);
            Backup("20200102_000000_plugin_oyun", "B.esp", new byte[] { 1 }, english);
            Backup("20200103_000000_plugin_oyun", "C.esp", new byte[] { 2 }, turkish);
            Backup("20200104_000000_plugin_oyun", "D.esp", new byte[] { 1 }, english);

            File.WriteAllBytes(Path.Combine(data, "B.esp"), new byte[] { 2 }); // our Turkish
            File.WriteAllBytes(Path.Combine(data, "C.esp"), new byte[] { 2 });
            File.WriteAllBytes(Path.Combine(data, "D.esp"), new byte[] { 7, 7 }); // user updated

            var logs = new List<string>();
            var (n, dir) = PluginGameInstaller.RestoreEnglishOriginals(game, app, logs.Add);
            Assert.True(n == 1, string.Join("|", logs) + "#" + dir);
            Assert.EndsWith("20200101_000000_plugin_oyun", dir);
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(Path.Combine(data, "B.esp")));
            Assert.Equal(_date, File.GetLastWriteTimeUtc(Path.Combine(data, "B.esp")));
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(data, "C.esp")));
            Assert.Equal(new byte[] { 7, 7 }, File.ReadAllBytes(Path.Combine(data, "D.esp")));
            Assert.Contains(logs, l => l.StartsWith("D.esp"));
        }

        [Fact]
        public void ModInPlaceWriter_PreservesLastWriteTime_OnWriteAndRestore()
        {
            Directory.CreateDirectory(_root);
            string target = Path.Combine(_root, "mod.txt"), output = Path.Combine(_root, "out.txt");
            File.WriteAllText(target, "english");
            File.SetLastWriteTimeUtc(target, _date);
            File.WriteAllText(output, "turkce");
            var r = ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = target } }, Path.Combine(_root, "bk"), null);
            Assert.Equal(1, r.Replaced);
            Assert.Equal("turkce", File.ReadAllText(target));
            Assert.Equal(_date, File.GetLastWriteTimeUtc(target));
            var rr = ModInPlaceWriter.Restore(r.BackupDirectory);
            Assert.Equal(1, rr.Replaced);
            Assert.Equal("english", File.ReadAllText(target));
            Assert.Equal(_date, File.GetLastWriteTimeUtc(target));
        }

        [Fact]
        public void ActivationChecker_ReportsInactiveTranslatedPlugins()
        {
            string game = Path.Combine(_root, "Game"), data = Path.Combine(game, "Data"), local = Path.Combine(_root, "Local");
            Directory.CreateDirectory(data); Directory.CreateDirectory(Path.Combine(local, "FalloutNV"));
            foreach (var f in new[] { "FalloutNV.esm", "DeadMoney.esm", "Mod.esp", "Off.esp" }) File.WriteAllBytes(Path.Combine(data, f), new byte[1]);
            File.WriteAllLines(Path.Combine(local, "FalloutNV", "plugins.txt"), new[] { "# comment", "DeadMoney.esm", "*Mod.esp" });
            var inactive = PluginActivationChecker.FindInactiveTranslatedPlugins(GameType.FalloutNV, game,
                new[] { "FalloutNV.esm", "DeadMoney.esm", "Mod.esp", "Off.esp", "Missing.esp" }, local);
            Assert.Equal(new[] { "Off.esp" }, inactive.ToArray());
            Assert.Empty(PluginActivationChecker.FindInactiveTranslatedPlugins(GameType.SkyrimSE, game, new[] { "Off.esp" }, local));
        }
    }
}
