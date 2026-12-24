using System.Text;
using BethesdaTrTranslator.Core.Formats;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Fallout 76: Data\strings içine elle konmuş ya da bir mod arşivinden gelen metin tablosu oyun güncellenince eskir ve eksik satırlar oyunda
    /// "LOOKUP FAILED" diye görünür. Yalnız eksik satırlar oyunun kendi tablosundan eklenir; var olan satırlara, mod arşivlerine ve ayarlara dokunulmaz.
    /// </summary>
    public static class OnlineTextTable
    {
        public sealed record Table(string Name, string Source, int Missing, bool Loose);

        private const string Official = "SeventySix - Localization.ba2";
        private const string Marker = ".yoktu"; // onarımdan önce klasörde böyle bir dosya yoktu
        private static readonly Encoding Raw = Encoding.Latin1; // metin baytları birebir taşınır
        private static readonly string[] Kinds = { ".strings", ".dlstrings", ".ilstrings" };

        private static string Folder(string install) => Path.Combine(install, "Data", "strings");
        private static string Backups(string appDataRoot) => Path.Combine(appDataRoot, "Performans", "Fallout76", "metin");
        public static bool HasBackup(string appDataRoot) => Directory.Exists(Backups(appDataRoot)) && Directory.EnumerateFiles(Backups(appDataRoot)).Any();

        public static List<Table> Check(string install) => Build(install, (_, _) => { });

        /// <summary>Eksik satırları ekler; eklenen satır sayısını döndürür. Oyun kapalıyken çağrılmalıdır.</summary>
        public static int Repair(string install, string appDataRoot)
        {
            var pending = new List<(string Name, byte[] Bytes)>();
            int added = Build(install, (name, bytes) => pending.Add((name, bytes))).Sum(t => t.Missing);
            foreach (var (name, bytes) in pending)
            {
                string target = Path.Combine(Folder(install), name), copy = Path.Combine(Backups(appDataRoot), name);
                Directory.CreateDirectory(Folder(install));
                Directory.CreateDirectory(Backups(appDataRoot));
                if (!File.Exists(copy) && !File.Exists(copy + Marker))
                {
                    if (File.Exists(target)) File.Copy(target, copy); else File.WriteAllText(copy + Marker, string.Empty);
                }
                string temp = target + ".aether_yeni";
                try { File.WriteAllBytes(temp, bytes); File.Move(temp, target, overwrite: true); }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            return added;
        }

        /// <summary>Onarımdan önceki hâle döner.</summary>
        public static int Restore(string install, string appDataRoot)
        {
            if (!HasBackup(appDataRoot)) return 0;
            int count = 0;
            foreach (string copy in Directory.GetFiles(Backups(appDataRoot)))
            {
                string name = Path.GetFileName(copy);
                if (name.EndsWith(Marker, StringComparison.Ordinal)) File.Delete(Path.Combine(Folder(install), name[..^Marker.Length]));
                else File.Copy(copy, Path.Combine(Folder(install), name), true);
                File.Delete(copy);
                count++;
            }
            return count;
        }

        private static List<Table> Build(string install, Action<string, byte[]> repaired)
        {
            var result = new List<Table>();
            string data = Path.Combine(install, "Data"), archive = Path.Combine(data, Official);
            if (!File.Exists(archive)) return result;
            using var official = ArchiveFactory.Open(archive);
            Dictionary<string, (string Archive, string Path)>? mods = null;
            foreach (var file in official.Files.Where(f => Kinds.Contains(Path.GetExtension(f.VirtualPath).ToLowerInvariant())).ToList())
            {
                string name = Path.GetFileName(file.VirtualPath.Replace('\\', '/'));
                string loose = Path.Combine(Folder(install), name);
                byte[] current;
                string source;
                if (File.Exists(loose)) { current = File.ReadAllBytes(loose); source = "Data\\strings"; }
                else
                {
                    mods ??= ModTables(data);
                    if (!mods.TryGetValue(name, out var m)) continue; // oyunun kendi tablosu kullanılıyor
                    using var mod = ArchiveFactory.Open(Path.Combine(data, m.Archive));
                    current = mod.ReadFile(m.Path);
                    source = m.Archive;
                }
                var kind = StringsFileCodec.DetectKind(name);
                var ours = StringsFileCodec.Read(current, kind, Raw);
                var known = ours.Select(e => e.Id).ToHashSet();
                var missing = StringsFileCodec.Read(official.ReadFile(file.VirtualPath), kind, Raw).Where(e => known.Add(e.Id)).ToList();
                if (missing.Count == 0) continue;
                result.Add(new Table(name, source, missing.Count, File.Exists(loose)));
                repaired(name, StringsFileCodec.Write(ours.Concat(missing).OrderBy(e => e.Id).ToList(), kind, Raw));
            }
            return result;
        }

        private static Dictionary<string, (string, string)> ModTables(string data)
        {
            var found = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in Directory.GetFiles(data, "*.ba2").Where(p => !Path.GetFileName(p).StartsWith("SeventySix - ", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    using var mod = ArchiveFactory.Open(path);
                    foreach (var f in mod.Files.Where(f => Kinds.Contains(Path.GetExtension(f.VirtualPath).ToLowerInvariant())))
                        found[Path.GetFileName(f.VirtualPath.Replace('\\', '/'))] = (Path.GetFileName(path), f.VirtualPath);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException) { } // okunamayan mod arşivi atlanır
            }
            return found;
        }
    }
}
