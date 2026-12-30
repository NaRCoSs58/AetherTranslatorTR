using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    public enum TurkishRouteKind
    {
        /// <summary>Olağan yol: modun dosyası yedeklenip çevrilir.</summary>
        InPlace,
        /// <summary>Mod dil dosyasını kendisi seçiyor: Türkçe dosya eklenir, ayarda seçilir.</summary>
        OwnLanguageFile,
        /// <summary>Mod Türkçe metniyle geliyor: önce o kullanılır.</summary>
        ShippedTurkish,
        /// <summary>Mod metninin değişmesini kabul etmiyor: Türkçe ayrı dosyada durur, asıl dosyaya dokunulmaz.</summary>
        SeparateFile,
        /// <summary>Güvenli yol yok: denetlenen dosya İngilizce kalır.</summary>
        LeaveEnglish
    }

    /// <summary>Bir modun Türkçe metni hangi yolla kabul edeceğini, klasörüne bakarak belirler. Hiçbir şey yazmaz; bütün oyunlarda çalışır.</summary>
    public static class TurkishRoute
    {
        private static readonly Regex ProofName = new(@"(integrity|checksum|sha256sums|md5sums)|\.(md5|sha1|sha256)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private const long MaxProofBytes = 4 * 1024 * 1024;

        public static (TurkishRouteKind Kind, string Reason) Decide(string modDirectory, GameType? game)
        {
            if (string.IsNullOrEmpty(modDirectory) || !Directory.Exists(modDirectory)) return (TurkishRouteKind.InPlace, string.Empty);
            try
            {
                var texts = MenuTexts(modDirectory).ToList();
                var refused = texts.Where(t => IsRefused(t, modDirectory)).ToList();
                if (refused.Count > 0)
                    return refused.All(t => CanStandBeside(t, game))
                        ? (TurkishRouteKind.SeparateFile, "Mod kendi dil dosyasının değişmesini kabul etmiyor → Türkçesi ayrı dosyada kurulur, modun dosyasına dokunulmaz.")
                        : (TurkishRouteKind.LeaveEnglish, $"Mod şu dosyaları denetliyor ve ayrı Türkçe dosyayı okumuyor: {string.Join(", ", refused.Where(t => !CanStandBeside(t, game)).Select(Path.GetFileName))} → bu dosyalar İngilizce kalır, geri kalanı çevrilir.");
                if (OwnTemplates(modDirectory).Any())
                    return (TurkishRouteKind.OwnLanguageFile, "Modun kendi dil dosyası sistemi var → programda Türkçesi hazırsa ayrı dosya olarak eklenir ve modun ayarında seçilir; değilse menü İngilizce kalır.");
                if (texts.Any(t => ShippedTurkish(t) != null))
                    return (TurkishRouteKind.ShippedTurkish, "Mod Türkçe metniyle geliyor → önce modun kendi Türkçesi kullanılır, eksik satırlar çevrilir.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return (TurkishRouteKind.InPlace, string.Empty);
        }

        /// <summary>Mod bu dosyanın özetini tutuyor mu? Bilinen modlar ya da klasörde dosyanın adını anan bir denetim dosyası.</summary>
        public static bool IsRefused(string file, string? modDirectory)
        {
            if (CheckedLanguageFiles.IsChecked(file)) return true;
            if (string.IsNullOrEmpty(modDirectory) || !Directory.Exists(modDirectory)) return false;
            string name = Path.GetFileName(file);
            return Proofs(modDirectory).Any(p => File.ReadAllText(p).Contains(name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Ayrı dosya yalnız yolu doğrulanmış yerde kullanılır: Skyrim SE'de SKSE'nin okuduğu Interface\Translations metinleri.
        /// Fallout 4'te aynı anahtarın hangi dosyadan alındığı doğrulanmadığı için kullanılmaz.
        /// </summary>
        public static bool CanStandBeside(string file, GameType? game) =>
            CheckedLanguageFiles.IsChecked(file) ||
            game == GameType.SkyrimSE && file.EndsWith("_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(Path.GetDirectoryName(file) ?? string.Empty).Equals("Translations", StringComparison.OrdinalIgnoreCase);

        /// <summary>Modla birlikte gelen Türkçe metin dosyası (X_TURKISH.txt / X_tr.txt); yoksa null.</summary>
        public static string? ShippedTurkish(string english)
        {
            string? tr = english.EndsWith("_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) ? english[..^12] + "_TURKISH.txt"
                : english.EndsWith("_en.txt", StringComparison.OrdinalIgnoreCase) ? english[..^7] + "_tr.txt" : null;
            return tr != null && File.Exists(tr) ? tr : null;
        }

        /// <summary>
        /// Modun Türkçe dosyasındaki gerçek Türkçe satırları çeviri çıktısına işler. Birçok mod bu dosyayı İngilizce kopya olarak koyar;
        /// İngilizcesiyle aynı kalan satır alınmaz.
        /// </summary>
        public static byte[] WithShipped(byte[] output, byte[] english, byte[] shipped)
        {
            var own = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var l in InterfaceTextCodec.Read(shipped).Lines) if (l.Key != null && !string.IsNullOrWhiteSpace(l.Value)) own.TryAdd(l.Key, l.Value!);
            var source = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var l in InterfaceTextCodec.Read(english).Lines) if (l.Key != null) source.TryAdd(l.Key, l.Value ?? string.Empty);
            var doc = InterfaceTextCodec.Read(output);
            var lines = new Dictionary<int, string>();
            foreach (var l in doc.Lines)
                if (l.Key != null && own.TryGetValue(l.Key, out string? tr) && source.TryGetValue(l.Key, out string? en) && tr.Trim() != en.Trim() && Translation.ModTexts.SameFields(en, tr))
                    lines[l.Index] = tr;
            return lines.Count == 0 ? output : InterfaceTextCodec.Write(doc, lines);
        }

        /// <summary>Modun çevirmenler için bıraktığı şablonlar (lang\template.txt, lang\_template.json).</summary>
        private static IEnumerable<string> OwnTemplates(string mod) => Roots(mod).SelectMany(r => new[] { "SKSE", "F4SE" }.Select(x => Path.Combine(r, x, "Plugins")))
            .Where(Directory.Exists).SelectMany(Directory.GetDirectories)
            .SelectMany(d => new[] { Path.Combine(d, "lang", "template.txt"), Path.Combine(d, "lang", "_template.json") }).Where(File.Exists);

        private static IEnumerable<string> MenuTexts(string mod) => Roots(mod)
            .SelectMany(r => new[] { @"Interface\Translations", @"SKSE\Plugins", @"F4SE\Plugins" }.Select(x => Path.Combine(r, x))).Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.txt")).Where(f => f.EndsWith("_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) || f.EndsWith("_en.txt", StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<string> Roots(string mod) => new[] { mod, Path.Combine(mod, "Data") }.Where(Directory.Exists);

        // Denetim dosyası modun üst klasörlerinde olur; model ve doku klasörlerine inilmez.
        private static IEnumerable<string> Proofs(string mod) => Directory.EnumerateFiles(mod, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
            .Where(f => ProofName.IsMatch(Path.GetRelativePath(mod, f)) && (Path.GetExtension(f).ToLowerInvariant() is "" or ".txt" or ".json" or ".md5" or ".sha1" or ".sha256") && new FileInfo(f).Length <= MaxProofBytes);
    }
}
