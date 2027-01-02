using System;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModManagerLocatorTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_mm_" + Guid.NewGuid().ToString("N"));

        public ModManagerLocatorTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private static GameProfile Skyrim() => new() { GameType = GameType.SkyrimSE, DisplayName = "Skyrim Special Edition" };

        private string MakeMod(string baseDir, string name)
        {
            string dir = Path.Combine(baseDir, name);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".esp"), new byte[] { 1 });
            return dir;
        }

        [Fact]
        public void PortableMo2InstanceListsOnlyEnabledModsOfActiveProfile()
        {
            string inst = Path.Combine(_root, "MO2");
            string mods = Path.Combine(inst, "mods");
            MakeMod(mods, "On Mod"); MakeMod(mods, "Off Mod");
            Directory.CreateDirectory(Path.Combine(inst, "profiles", "Main"));
            File.WriteAllText(Path.Combine(inst, "profiles", "Main", "modlist.txt"), "# header\n+On Mod\n-Off Mod\n");
            File.WriteAllText(Path.Combine(inst, "ModOrganizer.ini"),
                "[General]\ngameName=Skyrim Special Edition\nselected_profile=@ByteArray(Main)\n[Settings]\nmod_directory=%BASE_DIR%/mods\n");

            var found = ModManagerLocator.Discover(Skyrim(), Path.Combine(_root, "game"), new[] { inst });

            var mod = Assert.Single(found);
            Assert.Equal("MO2", mod.Manager);
            Assert.Equal("On Mod", mod.Name);
        }

        [Fact]
        public void Mo2InstanceOfAnotherGameIsNotCounted()
        {
            string game = Path.Combine(_root, "game");
            string other = Path.Combine(_root, "Oblivion");
            string own = Path.Combine(_root, "Skyrim");
            Directory.CreateDirectory(other);
            Directory.CreateDirectory(own);
            File.WriteAllText(Path.Combine(other, "ModOrganizer.ini"), "[General]\ngameName=Oblivion\ngamePath=@ByteArray(C:\\\\Games\\\\Oblivion)\n");
            File.WriteAllText(Path.Combine(own, "ModOrganizer.ini"), "[General]\ngameName=Skyrim Special Edition\ngamePath=@ByteArray(" + game.Replace("\\", "\\\\") + ")\n");

            var found = ModManagerLocator.Mo2Instances(Skyrim(), game, new[] { other, own }, Path.Combine(_root, "empty"));

            Assert.Equal(own, Assert.Single(found).Dir);
        }

        [Fact]
        public void OnlyMo2IsTrueUntilVortexDeploysModsToTheGame()
        {
            string game = Path.Combine(_root, "Oblivion"), local = Path.Combine(_root, "local");
            string data = Path.Combine(game, "Data"), instance = Path.Combine(local, "ModOrganizer", "Oblivion");
            Directory.CreateDirectory(data);
            var profile = GameCatalog.GetByType(GameType.OblivionClassic);
            Assert.False(ModManagerLocator.OnlyMo2(profile, game, null, local));

            Directory.CreateDirectory(instance);
            File.WriteAllText(Path.Combine(instance, "ModOrganizer.ini"), "[General]\ngameName=Oblivion\ngamePath=@ByteArray(" + game.Replace("\\", "\\\\") + ")\n");
            Assert.True(ModManagerLocator.OnlyMo2(profile, game, null, local));

            File.WriteAllText(Path.Combine(data, "vortex.deployment.json"), "{\"stagingPath\":\"" + _root.Replace("\\", "\\\\") + "\",\"files\":[{\"relPath\":\"a.esp\",\"source\":\"Deployed\"}]}");
            Assert.False(ModManagerLocator.OnlyMo2(profile, game, null, local));
        }

        [Fact]
        public void LibraryShowsOnlyModsVortexStillHasWithTheirCurrentState()
        {
            string game = Path.Combine(_root, "game"), data = Path.Combine(game, "Data"), staging = Path.Combine(_root, "staging"), old = Path.Combine(_root, "eski");
            Directory.CreateDirectory(data);
            foreach (string n in new[] { "Acik", "Kapatildi", "Silindi" }) MakeMod(staging, n);
            MakeMod(old, "EskiKlasorde");
            string Json(params string[] on) => "{\"stagingPath\":\"" + staging.Replace("\\", "\\\\") + "\",\"files\":[" + string.Join(",", on.Select(n => "{\"relPath\":\"" + n + ".esp\",\"source\":\"" + n + "\"}")) + "]}";
            File.WriteAllText(Path.Combine(data, "vortex.deployment.json"), Json("Acik", "Kapatildi"));
            var vortex = new System.Collections.Generic.Dictionary<string, VortexModInfo>(StringComparer.OrdinalIgnoreCase)
                { ["Acik"] = new VortexModInfo { Enabled = true }, ["Kapatildi"] = new VortexModInfo { Enabled = false } };

            var found = ModManagerLocator.Installed(Skyrim(), game, null, vortex).Where(m => m.Directory.StartsWith(_root)).OrderBy(m => m.Name).Select(m => (m.Name, m.Enabled));

            Assert.Equal(new[] { ("Acik", true), ("Kapatildi", false) }, found);
        }

        [Fact]
        public void VortexDeploymentManifestDecidesWhichModsAreActive()
        {
            string game = Path.Combine(_root, "game");
            string data = Path.Combine(game, "Data");
            Directory.CreateDirectory(data);
            string staging = Path.Combine(_root, "staging");
            MakeMod(staging, "Deployed"); MakeMod(staging, "NotDeployed");
            string json = "{\"stagingPath\":\"" + staging.Replace("\\", "\\\\") + "\",\"files\":[{\"relPath\":\"a.esp\",\"source\":\"Deployed\"}]}";
            File.WriteAllText(Path.Combine(data, "vortex.deployment.json"), json);

            var found = ModManagerLocator.Discover(Skyrim(), game);

            var mod = Assert.Single(found.Where(m => m.Manager == "Vortex"));
            Assert.Equal("Deployed", mod.Name);
        }

        [Fact]
        public void ScannerTagsModPluginsWithTheirSourceAndLeavesGameDataUntagged()
        {
            string game = Path.Combine(_root, "game");
            Directory.CreateDirectory(Path.Combine(game, "Data"));
            string inst = Path.Combine(_root, "MO2");
            string mods = Path.Combine(inst, "mods");
            string modDir = MakeMod(mods, "CoolMod");
            File.WriteAllText(Path.Combine(inst, "ModOrganizer.ini"), "[General]\ngameName=Skyrim Special Edition\n");

            var plugins = PluginScanner.ScanPlugins(Skyrim(), game, new[] { inst });

            var p = Assert.Single(plugins, x => x.FileName == "CoolMod.esp");
            Assert.Equal("MO2: CoolMod", p.SourceLabel);
            Assert.Equal(modDir, p.SourceDirectory);
        }
    }
}
