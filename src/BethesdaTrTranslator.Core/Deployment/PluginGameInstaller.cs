using System.Text.Json;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class PluginInstallResult
    {
        public bool Success { get; set; }
        public int Copied { get; set; }
        public string BackupDirectory { get; set; } = string.Empty;
        public string RestoreBatPath { get; set; } = string.Empty;
        public string Error { get; set; } = string.Empty;
    }

    /// <summary>
    /// Metni .esm/.esp içinde taşıyan oyunlar (Fallout 3 / New Vegas / Oblivion) için yedekli kurulum.
    /// Çevrilmiş eklentileri ve font/doku dosyalarını oyunun Data klasörüne kopyalar; değiştirilen her dosyanın
    /// orijinali önce yedeklenir. ESM/ESP "son değiştirilme" tarihleri korunur çünkü bu oyunlar ana dosya
    /// yükleme sırasını tarihe göre belirler; tarih değişirse oyun açılmaz.
    /// </summary>
    public static class PluginGameInstaller
    {
        private sealed class Record
        {
            public string Path { get; set; } = string.Empty;
            public bool Existed { get; set; }
            public long OriginalLength { get; set; }
            public DateTime OriginalWriteUtc { get; set; }
        }

        private sealed class Manifest
        {
            public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
            public string GameDataPath { get; set; } = string.Empty;
            public List<Record> Files { get; set; } = new();
        }

        private static bool IsPlugin(string rel) =>
            rel.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".esp", StringComparison.OrdinalIgnoreCase);

        public static PluginInstallResult Install(string outputFolder, string gameInstallPath, string appDataRoot, Action<string>? log = null)
        {
            var result = new PluginInstallResult();
            try
            {
                string data = System.IO.Path.Combine(gameInstallPath, "Data");
                if (!Directory.Exists(outputFolder)) { result.Error = "Çıktı klasörü bulunamadı."; return result; }
                if (!Directory.Exists(data)) { result.Error = "Oyunun Data klasörü bulunamadı."; return result; }

                var files = new List<string>();
                foreach (string full in Directory.EnumerateFiles(outputFolder, "*", SearchOption.AllDirectories))
                {
                    string rel = System.IO.Path.GetRelativePath(outputFolder, full);
                    string name = System.IO.Path.GetFileName(rel);
                    if (name.StartsWith("Aether_", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                    bool rootFile = rel.IndexOf(System.IO.Path.DirectorySeparatorChar) < 0;
                    if (rootFile && name.StartsWith("Credits", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    { files.Add(rel); continue; }
                    if (IsPlugin(rel) && rel.IndexOf(System.IO.Path.DirectorySeparatorChar) < 0 || rel.StartsWith("textures" + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                        || rel.StartsWith("menus" + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        files.Add(rel);
                }
                if (files.Count == 0) { result.Error = "Kurulacak dosya bulunamadı."; return result; }

                string backupDir = System.IO.Path.Combine(appDataRoot, "ModBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_plugin_oyun");
                string backupData = System.IO.Path.Combine(backupDir, "Data");
                Directory.CreateDirectory(backupData);
                var manifest = new Manifest { GameDataPath = data };

                // 1) Önce tüm orijinalleri yedekle (hiçbir şey yazmadan).
                foreach (string rel in files)
                {
                    string target = System.IO.Path.Combine(data, rel);
                    var rec = new Record { Path = rel, Existed = File.Exists(target) };
                    if (rec.Existed)
                    {
                        var fi = new FileInfo(target);
                        rec.OriginalLength = fi.Length;
                        rec.OriginalWriteUtc = fi.LastWriteTimeUtc;
                        string b = System.IO.Path.Combine(backupData, rel);
                        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(b)!);
                        File.Copy(target, b, overwrite: false);
                        File.SetLastWriteTimeUtc(b, rec.OriginalWriteUtc);
                    }
                    manifest.Files.Add(rec);
                }
                File.WriteAllText(System.IO.Path.Combine(backupDir, "manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                log?.Invoke($"Yedek alındı: {backupDir}");

                // 2) Kopyala; ESM/ESP tarihini koru.
                foreach (var rec in manifest.Files)
                {
                    string src = System.IO.Path.Combine(outputFolder, rec.Path);
                    string dst = System.IO.Path.Combine(data, rec.Path);
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dst)!);
                    File.Copy(src, dst, overwrite: true);
                    if (IsPlugin(rec.Path) && rec.Existed) File.SetLastWriteTimeUtc(dst, rec.OriginalWriteUtc);
                    result.Copied++;
                }

                result.BackupDirectory = backupDir;
                result.RestoreBatPath = WriteRestoreScript(backupDir);
                result.Success = true;
                return result;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                result.Error = ex.Message;
                return result;
            }
        }

        /// <summary>
        /// Çeviriden önce oyunun ESM/ESP dosyalarını İLK yedekteki orijinal İngilizce hallerine döndürür.
        /// Böylece çeviri hep orijinal İngilizceden yapılır; daha önce kurulmuş Türkçe dosya kaynak alınmaz
        /// (aksi halde yarım kalan İngilizce satırlar "değişmeden onaylı" sayılıp atlanır). Yedek yoksa dokunmaz.
        /// </summary>
        public static (int restored, string backup) RestoreEnglishOriginals(string gameInstallPath, string appDataRoot)
        {
            try
            {
                string data = System.IO.Path.Combine(gameInstallPath, "Data");
                string root = System.IO.Path.Combine(appDataRoot, "ModBackups");
                if (!Directory.Exists(root)) return (0, string.Empty);
                foreach (string dir in Directory.GetDirectories(root, "*_plugin_oyun").OrderBy(d => System.IO.Path.GetFileName(d), StringComparer.Ordinal))
                {
                    string mf = System.IO.Path.Combine(dir, "manifest.json");
                    if (!File.Exists(mf)) continue;
                    var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(mf));
                    if (manifest == null || !string.Equals(System.IO.Path.GetFullPath(manifest.GameDataPath).TrimEnd('\\'), System.IO.Path.GetFullPath(data).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        continue;
                    int n = 0;
                    foreach (var rec in manifest.Files.Where(r => r.Existed && IsPlugin(r.Path)))
                    {
                        string b = System.IO.Path.Combine(dir, "Data", rec.Path);
                        string dst = System.IO.Path.Combine(data, rec.Path);
                        if (!File.Exists(b)) continue;
                        if (File.Exists(dst) && new FileInfo(dst).Length == new FileInfo(b).Length && File.ReadAllBytes(dst).AsSpan().SequenceEqual(File.ReadAllBytes(b))) continue;
                        File.Copy(b, dst, overwrite: true);
                        File.SetLastWriteTimeUtc(dst, rec.OriginalWriteUtc);
                        n++;
                    }
                    return (n, dir); // yalnızca en eski (orijinal) yedek
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            return (0, string.Empty);
        }

        public static (int restored, string error) Restore(string backupDir)
        {
            try
            {
                var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(System.IO.Path.Combine(backupDir, "manifest.json")));
                if (manifest == null) return (0, "Yedek listesi okunamadı.");
                int n = 0;
                foreach (var rec in manifest.Files)
                {
                    string dst = System.IO.Path.Combine(manifest.GameDataPath, rec.Path);
                    string b = System.IO.Path.Combine(backupDir, "Data", rec.Path);
                    if (rec.Existed && File.Exists(b))
                    {
                        File.Copy(b, dst, overwrite: true);
                        if (IsPlugin(rec.Path)) File.SetLastWriteTimeUtc(dst, rec.OriginalWriteUtc);
                        n++;
                    }
                    else if (!rec.Existed && File.Exists(dst)) { File.Delete(dst); n++; }
                }
                return (n, string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return (0, ex.Message);
            }
        }

        private static string WriteRestoreScript(string backupDir)
        {
            string ps = System.IO.Path.Combine(backupDir, "Aether_Geri_Al.ps1");
            File.WriteAllText(ps,
@"$ErrorActionPreference='Stop'
$b=$PSScriptRoot; $m=Get-Content (Join-Path $b 'manifest.json') -Raw | ConvertFrom-Json
foreach($r in $m.Files){ $dst=Join-Path $m.GameDataPath $r.Path; $src=Join-Path (Join-Path $b 'Data') $r.Path
  if($r.Existed -and (Test-Path -LiteralPath $src)){ Copy-Item -LiteralPath $src -Destination $dst -Force; if($r.Path -match '\.(esm|esp)$'){ (Get-Item -LiteralPath $dst).LastWriteTimeUtc=[datetime]$r.OriginalWriteUtc } }
  elseif(-not $r.Existed -and (Test-Path -LiteralPath $dst)){ Remove-Item -LiteralPath $dst -Force } }
Write-Host 'Orijinal dosyalar geri yüklendi.'
", new System.Text.UTF8Encoding(true));
            string bat = System.IO.Path.Combine(backupDir, "Aether_Geri_Al.bat");
            File.WriteAllText(bat, "@echo off\r\npowershell -NoProfile -ExecutionPolicy Bypass -File \"%~dp0Aether_Geri_Al.ps1\"\r\npause\r\n");
            return bat;
        }
    }
}
