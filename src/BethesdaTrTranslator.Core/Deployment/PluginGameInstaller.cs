using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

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
        internal sealed class Record
        {
            public string Path { get; set; } = string.Empty;
            public bool Existed { get; set; }
            public long OriginalLength { get; set; }
            public DateTime OriginalWriteUtc { get; set; }
            // SHA-256 of the backed-up original and of the file we wrote. Empty in manifests from older versions.
            public string OriginalSha256 { get; set; } = string.Empty;
            public string InstalledSha256 { get; set; } = string.Empty;
        }

        private static string Sha(byte[] b) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b));

        private static bool SameUtc(DateTime a, DateTime b) => a.ToUniversalTime() == b.ToUniversalTime();

        /// <summary>
        /// True when the file at <paramref name="dst"/> is still what we installed (or already the original), i.e. the
        /// user / Vortex / MO2 did not update it afterwards. Old manifests without hashes fall back to the plugin date,
        /// which we always reset to the original on install (a mod update changes it).
        /// </summary>
        private static bool StillOurs(Record rec, string dst)
        {
            string cur = Sha(File.ReadAllBytes(dst));
            if (!string.IsNullOrEmpty(rec.InstalledSha256))
                return string.Equals(cur, rec.InstalledSha256, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(cur, rec.OriginalSha256, StringComparison.OrdinalIgnoreCase);
            if (IsPlugin(rec.Path) && rec.Existed)
                return SameUtc(File.GetLastWriteTimeUtc(dst), rec.OriginalWriteUtc);
            return true; // legacy non-plugin record: previous behaviour
        }

        internal sealed class Manifest
        {
            public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
            public string GameDataPath { get; set; } = string.Empty;
            public List<Record> Files { get; set; } = new();
        }

        private static bool IsPlugin(string rel) =>
            rel.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".esp", StringComparison.OrdinalIgnoreCase);

        public static PluginInstallResult Install(string outputFolder, string gameInstallPath, string appDataRoot, Action<string>? log = null, GameType? game = null, string? localAppData = null)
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
                        || rel.StartsWith("fonts" + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) // Oblivion yazı tipleri: kurulmazsa İ ı ş ğ kutucuk çıkar
                        || rel.StartsWith("menus" + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        files.Add(rel);
                }
                if (files.Count == 0) { result.Error = "Kurulacak dosya bulunamadı."; return result; }

                string backupDir = System.IO.Path.Combine(appDataRoot, "ModBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_plugin_oyun");
                string backupData = System.IO.Path.Combine(backupDir, "Data");
                Directory.CreateDirectory(backupData);
                var manifest = new Manifest { GameDataPath = data };

                string? banned = files.FirstOrDefault(f => ForbiddenTranslations.Found(File.ReadAllBytes(System.IO.Path.Combine(outputFolder, f)), game));
                if (banned != null) { result.Error = "Yasak çeviri (İngiliz Milletler Topluluğu) bulundu, hiçbir dosya kurulmadı: " + banned; return result; }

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
                        byte[] orig = File.ReadAllBytes(target);
                        File.Copy(target, b, overwrite: false);
                        File.SetLastWriteTimeUtc(b, rec.OriginalWriteUtc);
                        // Verify the copy; an unreadable/different backup must never become a restore source.
                        byte[] saved;
                        try { saved = File.ReadAllBytes(b); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { saved = Array.Empty<byte>(); }
                        if (!saved.AsSpan().SequenceEqual(orig))
                        {
                            try { File.Delete(b); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                            throw new IOException("Yedek dogrulanamadi (kopya kaynakla ayni degil): " + rel);
                        }
                        rec.OriginalSha256 = Sha(orig);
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
                    // Yer değiştirerek yaz: Vortex dosyaları sabit bağla kurar, üstüne yazmak mod yöneticisindeki aslını da bozardı.
                    string temp = dst + ".aether_yeni";
                    File.Copy(src, temp, overwrite: true);
                    File.Move(temp, dst, overwrite: true);
                    if (IsPlugin(rec.Path) && rec.Existed) File.SetLastWriteTimeUtc(dst, rec.OriginalWriteUtc);
                    else if (rec.Path.Equals(GamebryoUiText.PluginName, StringComparison.OrdinalIgnoreCase))
                        // Sıra tarihe göredir: ana dosyalardan hemen sonra yüklensin, diğer modlar bunun üstüne yazabilsin.
                        File.SetLastWriteTimeUtc(dst, Directory.GetFiles(data, "*.esm").Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.UtcNow).Max().AddMinutes(1));
                    rec.InstalledSha256 = Sha(File.ReadAllBytes(dst));
                    result.Copied++;
                }
                File.WriteAllText(System.IO.Path.Combine(backupDir, "manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

                if (game is { } g && manifest.Files.Any(f => f.Path.Equals(GamebryoUiText.PluginName, StringComparison.OrdinalIgnoreCase)))
                {
                    try { ActivateUiPlugin(g, data, backupDir, localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), log); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { log?.Invoke($"UYARI: {GamebryoUiText.PluginName} açılamadı ({ex.Message}); oyunun başlatıcısındaki Data Files / Veri Dosyaları bölümünden işaretleyin."); }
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

        /// <summary>Menü yazısı eklentisini oyunun plugins.txt listesine ekler; önceki liste yedek klasörüne kopyalanır.</summary>
        internal static void ActivateUiPlugin(GameType game, string data, string backupDir, string localAppData, Action<string>? log)
        {
            string? folder = game switch { GameType.Fallout3 => "Fallout3", GameType.FalloutNV => "FalloutNV", GameType.OblivionClassic => "Oblivion", _ => null };
            if (folder == null) return;
            string list = System.IO.Path.Combine(localAppData, folder, "plugins.txt");
            if (File.Exists(list)) { AddToPluginList(list, backupDir, log); return; }
            {
                // Liste hiç oluşmamış (oyun başlatıcısı açılmamış): resmî eklentilerle birlikte yaz ki DLC kapanmasın.
                var names = Directory.GetFiles(data, "*.esm").Concat(Directory.GetFiles(data, "*.esp"))
                    .OrderBy(File.GetLastWriteTimeUtc).Select(f => System.IO.Path.GetFileName(f)!)
                    .Where(n => n.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) || n.StartsWith("DLC", StringComparison.OrdinalIgnoreCase) ||
                                n.Equals("Knights.esp", StringComparison.OrdinalIgnoreCase) || n.Equals(GamebryoUiText.PluginName, StringComparison.OrdinalIgnoreCase));
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(list)!);
                File.WriteAllText(list, string.Join("\r\n", names) + "\r\n", Encoding.Latin1);
            }
            log?.Invoke($"Menü yazıları eklentisi oyunda açıldı: {GamebryoUiText.PluginName}");
        }

        /// <summary>Var olan bir plugins.txt listesinde (oyunun kendisi ya da MO2 profili) menü yazısı eklentisini açar.</summary>
        internal static void AddToPluginList(string list, string backupDir, Action<string>? log)
        {
            if (!File.Exists(list)) return;
            byte[] old = File.ReadAllBytes(list);
            string text = Encoding.Latin1.GetString(old);
            if (text.Split('\n').Any(l => l.Trim().Equals(GamebryoUiText.PluginName, StringComparison.OrdinalIgnoreCase))) return;
            Directory.CreateDirectory(backupDir);
            File.WriteAllBytes(System.IO.Path.Combine(backupDir, "plugins.txt"), old);
            string sep = text.Length == 0 || text.EndsWith('\n') ? string.Empty : "\r\n";
            File.WriteAllText(list, text + sep + GamebryoUiText.PluginName + "\r\n", Encoding.Latin1);
            log?.Invoke($"Menü yazıları eklentisi oyunda açıldı: {GamebryoUiText.PluginName}");
        }

        /// <summary>
        /// Çeviriden önce oyunun ESM/ESP dosyalarını İLK yedekteki orijinal İngilizce hallerine döndürür.
        /// Böylece çeviri hep orijinal İngilizceden yapılır; daha önce kurulmuş Türkçe dosya kaynak alınmaz
        /// (aksi halde yarım kalan İngilizce satırlar "değişmeden onaylı" sayılıp atlanır). Yedek yoksa dokunmaz.
        /// </summary>
        public static (int restored, string backup) RestoreEnglishOriginals(string gameInstallPath, string appDataRoot, Action<string>? log = null)
        {
            try
            {
                string data = System.IO.Path.Combine(gameInstallPath, "Data");
                string root = System.IO.Path.Combine(appDataRoot, "ModBackups");
                if (!Directory.Exists(root)) return (0, string.Empty);
                var manifests = new List<(string Dir, Manifest M)>();
                foreach (string dir in Directory.GetDirectories(root, "*_plugin_oyun").OrderBy(d => System.IO.Path.GetFileName(d), StringComparer.Ordinal))
                {
                    string mf = System.IO.Path.Combine(dir, "manifest.json");
                    if (!File.Exists(mf)) continue;
                    Manifest? manifest;
                    try { manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(mf)); }
                    catch (JsonException) { continue; }
                    if (manifest == null || !string.Equals(System.IO.Path.GetFullPath(manifest.GameDataPath).TrimEnd('\\'), System.IO.Path.GetFullPath(data).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        continue;
                    manifests.Add((dir, manifest));
                }
                if (manifests.Count == 0) return (0, string.Empty);

                // Hashes of every Turkish file we ever installed: a "backup" with such a hash is not an English original.
                var installed = new HashSet<string>(manifests.SelectMany(m => m.M.Files).Select(r => r.InstalledSha256)
                    .Where(h => !string.IsNullOrEmpty(h)), StringComparer.OrdinalIgnoreCase);
                var paths = manifests.SelectMany(m => m.M.Files).Where(r => r.Existed && IsPlugin(r.Path))
                    .Select(r => r.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                int n = 0;
                foreach (string path in paths)
                {
                    string dst = System.IO.Path.Combine(data, path);
                    if (!File.Exists(dst)) continue; // mod removed by the user: never resurrect it
                    // Oldest usable backup per file; fall back to later backups when missing/corrupt/Turkish.
                    Record? src = null; byte[]? srcBytes = null; string srcHash = string.Empty;
                    var recs = new List<Record>();
                    foreach (var (dir, m) in manifests)
                    {
                        var rec = m.Files.FirstOrDefault(r => r.Existed && string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase));
                        if (rec == null) continue;
                        recs.Add(rec);
                        if (src != null) continue;
                        string b = System.IO.Path.Combine(dir, "Data", path);
                        if (!File.Exists(b)) continue;
                        byte[] bb;
                        try { bb = File.ReadAllBytes(b); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                        string h = Sha(bb);
                        if (!string.IsNullOrEmpty(rec.OriginalSha256) ? !string.Equals(h, rec.OriginalSha256, StringComparison.OrdinalIgnoreCase)
                                                                      : rec.OriginalLength > 0 && bb.LongLength != rec.OriginalLength) continue;
                        if (installed.Contains(h)) continue;
                        src = rec; srcBytes = bb; srcHash = h;
                    }
                    if (src == null || srcBytes == null) continue;
                    string cur = Sha(File.ReadAllBytes(dst));
                    if (string.Equals(cur, srcHash, StringComparison.OrdinalIgnoreCase)) continue;
                    DateTime curDate = File.GetLastWriteTimeUtc(dst);
                    bool ours = installed.Contains(cur) ||
                                recs.Any(r => string.IsNullOrEmpty(r.InstalledSha256) && SameUtc(curDate, r.OriginalWriteUtc));
                    if (!ours)
                    {
                        log?.Invoke($"{path}: mod güncellenmiş, geri yükleme atlandı");
                        continue;
                    }
                    File.WriteAllBytes(dst, srcBytes);
                    File.SetLastWriteTimeUtc(dst, src.OriginalWriteUtc);
                    n++;
                }
                {
                    string dir = manifests[0].Dir; // en eski yedek klasörü (dosya bazında sonrakilere düşülür)
                    return (n, dir);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { log?.Invoke("Orijinal geri yükleme hatası: " + ex.Message); }
            return (0, string.Empty);
        }

        public static (int restored, string error) Restore(string backupDir, Action<string>? log = null)
        {
            try
            {
                var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(System.IO.Path.Combine(backupDir, "manifest.json")));
                if (manifest == null) return (0, "Yedek listesi okunamadı.");
                PatchGuard.MarkReleased(backupDir);
                int n = 0;
                foreach (var rec in manifest.Files)
                {
                    string dst = System.IO.Path.Combine(manifest.GameDataPath, rec.Path);
                    string b = System.IO.Path.Combine(backupDir, "Data", rec.Path);
                    if (rec.Existed && File.Exists(b))
                    {
                        if (File.Exists(dst) && !StillOurs(rec, dst))
                        {
                            log?.Invoke($"{rec.Path}: mod güncellenmiş, geri yükleme atlandı");
                            continue;
                        }
                        byte[] bb = File.ReadAllBytes(b);
                        if (!string.IsNullOrEmpty(rec.OriginalSha256) && !string.Equals(Sha(bb), rec.OriginalSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            log?.Invoke($"{rec.Path}: yedek bozuk, geri yükleme atlandı");
                            continue;
                        }
                        File.WriteAllBytes(dst, bb);
                        if (IsPlugin(rec.Path)) File.SetLastWriteTimeUtc(dst, rec.OriginalWriteUtc);
                        n++;
                    }
                    else if (!rec.Existed && File.Exists(dst))
                    {
                        if (!StillOurs(rec, dst)) { log?.Invoke($"{rec.Path}: dosya sonradan değişmiş, silinmedi"); continue; }
                        File.Delete(dst); n++;
                    }
                }
                return (n, string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return (0, ex.Message);
            }
        }

        /// <summary>Eski sürümün geri alma betiği "bilerek kaldırıldı" işaretini bırakmıyordu; yamayı koruyan sistem onu tanısın.</summary>
        internal static void RefreshRestoreScript(string backupDir)
        {
            string ps = System.IO.Path.Combine(backupDir, "Aether_Geri_Al.ps1");
            if (File.Exists(ps) && !File.ReadAllText(ps).Contains(PatchGuard.ReleaseMarker, StringComparison.Ordinal)) WriteRestoreScript(backupDir);
        }

        private static string WriteRestoreScript(string backupDir)
        {
            string ps = System.IO.Path.Combine(backupDir, "Aether_Geri_Al.ps1");
            File.WriteAllText(ps,
@"$ErrorActionPreference='Stop'
$b=$PSScriptRoot; $m=Get-Content (Join-Path $b 'manifest.json') -Raw | ConvertFrom-Json
Set-Content -LiteralPath (Join-Path $b 'geri_alindi.txt') -Value ([DateTime]::UtcNow.ToString('o'))
foreach($r in $m.Files){ $dst=Join-Path $m.GameDataPath $r.Path; $src=Join-Path (Join-Path $b 'Data') $r.Path
  if($r.InstalledSha256 -and (Test-Path -LiteralPath $dst)){ $h=(Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash; if($h -ne $r.InstalledSha256 -and $h -ne $r.OriginalSha256){ Write-Host ('Atlandi (mod guncellenmis): ' + $r.Path); continue } }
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
