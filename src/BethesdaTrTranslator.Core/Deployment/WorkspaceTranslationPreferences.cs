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
    }

    public static class WorkspaceTranslationPreferencesStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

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
                SkipSkyrimDragonLanguage = preferences.SkipSkyrimDragonLanguage
            };
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(safe, JsonOptions));
            File.Move(tempPath, path, overwrite: true);
        }
    }
}
