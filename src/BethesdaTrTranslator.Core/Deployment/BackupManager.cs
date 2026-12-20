using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class BackupFileRecord
    {
        public string RelativeDataPath { get; set; } = string.Empty;
        public bool ExistedOriginally { get; set; }
        public string OriginalSha256 { get; set; } = string.Empty;
        public string InstalledSha256 { get; set; } = string.Empty;
        public string TrustedSourceSha256 { get; set; } = string.Empty;
        public string TrustedSourceArchive { get; set; } = string.Empty;
        public string TrustedSourceEntry { get; set; } = string.Empty;
        public string TrustedSourceLanguage { get; set; } = string.Empty;
        public long TrustedSourceArchiveLength { get; set; }
        public DateTime TrustedSourceArchiveLastWriteUtc { get; set; }
    }

    public sealed class BackupManifest
    {
        public string BackupId { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
        public string GameInstallPath { get; set; } = string.Empty;
        public string GameDisplayName { get; set; } = string.Empty;
        public string GameType { get; set; } = string.Empty;
        public string GameVersion { get; set; } = string.Empty;
        public int SavesBackedUpCount { get; set; }
        public string? IniBackupPath { get; set; }
        public string? IniOriginalPath { get; set; }
        public List<BackupFileRecord> Files { get; set; } = new();
    }

    public sealed class UninstallReport
    {
        public int Actions { get; set; }
        public string? Error { get; set; }
        public List<string> UnresolvedLocalizationPaths { get; } = new();
        public bool HasPotentialResiduals => UnresolvedLocalizationPaths.Count > 0;
    }

    /// <summary>
    /// Creates verified full backups before any direct write into the game directory
    /// and supports one-click restore back to the untouched original game state.
    /// </summary>
    public static class BackupManager
    {
        public static string GetBackupRoot(string gameInstallPath) =>
            Path.Combine(gameInstallPath, "BethesdaTrTranslator_Backups");

        public static string GetSystemArchiveRoot(Models.GameType gameType, string? archiveBaseDirectory = null, string? gameInstallPath = null)
        {
            string root = archiveBaseDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherTranslatorTR");
            return string.IsNullOrWhiteSpace(gameInstallPath)
                ? Path.Combine(root, "GameArchives", gameType.ToString())
                : Path.Combine(GameDataIsolation.GetScopeRoot(gameType, gameInstallPath, root), "GameArchives");
        }

        public static void SaveSystemPatchAndOriginalArchive(
            Models.GameType gameType,
            IReadOnlyDictionary<string, byte[]> originalEnglishStrings,
            byte[]? originalFontSwf,
            string fontRelPath,
            IReadOnlyDictionary<string, byte[]> turkishPatchFiles,
            string? archiveBaseDirectory = null,
            string? gameInstallPath = null,
            string? gameVersion = null,
            IReadOnlyDictionary<string, VerifiedLocalizationSource>? verifiedSources = null)
        {
            string root = GetSystemArchiveRoot(gameType, archiveBaseDirectory, gameInstallPath);
            string origDir = Path.Combine(root, "OriginalEnglish");
            string trDir = Path.Combine(root, "TurkishPatch");

            foreach (var (relPath, bytes) in originalEnglishStrings)
            {
                if (verifiedSources == null || !verifiedSources.TryGetValue(relPath, out var source) ||
                    !source.IsTrustedGameArchive || !string.Equals(source.Language, "en", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(ComputeSha256(source.Bytes), ComputeSha256(bytes), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"İngilizce kaynak kökeni/hash doğrulanamadı: {relPath}. Yedek kaydı durduruldu.");
                if (LocalizationSourceValidator.LooksTurkishStringsFile(relPath, bytes))
                    throw new InvalidDataException($"Güvenilir İngilizce kaynak doğrulanamadı: {relPath}. Yedek/kurulum durduruldu.");

                string dst = Path.Combine(origDir, relPath);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                WriteVerifiedOriginalIfAbsent(dst, bytes, relPath);
            }

            if (originalFontSwf != null)
            {
                string dstFont = Path.Combine(origDir, fontRelPath);
                Directory.CreateDirectory(Path.GetDirectoryName(dstFont)!);
                WriteVerifiedOriginalIfAbsent(dstFont, originalFontSwf, fontRelPath);
            }

            if (verifiedSources != null)
            {
                var provenance = verifiedSources.ToDictionary(
                    pair => pair.Key,
                    pair => new
                    {
                        SourceArchive = pair.Value.ArchivePath,
                        SourceEntry = pair.Value.ArchiveEntry,
                        SourceLanguage = pair.Value.Language,
                        TrustedGameArchive = pair.Value.IsTrustedGameArchive,
                        SourceSha256 = ComputeSha256(pair.Value.Bytes),
                        SourceArchiveLength = pair.Value.ArchiveLength,
                        SourceArchiveLastWriteUtc = pair.Value.ArchiveLastWriteUtc
                    });
                string provenancePath = Path.Combine(root, "source_manifest.json");
                string provenanceJson = JsonSerializer.Serialize(new
                {
                    GameType = gameType.ToString(),
                    GameVersion = gameVersion ?? string.Empty,
                    SourceLanguage = "en",
                    Sources = provenance
                }, new JsonSerializerOptions { WriteIndented = true });
                WriteVerifiedOriginalIfAbsent(provenancePath, System.Text.Encoding.UTF8.GetBytes(provenanceJson), "source_manifest.json");
            }

            System.Threading.Tasks.Parallel.ForEach(turkishPatchFiles, kv =>
            {
                string dst = Path.Combine(trDir, kv.Key);
                string? dir = Path.GetDirectoryName(dst);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(dst, kv.Value);
            });
        }

        public static int UninstallTurkishPatch(
            string gameInstallPath,
            Models.GameProfile profile,
            string? mo2ModsDir = null,
            string? modName = null,
            string? vortexDownloadsDir = null)
            => UninstallTurkishPatchDetailed(gameInstallPath).Actions;

        public static UninstallReport UninstallTurkishPatchDetailed(string gameInstallPath)
        {
            var report = new UninstallReport();

            // Restore only files explicitly recorded by the direct-install manifest.
            var backups = ListBackups(gameInstallPath);
            if (backups.Count == 0)
            {
                report.Error = "Bu oyun kurulumuna ait yedek manifesti bulunamadı; hiçbir dosya değiştirilmedi.";
                return report;
            }
            string currentInstall = Path.GetFullPath(gameInstallPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string manifestInstall = Path.GetFullPath(backups[0].GameInstallPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(currentInstall, manifestInstall, StringComparison.OrdinalIgnoreCase))
            {
                report.Error = "Yedek manifesti seçili oyun kurulumuyla eşleşmiyor; işlem durduruldu.";
                return report;
            }
            try
            {
                report.Actions += RestoreBackup(backups[0]);
            }
            catch (Exception ex)
            {
                report.Error = ex.Message;
                report.UnresolvedLocalizationPaths.Add("Güvenilir kaynak doğrulanamadı; hiçbir manifest dosyası değiştirilmedi.");
                return report;
            }

            // The uninstaller batch file is owned by this application.
            string batPath = Path.Combine(gameInstallPath, "Aether_Yama_Kaldir.bat");
            if (File.Exists(batPath))
            {
                File.Delete(batPath);
                report.Actions++;
            }
            string psPath = Path.Combine(gameInstallPath, PatchInstaller.UninstallScriptName);
            if (File.Exists(psPath))
            {
                File.Delete(psPath);
                report.Actions++;
            }

            // Preserve mod-manager files and user configuration. Without per-file ownership
            // evidence, removing these paths could delete unrelated user content.
            AddUnresolvedLocalizationPaths(gameInstallPath, backups.FirstOrDefault(), report);
            return report;
        }

        private static void AddUnresolvedLocalizationPaths(
            string gameInstallPath,
            BackupManifest? manifest,
            UninstallReport report)
        {
            string dataRoot = Path.Combine(gameInstallPath, "Data");
            string translatePath = Path.Combine(dataRoot, "Interface", "Translate_ENGLISH.txt");
            bool translateWasTracked = manifest?.Files.Any(f =>
                string.Equals(f.RelativeDataPath, @"Interface\Translate_ENGLISH.txt", StringComparison.OrdinalIgnoreCase)) == true;
            if (File.Exists(translatePath) && !translateWasTracked)
                report.UnresolvedLocalizationPaths.Add(@"Interface\Translate_ENGLISH.txt (manifest dışı; korunarak bırakıldı)");

            string stringsRoot = Path.Combine(dataRoot, "Strings");
            if (!Directory.Exists(stringsRoot)) return;
            foreach (string path in Directory.EnumerateFiles(stringsRoot, "*_English.*STRINGS", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var kind = Formats.StringsFileCodec.DetectKind(path);
                    var entries = Formats.StringsFileCodec.Read(File.ReadAllBytes(path), kind, new UTF8Encoding(false));
                    int markers = entries.Sum(e => CountTurkishMarkers(e.Text));
                    if (markers >= 3)
                        report.UnresolvedLocalizationPaths.Add(Path.GetRelativePath(dataRoot, path) + " (yedeklenen içerik Türkçe olabilir)");
                }
                catch (Exception)
                {
                    // An unreadable table is not certified as English.
                    report.UnresolvedLocalizationPaths.Add(Path.GetRelativePath(dataRoot, path) + " (dil doğrulaması yapılamadı)");
                }
            }
        }

        private static int CountTurkishMarkers(string text)
        {
            string[] markers = { " için ", " lütfen", "oyun ", " kaydet", " devam", " hayır", " şimdi", " istiyorum", " emin misiniz", " beceriyi", " seçin", " yükle" };
            return markers.Count(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
        }

        public static BackupManifest CreateBackup(
            string gameInstallPath,
            string gameDisplayName,
            IEnumerable<string> relativeDataPathsToModify) =>
            CreateBackup(gameInstallPath, gameDisplayName, relativeDataPathsToModify, Models.GameType.SkyrimSE, string.Empty, null);

        public static BackupManifest CreateBackup(
            string gameInstallPath,
            string gameDisplayName,
            IEnumerable<string> relativeDataPathsToModify,
            Models.GameType gameType,
            string gameVersion,
            IReadOnlyDictionary<string, VerifiedLocalizationSource>? verifiedSources)
        {
            string backupId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string backupDir = Path.Combine(GetBackupRoot(gameInstallPath), backupId);
            if (Directory.Exists(backupDir))
                throw new IOException($"Yedek kimliği zaten var; mevcut yedek korunuyor: {backupId}");

            string dataRoot = Path.Combine(gameInstallPath, "Data");
            string[] relativePaths = relativeDataPathsToModify.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            // Validate every requested source and path before creating a backup directory or writing
            // any backup data. A bad source must not leave behind a misleading partial manifest.
            foreach (string relPath in relativePaths)
            {
                string srcPath = ResolveDataPath(dataRoot, relPath);
                bool exists = File.Exists(srcPath);
                bool requiresTrustedEnglishSource = IsEnglishStringFile(relPath) ||
                    string.Equals(relPath.Replace('/', '\\'), @"Interface\fonts_en.swf", StringComparison.OrdinalIgnoreCase);
                if (verifiedSources == null || !verifiedSources.TryGetValue(relPath, out var source))
                {
                    if (requiresTrustedEnglishSource)
                        throw new InvalidDataException($"Güvenilir BSA orijinal kaynağı yok: {relPath}. Yedek/kurulum durduruldu.");
                    continue;
                }
                bool isStringsFile = Path.GetExtension(relPath).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase);
                if (!source.IsTrustedGameArchive || isStringsFile && !string.Equals(source.Language, "en", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Doğrulanmış orijinal kaynak değil: {relPath}. DirectInstall durduruldu.");
                string sourceHash = ComputeSha256(source.Bytes);
                if (isStringsFile && LocalizationSourceValidator.LooksTurkishStringsFile(relPath, source.Bytes))
                    throw new InvalidDataException($"İngilizce kaynakta Türkçe içerik bulundu: {relPath}. Yedek oluşturulmadı.");
                if (exists && !string.Equals(ComputeSha256(File.ReadAllBytes(srcPath)), sourceHash, StringComparison.OrdinalIgnoreCase))
                {
                    // Eski/yabancı gevşek dosya (önceki yama, mod kalıntısı): silinmez, ayrı klasöre taşınır;
                    // oyun BSA'daki doğrulanmış orijinali kullanır ve kurulum durmaz.
                    string stray = Path.Combine(GetBackupRoot(gameInstallPath), backupId + "_eski_gevsek", "Data", relPath);
                    Directory.CreateDirectory(Path.GetDirectoryName(stray)!);
                    File.Move(srcPath, stray);
                }
            }

            Directory.CreateDirectory(backupDir);

            var manifest = new BackupManifest
            {
                BackupId = backupId,
                CreatedUtc = DateTime.UtcNow,
                GameInstallPath = gameInstallPath,
                GameDisplayName = gameDisplayName,
                GameType = gameType.ToString(),
                GameVersion = gameVersion
            };

            foreach (string relPath in relativePaths)
            {
                string srcPath = ResolveDataPath(dataRoot, relPath);
                bool exists = File.Exists(srcPath);
                var record = new BackupFileRecord
                {
                    RelativeDataPath = relPath,
                    ExistedOriginally = exists
                };

                if (verifiedSources != null && verifiedSources.TryGetValue(relPath, out var source))
                {
                    bool isStringsFile = Path.GetExtension(relPath).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase);
                    if (!source.IsTrustedGameArchive || isStringsFile && !string.Equals(source.Language, "en", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Doğrulanmış orijinal kaynak değil: {relPath}. DirectInstall durduruldu.");
                    string sourceHash = ComputeSha256(source.Bytes);
                    if (isStringsFile &&
                        LocalizationSourceValidator.LooksTurkishStringsFile(relPath, source.Bytes))
                        throw new InvalidDataException($"İngilizce kaynakta Türkçe içerik bulundu: {relPath}. Yedek oluşturulmadı.");
                    if (exists && !string.Equals(ComputeSha256(File.ReadAllBytes(srcPath)), sourceHash, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Kurulu {relPath} dosyası doğrulanmış BSA kaynağıyla eşleşmiyor. Güvenli yedek/kurulum durduruldu.");

                    record.TrustedSourceSha256 = sourceHash;
                    record.TrustedSourceArchive = source.ArchivePath;
                    record.TrustedSourceEntry = source.ArchiveEntry;
                    record.TrustedSourceLanguage = source.Language;
                    record.TrustedSourceArchiveLength = source.ArchiveLength;
                    record.TrustedSourceArchiveLastWriteUtc = source.ArchiveLastWriteUtc;
                    string trustedPath = Path.Combine(backupDir, "TrustedOriginal", "Data", relPath);
                    Directory.CreateDirectory(Path.GetDirectoryName(trustedPath)!);
                    File.WriteAllBytes(trustedPath, source.Bytes);
                }

                manifest.Files.Add(record);

                if (exists)
                {
                    string dstPath = Path.Combine(backupDir, "Data", relPath);
                    string? dstParent = Path.GetDirectoryName(dstPath);
                    if (!string.IsNullOrEmpty(dstParent))
                        Directory.CreateDirectory(dstParent);
                    File.Copy(srcPath, dstPath, overwrite: true);
                    record.OriginalSha256 = ComputeSha256(File.ReadAllBytes(dstPath));
                }
            }

            string manifestPath = Path.Combine(backupDir, "backup_manifest.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            return manifest;
        }

        public static void RecordInstalledFileHashes(BackupManifest manifest, IReadOnlyDictionary<string, byte[]> installedFiles)
        {
            foreach (var record in manifest.Files)
                if (installedFiles.TryGetValue(record.RelativeDataPath, out byte[]? bytes))
                    record.InstalledSha256 = ComputeSha256(bytes);

            string manifestPath = Path.Combine(GetBackupRoot(manifest.GameInstallPath), manifest.BackupId, "backup_manifest.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        }

        public static int BackupUserSaves(string gameInstallPath, BackupManifest manifest, Models.GameType gameType)
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string subFolder = gameType switch
            {
                Models.GameType.SkyrimSE => "Skyrim Special Edition",
                Models.GameType.SkyrimVR => "Skyrim VR",
                Models.GameType.SkyrimLE => "Skyrim",
                Models.GameType.Fallout4 => "Fallout4",
                Models.GameType.Fallout4VR => "Fallout4VR",
                Models.GameType.Fallout3 => "Fallout3",
                Models.GameType.FalloutNV => "FalloutNV",
                _ => "Skyrim Special Edition"
            };

            string savesDir = Path.Combine(docs, "My Games", subFolder, "Saves");
            if (!Directory.Exists(savesDir))
                return 0;

            string dstSavesDir = Path.Combine(GetBackupRoot(gameInstallPath), manifest.BackupId, "Saves_Backup");
            Directory.CreateDirectory(dstSavesDir);
            int count = 0;

            foreach (string file in Directory.GetFiles(savesDir))
            {
                File.Copy(file, Path.Combine(dstSavesDir, Path.GetFileName(file)), overwrite: true);
                count++;
            }

            manifest.SavesBackedUpCount = count;
            string manifestPath = Path.Combine(GetBackupRoot(gameInstallPath), manifest.BackupId, "backup_manifest.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            return count;
        }

        public static void BackupIniIfExists(string gameInstallPath, BackupManifest manifest, string iniFilePath)
        {
            if (!File.Exists(iniFilePath)) return;
            string dst = Path.Combine(GetBackupRoot(gameInstallPath), manifest.BackupId, "Ini_Backup", Path.GetFileName(iniFilePath));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(iniFilePath, dst, overwrite: true);
            manifest.IniBackupPath = dst;
            manifest.IniOriginalPath = iniFilePath;
            string manifestPath = Path.Combine(GetBackupRoot(gameInstallPath), manifest.BackupId, "backup_manifest.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        }

        public static List<BackupManifest> ListBackups(string gameInstallPath)
        {
            var list = new List<BackupManifest>();
            string root = GetBackupRoot(gameInstallPath);
            if (!Directory.Exists(root))
                return list;

            foreach (string dir in Directory.GetDirectories(root).OrderByDescending(d => d))
            {
                string manifestPath = Path.Combine(dir, "backup_manifest.json");
                if (!File.Exists(manifestPath)) continue;
                try
                {
                    var m = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(manifestPath));
                    if (m != null) list.Add(m);
                }
                catch { }
            }

            return list;
        }

        public static int RestoreBackup(BackupManifest manifest)
        {
            if (string.Equals(manifest.GameType, Models.GameType.Fallout76.ToString(), StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("Bethesda Fallout 76 için üçüncü taraf mod/patch işlemlerini desteklemiyor; yedek geri yükleme engellendi.");
            string backupDir = Path.Combine(GetBackupRoot(manifest.GameInstallPath), manifest.BackupId);
            string dataRoot = Path.Combine(manifest.GameInstallPath, "Data");
            var operations = new List<(string Target, string? Source, bool Delete)>();

            foreach (var rec in manifest.Files)
            {
                string targetPath = ResolveDataPath(dataRoot, rec.RelativeDataPath);
                string? trustedPath = null;
                if (!string.IsNullOrWhiteSpace(rec.TrustedSourceSha256))
                {
                    trustedPath = ResolveDataPath(Path.Combine(backupDir, "TrustedOriginal", "Data"), rec.RelativeDataPath);
                    if (!File.Exists(trustedPath))
                        throw new InvalidDataException($"Güvenilir BSA kaynak yedeği yok: {rec.RelativeDataPath}. Hiçbir dosya geri yüklenmedi.");
                    byte[] trustedBytes = File.ReadAllBytes(trustedPath);
                    bool isStringsFile = Path.GetExtension(rec.RelativeDataPath).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase);
                    if (!string.Equals(ComputeSha256(trustedBytes), rec.TrustedSourceSha256, StringComparison.OrdinalIgnoreCase) ||
                        isStringsFile && !string.Equals(rec.TrustedSourceLanguage, "en", StringComparison.OrdinalIgnoreCase) ||
                        isStringsFile && LocalizationSourceValidator.LooksTurkishStringsFile(rec.RelativeDataPath, trustedBytes))
                        throw new InvalidDataException($"BSA kaynak hash/dil doğrulaması başarısız: {rec.RelativeDataPath}. Hiçbir dosya geri yüklenmedi.");
                }

                if (!string.IsNullOrWhiteSpace(rec.InstalledSha256) && File.Exists(targetPath) &&
                    !string.Equals(ComputeSha256(File.ReadAllBytes(targetPath)), rec.InstalledSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Kurulum sonrası değiştirilmiş dosya korunuyor: {rec.RelativeDataPath}. Geri yükleme durduruldu.");

                if (rec.ExistedOriginally)
                {
                    string savedPath = ResolveDataPath(Path.Combine(backupDir, "Data"), rec.RelativeDataPath);
                    if (!File.Exists(savedPath))
                        throw new InvalidDataException($"Orijinal yedek dosyası eksik: {rec.RelativeDataPath}. Hiçbir dosya geri yüklenmedi.");
                    byte[] savedBytes = File.ReadAllBytes(savedPath);
                    if (!string.IsNullOrWhiteSpace(rec.OriginalSha256) &&
                        !string.Equals(ComputeSha256(savedBytes), rec.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Yedek hash doğrulaması başarısız: {rec.RelativeDataPath}. Hiçbir dosya geri yüklenmedi.");

                    bool englishStringFile = IsEnglishStringFile(rec.RelativeDataPath);
                    if (englishStringFile && string.IsNullOrWhiteSpace(rec.TrustedSourceSha256))
                        throw new InvalidDataException($"Güvenilir İngilizce BSA kaynağı yok: {rec.RelativeDataPath}. Hiçbir dosya geri yüklenmedi.");
                    if (string.IsNullOrWhiteSpace(rec.TrustedSourceSha256) &&
                        Path.GetFileName(rec.RelativeDataPath).Contains("_English", StringComparison.OrdinalIgnoreCase) &&
                        LocalizationSourceValidator.LooksTurkishStringsFile(rec.RelativeDataPath, savedBytes))
                        throw new InvalidDataException($"Yedek Türkçe veya güvenilmez içerik taşıyor: {rec.RelativeDataPath}. Hiçbir dosya geri yüklenmedi.");

                    operations.Add((targetPath, trustedPath ?? savedPath, false));
                }
                else
                {
                    if (File.Exists(targetPath))
                    {
                        if (string.IsNullOrWhiteSpace(rec.InstalledSha256))
                            throw new InvalidDataException($"Dosya sahibi doğrulanamıyor; korundu: {rec.RelativeDataPath}. Geri yükleme durduruldu.");
                        operations.Add((targetPath, null, true));
                    }
                }
            }

            int restoredCount = 0;
            foreach (var operation in operations)
            {
                if (operation.Delete)
                {
                    File.Delete(operation.Target);
                    restoredCount++;
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(operation.Target)!);
                File.Copy(operation.Source!, operation.Target, overwrite: true);
                restoredCount++;
            }
            return restoredCount;
        }

        private static string ResolveDataPath(string root, string relativePath)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
            if (!fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Manifest dışı yol reddedildi: {relativePath}");
            return fullPath;
        }

        private static bool IsEnglishStringFile(string relativePath) =>
            Path.GetExtension(relativePath).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(relativePath).Contains("_English", StringComparison.OrdinalIgnoreCase);

        private static void WriteVerifiedOriginalIfAbsent(string destination, byte[] bytes, string relativePath)
        {
            string expectedHash = ComputeSha256(bytes);
            if (File.Exists(destination))
            {
                string existingHash = ComputeSha256(File.ReadAllBytes(destination));
                if (string.Equals(existingHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    return;
                // Farklı eski kayıt (oyun/CC güncellemesi, önceki çalıştırmanın provenance'ı) silinmez:
                // yanına zaman damgalı kopya olarak taşınır, yeni doğrulanmış içerik yazılır.
                File.Move(destination, destination + ".eski_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
                _ = relativePath;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.WriteAllBytes(destination, bytes);
        }

        internal static string ComputeSha256(byte[] bytes) =>
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }
}
