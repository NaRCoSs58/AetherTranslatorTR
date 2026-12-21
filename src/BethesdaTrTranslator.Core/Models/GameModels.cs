using System;
using System.Collections.Generic;
using System.Text;

namespace BethesdaTrTranslator.Core.Models
{
    public enum GameType
    {
        SkyrimSE,
        SkyrimVR,
        SkyrimLE,
        Fallout4,
        Fallout4VR,
        Fallout76,
        Fallout3,
        FalloutNV,
        OblivionClassic,
        OblivionRemastered
    }

    public enum GameFamily
    {
        Skyrim,
        Fallout4,
        Fallout76,
        Fallout3,
        FalloutNV,
        OblivionClassic,
        OblivionRemastered
    }

    public enum PluginCategory
    {
        BaseGame,
        OfficialDlc,
        CreationClub,
        Mod
    }

    public enum TextSourceKind
    {
        StringsFile,
        DlStringsFile,
        IlStringsFile,
        InterfaceText,
        EmbeddedSubrecord,
        /// <summary>Player-visible string literal inside a compiled Papyrus script (.pex).</summary>
        PapyrusScript
    }

    public enum TranslationEntryStatus
    {
        Pending,
        GlossaryMatched,
        Cached,
        Translated,
        SkippedUntouched,
        SkippedBrokenTag,
        Verified,
        Error
    }

    /// <summary>Why an entry was deliberately left in its original language.</summary>
    public enum TranslationSkipReason
    {
        None,
        ProtectedCharacterName,
        DragonOrNonEnglish,
        CodeOrTechnical
    }

    public enum TranslationEngineMode
    {
        AutoMultiEngine = 0,
        BingOnly = 1,
        GoogleOnly = 2,
        LingvaAndMyMemory = 3,
        DeepLAndHybrid = 4,
        GoogleCloudOnly = 5,
        AzureTranslatorOnly = 6,
        DeepLOnly = 7
    }

    public enum TranslationQualityProfile
    {
        Fast = 0,
        Balanced = 1,
        Professional = 2,
        UltraQuality = 3,
        SmartAutomatic = 4
    }

    public enum InstallMode
    {
        ModExport,
        DirectInstall,
        ModWithAutoFallback,
        ModManager
    }

    public enum LanguageDeploymentStrategy
    {
        ReplaceEnglishFiles,
        AddTurkishLanguage
    }

    public sealed class GameProfile
    {
        public GameType GameType { get; init; }
        public string DisplayName { get; init; } = string.Empty;
        public string SteamAppId { get; init; } = string.Empty;
        public string[] ExecutableNames { get; init; } = Array.Empty<string>();
        public string[] RegistrySubKeys { get; init; } = Array.Empty<string>();
        public string[] SteamFolderNames { get; init; } = Array.Empty<string>();
        public string ArchiveExtension { get; init; } = ".bsa";
        public string FontArchiveName { get; init; } = "Skyrim - Interface.bsa";
        public string FontSwfRelativePath { get; init; } = @"Interface\fonts_en.swf";
        public string[] BasePluginNames { get; init; } = Array.Empty<string>();
        public string[] OfficialDlcNames { get; init; } = Array.Empty<string>();
        public bool DefaultUtf8Strings { get; init; } = true;
        public bool IsFullTranslationSupported { get; init; } = true;
        public bool SupportsCreationClub { get; init; }
        public string? CreationManifestFileName { get; init; }
        public string ModToolkitLabel { get; init; } = string.Empty;
        public string SupportStatus { get; init; } = "Tam destek";

