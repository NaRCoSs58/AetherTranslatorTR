using System;
using System.IO;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class WorkspaceTranslationPreferences
    {
        public int EngineSelectionIndex { get; set; }
        public int QualityProfileSelectionIndex { get; set; } = 1;
        public bool AllowAutomaticFallback { get; set; }
        public string CharacterProfile { get; set; } = "Neutral";
        public bool LiteraryBookTranslation { get; set; }
        public bool FalloutNoteTranslation { get; set; } = true;
        public bool SkipSkyrimDragonLanguage { get; set; } = true;
        // Oyun başına kalıcı arayüz seçimleri; null = henüz kaydedilmedi (mevcut değer korunur).
        public bool? EngineSaved { get; set; }
        public int? InstallModeIndex { get; set; }
        public int? LanguageStrategyIndex { get; set; }
        public bool? FontGlyphPatch { get; set; }
        public bool? IncludeMods { get; set; }
        public bool? AlsoTranslateMods { get; set; }
        public bool? AddToManager { get; set; }
        public int? ManagerKindIndex { get; set; }
    }

    public static class WorkspaceTranslationPreferencesStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
        private static readonly object SaveLock = new();

        public static string GetPath(GameType gameType, string installPath, string? appDataRoot = null) =>
            Path.Combine(GameDataIsolation.GetScopeRoot(gameType, installPath, appDataRoot), "settings", "translation-profile.json");

        public static WorkspaceTranslationPreferences Load(GameType gameType, string installPath, string? appDataRoot = null)
        {
            string path = GetPath(gameType, installPath, appDataRoot);
            try
            {
                if (!File.Exists(path)) return new WorkspaceTranslationPreferences();
                var result = JsonSerializer.Deserialize<WorkspaceTranslationPreferences>(File.ReadAllText(path))
                    ?? new WorkspaceTranslationPreferences();
                result.EngineSelectionIndex = Math.Clamp(result.EngineSelectionIndex, 0, 7);
                result.QualityProfileSelectionIndex = Math.Clamp(result.QualityProfileSelectionIndex, 0, 4);
                result.CharacterProfile = result.CharacterProfile is "Neutral" or "Heroic" or "Formal" or "Colloquial"
                    ? result.CharacterProfile : "Neutral";
                return result;
            }
            catch (JsonException) { return new WorkspaceTranslationPreferences(); }
            catch (IOException) { return new WorkspaceTranslationPreferences(); }
        }

        public static void Save(GameType gameType, string installPath, WorkspaceTranslationPreferences preferences, string? appDataRoot = null)
        {
            ArgumentNullException.ThrowIfNull(preferences);
            string path = GetPath(gameType, installPath, appDataRoot);
            string directory = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(directory);
            var safe = new WorkspaceTranslationPreferences
            {
                EngineSelectionIndex = Math.Clamp(preferences.EngineSelectionIndex, 0, 7),
                QualityProfileSelectionIndex = Math.Clamp(preferences.QualityProfileSelectionIndex, 0, 4),
                AllowAutomaticFallback = preferences.AllowAutomaticFallback,
                CharacterProfile = preferences.CharacterProfile is "Neutral" or "Heroic" or "Formal" or "Colloquial"
                    ? preferences.CharacterProfile : "Neutral",
                LiteraryBookTranslation = preferences.LiteraryBookTranslation,
                FalloutNoteTranslation = preferences.FalloutNoteTranslation,
                SkipSkyrimDragonLanguage = preferences.SkipSkyrimDragonLanguage,
                EngineSaved = preferences.EngineSaved,
                InstallModeIndex = preferences.InstallModeIndex is int im ? Math.Clamp(im, 0, 1) : null,
                LanguageStrategyIndex = preferences.LanguageStrategyIndex is int ls ? Math.Clamp(ls, 0, 1) : null,
                FontGlyphPatch = preferences.FontGlyphPatch,
                IncludeMods = preferences.IncludeMods,
                AlsoTranslateMods = preferences.AlsoTranslateMods,
                AddToManager = preferences.AddToManager,
                ManagerKindIndex = preferences.ManagerKindIndex is int mk ? Math.Clamp(mk, 0, 1) : null
            };
            string tempPath = path + ".tmp";
            lock (SaveLock)
            {
                File.WriteAllText(tempPath, JsonSerializer.Serialize(safe, JsonOptions));
                File.Move(tempPath, path, overwrite: true);
            }
        }
    }
}
