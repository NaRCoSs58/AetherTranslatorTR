using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Translation;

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
                if (ApplyJson(mod)) done.Add(Path.GetFileName(mod));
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

        /// <summary>"strings" bölümü İngilizce metni anahtar olarak kullanan modlar (lang\_template.json); dil, .ini içindeki iLanguage / sLanguageFile ile seçilir.</summary>
        private static bool ApplyJson(string mod)
        {
            const string mark = "AetherTranslatorTR";
            string template = Path.Combine(mod, "lang", "_template.json"), target = Path.Combine(mod, "lang", "turkish.json"), ini = mod + ".ini";
            if (!File.Exists(template) || !File.Exists(ini)) return false;
            try
            {
                if (JsonNode.Parse(File.ReadAllText(template)) is not JsonObject doc || doc["strings"] is not JsonObject strings) return false;
                var keys = strings.Select(s => s.Key).ToList();
                int filled = 0;
                foreach (string key in keys)
                {
                    string? tr = ModTexts.Find(Path.GetFileName(mod), null, key.Replace("\n", "\\n"))?.Replace("\\n", "\n");
                    strings[key] = tr ?? string.Empty; // boş satırı mod kendisi İngilizce gösterir
                    if (tr != null) filled++;
                }
                if (keys.Count == 0 || filled * 10 < keys.Count * 8) return false;
                doc["_comment"] = mark;
                doc["language"] = "Türkçe";
                doc["gameLanguage"] = "TURKISH";
                string text = doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                bool changed = false;
                if (!File.Exists(target) || File.ReadAllText(target) is { } old && old.Contains(mark, StringComparison.Ordinal) && old != text)
                { File.WriteAllText(target, text, new UTF8Encoding(false)); changed = true; }
                // Oyuncunun seçtiği başka dil korunur; yalnız otomatik ya da İngilizce olan değişir.
                string settings = File.ReadAllText(ini);
                if (Regex.IsMatch(settings, @"(?m)^iLanguage\s*=\s*[01]\s*$") && Regex.IsMatch(settings, @"(?m)^sLanguageFile\s*=[ \t]*\r?$"))
                {
                    settings = Regex.Replace(settings, @"(?m)^(iLanguage\s*=\s*)[01]", "${1}3");
                    File.WriteAllText(ini, Regex.Replace(settings, @"(?m)^(sLanguageFile\s*=)[ \t]*(?=\r?$)", "$1 turkish"));
                    changed = true;
                }
                return changed;
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return false; }
        }
    }
}