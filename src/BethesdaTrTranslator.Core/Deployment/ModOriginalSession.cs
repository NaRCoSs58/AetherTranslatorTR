using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Daha önce çevirdiğimiz mod dosyalarını, çeviri süresince yedekteki orijinaline döndürür; böylece yeni terimler ve
    /// anlatım profili eski Türkçe satırların üstüne değil modun kendi metnine uygulanır. <see cref="Dispose"/> çağrılınca,
    /// yerine yeni çeviri yazılmamış her dosyaya eski Türkçesi geri konur (hata, iptal, internet kesintisi).
    /// Yalnızca içeriği bizim yazdığımızla birebir aynı olan dosyaya dokunur; güncellenmiş mod dosyası olduğu gibi kalır.
    /// </summary>
    public sealed class ModOriginalSession : IDisposable
    {
        private sealed class Step
        {
            public string Target { get; set; } = string.Empty;
            public string Backup { get; set; } = string.Empty;
            public string OriginalSha { get; set; } = string.Empty;
            public string NewSha { get; set; } = string.Empty;
            public bool Created { get; set; }
        }

        private sealed class JournalItem
        {
            public string Path { get; set; } = string.Empty;
            public string OriginalSha { get; set; } = string.Empty;
            public string Copy { get; set; } = string.Empty;
        }

        private const string JournalFolder = "_cevrim_surerken";
        private static readonly HashSet<ModOriginalSession> Live = new();
        static ModOriginalSession() => AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            ModOriginalSession[] open;
            lock (Live) open = Live.ToArray();
            foreach (var s in open) s.Dispose();
        };

        private readonly object _sync = new();
        private string _journal = string.Empty;
        private readonly List<(string Path, byte[] Turkish, string OriginalSha)> _items = new();
        public int Count => _items.Count;

        public static ModOriginalSession Begin(IEnumerable<DiscoveredPlugin> plugins, string gameDataPath, string backupRoot)
        {
            Recover(backupRoot);
            var session = new ModOriginalSession();
            var history = ReadHistory(backupRoot);
            if (history.Count == 0) return session;
            session._journal = Path.Combine(backupRoot, JournalFolder, $"{Environment.ProcessId}_{Guid.NewGuid():N}");
            lock (Live) Live.Add(session);

            var owned = new OwnedFiles(plugins, gameDataPath);
            try
            {
                foreach (var (path, steps) in history)
                {
                    if (!File.Exists(path) || !owned.Contains(path)) continue;
                    session.TryRevert(path, steps);
                }
            }
            catch { session.Dispose(); throw; }
            return session;
        }

        /// <summary>
        /// Çeviri sürerken kapanan (çöken, elektrik giden) oturumun İngilizce bıraktığı mod dosyalarına Türkçesini geri koyar.
        /// Hâlâ çalışan başka bir oturumun dosyalarına dokunmaz.
        /// </summary>
        public static int Recover(string backupRoot)
        {
            int restored = 0;
            string root = Path.Combine(backupRoot, JournalFolder);
            if (!Directory.Exists(root)) return 0;
            foreach (string dir in Directory.GetDirectories(root))
            {
                try
                {
                    if (int.TryParse(Path.GetFileName(dir).Split('_')[0], out int pid) && IsAlive(pid)) continue;
                    bool complete = true;
                    foreach (string line in Directory.GetFiles(dir, "*.json"))
                    {
                        var item = JsonSerializer.Deserialize<JournalItem>(File.ReadAllBytes(line));
                        if (item == null) continue;
                        try { if (PutBack(item.Path, File.ReadAllBytes(Path.Combine(dir, item.Copy)), item.OriginalSha)) restored++; }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { complete = false; }
                    }
                    if (complete) Directory.Delete(dir, true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            }
            return restored;
        }

        /// <summary>A translation (in this or another process) has put originals in place for a while; nobody else may touch the mod files.</summary>
        internal static bool AnyActive(string backupRoot)
        {
            string root = Path.Combine(backupRoot, JournalFolder);
            return Directory.Exists(root) && Directory.GetDirectories(root).Any(d => int.TryParse(Path.GetFileName(d).Split('_')[0], out int pid) && IsAlive(pid));
        }

        private static bool IsAlive(int pid)
        {
            if (pid == Environment.ProcessId) return true;
            try
            {
                using var p = System.Diagnostics.Process.GetProcessById(pid);
                using var me = System.Diagnostics.Process.GetCurrentProcess();
                return !p.HasExited && string.Equals(p.ProcessName, me.ProcessName, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
        }

        // Kopya, dosya İngilizceye dönmeden önce diske yazılır.
        private void Remember(string path, byte[] turkish, string originalSha)
        {
            Directory.CreateDirectory(_journal);
            string name = _items.Count.ToString("D5");
            File.WriteAllBytes(Path.Combine(_journal, name + ".bin"), turkish);
            File.WriteAllBytes(Path.Combine(_journal, name + ".json"),
                JsonSerializer.SerializeToUtf8Bytes(new JournalItem { Path = path, OriginalSha = originalSha, Copy = name + ".bin" }));
            _items.Add((path, turkish, originalSha));
        }

        private static bool PutBack(string path, byte[] turkish, string originalSha)
        {
            if (originalSha.Length == 0)
            {
                if (File.Exists(path) || !Directory.Exists(Path.GetDirectoryName(path))) return false;
                File.WriteAllBytes(path, turkish);
                return true;
            }
            if (!File.Exists(path) || !string.Equals(Sha(File.ReadAllBytes(path)), originalSha, StringComparison.OrdinalIgnoreCase)) return false;
            Write(path, turkish);
            return true;
        }

        /// <summary>Verilen dosyalardan, şu anki içeriği bizim yazdığımız çeviri olanlar.</summary>
        public static HashSet<string> WrittenByUs(IEnumerable<string> paths, string backupRoot)
        {
            var ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var history = ReadHistory(backupRoot);
            foreach (string p in paths)
            {
                try
                {
                    if (!history.TryGetValue(Path.GetFullPath(p), out var steps) || !File.Exists(p)) continue;
                    string sha = Sha(File.ReadAllBytes(p));
                    if (steps.Any(x => string.Equals(x.S.NewSha, sha, StringComparison.OrdinalIgnoreCase))) ours.Add(p);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return ours;
        }

        private static Dictionary<string, List<(Step S, string Dir)>> ReadHistory(string backupRoot)
        {
            var history = new Dictionary<string, List<(Step S, string Dir)>>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(backupRoot)) return history;
            foreach (string dir in Directory.GetDirectories(backupRoot))
            {
                string file = Path.Combine(dir, ModInPlaceWriter.ManifestName);
                if (!File.Exists(file)) continue;
                try
                {
                    byte[] json = File.ReadAllBytes(file);
                    using (var doc = JsonDocument.Parse(json))
                        if (doc.RootElement.ValueKind != JsonValueKind.Array) continue; // oyun kurulumu yedeği
                    foreach (var s in JsonSerializer.Deserialize<List<Step>>(json) ?? new())
                    {
                        if (string.IsNullOrEmpty(s.Target) || string.IsNullOrEmpty(s.NewSha)) continue;
                        string key = Path.GetFullPath(s.Target);
                        if (!history.TryGetValue(key, out var list)) history[key] = list = new();
                        list.Add((s, dir));
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException) { }
            }
            return history;
        }

        private void TryRevert(string path, List<(Step S, string Dir)> steps)
        {
            try
            {
                byte[] current = File.ReadAllBytes(path);
                string sha = Sha(current);
                byte[]? original = null;
                bool created = false;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { sha };
                while (true)
                {
                    var (s, dir) = steps.FirstOrDefault(x => string.Equals(x.S.NewSha, sha, StringComparison.OrdinalIgnoreCase));
                    if (s == null) break;
                    if (s.Created) { created = true; break; }
                    if (!seen.Add(s.OriginalSha)) break;
                    string backup = Path.Combine(dir, Path.GetFileName(s.Backup));
                    if (!File.Exists(backup)) break;
                    byte[] bytes = File.ReadAllBytes(backup);
                    if (!string.Equals(Sha(bytes), s.OriginalSha, StringComparison.OrdinalIgnoreCase)) break;
                    original = bytes;
                    sha = s.OriginalSha;
                }
                if (created)
                {
                    Remember(path, current, string.Empty);
                    File.Delete(path);
                }
                else if (original != null)
                {
                    Remember(path, current, sha);
                    Write(path, original);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                bool complete = true;
                foreach (var (path, turkish, originalSha) in _items)
                {
                    try { PutBack(path, turkish, originalSha); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { complete = false; }
                }
                _items.Clear();
                lock (Live) Live.Remove(this);
                if (!complete || _journal.Length == 0) return; // yazılamayanlar sonraki açılışta günlükten tamamlanır
                try { if (Directory.Exists(_journal)) Directory.Delete(_journal, true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }

        // Aynı dosyanın üzerine yazılır: Vortex'in sabit bağlantıları ve dosya tarihi (yükleme sırası) korunur.
        private static void Write(string path, byte[] bytes)
        {
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read))
            {
                fs.SetLength(0);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            try { File.SetLastWriteTimeUtc(path, stamp); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b));

        /// <summary>Çevrilecek eklentilere ait dosyalar: eklentinin kendisi, mod klasörü, Data'daki karşılığı, menü metni ve arşivindeki betikler.</summary>
        private sealed class OwnedFiles
        {
            private readonly HashSet<string> _exact = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> _bases = new(StringComparer.OrdinalIgnoreCase);
            private readonly List<string> _roots = new();
            private readonly List<string> _archives;
            private readonly string _data;
            private bool _inData; // doğrudan Data'ya kurulmuş mod: gevşek betikleri de çeviriye girer
            private HashSet<string>? _scripts;

            public OwnedFiles(IEnumerable<DiscoveredPlugin> plugins, string data)
            {
                var list = plugins.Where(p => !string.IsNullOrEmpty(p.FilePath)).ToList();
                _data = Path.GetFullPath(data).TrimEnd('\\') + "\\";
                foreach (var p in list)
                {
                    _exact.Add(Path.GetFullPath(p.FilePath));
                    if (!string.IsNullOrEmpty(p.StagingFilePath)) _exact.Add(Path.GetFullPath(p.StagingFilePath!));
                    _bases.Add(Path.GetFileNameWithoutExtension(p.FilePath));
                    if (string.IsNullOrEmpty(p.SourceDirectory)) _inData = true;
                    foreach (string? dir in new[] { p.SourceDirectory, string.IsNullOrEmpty(p.StagingFilePath) ? null : Path.GetDirectoryName(p.StagingFilePath) })
                    {
                        if (string.IsNullOrEmpty(dir)) continue;
                        string root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
                        if (!root.Equals(_data, StringComparison.OrdinalIgnoreCase)) _roots.Add(root); else _inData = true;
                    }
                }
                _archives = list.SelectMany(p => p.LinkedArchivePaths).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            }

            public bool Contains(string path)
            {
                if (_exact.Contains(path) || _roots.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase))) return true;
                if (!path.StartsWith(_data, StringComparison.OrdinalIgnoreCase)) return false;
                string rel = path[_data.Length..];
                if (_roots.Any(r => File.Exists(r + rel))) return true;
                if (rel.StartsWith(@"Interface\Translations\", StringComparison.OrdinalIgnoreCase) || rel.StartsWith(@"Strings\", StringComparison.OrdinalIgnoreCase))
                {
                    string name = Path.GetFileNameWithoutExtension(rel);
                    int cut = name.LastIndexOf('_');
                    return cut > 0 && _bases.Contains(name[..cut]);
                }
                return rel.StartsWith(@"Scripts\", StringComparison.OrdinalIgnoreCase) && (_inData || Scripts().Contains(rel));
            }

            private HashSet<string> Scripts()
            {
                if (_scripts != null) return _scripts;
                _scripts = new(StringComparer.OrdinalIgnoreCase);
                foreach (string a in _archives)
                {
                    try
                    {
                        using var reader = ArchiveFactory.Open(a);
                        foreach (var e in reader.Files)
                        {
                            string v = e.VirtualPath.Replace('/', '\\');
                            if (v.StartsWith(@"Scripts\", StringComparison.OrdinalIgnoreCase)) _scripts.Add(v);
                        }
                    }
                    catch (Exception) { } // okunamayan arşiv: betikleri bizim sayılmaz, dokunulmaz
                }
                return _scripts;
            }
        }
    }
}
