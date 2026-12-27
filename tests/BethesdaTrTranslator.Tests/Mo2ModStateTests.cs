using System;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class Mo2ModStateTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aether_mo2_" + Guid.NewGuid().ToString("N"));
        private readonly string _list, _plugins;

        public Mo2ModStateTests()
        {
            string profile = Path.Combine(_dir, "profiles", "Default");
            Directory.CreateDirectory(profile);
            _list = Path.Combine(profile, "modlist.txt");
            _plugins = Path.Combine(profile, "plugins.txt");
            foreach (var (mod, file) in new[] { ("A", "a.esp"), ("B", "b.esp"), ("B Türkçe", "b.esp"), ("C", "c.esm") })
            {
                Directory.CreateDirectory(Path.Combine(_dir, "mods", mod));
                File.WriteAllText(Path.Combine(_dir, "mods", mod, file), mod);
            }
            File.WriteAllLines(_list, new[] { "# MO2", "+A", "+B Türkçe", "+B", "-C", "*DLC: Dawnguard" });
            File.WriteAllLines(_plugins, new[] { "# MO2", "*a.esp", "*b.esp" });
        }

        public void Dispose() => Directory.Delete(_dir, true);

        private ManagedMod Mod(string name) => new() { Manager = "MO2", Name = name, Directory = Path.Combine(_dir, "mods", name), ModListPath = _list };

        [Fact]
        public void EnableAndDisable_ChangeModListAndPlugins()
        {
            Assert.True(Mo2ModState.SetEnabled(Mod("C"), true, GameType.SkyrimSE));
            Assert.True(Mo2ModState.SetEnabled(Mod("A"), false, GameType.SkyrimSE));
            Assert.Equal(new[] { "# MO2", "-A", "+B Türkçe", "+B", "+C", "*DLC: Dawnguard" }, File.ReadAllLines(_list));
            Assert.Equal(new[] { "# MO2", "*b.esp", "*c.esm" }, File.ReadAllLines(_plugins));
        }

        [Fact]
        public void Disable_KeepsPlugin_WhenTurkishCopyStillProvidesIt()
        {
            Assert.True(Mo2ModState.SetEnabled(Mod("B"), false, GameType.SkyrimSE));
            Assert.Contains("*b.esp", File.ReadAllLines(_plugins));
        }

        [Fact]
        public void OldGames_ListPluginsWithoutStars()
        {
            Assert.True(Mo2ModState.SetEnabled(Mod("C"), true, GameType.FalloutNV));
            Assert.Contains("c.esm", File.ReadAllLines(_plugins));
        }

        [Fact]
        public void Remove_ThenRestore_PutsModBackInItsPlace()
        {
            string[] list = File.ReadAllLines(_list);
            var gone = Mo2ModState.Remove(Mod("A"), GameType.SkyrimSE);
            Assert.False(Directory.Exists(Path.Combine(_dir, "mods", "A")));
            Assert.True(File.Exists(Path.Combine(gone.Kept, "a.esp")));
            Assert.DoesNotContain("+A", File.ReadAllLines(_list));
            Assert.DoesNotContain("*a.esp", File.ReadAllLines(_plugins));

            Assert.True(Mo2ModState.Restore(gone, true, GameType.SkyrimSE));
            Assert.Equal(list, File.ReadAllLines(_list));
            Assert.Contains("*a.esp", File.ReadAllLines(_plugins));
            Assert.False(Mo2ModState.Restore(gone, true, GameType.SkyrimSE));
        }

        [Fact]
        public void Store_RemembersRemovedAndDeliberatelyDisabledMods()
        {
            string old = RemovedModStore.FilePath;
            RemovedModStore.FilePath = Path.Combine(_dir, "durum.json");
            try
            {
                var gone = new RemovedMod { Game = "Skyrim", Name = "Işık", Directory = Path.Combine(_dir, "mods", "Işık") };
                RemovedModStore.Add(gone);
                RemovedModStore.Add(gone);
                Assert.Equal("Işık", Assert.Single(RemovedModStore.For("Skyrim")).Name);
                Assert.Empty(RemovedModStore.For("Fallout 4"));
                RemovedModStore.Forget(gone);
                Assert.Empty(RemovedModStore.For("Skyrim"));
                RemovedModStore.SetOffByUser(Mod("A"), true);
                Assert.True(RemovedModStore.IsOffByUser(Mod("A")));
                RemovedModStore.SetOffByUser(Mod("A"), false);
                Assert.False(RemovedModStore.IsOffByUser(Mod("A")));
            }
            finally { RemovedModStore.FilePath = old; }
        }
    }
}
