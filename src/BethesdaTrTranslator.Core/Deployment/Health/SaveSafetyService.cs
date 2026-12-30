using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment.Health
{
    public sealed class SaveFileRecord
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public long Length { get; set; }
        public DateTime LastWriteUtc { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public string Assessment { get; set; } = string.Empty;
    }

    public sealed class SaveAnalysisReport
    {
        public string GameType { get; set; } = string.Empty;
        public string InstallPath { get; set; } = string.Empty;
        public string SaveDirectory { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public string FormatLimit { get; set; } = string.Empty;
        public List<SaveFileRecord> Files { get; set; } = new();
        public List<string> Findings { get; set; } = new();
    }

    public sealed class SaveBackupManifest
    {
        public string BackupId { get; set; } = string.Empty;
        public string GameType { get; set; } = string.Empty;
        public string InstallPath { get; set; } = string.Empty;
        public string SourceSaveDirectory { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
        public List<SaveFileRecord> Files { get; set; } = new();
        public bool Automatic { get; set; } // eski ve elle alınan yedeklerde false; yalnız true olanlar silinebilir
    }

    /// <summary>Save operations only read originals. Restores are staged outside the game's save folder.</summary>
    public static class SaveSafetyService
    {
        private static readonly string[] CompanionExtensions = { ".skse", ".bak", ".f4se", ".nvse", ".obse" };
        private static readonly object AutoLock = new();

        private static bool IsSaveFile(string path, string extension) =>
            Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase) ||
            CompanionExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Oyundan ya da mod kaldırmadan önce alınan yedek. Kayıt yoksa ya da son yedekten beri değişmediyse null döner.
        /// Yalnız otomatik yedeklerin en yeni <paramref name="keep"/> tanesi tutulur.
        /// </summary>
        public static SaveBackupManifest? AutoBackup(GameType type, string installPath, string appDataRoot, string? documentsRoot = null, int keep = 10)
        {
            lock (AutoLock)
            {
                string? directory = GetSaveDirectory(type, documentsRoot);
                if (directory == null || !Directory.Exists(directory)) return null;
                string extension = GameHealthService.GetCapabilities(type).SaveExtension;
                var saves = new DirectoryInfo(directory).GetFiles().Where(f => IsSaveFile(f.Name, extension)).ToList();
                if (!saves.Any(f => f.Extension.Equals(extension, StringComparison.OrdinalIgnoreCase))) return null;
                var last = ListBackups(type, installPath, appDataRoot).FirstOrDefault();
                if (last != null && last.Files.Count == saves.Count && saves.All(f => last.Files.Any(b =>
                        b.FileName.Equals(f.Name, StringComparison.OrdinalIgnoreCase) && b.Length == f.Length && b.LastWriteUtc == f.LastWriteTimeUtc)))
                    return null;

                var made = CreateBackup(type, installPath, appDataRoot, documentsRoot, automatic: true);
                try
                {
                    string root = Path.Combine(GameDataIsolation.GetScopeRoot(type, installPath, appDataRoot), "SaveBackups");
                    foreach (var old in ListBackups(type, installPath, appDataRoot).Where(m => m.Automatic).Skip(keep))
                        if (old.BackupId.Length > 0 && Path.GetFileName(old.BackupId).Equals(old.BackupId, StringComparison.Ordinal) && !old.BackupId.StartsWith('.'))
                            Directory.Delete(Path.Combine(root, old.BackupId), recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // eski yedek kalırsa sonraki seferde silinir
                return made;
            }
        }

        public static string? GetSaveDirectory(GameType type, string? documentsRoot = null)
        {
            var capability = GameHealthService.GetCapabilities(type);
            if (capability.HasServerOwnedSaves || string.IsNullOrWhiteSpace(capability.SaveFolderName)) return null;
            string documents = documentsRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(documents, "My Games", capability.SaveFolderName, "Saves");
        }

        public static SaveAnalysisReport Analyze(GameType type, string installPath, string? documentsRoot = null)
        {
            var cap = GameHealthService.GetCapabilities(type);
            string? directory = GetSaveDirectory(type, documentsRoot);
            var report = new SaveAnalysisReport
            {
                GameType = type.ToString(),
                InstallPath = Path.GetFullPath(installPath),
                SaveDirectory = directory ?? string.Empty,
                FormatLimit = cap.SaveFormatSupport
            };
            if (cap.HasServerOwnedSaves)
            {
                report.Findings.Add("Fallout 76 karakter kayıtları sunucu tarafındadır; yerel Save taraması veya kurtarması yapılmadı.");
                return report;
            }
            if (directory == null || !Directory.Exists(directory))
            {
                report.Findings.Add("Yerel Save klasörü bulunamadı; hiçbir dosya değiştirilmedi.");
                return report;
            }

            string extension = cap.SaveExtension;
            var saves = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                .Where(p => IsSaveFile(p, extension))
                .OrderByDescending(p => { try { return File.GetLastWriteTimeUtc(p); } catch { return DateTime.MinValue; } }).ToArray();
            if (saves.Length == 0) report.Findings.Add("Klasörde tanınan Save veya yardımcı kayıt dosyası yok.");
            foreach (string path in saves)
            {
                FileInfo info;
                try
                {
                    info = new FileInfo(path);
                    bool reparse = (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
                    if (reparse)
                    {
                        report.Files.Add(new SaveFileRecord { FileName = Path.GetFileName(path), FullPath = path, Length = info.Length, LastWriteUtc = info.LastWriteTimeUtc, Sha256 = "UNREADABLE:ReparsePoint", Assessment = "Bağlantı/reparse dosyası; hedefi takip edilmedi." });
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    report.Files.Add(new SaveFileRecord { FileName = Path.GetFileName(path), FullPath = path, Length = -1, Sha256 = "UNREADABLE:" + ex.GetType().Name, Assessment = "Dosya özellikleri okunamadı; özgün kayıt korunmuştur." });
                    continue;
                }
                string assessment = info.Length == 0 ? "Boş dosya; geçerli kayıt olduğuna dair kanıt yok." : "Dosya okunabilir; oyun içi yapısal doğrulama desteklenmiyor.";
                string hash;
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var hasher = SHA256.Create();
                    hash = Convert.ToHexString(hasher.ComputeHash(stream));
                }
                catch (Exception ex) { hash = "UNREADABLE:" + ex.GetType().Name; assessment = "Okunamadı; özgün dosya korunmuştur."; }
                report.Files.Add(new SaveFileRecord
                {
                    FileName = Path.GetFileName(path),
                    FullPath = path,
                    Length = info.Exists ? info.Length : -1,
                    LastWriteUtc = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue,
                    Sha256 = hash,
                    Assessment = assessment
                });
            }
            foreach (var group in report.Files.Where(f => !f.Sha256.StartsWith("UNREADABLE:", StringComparison.Ordinal))
                         .GroupBy(f => f.Sha256, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                report.Findings.Add($"Aynı SHA-256 değerine sahip {group.Count()} dosya bulundu ({string.Join(", ", group.Select(f => f.FileName))}); bu eşleşme kayıtların oyun içinde sağlam olduğunu kanıtlamaz.");
            return report;
        }

        public static SaveBackupManifest CreateBackup(GameType type, string installPath, string appDataRoot, string? documentsRoot = null, bool automatic = false)
        {
            var report = Analyze(type, installPath, documentsRoot);
            if (string.IsNullOrWhiteSpace(report.SaveDirectory) || !Directory.Exists(report.SaveDirectory))
                throw new DirectoryNotFoundException("Save klasörü bulunamadı; yedekleme yapılmadı.");
            string saveExtension = GameHealthService.GetCapabilities(type).SaveExtension;
            if (!report.Files.Any(f => Path.GetExtension(f.FileName).Equals(saveExtension, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Yedeklenecek {saveExtension} ana Save dosyası bulunamadı.");
            if (report.Files.Any(f => f.Sha256.StartsWith("UNREADABLE:", StringComparison.Ordinal)))
                throw new IOException("En az bir Save dosyası okunamadı; yedekleme güvenli biçimde durduruldu.");

            string scope = GameDataIsolation.GetScopeRoot(type, installPath, appDataRoot);
            string root = Path.Combine(scope, "SaveBackups");
            Directory.CreateDirectory(root);
            string id = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string destination = Path.Combine(root, id);
            Directory.CreateDirectory(destination);
            try
            {
                var manifest = new SaveBackupManifest
                {
                    BackupId = id,
                    GameType = type.ToString(),
                    InstallPath = Path.GetFullPath(installPath),
                    SourceSaveDirectory = report.SaveDirectory,
                    CreatedUtc = DateTime.UtcNow,
                    Automatic = automatic
                };
                foreach (var record in report.Files)
                {
                    var before = new FileInfo(record.FullPath);
                    string fileDestination = Path.Combine(destination, record.FileName);
                    File.Copy(record.FullPath, fileDestination, overwrite: false);
                    var after = new FileInfo(record.FullPath);
                    string copyHash;
                    using (var copy = new FileStream(fileDestination, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        using var hasher = SHA256.Create();
                        copyHash = Convert.ToHexString(hasher.ComputeHash(copy));
                    }
                    if (before.Length != after.Length || before.LastWriteTimeUtc != after.LastWriteTimeUtc ||
                        !copyHash.Equals(record.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new IOException($"Save yedekleme sırasında değişti veya kopya doğrulanamadı: {record.FileName}");
                    manifest.Files.Add(new SaveFileRecord
                    {
                        FileName = record.FileName,
                        Length = record.Length,
                        LastWriteUtc = record.LastWriteUtc,
                        Sha256 = record.Sha256,
                        Assessment = "Hash verified copy"
                    });
                }
                File.WriteAllText(Path.Combine(destination, "save_backup_manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                return manifest;
            }
            catch
            {
                if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true);
                throw;
            }
        }

        public static IReadOnlyList<SaveBackupManifest> ListBackups(GameType type, string installPath, string appDataRoot)
        {
            string root = Path.Combine(GameDataIsolation.GetScopeRoot(type, installPath, appDataRoot), "SaveBackups");
            if (!Directory.Exists(root)) return Array.Empty<SaveBackupManifest>();
            return Directory.GetFiles(root, "save_backup_manifest.json", SearchOption.AllDirectories)
                .Select(path => { try { return JsonSerializer.Deserialize<SaveBackupManifest>(File.ReadAllText(path)); } catch { return null; } })
                .Where(m => m != null && m.GameType == type.ToString() && Path.GetFullPath(m.InstallPath).Equals(Path.GetFullPath(installPath), StringComparison.OrdinalIgnoreCase))
                .Cast<SaveBackupManifest>().OrderByDescending(m => m.CreatedUtc).ToArray();
        }

        /// <summary>Copies a verified backup to a new recovery folder; never writes to the game Save directory.</summary>
        public static string RestoreToSeparateFolder(GameType type, string installPath, string appDataRoot, string backupId, string recoveryRoot)
        {
            string scope = GameDataIsolation.GetScopeRoot(type, installPath, appDataRoot);
            string? saves = GetSaveDirectory(type);
            if (!string.IsNullOrWhiteSpace(saves) && Directory.Exists(saves))
            {
                string rootPath = Path.GetFullPath(recoveryRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string savePath = Path.GetFullPath(saves).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (rootPath.StartsWith(savePath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Kurtarma kopyası oyun Save klasörünün içine çıkarılamaz; orijinal kayıtların güvenli ayrımı korunur.");
            }
            string backupRoot = Path.GetFullPath(Path.Combine(scope, "SaveBackups"));
            string backupDir = Path.GetFullPath(Path.Combine(backupRoot, backupId));
            if (!backupDir.StartsWith(backupRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Yedek yolu oyun kapsamının dışına çıkıyor.");
            string manifestPath = Path.Combine(backupDir, "save_backup_manifest.json");
            if (!File.Exists(manifestPath)) throw new FileNotFoundException("Yedek manifesti bulunamadı.", manifestPath);
            var manifest = JsonSerializer.Deserialize<SaveBackupManifest>(File.ReadAllText(manifestPath)) ?? throw new InvalidDataException("Yedek manifesti okunamadı.");
            if (manifest.GameType != type.ToString() || !Path.GetFullPath(manifest.InstallPath).Equals(Path.GetFullPath(installPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Save yedeği başka oyun veya kurulum için oluşturulmuş.");

            Directory.CreateDirectory(recoveryRoot);
            string destination = Path.Combine(Path.GetFullPath(recoveryRoot), $"{type}_{manifest.BackupId}");
            if (Directory.Exists(destination)) throw new IOException("Kurtarma hedefi zaten var; hiçbir dosya üzerine yazılmadı.");
            Directory.CreateDirectory(destination);
            try
            {
                foreach (var file in manifest.Files)
                {
                    string name = Path.GetFileName(file.FileName);
                    if (!name.Equals(file.FileName, StringComparison.Ordinal)) throw new InvalidDataException("Yedek manifestinde güvenli olmayan dosya adı var.");
                    string source = Path.Combine(backupDir, name);
                    if (!File.Exists(source)) throw new FileNotFoundException("Yedek dosyası eksik.", source);
                    using var stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
                    using var hasher = SHA256.Create();
                    string hash = Convert.ToHexString(hasher.ComputeHash(stream));
                    if (!hash.Equals(file.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException($"Yedek hash doğrulaması başarısız: {name}");
                    File.Copy(source, Path.Combine(destination, name), overwrite: false);
                }
                File.WriteAllText(Path.Combine(destination, "RECOVERY_README.txt"), "Bu klasör doğrulanmış ayrı Save kopyasıdır. Oyun Save klasörüne otomatik kurulmadı; orijinal kayıtlar değiştirilmedi.");
                return destination;
            }
            catch
            {
                if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true);
                throw;
            }
        }
    }
}
