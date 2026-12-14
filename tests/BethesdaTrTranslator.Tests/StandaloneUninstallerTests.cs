using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>The generated Aether_Yama_Kaldir.bat must work without the app.</summary>
    public sealed class StandaloneUninstallerTests : IDisposable
    {
        private readonly string _game = Path.Combine(Path.GetTempPath(), "aether_uninst_" + Guid.NewGuid().ToString("N"));

        public StandaloneUninstallerTests() => Directory.CreateDirectory(Path.Combine(_game, "Data", "Interface"));
        public void Dispose() { try { Directory.Delete(_game, true); } catch { } }

        private (int Exit, string Output) RunScript()
        {
            var psi = new ProcessStartInfo("powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -File \"{Path.Combine(_game, PatchInstaller.UninstallScriptName)}\"")
            { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            using var p = Process.Start(psi)!;
            string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, o);
        }

        private string Rel(string r) => Path.Combine(_game, "Data", r);

        private BackupManifest Install(Dictionary<string, byte[]> files)
        {
            var m = BackupManager.CreateBackup(_game, "Test", files.Keys, GameType.SkyrimSE, "1.0", null);
            foreach (var kv in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Rel(kv.Key))!);
                File.WriteAllBytes(Rel(kv.Key), kv.Value);
            }
            BackupManager.RecordInstalledFileHashes(m, files);
            PatchInstaller.WriteUninstallBat(_game, m, files.Keys, null!);
            return m;
        }

        [Fact]
        public void Script_RestoresOriginals_DeletesNewFiles_AndIsIdempotent()
        {
            if (!OperatingSystem.IsWindows()) return;
            File.WriteAllText(Rel(@"Interface\fontconfig.txt"), "ORIGINAL");
            Install(new Dictionary<string, byte[]>
            {
                [@"Interface\fontconfig.txt"] = Encoding.UTF8.GetBytes("TURKCE"),
                [@"Interface\yeni_dosya.txt"] = Encoding.UTF8.GetBytes("YENI"),
            });
            Assert.True(File.Exists(Path.Combine(_game, "Aether_Yama_Kaldir.bat")));

            var (exit, output) = RunScript();
            Assert.True(exit == 0, output);
            Assert.Equal("ORIGINAL", File.ReadAllText(Rel(@"Interface\fontconfig.txt")));
            Assert.False(File.Exists(Rel(@"Interface\yeni_dosya.txt")));

            // Running a second time must be a harmless no-op, not an error.
            var (exit2, output2) = RunScript();
            Assert.True(exit2 == 0, output2);
            Assert.Equal("ORIGINAL", File.ReadAllText(Rel(@"Interface\fontconfig.txt")));
        }

        [Fact]
        public void Script_RefusesToTouchFilesTheUserChangedAfterInstall()
        {
            if (!OperatingSystem.IsWindows()) return;
            File.WriteAllText(Rel(@"Interface\fontconfig.txt"), "ORIGINAL");
            Install(new Dictionary<string, byte[]> { [@"Interface\fontconfig.txt"] = Encoding.UTF8.GetBytes("TURKCE") });
            File.WriteAllText(Rel(@"Interface\fontconfig.txt"), "USER-EDIT");

            var (exit, _) = RunScript();
            Assert.NotEqual(0, exit);
            Assert.Equal("USER-EDIT", File.ReadAllText(Rel(@"Interface\fontconfig.txt")));
        }

        [Fact]
        public void AppUninstall_AlsoRemovesBothUninstallerFiles()
        {
            File.WriteAllText(Rel(@"Interface\fontconfig.txt"), "ORIGINAL");
            Install(new Dictionary<string, byte[]> { [@"Interface\fontconfig.txt"] = Encoding.UTF8.GetBytes("TURKCE") });

            var report = BackupManager.UninstallTurkishPatchDetailed(_game);
            Assert.Null(report.Error);
            Assert.Equal("ORIGINAL", File.ReadAllText(Rel(@"Interface\fontconfig.txt")));
            Assert.False(File.Exists(Path.Combine(_game, "Aether_Yama_Kaldir.bat")));
            Assert.False(File.Exists(Path.Combine(_game, PatchInstaller.UninstallScriptName)));
        }
    }
}
