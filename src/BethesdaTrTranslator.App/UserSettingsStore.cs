using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BethesdaTrTranslator.App
{
    internal sealed class UserSettings
    {
        public string DeepLApiKey { get; init; } = string.Empty;
        public string GoogleCloudApiKey { get; init; } = string.Empty;
        public string AzureTranslatorApiKey { get; init; } = string.Empty;
        public string AzureTranslatorRegion { get; init; } = string.Empty;
        public int QualityProfileSelectionIndex { get; init; } = 1;
        public bool AllowAutomaticFallback { get; init; }
        public int EngineSelectionIndex { get; init; }
        public string AccentColorHex { get; init; } = string.Empty;
        public string BackgroundColorHex { get; init; } = string.Empty;
        public string TextColorHex { get; init; } = string.Empty;
        public string UiFontFamily { get; init; } = "Theme";
        public double UiFontScale { get; init; } = 1.0;
        public string ApplicationLanguageCode { get; init; } = "auto";
        public string TargetLanguageCode { get; init; } = "auto";
        public bool MusicEnabled { get; init; } = true;
        public double MusicVolume { get; init; } = 0.35;
        public string MusicFolderPath { get; init; } = string.Empty;
        public bool MusicUseLocalFiles { get; init; }
        public bool MusicShuffleEnabled { get; init; }
        public bool MinimizeToTray { get; init; }
        public bool NormalWindow { get; init; }
        public bool AutoTranslateMods { get; init; }
        public bool AutoEnablePlugins { get; init; } = true;
        public int SeasonTheme { get; init; } = 1;
        public bool BlurAdultImages { get; init; } = true;
    }

    internal sealed class UserSettingsStore
    {
        private sealed class StoredSettings
        {
            public string ProtectedDeepLApiKey { get; set; } = string.Empty;
            public string ProtectedGoogleCloudApiKey { get; set; } = string.Empty;
            public string ProtectedAzureTranslatorApiKey { get; set; } = string.Empty;
            public string AzureTranslatorRegion { get; set; } = string.Empty;
            public int QualityProfileSelectionIndex { get; set; } = 1;
            public bool AllowAutomaticFallback { get; set; }
            public int EngineSelectionIndex { get; set; }
            public string AccentColorHex { get; set; } = string.Empty;
            public string BackgroundColorHex { get; set; } = string.Empty;
            public string TextColorHex { get; set; } = string.Empty;
            public string UiFontFamily { get; set; } = "Theme";
            public double UiFontScale { get; set; } = 1.0;
            public string ApplicationLanguageCode { get; set; } = "tr-TR";
            public string TargetLanguageCode { get; set; } = "tr-TR";
            public bool MusicEnabled { get; set; } = true;
            public double MusicVolume { get; set; } = 0.35;
            public string MusicFolderPath { get; set; } = string.Empty;
            public bool MusicUseLocalFiles { get; set; }
            public bool MusicShuffleEnabled { get; set; }
            public bool MinimizeToTray { get; set; }
            public bool NormalWindow { get; set; }
            public bool AutoTranslateMods { get; set; }
            public bool AutoEnablePlugins { get; set; } = true;
            public int SeasonTheme { get; set; } = 1;
            public bool BlurAdultImages { get; set; } = true;
        }

        private readonly string _path;
        private readonly string _myMemoryQuotaPath;
        private readonly object _myMemoryQuotaSync = new();

        private sealed class DailyQuota
        {
            public string UtcDate { get; set; } = string.Empty;
            public int CharactersReserved { get; set; }
        }

        public UserSettingsStore(string path)
        {
            _path = path;
            _myMemoryQuotaPath = path + ".mymemory-quota.json";
        }

        public bool TryReserveMyMemoryCharacters(int characterCount)
        {
            lock (_myMemoryQuotaSync)
            {
                try
                {
                    DateTime today = DateTime.UtcNow.Date;
                    DailyQuota quota = File.Exists(_myMemoryQuotaPath)
                        ? JsonSerializer.Deserialize<DailyQuota>(File.ReadAllText(_myMemoryQuotaPath)) ?? new DailyQuota()
                        : new DailyQuota();
                    if (!string.Equals(quota.UtcDate, today.ToString("yyyy-MM-dd"), StringComparison.Ordinal))
                    {
                        quota.UtcDate = today.ToString("yyyy-MM-dd");
                        quota.CharactersReserved = 0;
                    }
                    if (characterCount < 0 || quota.CharactersReserved + characterCount > BethesdaTrTranslator.Core.Translation.KeylessOnlineTranslator.MyMemoryAnonymousDailyCharacterLimit)
                        return false;
                    quota.CharactersReserved += characterCount;
                    string? directory = Path.GetDirectoryName(_myMemoryQuotaPath);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    string tempPath = _myMemoryQuotaPath + ".tmp";
                    File.WriteAllText(tempPath, JsonSerializer.Serialize(quota));
                    File.Move(tempPath, _myMemoryQuotaPath, overwrite: true);
                    return true;
                }
                catch { return false; }
            }
        }

        public UserSettings Load()
        {
            try
            {
                var stored = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_path));
                if (stored == null) return new UserSettings();
                return new UserSettings
                {
                    DeepLApiKey = Unprotect(stored.ProtectedDeepLApiKey),
                    GoogleCloudApiKey = Unprotect(stored.ProtectedGoogleCloudApiKey),
                    AzureTranslatorApiKey = Unprotect(stored.ProtectedAzureTranslatorApiKey),
                    AzureTranslatorRegion = stored.AzureTranslatorRegion,
                    QualityProfileSelectionIndex = Math.Clamp(stored.QualityProfileSelectionIndex, 0, 4),
                    AllowAutomaticFallback = stored.AllowAutomaticFallback,
                    EngineSelectionIndex = Math.Clamp(stored.EngineSelectionIndex, 0, 7),
                    AccentColorHex = stored.AccentColorHex,
                    BackgroundColorHex = stored.BackgroundColorHex,
                    TextColorHex = stored.TextColorHex,
                    UiFontFamily = NormalizeFont(stored.UiFontFamily),
                    UiFontScale = Math.Clamp(stored.UiFontScale, 0.85, 1.25),
                    ApplicationLanguageCode = NormalizeLanguageCode(stored.ApplicationLanguageCode),
                    TargetLanguageCode = NormalizeLanguageCode(stored.TargetLanguageCode),
                    MusicEnabled = stored.MusicEnabled,
                    MusicVolume = Math.Clamp(stored.MusicVolume, 0.0, 1.0),
                    MusicFolderPath = stored.MusicFolderPath,
                    MusicUseLocalFiles = stored.MusicUseLocalFiles,
                    MusicShuffleEnabled = stored.MusicShuffleEnabled,
                    MinimizeToTray = stored.MinimizeToTray,
                    NormalWindow = stored.NormalWindow,
                    AutoTranslateMods = stored.AutoTranslateMods,
                    AutoEnablePlugins = stored.AutoEnablePlugins, SeasonTheme = stored.SeasonTheme, BlurAdultImages = stored.BlurAdultImages
                };
            }
            catch
            {
                return new UserSettings();
            }
        }

        public UserSettings Save(string deepLApiKey, int engineSelectionIndex,
            string googleCloudApiKey = "", string azureTranslatorApiKey = "", string azureTranslatorRegion = "",
            int qualityProfileSelectionIndex = 1, bool allowAutomaticFallback = false,
            string accentColorHex = "", string backgroundColorHex = "", string textColorHex = "",
            string uiFontFamily = "Segoe UI", double uiFontScale = 1.0,
            string applicationLanguageCode = "tr-TR", string targetLanguageCode = "tr-TR",
            bool? musicEnabled = null, double? musicVolume = null,
            string? musicFolderPath = null, bool? musicUseLocalFiles = null,
            bool? musicShuffleEnabled = null, bool? minimizeToTray = null, bool? autoTranslateMods = null,
            bool? autoEnablePlugins = null,
            int? seasonTheme = null, bool? normalWindow = null, bool? blurAdultImages = null)
        {
            var previous = Load();
            var stored = new StoredSettings
            {
                ProtectedDeepLApiKey = Protect(deepLApiKey),
                ProtectedGoogleCloudApiKey = Protect(googleCloudApiKey),
                ProtectedAzureTranslatorApiKey = Protect(azureTranslatorApiKey),
                AzureTranslatorRegion = azureTranslatorRegion.Trim(),
                QualityProfileSelectionIndex = Math.Clamp(qualityProfileSelectionIndex, 0, 4),
                AllowAutomaticFallback = allowAutomaticFallback,
                EngineSelectionIndex = Math.Clamp(engineSelectionIndex, 0, 7),
                AccentColorHex = accentColorHex,
                BackgroundColorHex = backgroundColorHex,
                TextColorHex = textColorHex,
                UiFontFamily = NormalizeFont(uiFontFamily),
                UiFontScale = Math.Clamp(uiFontScale, 0.85, 1.25),
                ApplicationLanguageCode = NormalizeLanguageCode(applicationLanguageCode),
                TargetLanguageCode = NormalizeLanguageCode(targetLanguageCode),
                MusicEnabled = musicEnabled ?? previous.MusicEnabled,
                MusicVolume = Math.Clamp(musicVolume ?? previous.MusicVolume, 0.0, 1.0),
                MusicFolderPath = musicFolderPath ?? previous.MusicFolderPath,
                MusicUseLocalFiles = musicUseLocalFiles ?? previous.MusicUseLocalFiles,
                MusicShuffleEnabled = musicShuffleEnabled ?? previous.MusicShuffleEnabled,
                MinimizeToTray = minimizeToTray ?? previous.MinimizeToTray,
                NormalWindow = normalWindow ?? previous.NormalWindow,
                AutoTranslateMods = autoTranslateMods ?? previous.AutoTranslateMods,
                AutoEnablePlugins = autoEnablePlugins ?? previous.AutoEnablePlugins,
                SeasonTheme = seasonTheme ?? previous.SeasonTheme,
                BlurAdultImages = blurAdultImages ?? previous.BlurAdultImages
            };

            string? directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string tempPath = _path + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(stored));
            File.Move(tempPath, _path, overwrite: true);

            return new UserSettings
            {
                BlurAdultImages = stored.BlurAdultImages,
                DeepLApiKey = deepLApiKey.Trim(),
                GoogleCloudApiKey = googleCloudApiKey.Trim(),
                AzureTranslatorApiKey = azureTranslatorApiKey.Trim(),
                AzureTranslatorRegion = azureTranslatorRegion.Trim(),
                QualityProfileSelectionIndex = stored.QualityProfileSelectionIndex,
                AllowAutomaticFallback = stored.AllowAutomaticFallback,
                EngineSelectionIndex = stored.EngineSelectionIndex,
                AccentColorHex = stored.AccentColorHex,
                BackgroundColorHex = stored.BackgroundColorHex,
                TextColorHex = stored.TextColorHex,
                UiFontFamily = stored.UiFontFamily,
                UiFontScale = stored.UiFontScale,
                ApplicationLanguageCode = stored.ApplicationLanguageCode,
                TargetLanguageCode = stored.TargetLanguageCode,
                MusicEnabled = stored.MusicEnabled,
                MusicVolume = stored.MusicVolume,
                MusicFolderPath = stored.MusicFolderPath,
                MusicUseLocalFiles = stored.MusicUseLocalFiles,
                MusicShuffleEnabled = stored.MusicShuffleEnabled,
                MinimizeToTray = stored.MinimizeToTray,
                NormalWindow = stored.NormalWindow,
                AutoTranslateMods = stored.AutoTranslateMods,
                AutoEnablePlugins = stored.AutoEnablePlugins, SeasonTheme = stored.SeasonTheme
            };
        }

        public void SaveMusicPreferences(bool musicEnabled, double musicVolume, bool? musicShuffleEnabled = null)
        {
            try
            {
                StoredSettings stored = File.Exists(_path)
                    ? JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_path)) ?? new StoredSettings()
                    : new StoredSettings();
                stored.MusicEnabled = musicEnabled;
                stored.MusicVolume = Math.Clamp(musicVolume, 0.0, 1.0);
                stored.MusicShuffleEnabled = musicShuffleEnabled ?? stored.MusicShuffleEnabled;
                string? directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                string tempPath = _path + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(stored));
                File.Move(tempPath, _path, overwrite: true);
            }
            catch { }
        }

        public UserSettings SaveMusicLibrary(string musicFolderPath, bool useLocalFiles)
        {
            try
            {
                StoredSettings stored = File.Exists(_path)
                    ? JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_path)) ?? new StoredSettings()
                    : new StoredSettings();
                stored.MusicFolderPath = Path.GetFullPath(musicFolderPath);
                stored.MusicUseLocalFiles = useLocalFiles;
                string? directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                string tempPath = _path + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(stored));
                File.Move(tempPath, _path, overwrite: true);
            }
            catch { }
            return Load();
        }

        private static string NormalizeFont(string? value) => value is "Theme" or "Segoe UI" ? value : "Theme";
        // Eski kayıtta dil yoksa Türkçe kalır; "auto" Windows dilini izler.
        private static string NormalizeLanguageCode(string? value)
        {
            string code = (value ?? "").Split('-')[0].ToLowerInvariant();
            return code == "auto" || code != "tr" && BethesdaTrTranslator.Core.Translation.UiTexts.Default.Languages.Contains(code) ? code : "tr-TR";
        }

        /// <summary>Yalnız dil seçimini yazar; diğer ayarlara dokunmaz.</summary>
        public UserSettings SaveLanguages(string application, string target)
        {
            StoredSettings stored;
            try { stored = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_path)) ?? new StoredSettings(); }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { stored = new StoredSettings(); }
            stored.ApplicationLanguageCode = NormalizeLanguageCode(application);
            stored.TargetLanguageCode = NormalizeLanguageCode(target);
            string? directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(stored));
            File.Move(_path + ".tmp", _path, overwrite: true);
            return Load();
        }

        private static string Protect(string value)
        {
            byte[] clear = Encoding.UTF8.GetBytes(value.Trim());
            return Convert.ToBase64String(ProtectedData.Protect(clear, optionalEntropy: null, DataProtectionScope.CurrentUser));
        }

        private static string Unprotect(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            byte[] cipher = Convert.FromBase64String(value);
            byte[] clear = ProtectedData.Unprotect(cipher, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(clear);
        }
    }
}
