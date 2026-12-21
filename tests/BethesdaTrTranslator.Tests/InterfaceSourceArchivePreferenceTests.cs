using System.Collections.Generic;
using System.IO;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class InterfaceSourceArchivePreferenceTests
    {
        [Theory]
        [InlineData(GameType.Fallout4)]
        [InlineData(GameType.SkyrimSE)]
        public void GameInterfaceArchive_WinsOverAlphabeticallyEarlierArchive(GameType type)
        {
            var p = GameCatalog.GetByType(type);
            string data = Path.Combine(Path.GetTempPath(), "x", "Data");
            string official = Path.Combine(data, p.FontArchiveName);
            string early = Path.Combine(data, "AAA Mod - Main" + p.ArchiveExtension);
            Assert.True(PluginScanner.PreferInterfaceArchive(official, early, p));
            Assert.False(PluginScanner.PreferInterfaceArchive(early, official, p));
        }

        [Fact]
        public void ModArchive_IsNeverTrustedInterfaceSource()
        {
            var p = GameCatalog.GetByType(GameType.Fallout4);
            string install = Path.Combine(Path.GetTempPath(), "x");
            string mod = Path.Combine(install, "Data", "AAA Mod - Main.ba2");
            Assert.False(PluginScanner.IsTrustedOfficialArchive(mod, p, install, new HashSet<string>()));
            Assert.True(PluginScanner.IsTrustedOfficialArchive(Path.Combine(install, "Data", p.FontArchiveName), p, install, new HashSet<string>()));
        }
    }
}
