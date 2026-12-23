using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// Fallout 3 / New Vegas / Oblivion menü yazıları. Devam Et / Yükle / Ayarlar / envanter ve durum etiketlerinin çoğu
    /// .esm içinde değil, oyunun .exe dosyasındaki varsayılan GMST değerleridir; Oblivion'un menü düğmeleri ise
    /// menus\strings.xml içindedir. Burada exe'den İngilizce varsayılanlar okunur ve çeviriler küçük bir eklentiye
    /// (<see cref="PluginName"/>) GMST kaydı olarak yazılır. Exe dosyasına hiçbir zaman yazılmaz.
    /// </summary>
    public static class GamebryoUiText
    {
        public const string PluginName = "AetherTR_Arayuz.esp";
        public const string OblivionStringsXml = @"menus\strings.xml";

        public static bool Applies(GameType? game) =>
            game is GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic;

        private static string ExeName(GameType game) => game switch
        {
            GameType.Fallout3 => "Fallout3.exe",
            GameType.FalloutNV => "FalloutNV.exe",
            _ => "Oblivion.exe"
        };

        private static string MasterName(GameType game) => game switch
        {
            GameType.Fallout3 => "Fallout3.esm",
            GameType.FalloutNV => "FalloutNV.esm",
            _ => "Oblivion.esm"
        };

        // ------------------------------------------------------------------ elle hazırlanmış Türkçe karşılıklar

        private static readonly Lazy<Dictionary<string, string>> Curated = new(LoadCurated);

        /// <summary>
        /// Anahtar + İngilizce metin birebir eşleşirse elle hazırlanmış Türkçeyi verir. Sözlükte "=" olanlar
        /// (tuş adı, kod satırı) için çeviri İngilizcenin aynısıdır.
        /// </summary>
        public static bool TryGetCurated(string editorId, string english, out string turkish)
        {
            turkish = string.Empty;
            if (string.IsNullOrEmpty(editorId) || string.IsNullOrWhiteSpace(english)) return false;
            bool oblivion = ActiveFamily.Value == GameFamily.OblivionClassic;
            string hash = Hash(english);
            string? t = null;
            if (!(oblivion && Curated.Value.TryGetValue(CuratedKey("obl:" + editorId, hash), out t)) &&
                !Curated.Value.TryGetValue(CuratedKey(editorId, hash), out t)) return false;
            if (oblivion) t = OblivionTerms(t);
            if (t == "=") { turkish = english; return true; }
            if (t == "\\s") { turkish = " "; return true; } // " of " gibi bağlaçlar: Türkçede yalnızca boşluk kalır
            int lead = english.Length - english.TrimStart().Length;
            int trail = english.Length - english.TrimEnd().Length;
            turkish = english[..lead] + t.Replace("\\n", "\n").Replace("\\s", " ") + english[(english.Length - trail)..];
            return true;
        }

        /// <summary>Tüm oyunlar için: GMST adı (Skyrim/Fallout 4'te metin tablosu bağlamından) ya da "$" menü anahtarıyla arar.</summary>
        public static bool TryGetCurated(TranslatableEntry entry, out string turkish)
        {
            turkish = string.Empty;
            string id = CuratedId(entry);
            return id.Length > 0 && TryGetCurated(id, entry.OriginalText, out turkish);
        }

        /// <summary>Çevrilen oyun ailesi; aynı anahtar oyunlar arasında farklı terimle geçebilir (Strength: Kuvvet / Güç).</summary>
        internal static readonly System.Threading.AsyncLocal<GameFamily?> ActiveFamily = new();

        /// <summary>Oblivion metinlerinde "skill" her yerde "yetenek"tir; menü yazıları da aynı kelimeyi kullanır.</summary>
        internal static string OblivionTerms(string text) => BeceriRx.Replace(text, m =>
        {
            string tr = m.Value.ToLower(Tr) switch
            {
                "becerisi" or "beceriyi" => "yeteneği",
                "becerin" => "yeteneğin",
                "beceriler" => "yetenekler",
                _ => "yetenek"
            };
            if (m.Value.Length > 1 && char.IsUpper(m.Value[1])) return tr.ToUpper(Tr);
            return char.IsUpper(m.Value[0]) ? char.ToUpper(tr[0], Tr) + tr[1..] : tr;
        });

        private static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Regex BeceriRx = new("(?:beceri|Beceri|BECERİ)(?:ler|LER|si|Sİ|yi|Yİ|n(?!i)|N(?!İ))?", RegexOptions.Compiled);

        private const string LocalizedGmst = "GMST:DATA (";

        private static string CuratedId(TranslatableEntry e)
        {
            string type = e.RecordType ?? string.Empty;
            if (type == "GMST") return e.EditorId ?? string.Empty; // Oblivion strings.xml satırları da böyle gelir
            if (e.SourceKind == TextSourceKind.InterfaceText) return e.InterfaceKey ?? string.Empty;
            return type.StartsWith(LocalizedGmst, StringComparison.Ordinal) ? type[LocalizedGmst.Length..].TrimEnd(')') : string.Empty;
        }

        /// <summary>Menüde, düğmede ya da kısa oyun iletisinde görünen metin mi?</summary>
        public static bool IsMenuText(TranslatableEntry e) =>
            e.SourceKind == TextSourceKind.InterfaceText || (e.RecordType ?? string.Empty).StartsWith("GMST", StringComparison.Ordinal);

        private static string CuratedKey(string id, string hash) => id.Trim().ToLowerInvariant() + "|" + hash;

        internal static string Hash(string text)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(text.Trim())) h = (h ^ b) * 16777619;
            return h.ToString("x8");
        }

        private static Dictionary<string, string> LoadCurated()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.gamebryo_ui_tr.txt");
            if (s == null) return d;
            using var r = new StreamReader(s, Encoding.UTF8);
            while (r.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length == 3) d[CuratedKey(p[0], p[1])] = p[2];
            }
            return d;
        }

        // ------------------------------------------------------------------ exe'deki varsayılan GMST metinleri

        private static readonly Regex SettingName = new("^s[A-Z][A-Za-z0-9_]{3,}$", RegexOptions.Compiled);
        private static readonly Regex CodeLikeValue = new(@"^[a-z]{1,2}[A-Z]\w+$|^UI[A-Z]\w+$|\\|\.(nif|dds|wav|kf|ini|xml|dll|exe)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex TechnicalName = new(@"^sDebug|Icon|Sound$|Path$|^s(Free|GetValue)$", RegexOptions.Compiled);

        /// <summary>Oyunun exe dosyasındaki varsayılan GMST metinleri (ad → İngilizce). Okunamazsa boş döner.</summary>
        public static IReadOnlyDictionary<string, string> ReadExeDefaults(string gameInstallPath, GameType game)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string exe = Path.Combine(gameInstallPath, ExeName(game));
            if (!Applies(game) || !File.Exists(exe)) return result;
            byte[] image;
            try { image = File.ReadAllBytes(exe); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return result; }

            foreach (var (name, value) in ReadDefaults(image))
                if (value.Any(char.IsLetter) && !CodeLikeValue.IsMatch(value) && !TechnicalName.IsMatch(name))
                    result.TryAdd(name, value);
            return result;
        }

        private readonly record struct Section(string Name, uint Va, uint Raw, uint Size);

        internal static IReadOnlyDictionary<string, string> ReadDefaults(byte[] b)
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (b.Length < 0x200 || b[0] != 'M' || b[1] != 'Z') return found;
            int pe = BitConverter.ToInt32(b, 0x3C);
            if (pe <= 0 || pe + 0x100 > b.Length || b[pe] != 'P' || b[pe + 1] != 'E' || BitConverter.ToUInt16(b, pe + 24) != 0x10B)
                return found; // yalnızca 32 bit PE
            int count = BitConverter.ToUInt16(b, pe + 6), optional = BitConverter.ToUInt16(b, pe + 20);
            uint imageBase = BitConverter.ToUInt32(b, pe + 52);
            var sections = new List<Section>();
            for (int i = 0; i < count; i++)
            {
                int q = pe + 24 + optional + i * 40;
                if (q + 40 > b.Length) return found;
                uint raw = BitConverter.ToUInt32(b, q + 20), size = BitConverter.ToUInt32(b, q + 16);
                if (raw >= b.Length) continue;
                size = (uint)Math.Min(size, b.Length - raw);
                sections.Add(new Section(Encoding.ASCII.GetString(b, q, 8).TrimEnd('\0'), BitConverter.ToUInt32(b, q + 12), raw, size));
            }

            string? At(uint address)
            {
                if (address < imageBase) return null;
                uint rva = address - imageBase;
                foreach (var s in sections)
                    if (s.Name is ".rdata" or ".data" && rva >= s.Va && rva < s.Va + s.Size)
                        return ReadText(b, (int)(rva - s.Va + s.Raw));
                return null;
            }
            void Add(uint nameAt, uint valueAt)
            {
                string? name = At(nameAt);
                if (name == null || !SettingName.IsMatch(name)) return;
                string? value = At(valueAt);
                if (value != null) found.TryAdd(name, value);
            }

            // Fallout 3: .data içindeki { değer, ad } işaretçi çiftleri.
            foreach (var s in sections.Where(s => s.Name == ".data"))
                for (long i = s.Raw + 4; i + 4 <= s.Raw + s.Size; i += 4)
                    Add(BitConverter.ToUInt32(b, (int)i), BitConverter.ToUInt32(b, (int)i - 4));
            // Oblivion: push değer; push ad.   Fallout 3: mov [r+8], ad; mov [r+4], değer.
            foreach (var s in sections.Where(s => s.Name == ".text"))
                for (long l = s.Raw; l + 14 <= s.Raw + s.Size; l++)
                {
                    int i = (int)l;
                    if (b[i] == 0x68 && b[i + 5] == 0x68)
                        Add(BitConverter.ToUInt32(b, i + 6), BitConverter.ToUInt32(b, i + 1));
                    else if (b[i] == 0xC7 && b[i + 2] == 8 && b[i + 7] == 0xC7 && b[i + 9] == 4)
                        Add(BitConverter.ToUInt32(b, i + 3), BitConverter.ToUInt32(b, i + 10));
                }

            // New Vegas'ın kod bölümü Steam tarafından şifreli olduğundan işaretçiler okunamaz; adın hemen ardındaki
            // metin varsayılan değerdir (Oblivion'da işaretçilerle karşılaştırıldı: 844 kaydın 837'si aynı, kalan 7'si
            // aşağıdaki "ad / kod benzeri" süzgecine takılıyor).
            if (found.Count < 100)
                foreach (var s in sections.Where(s => s.Name == ".rdata"))
                {
                    string? previous = null;
                    int o = (int)s.Raw, end = (int)(s.Raw + s.Size);
                    while (o < end)
                    {
                        string? text = ReadText(b, o);
                        if (string.IsNullOrEmpty(text)) { previous = null; o += 4; continue; }
                        if (previous != null && SettingName.IsMatch(previous) && !Regex.IsMatch(text, "^[a-z]{1,2}[A-Z]") && text.All(c => c < 0x80))
                            found.TryAdd(previous, text);
                        previous = text;
                        o = (o + text.Length + 4) & ~3;
                    }
                }
            return found;
        }

        private static string? ReadText(byte[] b, int offset)
        {
            int e = offset;
            while (e < b.Length && b[e] != 0 && e - offset < 3000)
            {
                if (b[e] < 32 && b[e] is < 9 or > 13) return null;
                e++;
            }
            return Encoding.Latin1.GetString(b, offset, e - offset);
        }

        // ------------------------------------------------------------------ eklenti (AetherTR_Arayuz.esp)

        /// <summary>Tek master'lı, yalnızca GMST kayıtları içeren eklenti üretir.</summary>
        public static byte[] BuildPlugin(GameType game, IReadOnlyDictionary<string, string> settings, Encoding encoding)
        {
            int headerSize = game == GameType.OblivionClassic ? 20 : 24;
            var ordered = settings.Where(k => !string.IsNullOrEmpty(k.Value)).OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToList();

            using var records = new MemoryStream();
            uint formId = 0x01000800;
            foreach (var (name, value) in ordered)
            {
                using var payload = new MemoryStream();
                WriteSub(payload, "EDID", Encoding.ASCII.GetBytes(name + "\0"));
                WriteSub(payload, "DATA", encoding.GetBytes(value + "\0"));
                WriteRecord(records, "GMST", formId++, payload.ToArray(), headerSize, game);
            }

            using var head = new MemoryStream();
            using (var hedr = new MemoryStream())
            {
                hedr.Write(BitConverter.GetBytes(game switch { GameType.Fallout3 => 0.94f, GameType.FalloutNV => 1.34f, _ => 1.0f }));
                hedr.Write(BitConverter.GetBytes(ordered.Count + 1)); // kayıt + GRUP sayısı
                hedr.Write(BitConverter.GetBytes(0x800u + (uint)ordered.Count));
                WriteSub(head, "HEDR", hedr.ToArray());
            }
            WriteSub(head, "CNAM", Encoding.ASCII.GetBytes("AetherTranslatorTR\0"));
            WriteSub(head, "MAST", Encoding.ASCII.GetBytes(MasterName(game) + "\0"));
            WriteSub(head, "DATA", new byte[8]);

            using var output = new MemoryStream();
            WriteRecord(output, "TES4", 0, head.ToArray(), headerSize, game);
            output.Write(Encoding.ASCII.GetBytes("GRUP"));
            output.Write(BitConverter.GetBytes((uint)(records.Length + headerSize)));
            output.Write(Encoding.ASCII.GetBytes("GMST"));
            output.Write(new byte[headerSize - 12]);
            records.Position = 0;
            records.CopyTo(output);
            byte[] bytes = output.ToArray();
            PluginRecordCodec.VerifyPluginBinaryIntegrity(bytes, game);
            return bytes;
        }

        private static void WriteSub(Stream s, string type, byte[] data)
        {
            s.Write(Encoding.ASCII.GetBytes(type));
            s.Write(BitConverter.GetBytes(checked((ushort)data.Length)));
            s.Write(data);
        }

        private static void WriteRecord(Stream s, string type, uint formId, byte[] payload, int headerSize, GameType game)
        {
            s.Write(Encoding.ASCII.GetBytes(type));
            s.Write(BitConverter.GetBytes((uint)payload.Length));
            s.Write(new byte[4]); // bayraklar
            s.Write(BitConverter.GetBytes(formId));
            s.Write(new byte[4]); // sürüm denetimi
            if (headerSize == 24)
            {
                s.Write(BitConverter.GetBytes((ushort)(game == GameType.Fallout3 ? 2 : 15)));
                s.Write(new byte[2]);
            }
            s.Write(payload);
        }

        /// <summary>Data klasöründeki mevcut AetherTR_Arayuz.esp içindeki GMST metinleri (elle eklenmiş olabilir; korunur).</summary>
        public static IReadOnlyDictionary<string, string> ReadExistingPlugin(string dataPath, GameType game, Encoding encoding)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string path = Path.Combine(dataPath, PluginName);
            if (!File.Exists(path)) return d;
            try
            {
                foreach (var e in PluginRecordCodec.Extract(path, encoding, game).EmbeddedEntries)
                    if (e.RecordType == "GMST" && e.EditorId.Length > 0) d[e.EditorId] = e.OriginalText;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { }
            return d;
        }

        // ------------------------------------------------------------------ Oblivion menus\strings.xml

        private static readonly Regex XmlLine = new(@"<(_\w+)>([^<]*)</\1>", RegexOptions.Compiled);

        /// <summary>strings.xml içindeki { sıra, ad, metin } üçlüleri.</summary>
        public static IReadOnlyList<(int Index, string Name, string Text)> ReadStringsXml(byte[] bytes, Encoding encoding) =>
            XmlLine.Matches(encoding.GetString(bytes)).Select((m, i) => (i, m.Groups[1].Value, m.Groups[2].Value.Trim())).ToList();

        /// <summary>Yalnızca etiket içi metinler değişir; yorumlar, sıra ve boşluklar aynı kalır.</summary>
        public static byte[] WriteStringsXml(byte[] original, IReadOnlyDictionary<int, string> turkish, Encoding encoding)
        {
            int index = -1;
            string xml = XmlLine.Replace(encoding.GetString(original), m =>
            {
                index++;
                if (!turkish.TryGetValue(index, out string? t) || string.IsNullOrWhiteSpace(t) || t.IndexOfAny(new[] { '<', '>', '&' }) >= 0)
                    return m.Value;
                return $"<{m.Groups[1].Value}> {t.Trim()} </{m.Groups[1].Value}>";
            });
            return encoding.GetBytes(xml);
        }
    }
}
