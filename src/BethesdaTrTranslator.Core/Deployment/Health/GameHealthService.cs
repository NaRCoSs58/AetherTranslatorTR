using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment.Health
{
    public enum HealthSeverity { Information, Warning, Critical }

    public sealed class HealthFinding
    {
        public HealthSeverity Severity { get; set; }
        public string Area { get; set; } = string.Empty;
        /// <summary>Ekranda gösterilen Türkçe alan adı.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string AreaLabel => Area switch
        {
            "Archive access" or "Archive signature" or "Archives" => "Arşivler",
            "Base plugin" => "Ana dosya",
            "Data" => "Data klasörü",
            "Executable" => "Oyun dosyası",
            "Extender DLL" => "Betik eklentisi",
            "Install" => "Kurulum",
            "Inventory" => "Dosya listesi",
            "Load order" => "Yükleme sırası",
            "Missing master" => "Eksik ana dosya",
            "Mod support" => "Mod desteği",
            "Plugin format" or "Plugins" => "Eklentiler",
            "Unreal packages" => "Oyun paketleri",
            _ => Area
        };
        public string Message { get; set; } = string.Empty;
        public string Recommendation { get; set; } = string.Empty;
        public string? Path { get; set; }
    }

    public sealed class GameHealthReport
    {
        public string GameType { get; set; } = string.Empty;
        public string GameName { get; set; } = string.Empty;
        public string InstallPath { get; set; } = string.Empty;
        public string GameVersion { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public bool IsDeepScan { get; set; }
        public List<HealthFinding> Findings { get; set; } = new();
    }

    public sealed class GameHealthCapabilities
    {
        public string SaveExtension { get; init; } = string.Empty;
        public string SaveFolderName { get; init; } = string.Empty;
        public string SaveFormatSupport { get; init; } = string.Empty;
        public bool HasServerOwnedSaves { get; init; }
        public bool PluginDependencyScanSupported { get; init; }
        public string RepairMethod { get; init; } = string.Empty;
    }

    public sealed class IntegrityFileRecord
    {
        public string RelativePath { get; set; } = string.Empty;
        public long Length { get; set; }
        public string Sha256 { get; set; } = string.Empty;
    }

    public sealed class IntegritySnapshot
    {
        public string GameType { get; set; } = string.Empty;
        public string InstallPath { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public bool IsOfficialReference { get; set; }
        public List<IntegrityFileRecord> Files { get; set; } = new();
    }

    /// <summary>Read-only diagnostics. A local inventory is explicitly not an official clean-file baseline.</summary>
    public static class GameHealthService
    {
        public static GameHealthCapabilities GetCapabilities(GameType type) => type switch
        {
            GameType.SkyrimSE => Local(".ess", "Skyrim Special Edition", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Steam > Özellikler > Yüklü Dosyalar > \"Dosya bütünlüğünü doğrula\". Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.SkyrimLE => Local(".ess", "Skyrim", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Steam > Özellikler > Yüklü Dosyalar > \"Dosya bütünlüğünü doğrula\". Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.SkyrimVR => Local(".ess", "Skyrim VR", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Oyunun mağazasındaki dosya doğrulamayı kullanın. Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.Fallout3 => Local(".fos", "Fallout3", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Steam > Özellikler > Yüklü Dosyalar > \"Dosya bütünlüğünü doğrula\". Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.FalloutNV => Local(".fos", "FalloutNV", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Steam > Özellikler > Yüklü Dosyalar > \"Dosya bütünlüğünü doğrula\". Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.OblivionClassic => Local(".ess", "Oblivion", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Steam > Özellikler > Yüklü Dosyalar > \"Dosya bütünlüğünü doğrula\". Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.OblivionRemastered => new GameHealthCapabilities
            {
                SaveFormatSupport = "Bu oyunun kayıt dosyaları incelenmez.",
                PluginDependencyScanSupported = false,
                RepairMethod = "Bethesda bu oyunda modları resmî olarak desteklemiyor. Onarım için mağazanın dosya doğrulamasını kullanın; çeviri kapalıdır."
            },
            GameType.Fallout4 => Local(".fos", "Fallout4", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Steam, Xbox ya da Epic uygulamasındaki dosya doğrulamayı kullanın. Türkçe yamayı ve modları etkileyebilir; önce yedek alın."),
            GameType.Fallout4VR => Local(".fos", "Fallout4VR", "Kayıtlar yalnızca okunur ve yedeklenir; bozuk kayıt onarımı yoktur.", true, "Oyunun mağazasındaki dosya doğrulamayı kullanın. Türkçe yamayı geri alabilir; önce yedek alın."),
            GameType.Fallout76 => new GameHealthCapabilities
            {
                HasServerOwnedSaves = true,
                SaveFormatSupport = "Karakter kayıtları sunucudadır; yerel kayıt kurtarma yoktur.",
                PluginDependencyScanSupported = true,
                RepairMethod = "Mağazanın dosya doğrulamasını kullanın. Hile koruması ve çevrimiçi güvenlik dosyalarına dokunmayın."
            },
            _ => new GameHealthCapabilities { SaveFormatSupport = "Desteklenmeyen oyun." }
        };

        private static GameHealthCapabilities Local(string extension, string folder, string saveSupport, bool plugins, string repair) => new()
        {
            SaveExtension = extension,
            SaveFolderName = folder,
            SaveFormatSupport = saveSupport,
            PluginDependencyScanSupported = plugins,
            RepairMethod = repair
        };

        public static GameHealthReport Analyze(GameProfile profile, string installPath, bool deep)
        {
            var report = new GameHealthReport
            {
                GameType = profile.GameType.ToString(),
                GameName = profile.DisplayName,
                InstallPath = Path.GetFullPath(installPath),
                IsDeepScan = deep
            };
            if (!Directory.Exists(installPath))
            {
                report.Findings.Add(Finding(HealthSeverity.Critical, "Install", "Oyun klasörü bulunamadı.", "Doğru kurulum klasörünü seçin."));
                return report;
            }

            if (profile.GameType == GameType.OblivionRemastered)
            {
                InspectRemasteredPakInventory(installPath, report);
                string? remasteredExe = profile.ExecutableNames.Select(n => Path.Combine(installPath, n)).FirstOrDefault(File.Exists);
                if (remasteredExe == null)
                    report.Findings.Add(Finding(HealthSeverity.Critical, "Executable", "Oblivion Remastered oyun dosyası bulunamadı.", "Oyunun kurulu olduğu klasörü seçin."));
                else
                {
                    var version = FileVersionInfo.GetVersionInfo(remasteredExe);
                    report.GameVersion = string.IsNullOrWhiteSpace(version.ProductVersion) ? version.FileVersion ?? "unknown" : version.ProductVersion;
                    report.Findings.Add(Finding(HealthSeverity.Information, "Executable", $"{Path.GetFileName(remasteredExe)} bulundu, sürüm {report.GameVersion}.", "Yalnızca sürüm okundu; oyun paketleri incelenmedi."));
                    report.Findings.Add(Finding(HealthSeverity.Warning, "Mod support", "Bethesda, Oblivion Remastered için resmî mod desteği vermiyor.", "Denetim yalnızca okur; yama, kurulum, eklenti taraması ve kayıt kurtarma kapalıdır."));
                }
                return report;
            }

            string? executable = profile.ExecutableNames.Select(n => Path.Combine(installPath, n)).FirstOrDefault(File.Exists);
            if (executable == null)
                report.Findings.Add(Finding(HealthSeverity.Critical, "Executable", "Oyunun .exe dosyası bulunamadı.", "Seçilen oyun klasörünü denetleyin; gerekirse mağazadan onarın."));
            else
            {
                var info = FileVersionInfo.GetVersionInfo(executable);
                report.GameVersion = string.IsNullOrWhiteSpace(info.ProductVersion) ? info.FileVersion ?? "unknown" : info.ProductVersion;
                report.Findings.Add(Finding(HealthSeverity.Information, "Executable", $"{Path.GetFileName(executable)} bulundu, sürüm {report.GameVersion}.", "Sürüm okundu; modlarla uyum denetlenmedi."));
            }

            string data = Path.Combine(installPath, "Data");
            if (!Directory.Exists(data))
                report.Findings.Add(Finding(HealthSeverity.Critical, "Data", "Oyunun Data klasörü yok.", "Kurulum klasörünü denetleyin ya da oyunu mağazadan onarın.", data));
            else
            {
                foreach (string basePlugin in profile.BasePluginNames)
                    if (!File.Exists(Path.Combine(data, basePlugin)))
                        report.Findings.Add(Finding(HealthSeverity.Critical, "Base plugin", $"Oyunun ana dosyası eksik: {basePlugin}.", "Oyunu mağazadaki dosya doğrulamayla onarın.", Path.Combine(data, basePlugin)));

                InspectArchives(data, profile.ArchiveExtension, report);
                InspectScriptExtenderLog(profile, report);
                if (deep) InspectPlugins(profile, installPath, report);
            }

            if (!report.Findings.Any())
                report.Findings.Add(Finding(HealthSeverity.Information, "Install", "Kurulumda temel bir sorun görülmedi.", "Bu denetim, mağazanın dosya doğrulamasının yerini tutmaz."));
            return report;
        }

        /// <summary>
        /// Mod/oyun sürüm uyumluluğu: F4SE/SKSE son açılış kaydında "yüklenemedi / sürümle uyumsuz / sürüm verisi yok"
        /// diyen eklenti DLL'lerini bulur. Salt okunur; hiçbir dosyaya dokunmaz.
        /// </summary>
        private static void InspectScriptExtenderLog(GameProfile profile, GameHealthReport report)
        {
            string? folder, sub, logName;
            switch (profile.GameType)
            {
                case GameType.Fallout4: folder = "Fallout4"; sub = "F4SE"; logName = "f4se.log"; break;
                case GameType.SkyrimSE: folder = "Skyrim Special Edition"; sub = "SKSE"; logName = "skse64.log"; break;
                case GameType.SkyrimVR: folder = "Skyrim VR"; sub = "SKSE"; logName = "sksevr.log"; break;
                case GameType.SkyrimLE: folder = "Skyrim"; sub = "SKSE"; logName = "skse.log"; break;
                default: return;
            }
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string logPath = Path.Combine(docs, "My Games", folder, sub, logName);
            if (!File.Exists(logPath)) return;
            try
            {
                var rx = new System.Text.RegularExpressions.Regex(
                    @"plugin\s+(?<n>[^\s(]+\.dll)\s*\(.*?\)\s*(?<why>disabled[^\r\n]*|no version data[^\r\n]*|couldn't load[^\r\n]*|failed[^\r\n]*|not loaded[^\r\n]*)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in File.ReadAllLines(logPath))
                {
                    var m = rx.Match(line);
                    if (!m.Success || !seen.Add(m.Groups["n"].Value)) continue;
                    string why = m.Groups["why"].Value.Trim();
                    bool noVersion = why.IndexOf("no version data", StringComparison.OrdinalIgnoreCase) >= 0;
                    report.Findings.Add(Finding(HealthSeverity.Warning, "Eklenti uyumu",
                        $"{m.Groups["n"].Value}: oyun/{sub} sürümüyle çalışmıyor ({why}).",
                        noVersion
                            ? "Bu DLL yüklenmiyor (genellikle eski ya da bu oyun sürümü için derlenmemiş). Modun yeni sürümünü kur ya da modu kaldır."
                            : "Oyun güncellenmiş olabilir; modun bu oyun sürümü için yeni sürümünü kur ya da modu kaldır.",
                        logPath));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void InspectRemasteredPakInventory(string installPath, GameHealthReport report)
        {
            string[] candidates =
            {
                Path.Combine(installPath, "OblivionRemastered", "Content", "Paks"),
                Path.Combine(installPath, "Content", "Paks")
            };
            string? pakDirectory = candidates.FirstOrDefault(Directory.Exists);
            if (pakDirectory == null)
            {
                report.Findings.Add(Finding(HealthSeverity.Information, "Unreal packages",
                    "Seçilen klasörde oyunun Paks klasörü bulunamadı.",
                    "Seçilen klasörün dışına bakılmaz."));
                return;
            }

            try
            {
                var files = Directory.GetFiles(pakDirectory, "*.pak", SearchOption.TopDirectoryOnly);
                long bytes = files.Sum(path => new FileInfo(path).Length);
                report.Findings.Add(Finding(HealthSeverity.Information, "Unreal packages",
                    $"{files.Length} .pak dosyası bulundu, toplam {bytes:N0} bayt.",
                    "Yalnızca dosya adları ve boyutları okundu; içerik incelenmedi."));
            }
            catch (Exception ex)
            {
                report.Findings.Add(Finding(HealthSeverity.Warning, "Unreal packages",
                    $"Paks klasörü okunamadı: {ex.Message}",
                    "Hiçbir dosya değiştirilmedi."));
            }
        }

        private static void InspectArchives(string data, string extension, GameHealthReport report)
        {
            string[] files;
            try { files = Directory.GetFiles(data, "*" + extension, SearchOption.TopDirectoryOnly); }
            catch (Exception ex)
            {
                report.Findings.Add(Finding(HealthSeverity.Warning, "Archives", $"Arşivler listelenemedi: {ex.Message}", "Klasör izinlerini denetleyin."));
                return;
            }
            int bad = 0;
            Span<byte> signature = stackalloc byte[4];
            foreach (string path in files)
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (stream.Length < 4 || stream.Read(signature) != 4 || !HasExpectedArchiveSignature(signature, extension))
                    {
                        bad++;
                        report.Findings.Add(Finding(HealthSeverity.Warning, "Archive signature", $"Tanınmayan ya da yarım kalmış {extension} arşivi: {Path.GetFileName(path)}.", "Yalnızca dosyanın başı denetlendi. Oyunu mağazadan onarın; arşivi güvenilmeyen bir kaynaktan almayın.", path));
                    }
                }
                catch (Exception ex) { report.Findings.Add(Finding(HealthSeverity.Warning, "Archive access", $"{Path.GetFileName(path)} okunamadı: {ex.Message}", "Dosyayı kullanan programları kapatıp yeniden deneyin.", path)); }
            }
            report.Findings.Add(Finding(bad == 0 ? HealthSeverity.Information : HealthSeverity.Warning, "Archives", $"{files.Length} {extension} arşivi denetlendi; {bad} tanesi bozuk ya da tanınmıyor.", "Yalnızca dosya başları denetlendi."));
        }

        internal static bool HasExpectedArchiveSignature(ReadOnlySpan<byte> bytes, string extension)
        {
            if (extension.Equals(".bsa", StringComparison.OrdinalIgnoreCase))
                return bytes.Length >= 4 && bytes[0] == (byte)'B' && bytes[1] == (byte)'S' && bytes[2] == (byte)'A' && bytes[3] == 0;
            if (extension.Equals(".ba2", StringComparison.OrdinalIgnoreCase))
                return bytes.Length >= 4 && bytes[0] == (byte)'B' && bytes[1] == (byte)'T' && bytes[2] == (byte)'D' && bytes[3] == (byte)'X';
            return false;
        }

        private static void InspectPlugins(GameProfile profile, string installPath, GameHealthReport report)
        {
            try
            {
                var plugins = PluginScanner.ScanPlugins(profile, installPath)
                    .Where(p => !p.IsTextCarrier).ToList(); // F4SE metin taşıyıcıları eklenti değildir
                var available = new HashSet<string>(plugins.Select(p => p.FileName), StringComparer.OrdinalIgnoreCase);
                var missing = new List<string>();
                int unreadable = 0;
                foreach (var plugin in plugins)
                {
                    try
                    {
                        foreach (string master in PluginRecordCodec.ReadMasterNames(plugin.FilePath, profile.GameType))
                            if (!available.Contains(master)) missing.Add($"{plugin.FileName} → {master}");
                    }
                    catch (InvalidDataException) { unreadable++; }
                    catch (EndOfStreamException) { unreadable++; }
                }
                foreach (string dependency in missing.Distinct(StringComparer.OrdinalIgnoreCase))
                    report.Findings.Add(Finding(HealthSeverity.Warning, "Missing master", dependency, "Gereken ana dosyayı mod yöneticinizden kurun ya da açın; yükleme sırası buradan değiştirilmez."));
                if (unreadable > 0)
                    report.Findings.Add(Finding(HealthSeverity.Warning, "Plugin format", $"{unreadable} eklenti okunamadı.", "Bu modları yeniden kurmayı deneyin; hiçbir dosya değiştirilmedi."));
                report.Findings.Add(Finding(HealthSeverity.Information, "Plugins", $"{plugins.Count} eklenti okundu. Eksik ana dosya: {missing.Distinct(StringComparer.OrdinalIgnoreCase).Count()}.", "Yalnızca bağımlılıklar denetlendi; yükleme sırası denetlenmedi."));
                InspectActivePluginList(profile.GameType, available, report);
                InspectScriptExtenderDlls(profile.GameType, installPath, report);
            }
            catch (Exception ex) { report.Findings.Add(Finding(HealthSeverity.Warning, "Plugins", $"Eklenti taraması tamamlanamadı: {ex.Message}", "Hiçbir eklenti değiştirilmedi.")); }
        }

        private static void InspectActivePluginList(GameType gameType, HashSet<string> available, GameHealthReport report)
        {
            string folder = gameType switch
            {
                GameType.SkyrimSE => "Skyrim Special Edition", GameType.SkyrimLE => "Skyrim", GameType.SkyrimVR => "Skyrim VR",
                GameType.Fallout3 => "Fallout3", GameType.FalloutNV => "FalloutNV", GameType.Fallout4 => "Fallout4",
                GameType.Fallout4VR => "Fallout4VR", GameType.Fallout76 => "Fallout76", GameType.OblivionClassic => "Oblivion", _ => string.Empty
            };
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), folder);
            string pluginsFile = Path.Combine(root, "plugins.txt");
            string orderFile = Path.Combine(root, "loadorder.txt");
            if (!File.Exists(pluginsFile) && !File.Exists(orderFile))
            {
                report.Findings.Add(Finding(HealthSeverity.Information, "Load order", "Yükleme sırası dosyası bulunamadı; MO2/Vortex sırayı kendi profilinde tutuyor olabilir.", "Mod yöneticinizdeki etkin profili denetleyin."));
                return;
            }
            if (File.Exists(pluginsFile))
            {
                string[] enabled = File.ReadAllLines(pluginsFile).Select(line => line.Trim())
                    .Where(line => line.StartsWith('*')).Select(line => line.TrimStart('*').Trim())
                    .Where(line => line.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) || line.EndsWith(".esp", StringComparison.OrdinalIgnoreCase) || line.EndsWith(".esl", StringComparison.OrdinalIgnoreCase)).ToArray();
                foreach (string missing in enabled.Where(name => !available.Contains(name)))
                    report.Findings.Add(Finding(HealthSeverity.Warning, "Load order", $"Açık görünen eklenti bulunamadı: {missing}.", "Mod yöneticinizde doğru profilin açık olduğunu denetleyin; hiçbir dosya değiştirilmedi."));
                report.Findings.Add(Finding(HealthSeverity.Information, "Load order", $"plugins.txt içinde {enabled.Length} açık eklenti var.", "Kesin sıralama için mod yöneticinize bakın.", pluginsFile));
            }
            if (File.Exists(orderFile))
                report.Findings.Add(Finding(HealthSeverity.Information, "Load order", $"loadorder.txt bulundu ({File.ReadAllLines(orderFile).Length} satır).", "Sıralamayı mod yöneticinizden denetleyin.", orderFile));
        }

        private static void InspectScriptExtenderDlls(GameType gameType, string installPath, GameHealthReport report)
        {
            string extender = gameType switch
            {
                GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR => "SKSE",
                GameType.Fallout4 or GameType.Fallout4VR => "F4SE",
                GameType.Fallout3 => "FOSE",
                GameType.FalloutNV => "NVSE",
                GameType.OblivionClassic => "OBSE",
                _ => string.Empty
            };
            if (extender.Length == 0) return;
            string folder = Path.Combine(installPath, "Data", extender, "Plugins");
            if (!Directory.Exists(folder)) return;
            var dlls = Directory.GetFiles(folder, "*.dll", SearchOption.TopDirectoryOnly);
            foreach (string dll in dlls)
            {
                var version = FileVersionInfo.GetVersionInfo(dll);
                string value = string.IsNullOrWhiteSpace(version.ProductVersion) ? version.FileVersion ?? "bilinmiyor" : version.ProductVersion;
                report.Findings.Add(Finding(HealthSeverity.Information, "Extender DLL", $"{Path.GetFileName(dll)} sürümü: {value}.", "Oyun sürümünüzle uyumunu mod sayfasından denetleyin.", dll));
            }
        }

        public static IntegritySnapshot CreateInventory(GameType gameType, string installPath, Action<int, string>? progress = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var snapshot = new IntegritySnapshot { GameType = gameType.ToString(), InstallPath = Path.GetFullPath(installPath) };
            if (!Directory.Exists(installPath)) throw new DirectoryNotFoundException(installPath);
            var paths = EnumerateFilesWithoutFollowingReparsePoints(installPath).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string path = paths[i];
                try
                {
                    var info = new FileInfo(path);
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1024 * 128, FileOptions.SequentialScan);
                    using var hasher = SHA256.Create();
                    string hash = Convert.ToHexString(hasher.ComputeHash(stream));
                    snapshot.Files.Add(new IntegrityFileRecord { RelativePath = Path.GetRelativePath(installPath, path), Length = info.Length, Sha256 = hash });
                }
                catch (Exception ex) { snapshot.Files.Add(new IntegrityFileRecord { RelativePath = Path.GetRelativePath(installPath, path), Length = -1, Sha256 = "UNREADABLE:" + ex.GetType().Name }); }
                if (i % 32 == 0) progress?.Invoke(paths.Length == 0 ? 100 : (i * 100 / paths.Length), Path.GetFileName(path));
            }
            progress?.Invoke(100, "Complete");
            return snapshot;
        }

        public static IReadOnlyList<HealthFinding> CompareInventories(IntegritySnapshot baseline, IntegritySnapshot current)
        {
            var findings = new List<HealthFinding>();
            if (!Path.GetFullPath(baseline.InstallPath).Equals(Path.GetFullPath(current.InstallPath), StringComparison.OrdinalIgnoreCase) || baseline.GameType != current.GameType)
                return new[] { Finding(HealthSeverity.Critical, "Inventory", "Karşılaştırılan listeler farklı oyunlara ait.", "Aynı oyunun listelerini karşılaştırın.") };
            var before = baseline.Files.ToDictionary(x => x.RelativePath, StringComparer.OrdinalIgnoreCase);
            var after = current.Files.ToDictionary(x => x.RelativePath, StringComparer.OrdinalIgnoreCase);
            foreach (var item in before)
            {
                if (!after.TryGetValue(item.Key, out var now)) findings.Add(Finding(HealthSeverity.Warning, "Inventory", $"Önceki listeye göre dosya silinmiş: {item.Key}", "Gerekirse oyunu mağazadan onarın."));
                else if (item.Value.Length != now.Length || !item.Value.Sha256.Equals(now.Sha256, StringComparison.OrdinalIgnoreCase))
                    findings.Add(Finding(HealthSeverity.Warning, "Inventory", $"Önceki listeye göre dosya değişmiş: {item.Key}", "Değişiklik, dosyanın bozuk olduğu anlamına gelmez."));
            }
            foreach (var item in after.Keys.Except(before.Keys, StringComparer.OrdinalIgnoreCase)) findings.Add(Finding(HealthSeverity.Information, "Inventory", $"Önceki listeye göre yeni dosya: {item}", "Güncelleme, mod ya da kendi dosyanız olabilir."));
            if (findings.Count == 0) findings.Add(Finding(HealthSeverity.Information, "Inventory", "Önceki listeye göre değişiklik yok.", "Bu, resmî dosya doğrulamanın yerini tutmaz."));
            return findings;
        }

        public static string SaveReport(GameHealthReport report, string appDataRoot)
        {
            string scope = GameDataIsolation.GetScopeRoot(Enum.Parse<GameType>(report.GameType), report.InstallPath, appDataRoot);
            string dir = Path.Combine(scope, "HealthReports");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, report.CreatedUtc.ToString("yyyyMMdd_HHmmss_fff") + ".json");
            File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            return path;
        }

        public static string SaveInventory(IntegritySnapshot snapshot, string appDataRoot)
        {
            string scope = GameDataIsolation.GetScopeRoot(Enum.Parse<GameType>(snapshot.GameType), snapshot.InstallPath, appDataRoot);
            string dir = Path.Combine(scope, "HealthReports");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "integrity_" + snapshot.CreatedUtc.ToString("yyyyMMdd_HHmmss_fff") + ".json");
            if (File.Exists(path)) path = Path.Combine(dir, "integrity_" + snapshot.CreatedUtc.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = false }), new UTF8Encoding(false));
            return path;
        }

        public static IntegritySnapshot? LoadInventory(GameType gameType, string installPath, string appDataRoot)
        {
            string scope = GameDataIsolation.GetScopeRoot(gameType, installPath, appDataRoot);
            string dir = Path.Combine(scope, "HealthReports");
            try
            {
                if (!Directory.Exists(dir)) return null;
                return Directory.GetFiles(dir, "integrity_*.json", SearchOption.TopDirectoryOnly)
                    .Select(path => { try { return JsonSerializer.Deserialize<IntegritySnapshot>(File.ReadAllText(path)); } catch { return null; } })
                    .Where(snapshot => snapshot != null && snapshot.GameType == gameType.ToString() && Path.GetFullPath(snapshot.InstallPath).Equals(Path.GetFullPath(installPath), StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(snapshot => snapshot!.CreatedUtc).FirstOrDefault();
            }
            catch { return null; }
        }

        private static IEnumerable<string> EnumerateFilesWithoutFollowingReparsePoints(string root)
        {
            var pending = new Stack<string>();
            pending.Push(Path.GetFullPath(root));
            while (pending.Count > 0)
            {
                string dir = pending.Pop();
                IEnumerable<string> entries;
                try { entries = Directory.EnumerateFileSystemEntries(dir).ToArray(); }
                catch { continue; }
                foreach (string entry in entries)
                {
                    FileAttributes attributes;
                    try { attributes = File.GetAttributes(entry); } catch { continue; }
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        if (Path.GetFileName(entry).Equals("BethesdaTrTranslator_Backups", StringComparison.OrdinalIgnoreCase)) continue;
                        pending.Push(entry);
                    }
                    else yield return entry;
                }
            }
        }

        private static HealthFinding Finding(HealthSeverity severity, string area, string message, string recommendation, string? path = null) =>
            new() { Severity = severity, Area = area, Message = message, Recommendation = recommendation, Path = path };
    }
}
