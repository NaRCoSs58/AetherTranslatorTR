using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Tests;

public sealed class WorkspacePreferencesTests
{
    [Fact]
    public void TranslationProfiles_AreIsolatedByGameAndInstall()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherWorkspacePrefs", Guid.NewGuid().ToString("N"));
        try
        {
            WorkspaceTranslationPreferencesStore.Save(GameType.SkyrimSE, @"C:\Games\Skyrim", new()
            {
                EngineSelectionIndex = 5, QualityProfileSelectionIndex = 3, AllowAutomaticFallback = true, CharacterProfile = "Formal", LiteraryBookTranslation = true, SkipSkyrimDragonLanguage = false
            }, root);
            var skyrim = WorkspaceTranslationPreferencesStore.Load(GameType.SkyrimSE, @"C:\Games\Skyrim", root);
            var fallout = WorkspaceTranslationPreferencesStore.Load(GameType.Fallout4, @"C:\Games\Skyrim", root);
            var secondInstall = WorkspaceTranslationPreferencesStore.Load(GameType.SkyrimSE, @"D:\Games\Skyrim", root);

            Assert.Equal(5, skyrim.EngineSelectionIndex);
            Assert.Equal("Formal", skyrim.CharacterProfile);
            Assert.True(skyrim.LiteraryBookTranslation);
            Assert.False(skyrim.SkipSkyrimDragonLanguage);
            Assert.Equal(0, fallout.EngineSelectionIndex);
            Assert.Equal(0, secondInstall.EngineSelectionIndex);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void TranslationProfile_ClampsUnknownValues()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherWorkspacePrefs", Guid.NewGuid().ToString("N"));
        try
        {
            WorkspaceTranslationPreferencesStore.Save(GameType.Fallout3, @"C:\Games\Fallout3", new()
            {
                EngineSelectionIndex = 99, QualityProfileSelectionIndex = -5, CharacterProfile = "unknown"
            }, root);
            var loaded = WorkspaceTranslationPreferencesStore.Load(GameType.Fallout3, @"C:\Games\Fallout3", root);
            Assert.Equal(7, loaded.EngineSelectionIndex);
            Assert.Equal(0, loaded.QualityProfileSelectionIndex);
            Assert.Equal("Neutral", loaded.CharacterProfile);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }
}