        public Encoding GetStringsEncoding(bool forceUtf8)
        {
            if (forceUtf8 || DefaultUtf8Strings)
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1254);
        }
    }

    public sealed class DiscoveredPlugin
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string BaseName => System.IO.Path.GetFileNameWithoutExtension(FileName);
        public PluginCategory Category { get; set; }
        public bool IsLocalized { get; set; }
        public bool IsEslFlagged { get; set; }
        public bool Selected { get; set; } = true;
        /// <summary>"Oyun Data", "MO2: &lt;mod&gt;" or "Vortex: &lt;mod&gt;".</summary>
        public string SourceLabel { get; set; } = "Oyun Data";
        /// <summary>Mod root folder when the plugin comes from MO2/Vortex; null for the game's Data folder.</summary>
        public string? SourceDirectory { get; set; }
        /// <summary>Same plugin in the Vortex staging folder when FilePath is the deployed Data copy (hardlink or copy); null otherwise.</summary>
        public string? StagingFilePath { get; set; }
        /// <summary>Mod translation decision (mod plugins only): verdict + plain-Turkish reason.</summary>
        public string ModVerdict { get; set; } = string.Empty;
        public List<string> LinkedArchivePaths { get; } = new();
        /// <summary>Nexus mod id / display name from meta.ini or download name (external mods only).</summary>
        public int NexusId { get; set; }
        public string ModDisplayName { get; set; } = string.Empty;
        /// <summary>Set when the mod is itself a translation/language pack: it is left unselected by default.</summary>
        public string? ModNote { get; set; }
        public List<string> LooseStringsFiles { get; } = new();
        public int ExtractedTextCount { get; set; }
        public int SkippedDragonOrCodeCount { get; set; }
        public int ToTranslateCount { get; set; }
        public string CategoryLabel => Category switch
        {
            PluginCategory.BaseGame => "Ana Oyun",
            PluginCategory.OfficialDlc => "Resmi DLC",
            PluginCategory.CreationClub => "Creation Club",
            PluginCategory.Mod => "Mod",
            _ => "Diğer"
        };
    }

    public sealed class GameDetectionResult
    {
        public bool Found { get; set; }
        public GameProfile? Profile { get; set; }
        public string InstallPath { get; set; } = string.Empty;
        public string DataPath { get; set; } = string.Empty;
        public string GameVersion { get; set; } = string.Empty;
        public string EditionLabel { get; set; } = string.Empty;
        public int CreationClubCount { get; set; }
        public string DetectionSource { get; set; } = string.Empty;
        public string StatusMessage { get; set; } = string.Empty;
        public List<DiscoveredPlugin> Plugins { get; } = new();
    }

    public sealed class TranslatableEntry
    {
        public string UniqueKey { get; init; } = string.Empty;
        public string PluginFileName { get; init; } = string.Empty;
        public TextSourceKind SourceKind { get; init; }
        public string StringsFilePathInOutput { get; init; } = string.Empty;
        public uint StringId { get; init; }
        public uint FormId { get; init; }
        public string InterfaceKey { get; init; } = string.Empty;
        public VoiceAssetHint? VoiceAssetHint { get; init; }
        public string RecordType { get; init; } = string.Empty;
        public string SubrecordType { get; init; } = string.Empty;
        public string EditorId { get; init; } = string.Empty;
        public int SubrecordOccurrenceIndex { get; init; }
        public string OriginalText { get; set; } = string.Empty;
        private string _translatedText = string.Empty;
        /// <summary>Çeviri motorlarının eklediği görünmez karakterler (U+200B vb.) oyun fontunda kare çıkar; burada temizlenir.</summary>
        public string TranslatedText
        {
            get => _translatedText;
            set => _translatedText = StripInvisible(value);
        }

        public static string StripInvisible(string? s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? string.Empty;
            if (s.IndexOfAny(InvisibleChars) < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
                if (Array.IndexOf(InvisibleChars, c) < 0) sb.Append(c);
            return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "(?<=\\S)  +(?=\\S)", " ");
        }

        private static readonly char[] InvisibleChars = { '\u200B', '\u200C', '\u200D', '\u2060', '\uFEFF', '\u00AD' };
        public TranslationEntryStatus Status { get; set; } = TranslationEntryStatus.Pending;
        public string? ErrorMessage { get; set; }
        public bool QualityValidated { get; set; }
        /// <summary>NPC_ FULL/SHRT that belongs to a unique character (Unique ACBS flag, or single-use name on flagless games).</summary>
        public bool IsCharacterNameCandidate { get; set; }
        public TranslationSkipReason SkipReason { get; set; }
    }

    public sealed class VoiceAssetHint
    {
        public string PluginFileName { get; init; } = string.Empty;
        public uint FormId { get; init; }
        public string? Topic { get; init; }
        public string? NpcEditorId { get; init; }
    }

    public sealed class TranslationOptions
    {
        public InstallMode InstallMode { get; set; } = InstallMode.ModWithAutoFallback;
        public LanguageDeploymentStrategy LanguageStrategy { get; set; } = LanguageDeploymentStrategy.ReplaceEnglishFiles;
        public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.AutoMultiEngine;
        public string OutputDirectory { get; set; } = string.Empty;
        // Optional archive base directory, primarily for isolated tests and portable deployments.
        public string? SystemArchiveRoot { get; set; }
        public string ModName { get; set; } = "Skyrim_Turkce_Yama_TR";
        public bool CreateZipArchive { get; set; } = true;
        /// <summary>"", "MO2" or "Vortex": also hand the finished standalone mod to that manager.</summary>
        public string AddToManager { get; set; } = string.Empty;
        public bool PatchTurkishFontGlyphs { get; set; } = true;
        public bool CreateBackupBeforeDirectInstall { get; set; } = true;
        public bool BackupSavesBeforeDirectInstall { get; set; } = true;
        public bool ForceUtf8 { get; set; } = true;
        public bool SkipSkyrimDragonLanguage { get; set; } = true;
        // Kept as a source-compatible alias; family gating remains in the pipeline/analyzer.
        public bool SkipDragonAndNonEnglish
        {
            get => SkipSkyrimDragonLanguage;
            set => SkipSkyrimDragonLanguage = value;
        }
        public bool KeepProperNounsUntouched { get; set; } = false;
        /// <summary>Keep unique character names (e.g. "Hadvar") in the original; generic titles are still translated.</summary>
        public bool ProtectCharacterNames { get; set; } = true;
        public int ChunkCount { get; set; } = 3;
        public int MaxConcurrency { get; set; } = 8;
        public GameFamily TargetGameFamily { get; set; } = GameFamily.Skyrim;
        public string CharacterProfile { get; set; } = "Neutral";
        public bool LiteraryBookTranslation { get; set; }
        public bool FalloutNoteTranslation { get; set; } = true;
        public string ApplicationLanguageCode { get; set; } = "tr-TR";
        public string TargetLanguageCode { get; set; } = "tr-TR";
        public string? DeepLApiKey { get; set; }
        public string? GoogleCloudApiKey { get; set; }
        public string? AzureTranslatorApiKey { get; set; }
        public string? AzureTranslatorRegion { get; set; }
        public TranslationQualityProfile QualityProfile { get; set; } = TranslationQualityProfile.Balanced;
        public bool AllowAutomaticFallback { get; set; }
    }

    public sealed class GameCompatibilityTestReport
    {
        public bool Passed { get; set; }
        public int VerifiedStringsFiles { get; set; }
        public int VerifiedPlugins { get; set; }
        public int VerifiedScripts { get; set; }
        public int VerifiedInterfaceFiles { get; set; }
        public bool FontGlyphsVerified { get; set; }
        public bool GameExecutableFound { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    public sealed class TranslationProgressReport
    {
        public string Phase { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
        public int Completed { get; init; }
        public int Total { get; init; }
        public double Percentage => Total <= 0 ? 0 : Math.Min(100.0, (Completed * 100.0) / Total);
    }

    public sealed class AuditSummary
    {
        public int TotalEntries { get; set; }
        public int GlossaryMatched { get; set; }
        public int CacheMatched { get; set; }
        public int OnlineTranslated { get; set; }
        public int VerifiedZeroError { get; set; }
        public int UntranslatedRemaining { get; set; }
        public int TagErrors { get; set; }
        public int EmptyErrors { get; set; }
        public int RepairedCount { get; set; }
        /// <summary>Güvenle çevrilemediği için orijinal metniyle bırakılan satır sayısı (oyun bozulmaz; ayrıntı günlükte).</summary>
        public int KeptOriginalCount { get; set; }
        public List<string> KeptOriginalKeys { get; } = new();
        public string EngineStatsSummary { get; set; } = string.Empty;
        public List<string> FailedKeys { get; } = new();
        public double VerifiedCoveragePercentage => TotalEntries <= 0
            ? 0
            : Math.Clamp((VerifiedZeroError * 100.0) / TotalEntries, 0, 100);
        public bool IsZeroErrorComplete =>
            TotalEntries > 0 && VerifiedZeroError == TotalEntries &&
            UntranslatedRemaining == 0 && TagErrors == 0 && EmptyErrors == 0;
    }
}
