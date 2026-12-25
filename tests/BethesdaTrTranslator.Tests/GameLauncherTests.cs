using System;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class GameLauncherTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_baslat_" + Guid.NewGuid().ToString("N"));
        private string Local => Path.Combine(_root, "yerel");
        public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        private string Install(string name, params string[] files)
        {
            string dir = Path.Combine(_root, "steamapps", "common", name);
            Directory.CreateDirectory(dir);
            foreach (string f in files) Put(Path.Combine(dir, f), "x");
            return dir;
        }
        private static string Put(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
            return path;
        }
        private LaunchChoice[] Choices(GameType game, string install, string? mo2 = null) => GameLauncher.Choices(GameCatalog.GetByType(game), install, null, Local, mo2).ToArray();

        [Fact]
        public void CleanGameStartsNormally()
        {
            var c = Assert.Single(Choices(GameType.SkyrimSE, Install("Skyrim", "SkyrimSE.exe")));
            Assert.Equal((LaunchKind.Normal, "steam://rungameid/489830"), (c.Kind, c.File));
        }

        [Fact]
        public void ScriptModsNeverStartTheOriginalGame()
        {
            string install = Install("Skyrim", "SkyrimSE.exe", @"Data\SKSE\Plugins\a.dll");
            var c = Assert.Single(Choices(GameType.SkyrimSE, install));
            Assert.NotNull(c.Problem);
            Assert.Empty(c.File);
            string loader = Put(Path.Combine(install, "skse64_loader.exe"), "x");
            c = Assert.Single(Choices(GameType.SkyrimSE, install));
            Assert.Equal((loader, install, null), (c.File, c.Folder, c.Problem));
        }

        [Fact]
        public void VortexModsStartThroughTheScriptLoader()
        {
            string install = Install("Skyrim", "SkyrimSE.exe", "skse64_loader.exe", @"Data\SKSE\Plugins\a.dll");
            Put(Path.Combine(install, "Data", "vortex.deployment.json"), "{\"stagingPath\":\"C:\\\\yok\",\"files\":[{\"relPath\":\"a.esp\",\"source\":\"Mod\"}]}");
            var c = Choices(GameType.SkyrimSE, install);
            Assert.Equal(new[] { LaunchKind.Vortex, LaunchKind.ScriptExtender }, c.Select(x => x.Kind));
            Assert.EndsWith("skse64_loader.exe", c[0].File);
        }

        [Fact]
        public void ModOrganizerUsesItsOwnShortcut()
        {
            string install = Install("Skyrim", "SkyrimSE.exe", "skse64_loader.exe"), exe = Put(Path.Combine(_root, "MO2", "ModOrganizer.exe"), "x"), dir = Path.Combine(Local, "ModOrganizer", "Benim Skyrim");
            Put(Path.Combine(dir, "mods", "A", "SKSE", "Plugins", "a.dll"), "x");
            string ini = "[General]\ngameName=Skyrim Special Edition\ngamePath=@ByteArray(" + install.Replace(@"\", @"\\") + ")\n[customExecutables]\nsize=2\n1\\binary=" + install.Replace('\\', '/') + "/SkyrimSE.exe\n1\\title=Oyun\n";
            Put(Path.Combine(dir, "ModOrganizer.ini"), ini);
            var c = Choices(GameType.SkyrimSE, install, exe);
            Assert.Equal(LaunchKind.ModOrganizer, c[0].Kind);
            Assert.NotNull(c[0].Problem); // listede yükleyici yok: oyunun kendisi açılmaz
            Assert.DoesNotContain(c, x => x.Kind == LaunchKind.Normal);
            Put(Path.Combine(dir, "ModOrganizer.ini"), ini + "2\\binary=" + install.Replace('\\', '/') + "/skse64_loader.exe\n2\\title=SKSE\n");
            c = Choices(GameType.SkyrimSE, install, exe);
            Assert.Equal((exe, "\"moshortcut://Benim Skyrim:SKSE\"", null), (c[0].File, c[0].Arguments, c[0].Problem));
        }

        [Fact]
        public void PatchedNewVegasLoadsNvseItself()
        {
            string install = Install("Fallout New Vegas", "nvse_loader.exe", "nvse_1_4.dll", "FalloutNV.exe");
            Assert.EndsWith("nvse_loader.exe", Choices(GameType.FalloutNV, install)[0].File);
            File.WriteAllText(Path.Combine(install, "FalloutNV.exe"), "MZ nvse_steam_loader.dll");
            Assert.EndsWith("FalloutNV.exe", Choices(GameType.FalloutNV, install)[0].File);
        }

        [Fact]
        public void OnlineGamePrefersVortexThenQuickConfiguration()
        {
            string install = Install("Fallout76", "Fallout76.exe");
            Put(Path.Combine(Local, "Fallout 76 Quick Configuration", "profiles.xml"), $"<G><P><InstallationPath>{install}</InstallationPath><LauncherURL>steam://run/1151340</LauncherURL><LaunchOption>OpenURL</LaunchOption></P></G>");
            var c = Choices(GameType.Fallout76, install);
            Assert.Equal((LaunchKind.QuickConfiguration, "steam://run/1151340"), (c[0].Kind, c[0].File));
            Put(Path.Combine(install, "Data", "vortex.deployment.json"), "{\"stagingPath\":\"C:\\\\yok\",\"files\":[{\"relPath\":\"a.ba2\",\"source\":\"Mod\"}]}");
            Assert.Equal(new[] { LaunchKind.Vortex, LaunchKind.QuickConfiguration, LaunchKind.Normal }, Choices(GameType.Fallout76, install).Select(x => x.Kind));
        }
    }
}