using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BethesdaTrTranslator.Core.Deployment;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModOutputUninstallerTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_mu_" + Guid.NewGuid().ToString("N"));
        public ModOutputUninstallerTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private static int RunScript(string scriptDir, string? target = null)
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-ExecutionPolicy"); psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File"); psi.ArgumentList.Add(Path.Combine(scriptDir, ModOutputUninstaller.ScriptName));
            psi.ArgumentList.Add(target ?? string.Empty);
            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
            p.WaitForExit(60000);
            return p.ExitCode;
        }

        private string Build(out string foreign)
        {
            string mod = Path.Combine(_root, "out");
            var files = new Dictionary<string, byte[]>
            {
                ["Strings\\a_turkish.STRINGS"] = new byte[] { 1, 2, 3 },
                ["Test.esp"] = new byte[] { 9, 9 }
            };
            foreach (var kv in files)
            {
                string full = Path.Combine(mod, kv.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllBytes(full, kv.Value);
            }
            foreign = Path.Combine(mod, "kullanici_notu.txt");
            File.WriteAllText(foreign, "benim");
            ModOutputUninstaller.Write(mod, files);
            return mod;
        }

        [Fact]
        public void RemovesOnlyOwnUnchangedFilesAndKeepsForeignFiles()
        {
            string mod = Build(out string foreign);
            Assert.Equal(0, RunScript(mod));
            Assert.False(File.Exists(Path.Combine(mod, "Test.esp")));
            Assert.False(Directory.Exists(Path.Combine(mod, "Strings")));
            Assert.True(File.Exists(foreign));
        }

        [Fact]
        public void KeepsModifiedFilesAndLeavesRemoverInPlace()
        {
            string mod = Build(out _);
            File.WriteAllBytes(Path.Combine(mod, "Test.esp"), new byte[] { 7 });
            Assert.Equal(2, RunScript(mod));
            Assert.True(File.Exists(Path.Combine(mod, "Test.esp")));
            Assert.False(File.Exists(Path.Combine(mod, "Strings", "a_turkish.STRINGS")));
            Assert.True(File.Exists(Path.Combine(mod, ModOutputUninstaller.ManifestName)));
        }

        [Fact]
        public void RefusesGameFolder()
        {
            string mod = Build(out _);
            string game = Path.Combine(_root, "game");
            Directory.CreateDirectory(game);
            File.WriteAllBytes(Path.Combine(game, "SkyrimSE.exe"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(game, "Test.esp"), new byte[] { 9, 9 });
            Assert.Equal(1, RunScript(mod, game));
            Assert.True(File.Exists(Path.Combine(game, "Test.esp")));
        }

        [Fact]
        public void HandlesDataPrefixedInstallFolderViaTarget()
        {
            string mod = Build(out _);
            string inst = Path.Combine(_root, "mods", "TrMod");
            Directory.CreateDirectory(Path.Combine(inst, "Data"));
            File.WriteAllBytes(Path.Combine(inst, "Data", "Test.esp"), new byte[] { 9, 9 });
            Assert.Equal(0, RunScript(mod, inst));
            Assert.False(File.Exists(Path.Combine(inst, "Data", "Test.esp")));
            Assert.True(File.Exists(Path.Combine(mod, "Test.esp")));
        }

        [Fact]
        public void BatRemovesOwnFilesThenDeletesItselfAndHelpers()
        {
            string mod = Build(out string foreign);
            var psi = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
            psi.ArgumentList.Add("/c"); psi.ArgumentList.Add(Path.Combine(mod, ModOutputUninstaller.BatName));
            using var p = Process.Start(psi)!;
            p.StandardInput.Close(); p.StandardOutput.ReadToEnd(); p.WaitForExit(60000);
            Assert.False(File.Exists(Path.Combine(mod, "Test.esp")));
            Assert.False(File.Exists(Path.Combine(mod, ModOutputUninstaller.BatName)));
            Assert.False(File.Exists(Path.Combine(mod, ModOutputUninstaller.ScriptName)));
            Assert.False(File.Exists(Path.Combine(mod, ModOutputUninstaller.ManifestName)));
            Assert.True(File.Exists(foreign));
        }
    }
}