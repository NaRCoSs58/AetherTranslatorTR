using System;
using System.IO;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class OutputFolderPolicyTests
    {
        private static string NewDesktop()
        {
            string d = Path.Combine(Path.GetTempPath(), "aet_desk_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        [Fact]
        public void DefaultIsUnderSingleRootFolder()
        {
            string desk = NewDesktop();
            Assert.Equal(Path.Combine(desk, "AetherTranslatorTR_Ciktilar", "SkyrimSE"), OutputFolderPolicy.GetDefault("SkyrimSE", desk));
        }

        [Fact]
        public void MissingDriveDesktopRootAndLegacyFolderFallBack()
        {
            string desk = NewDesktop();
            string legacy = Directory.CreateDirectory(Path.Combine(desk, "AetherTranslator_SkyrimSE_x_Cikti")).FullName;
            string expected = OutputFolderPolicy.GetDefault("SkyrimSE", desk);
            foreach (var stored in new[] { "Q:\\NoUsb\\Out", desk, legacy, "" })
            {
                Assert.Equal(expected, OutputFolderPolicy.Resolve(stored, "SkyrimSE", out bool replaced, desk));
                Assert.True(replaced);
            }
            Assert.True(Directory.Exists(legacy)); // kullanıcı dosyasına dokunulmaz
        }

        [Fact]
        public void ExistingCustomFolderIsKept()
        {
            string desk = NewDesktop();
            string custom = Directory.CreateDirectory(Path.Combine(desk, "Benim", "Cikti")).FullName;
            Assert.Equal(custom, OutputFolderPolicy.Resolve(custom, "Fallout4", out bool replaced, desk));
            Assert.False(replaced);
        }

        [Fact]
        public void PerGameUiPreferencesRoundTrip()
        {
            string root = NewDesktop();
            string install = Path.Combine(root, "game");
            WorkspaceTranslationPreferencesStore.Save(GameType.Fallout4, install, new WorkspaceTranslationPreferences
            {
                EngineSaved = true, EngineSelectionIndex = 3, InstallModeIndex = 0, LanguageStrategyIndex = 1,
                FontGlyphPatch = false, IncludeMods = false, AlsoTranslateMods = false, AddToManager = true, ManagerKindIndex = 0
            }, root);
            var p = WorkspaceTranslationPreferencesStore.Load(GameType.Fallout4, install, root);
            Assert.True(p.EngineSaved);
            Assert.Equal(3, p.EngineSelectionIndex);
            Assert.Equal(0, p.InstallModeIndex);
            Assert.Equal(1, p.LanguageStrategyIndex);
            Assert.False(p.FontGlyphPatch);
            Assert.False(p.IncludeMods);
            Assert.False(p.AlsoTranslateMods);
            Assert.True(p.AddToManager);
            Assert.Equal(0, p.ManagerKindIndex);
        }
    }
}
