using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Automation
{
    /// <summary>
    /// Kendi dil dosyasını kullanan modlar: <c>lang\template.txt</c> içindeki "en / tr" çiftleri doldurulup yanına <c>tr.txt</c> yazılır
    /// ve modun ayarında dil Türkçe seçilir. Modun DLL dosyasına dokunulmaz.
    /// </summary>
    public static class ModLanguageFiles
    {
        private static readonly Regex PairRx = new("^en \"(.*)\"(\r?\n)tr \"\"", RegexOptions.Compiled | RegexOptions.Multiline);
        private static readonly Lazy<Dictionary<string, string>> Known = new(() =>
        {
            using var s = typeof(ModLanguageFiles).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.dil_dosyalari_tr.txt")!;
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in new StreamReader(s, Encoding.UTF8).ReadToEnd().Replace("\r", "").Split('\n'))
                if (line.Length > 0 && line[0] != '#' && line.Split('\t') is { Length: 2 } p) map[p[0]] = p[1];
            return map;
        });

        /// <summary>Boş bırakılan satırı mod kendisi İngilizce gösterir; bilinmeyen satır bu yüzden boş kalır.</summary>
        internal static (string Text, int Filled, int Total) Fill(string template)
        {
            int filled = 0, total = 0;
            string text = PairRx.Replace(template, m =>
            {
                total++;
                if (!Known.Value.TryGetValue(m.Groups[1].Value, out string? tr) || !Fields(tr).SequenceEqual(Fields(m.Groups[1].Value))) return m.Value;
                filled++;
                return $"en \"{m.Groups[1].Value}\"{m.Groups[2].Value}tr \"{tr}\"";
            });
            return (Regex.Replace(text, "^language \"\"", "language \"Türkçe\"", RegexOptions.Multiline), filled, total);
        }

        private static IEnumerable<string> Fields(string s) => Regex.Matches(s, @"\{[^{}]*\}").Select(m => m.Value);

        /// <summary>Türkçe dosyası yazılan modların adları.</summary>
        public static List<string> Apply(string installPath)
        {
            var done = new List<string>();
            string plugins = Path.Combine(installPath, "Data", "SKSE", "Plugins");
            if (!Directory.Exists(plugins)) return done;
            foreach (string mod in Directory.GetDirectories(plugins))
            {
                string template = Path.Combine(mod, "lang", "template.txt"), target = Path.Combine(mod, "lang", "tr.txt"), ini = mod + ".ini";
                if (!File.Exists(template)) continue;
                var (text, filled, total) = Fill(File.ReadAllText(template));
                if (total == 0 || filled * 10 < total * 8) continue;
                bool changed = false;
                // Başkasının hazırladığı Türkçe dosyanın üstüne yazılmaz; yalnız bizimki yeni şablona göre yenilenir.
                string mark = "# AetherTranslatorTR";
                int first = text.IndexOf('\n') + 1; // dil adı ilk satırda kalır
                text = text[..first] + mark + "\n" + text[first..];
                if (!File.Exists(target) || File.ReadAllText(target) is { } old && old.Contains(mark, StringComparison.Ordinal) && old != text)
                { File.WriteAllText(target, text, new UTF8Encoding(false)); changed = true; }
                if (File.Exists(ini))
                {
                    string settings = File.ReadAllText(ini);
                    // Oyuncunun seçtiği başka dil korunur; yalnız seçilmemiş ya da İngilizce olan değişir.
                    string next = Regex.IsMatch(settings, @"(?m)^Language\s*=") ? Regex.Replace(settings, @"(?m)^Language\s*=[ \t]*(?:en)?[ \t]*(?=\r?$)", "Language=tr") : settings.TrimEnd() + "\r\nLanguage=tr\r\n";
                    if (next != settings) { File.WriteAllText(ini, next); changed = true; }
                }
                if (changed) done.Add(Path.GetFileName(mod));
            }
            return done;
        }
    }
}