using System.Security.Cryptography;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Bazı modlar kendi İngilizce dil dosyasının değişip değişmediğini denetler ve değişmişse her açılışta uyarı gösterir (OStim).
    /// Bu dosyalar olduğu gibi kalır; Türkçesi yanına ayrı bir dosya olarak konur. OStim klasördeki bütün <c>*_ENGLISH.txt</c>
    /// dosyalarını ada göre sırayla okur ve bir anahtarın ilk karşılığını kullanır; bu yüzden bizim dosyamızın adı önce gelir.
    /// </summary>
    public static class CheckedLanguageFiles
    {
        public const string Prefix = "AetherTR_";

        // Dosya adı → modun denetim dosyası (oyunun Data ya da modun kendi klasörüne göre).
        private static readonly Dictionary<string, string> Known = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ONav_ENGLISH.txt"] = @"OStim\integrity\translations",
            ["OScenes_ENGLISH.txt"] = @"OStim\integrity\translations",
            // Bu ikisini mod denetlemez ama aynı yoldan okur; asılları da olduğu gibi kalsın diye Türkçeleri ayrı durur (LanguageLayer).
            ["OStat_ENGLISH.txt"] = @"OStim\integrity\translations",
            ["OStim_ENGLISH.txt"] = @"OStim\integrity\translations"
        };

        public static IReadOnlyCollection<string> Names => Known.Keys;

        public static bool IsOurs(string path) => Path.GetFileName(path).StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

        /// <summary>Mod bu dosyayı kendisi mi denetliyor? Öyleyse içine yazılmaz.</summary>
        public static bool IsChecked(string path)
        {
            if (IsOurs(path)) return false;
            if (!Known.TryGetValue(Path.GetFileName(path), out string? proof))
                return path.EndsWith("_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) && File.Exists(TurkishPath(path)); // tarama ayrı dosyaya karar vermişti
            string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (folder == null || !Path.GetFileName(folder).Equals("Translations", StringComparison.OrdinalIgnoreCase)) return false;
            string? root = Path.GetDirectoryName(Path.GetDirectoryName(folder));
            return root != null && File.Exists(Path.Combine(root, proof));
        }

        public static string TurkishPath(string path) => Path.Combine(Path.GetDirectoryName(path)!, Prefix + Path.GetFileName(path));

        /// <summary>Eski sürümün üstüne yazdığı dosyalara modun aslını geri koyar, Türkçesini yan dosyaya taşır. Oyun kapalıyken çağrılır.</summary>
        /// <returns>Düzeltilen dosya sayısı.</returns>
        public static int Repair(string dataFolder, string backupRoot, GameType game)
        {
            if (!Directory.Exists(backupRoot)) return 0;
            var ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var found = new List<(ModInPlaceWriter.ManifestEntry Entry, string Dir)>();
            foreach (string dir in Directory.GetDirectories(backupRoot).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                string manifest = Path.Combine(dir, ModInPlaceWriter.ManifestName);
                if (!File.Exists(manifest)) continue;
                try
                {
                    string json = File.ReadAllText(manifest);
                    if (!Known.Keys.Any(k => json.Contains(k, StringComparison.OrdinalIgnoreCase))) continue;
                    foreach (var e in JsonSerializer.Deserialize<List<ModInPlaceWriter.ManifestEntry>>(json) ?? new())
                        if (!e.Created && e.Backup.Length > 0 && IsChecked(e.Target)) { found.Add((e, dir)); ours.Add(e.NewSha); }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            }

            string data = Path.GetFullPath(dataFolder).TrimEnd('\\') + "\\";
            bool InData(string path) => Path.GetFullPath(path).StartsWith(data, StringComparison.OrdinalIgnoreCase);
            int repaired = 0;
            // Önce oyun klasörü: Vortex kopyası çoğu zaman aynı dosyadır ve birlikte düzelir.
            foreach (var group in found.GroupBy(f => Path.GetFullPath(f.Entry.Target), StringComparer.OrdinalIgnoreCase).OrderByDescending(g => InData(g.Key)))
            {
                if (!File.Exists(group.Key)) continue;
                byte[] now = File.ReadAllBytes(group.Key);
                if (!ours.Contains(Sha(now))) continue;
                byte[]? original = null;
                foreach (var (e, dir) in group.Where(g => !ours.Contains(g.Entry.OriginalSha)))
                {
                    string copy = Path.Combine(dir, e.Backup);
                    if (File.Exists(copy) && File.ReadAllBytes(copy) is var b && Sha(b).Equals(e.OriginalSha, StringComparison.OrdinalIgnoreCase)) original = b;
                }
                if (original == null) continue;

                bool deployed = InData(group.Key) || !File.Exists(Path.Combine(data, "Interface", "Translations", Path.GetFileName(group.Key)));
                string turkish = TurkishPath(group.Key);
                if (deployed && !File.Exists(turkish))
                {
                    string temp = Path.GetTempFileName();
                    try
                    {
                        File.WriteAllBytes(temp, now);
                        ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = temp, TargetPath = turkish, AllowCreate = true, OwnerPlugin = group.Last().Entry.Owner } }, backupRoot, game);
                    }
                    finally { File.Delete(temp); }
                    if (!File.Exists(turkish)) continue; // Türkçesi güvene alınmadan asıl dosyaya dokunulmaz
                }
                ModInPlaceWriter.WriteInPlace(group.Key, original);
                repaired++;
            }
            return repaired;
        }

        private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
    }
}
