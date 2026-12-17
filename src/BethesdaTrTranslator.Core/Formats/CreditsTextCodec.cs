using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// Interface\credits.txt (Skyrim/Fallout yapımcı listesi). Yalnızca BÜYÜK HARFLİ görev başlıkları çevrilir
    /// ("LEAD PRODUCER"); ad soyad satırları, &lt;img&gt;/&lt;b&gt; etiketli satırlar ve adresler olduğu gibi kalır.
    /// Satır yapısı ve satır sonları birebir korunur; çıktı UTF-8 BOM'lu yazılır (motor bunu okur).
    /// </summary>
    public static class CreditsTextCodec
    {
        public const string FileName = "credits.txt";
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Regex LineSplit = new(@"(\r\n|\n|\r)", RegexOptions.Compiled);

        public static bool IsCreditsPath(string? path) =>
            string.Equals(Path.GetFileName(path ?? string.Empty), FileName, StringComparison.OrdinalIgnoreCase);

        /// <summary>Görev başlığı mı: en az iki büyük harf, hiç küçük harf yok, etiket/adres yok.</summary>
        public static bool IsHeading(string line)
        {
            string t = line.Trim();
            if (t.Length < 2 || t.Contains('<') || t.Contains('@') ||
                t.Contains("WWW.", StringComparison.OrdinalIgnoreCase) || t.Contains("HTTP", StringComparison.OrdinalIgnoreCase))
                return false;
            int upper = 0;
            foreach (char c in t)
            {
                if (char.IsLower(c)) return false;
                if (char.IsUpper(c)) upper++;
            }
            return upper >= 2;
        }

        public static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            int skip = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            return new UTF8Encoding(false).GetString(bytes, skip, bytes.Length - skip);
        }

        /// <summary>(satır numarası, başlık metni) — satır numarası <see cref="Write"/> için anahtardır.</summary>
        public static List<(int Index, string Text)> ReadHeadings(byte[] bytes)
        {
            var result = new List<(int, string)>();
            int index = 0;
            foreach (string part in LineSplit.Split(Decode(bytes)))
            {
                if (IsSeparator(part)) continue;
                if (IsHeading(part)) result.Add((index, part.Trim()));
                index++;
            }
            return result;
        }

        public static byte[] Write(byte[] original, IReadOnlyDictionary<int, string> translatedByLine)
        {
            var sb = new StringBuilder();
            int index = 0;
            foreach (string part in LineSplit.Split(Decode(original)))
            {
                if (IsSeparator(part)) { sb.Append(part); continue; }
                string line = part;
                if (IsHeading(part) && translatedByLine.TryGetValue(index, out string? tr) &&
                    !string.IsNullOrWhiteSpace(tr) && tr.IndexOfAny(new[] { '\r', '\n', '<', '>' }) < 0)
                {
                    int lead = part.Length - part.TrimStart().Length;
                    int trail = part.Length - part.TrimEnd().Length;
                    line = part.Substring(0, lead) + tr.Trim().ToUpper(Tr) + part.Substring(part.Length - trail);
                }
                sb.Append(line);
                index++;
            }
            var enc = new UTF8Encoding(true);
            var body = enc.GetBytes(sb.ToString());
            var output = new byte[3 + body.Length];
            output[0] = 0xEF; output[1] = 0xBB; output[2] = 0xBF;
            Buffer.BlockCopy(body, 0, output, 3, body.Length);
            return output;
        }

        private static bool IsSeparator(string part) => part is "\r\n" or "\n" or "\r";
    }
}
