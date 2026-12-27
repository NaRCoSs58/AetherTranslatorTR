using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Formats
{
    public sealed record MenuJsonText(int Index, string Path, string Value, int Start, int Length);

    /// <summary>
    /// Oyun içi mod menülerinin JSON metinleri: MCM Helper / Fallout 4 MCM (MCM\Config\&lt;Mod&gt;\config.json) ve
    /// SKSE Menu Framework (SKSEMenuFrameworkStrings.json). Yalnızca ekranda görünen değerler değişir; dosyanın kalan her
    /// baytı (anahtar, biçim, girinti, açıklama satırı) aynı kalır.
    /// </summary>
    public static class MenuJsonCodec
    {
        private static readonly JsonReaderOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        private static readonly Regex McmRx = new(@"^MCM\\Config\\[^\\]+\\(?:config|keybinds)\.json$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex StringsRx = new(@"^(?:SKSE|F4SE)\\Plugins\\[^\\]*Strings(?:_EN)?\.json$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly HashSet<string> McmVisible = new(StringComparer.Ordinal) { "text", "help", "displayName", "pageDisplayName", "desc", "description", "tooltip", "label", "header", "title", "heading" };
        public const string MenuFrameworkIni = @"SKSE\Plugins\SKSEMenuFramework.ini";

        public static bool IsMenuJson(string virtualPath) => McmRx.IsMatch(virtualPath) || StringsRx.IsMatch(virtualPath);

        /// <summary>Mod klasöründeki menü JSON dosyaları (mod köküne göre yol → tam yol).</summary>
        public static IEnumerable<(string Relative, string Full)> FindIn(string modRoot)
        {
            var found = new List<(string, string)>();
            try
            {
                string mcm = Path.Combine(modRoot, "MCM", "Config");
                if (Directory.Exists(mcm))
                    foreach (string dir in Directory.GetDirectories(mcm))
                    {
                        foreach (string name in new[] { "config.json", "keybinds.json" })
                        {
                            string file = Path.Combine(dir, name);
                            if (File.Exists(file)) found.Add((Path.Combine("MCM", "Config", Path.GetFileName(dir), name), file));
                        }
                    }
                foreach (string sub in new[] { "SKSE", "F4SE" })
                {
                    string plugins = Path.Combine(modRoot, sub, "Plugins");
                    if (!Directory.Exists(plugins)) continue;
                    foreach (string file in Directory.GetFiles(plugins, "*Strings*.json"))
                    {
                        string rel = Path.Combine(sub, "Plugins", Path.GetFileName(file));
                        if (IsMenuJson(rel)) found.Add((rel, file));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return found;
        }

        /// <summary>Çevrilecek değerler. Dosya geçerli JSON değilse boş döner; dosyaya dokunulmaz.</summary>
        public static IReadOnlyList<MenuJsonText> Read(byte[] bytes, string virtualPath)
        {
            var result = new List<MenuJsonText>();
            bool mcm = McmRx.IsMatch(virtualPath);
            int bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            try
            {
                var reader = new Utf8JsonReader(bytes.AsSpan(bom), Options);
                var names = new Stack<string>();   // her açık nesne/dizi için onu tutan özellik adı
                string property = string.Empty;
                while (reader.Read())
                {
                    switch (reader.TokenType)
                    {
                        case JsonTokenType.StartObject:
                        case JsonTokenType.StartArray:
                            names.Push(property); property = string.Empty; break;
                        case JsonTokenType.EndObject:
                        case JsonTokenType.EndArray:
                            names.Pop(); property = string.Empty; break;
                        case JsonTokenType.PropertyName:
                            property = reader.GetString() ?? string.Empty; break;
                        case JsonTokenType.String:
                        {
                            string value = reader.GetString() ?? string.Empty;
                            string owner = property.Length > 0 ? property : names.Count > 0 ? names.Peek() : string.Empty;
                            bool visible = mcm
                                ? McmVisible.Contains(owner) || (property.Length == 0 && owner == "options")
                                : names.Count == 1 && property.Length > 0; // düz "anahtar": "metin" listesi
                            if (visible && IsProse(value))
                                result.Add(new MenuJsonText(result.Count, owner, value, bom + (int)reader.TokenStartIndex, (int)(reader.BytesConsumed - reader.TokenStartIndex)));
                            property = string.Empty;
                            break;
                        }
                        default: property = string.Empty; break;
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return Array.Empty<MenuJsonText>(); }
            // Metin olarak saklanan seçenek (ModSettingString) değiştirilirse mod ayarını tanıyamaz.
            if (mcm && Encoding.UTF8.GetString(bytes).Contains("ModSettingString", StringComparison.Ordinal))
                return result.Where(r => r.Path != "options").Select((r, i) => r with { Index = i }).ToList();
            return result;
        }

        public static byte[] Write(byte[] original, string virtualPath, IReadOnlyDictionary<int, string> translated)
        {
            using var output = new MemoryStream(original.Length + 256);
            int at = 0;
            foreach (var t in Read(original, virtualPath))
            {
                if (!translated.TryGetValue(t.Index, out string? text) || string.IsNullOrWhiteSpace(text) || text == t.Value) continue;
                output.Write(original, at, t.Start - at);
                output.Write(JsonSerializer.SerializeToUtf8Bytes(text, Plain));
                at = t.Start + t.Length;
            }
            output.Write(original, at, original.Length - at);
            return output.ToArray();
        }

        /// <summary>Aynı anahtar düzeni ve aynı sayıda metin mi? (yazmadan önceki güvenlik denetimi)</summary>
        public static bool SameShape(byte[] a, byte[] b)
        {
            try { return Shape(a).SequenceEqual(Shape(b), StringComparer.Ordinal); }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return false; }
        }

        private static List<string> Shape(byte[] bytes)
        {
            int bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            var reader = new Utf8JsonReader(bytes.AsSpan(bom), Options);
            var shape = new List<string>();
            while (reader.Read())
                shape.Add(reader.TokenType is JsonTokenType.PropertyName or JsonTokenType.Number
                    ? Encoding.UTF8.GetString(reader.ValueSpan) : reader.TokenType.ToString());
            return shape;
        }

        /// <summary>SKSE Menu Framework Türkçe harfleri yalnızca bu ayar açıksa yükler; kapalıyken İ/ı/ş/ğ kare görünür.</summary>
        public static byte[] EnableTurkishGlyphs(byte[] ini)
        {
            string text = Encoding.Latin1.GetString(ini);
            return Encoding.Latin1.GetBytes(Regex.Replace(text, @"(?m)^(\s*EnableTurkish\s*=\s*)false\b", "${1}true", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        }

        private static bool IsProse(string v) =>
            !string.IsNullOrWhiteSpace(v) && !v.TrimStart().StartsWith('$') && v.Count(char.IsLetter) >= 2;
    }
}
