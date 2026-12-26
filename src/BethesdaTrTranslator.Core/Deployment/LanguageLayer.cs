using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// <see cref="CheckedLanguageFiles"/> içindeki modların Türkçesi, modun İngilizce dosyasına dokunmadan ayrı dosyalarda durur.
    /// Mod kendi metnini bizim dosyamızdan okur. Ayar menüsünü (MCM) ise SKSE okur: plugins.txt sırasıyla her etkin eklenti için
    /// "&lt;eklenti&gt;_ENGLISH.txt" arar ve bir anahtarın ilk karşılığını tutar. Bu yüzden menü metni, moddan önce gelen ve kendi metin
    /// dosyası olmayan bir eklentinin adıyla yazılır; yeni eklenti eklenmez, yükleme sırası ve kayıt etkilenmez.
    /// </summary>
    public static class LanguageLayer
    {
        public const string Marker = "; AetherTranslatorTR";
        private const string Ending = "_ENGLISH.txt";
        private const int SkseLineLimit = 510;
        private static readonly ConcurrentDictionary<string, string> LastState = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Oyun kapalıyken çağrılır. Bir şey değişmediyse dosya okunmaz.</summary>
        /// <returns>Yazılan ya da silinen dosya sayısı.</returns>
        public static int Apply(string dataFolder, string backupRoot, GameType game, string? localAppData = null, bool force = false)
        {
            if (game != GameType.SkyrimSE) return 0;
            string folder = Path.Combine(dataFolder, "Interface", "Translations");
            string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Skyrim Special Edition", "plugins.txt");
            if (!Directory.Exists(folder)) return 0;
            string before = State(folder, list, backupRoot);
            if (!force && LastState.TryGetValue(dataFolder, out string? last) && last == before) return 0;

            int changed = 0;
            bool wanted = Wanted(backupRoot);
            var menus = new List<(string Plugin, byte[] Text)>();
            foreach (string name in Layered(folder))
            {
                string english = Path.Combine(folder, name), turkish = CheckedLanguageFiles.TurkishPath(english);
                if (!wanted && File.Exists(turkish)) { File.Delete(turkish); changed++; }
                if (!wanted || !File.Exists(english) || !CheckedLanguageFiles.IsChecked(english)) continue;
                byte[] text = Compose(name, File.ReadAllBytes(english), File.Exists(turkish) ? File.ReadAllBytes(turkish) : null);
                changed += WriteIfNew(turkish, text);
                string plugin = name[..^Ending.Length] + ".esp";
                foreach (string p in new[] { ".esm", ".esl", ".esp" }.Select(x => Path.ChangeExtension(plugin, x)).Where(p => File.Exists(Path.Combine(dataFolder, p)))) menus.Add((p, text));
            }
            string? menuHost = menus.Count > 0 ? Host(dataFolder, folder, list, menus.Select(m => m.Plugin).ToHashSet(StringComparer.OrdinalIgnoreCase)) : null;
            foreach (string old in Directory.GetFiles(folder, "*" + Ending).Where(IsMenuLayer))
                if (!old.Equals(menuHost, StringComparison.OrdinalIgnoreCase)) { File.Delete(old); changed++; }
            if (menuHost != null) changed += WriteIfNew(menuHost, Mark(menus.Select(m => m.Text)));
            LastState[dataFolder] = State(folder, list, backupRoot);
            return changed;
        }

        /// <summary>SKSE için yazdığımız menü dosyası mı? İlk satırındaki işaretten anlaşılır.</summary>
        public static bool IsMenuLayer(string path)
        {
            try
            {
                using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                byte[] head = new byte[2 + Marker.Length * 2];
                return s.Read(head) == head.Length && Encoding.Unicode.GetString(head, 2, head.Length - 2) == Marker;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }

        internal static byte[] Compose(string name, byte[] english, byte[]? turkish)
        {
            var doc = InterfaceTextCodec.Read(english);
            var known = new Dictionary<string, string>(StringComparer.Ordinal);
            if (turkish != null)
                foreach (var l in InterfaceTextCodec.Read(turkish).Lines)
                    if (l.Key != null && !string.IsNullOrWhiteSpace(l.Value)) known.TryAdd(l.Key, l.Value!);
            var lines = new Dictionary<int, string>();
            foreach (var l in doc.Lines)
            {
                if (l.Key == null || string.IsNullOrWhiteSpace(l.Value)) continue;
                string source = l.Value!.Trim();
                string? tr = ModTexts.Find(name, l.Key, source) ?? (known.TryGetValue(l.Key, out string? k) && ModTexts.SameFields(source, k) ? k : null);
                if (tr != null && l.Key.Length + 1 + tr.Length < SkseLineLimit) lines[l.Index] = tr;
            }
            return InterfaceTextCodec.Write(doc, lines);
        }

        private static byte[] Mark(IEnumerable<byte[]> texts) => new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(Marker + "\r\n"))
            .Concat(texts.SelectMany(t => t[2..].Concat(Encoding.Unicode.GetBytes("\r\n")))).ToArray();

        private static List<string> Layered(string folder) => CheckedLanguageFiles.Names
            .Concat(Directory.GetFiles(folder, CheckedLanguageFiles.Prefix + "*" + Ending).Select(f => Path.GetFileName(f)[CheckedLanguageFiles.Prefix.Length..]))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>Listede moddan önce gelen, ne ayrı dosyası ne arşivi olan ilk etkin eklentinin metin dosyası.</summary>
        private static string? Host(string data, string folder, string list, HashSet<string> plugins)
        {
            if (!File.Exists(list)) return null;
            foreach (string line in File.ReadLines(list, Encoding.Latin1).Select(l => l.Trim()).Where(l => l.StartsWith('*')))
            {
                string name = line[1..], bare = Path.GetFileNameWithoutExtension(name), text = Path.Combine(folder, bare + Ending);
                if (plugins.Contains(name)) return null;
                if (File.Exists(Path.Combine(data, name)) && !File.Exists(Path.Combine(data, bare + ".bsa")) && (!File.Exists(text) || IsMenuLayer(text))) return text;
            }
            return null;
        }

        /// <summary>Türkçesi kurulmuş ve sonradan bilerek kaldırılmamış mı?</summary>
        private static bool Wanted(string backupRoot)
        {
            if (!Directory.Exists(backupRoot)) return false;
            foreach (string dir in Directory.GetDirectories(backupRoot))
            {
                string manifest = Path.Combine(dir, ModInPlaceWriter.ManifestName);
                if (!File.Exists(manifest) || File.Exists(Path.Combine(dir, PatchGuard.ReleaseMarker))) continue;
                try
                {
                    string json = File.ReadAllText(manifest);
                    if (CheckedLanguageFiles.Names.Append(CheckedLanguageFiles.Prefix).Any(n => json.Contains(n, StringComparison.OrdinalIgnoreCase))) return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return false;
        }

        private static int WriteIfNew(string path, byte[] bytes)
        {
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return 0;
            string temp = path + ".aether_yeni";
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
            return 1;
        }

        private static string State(string folder, string list, string backupRoot) => string.Join('|',
            new[] { list }.Concat(Layered(folder).SelectMany(n => new[] { Path.Combine(folder, n), Path.Combine(folder, CheckedLanguageFiles.Prefix + n) }))
                .Select(p => File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks + "/" + new FileInfo(p).Length : "-")
                .Append(Directory.GetLastWriteTimeUtc(folder).Ticks.ToString())
                .Append(Directory.Exists(backupRoot) ? Directory.GetLastWriteTimeUtc(backupRoot).Ticks.ToString() : "-"));
    }
}
