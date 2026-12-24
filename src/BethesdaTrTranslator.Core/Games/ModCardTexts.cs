using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>
    /// Mod kütüphanesi kartlarının Türkçe adı ve kısa özeti (dictionaries\mod_kartlari_tr.txt). Listede olmayan modun adı
    /// sürüm ve paket artıklarından arındırılır; özeti dışarıdan (Nexus açıklamasının çevirisi) gelir.
    /// </summary>
    public static class ModCardTexts
    {
        private static readonly Lazy<Dictionary<string, (string Name, string Summary)>> Rows = new(() =>
        {
            var map = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
            using var stream = typeof(ModCardTexts).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.mod_kartlari_tr.txt");
            if (stream == null) return map;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (reader.ReadLine() is { } line)
            {
                string[] p = line.Split('\t');
                if (!line.StartsWith('#') && p.Length == 3) map[p[0].Trim()] = (p[1].Trim(), p[2].Trim());
            }
            return map;
        });

        public static bool TryGet(string site, int nexusId, string modName, out string name, out string summary)
        {
            bool hit = Rows.Value.TryGetValue($"{site} {modName.Trim()}", out var row) || nexusId > 0 && Rows.Value.TryGetValue($"{site} {nexusId}", out row);
            (name, summary) = hit ? row : (string.Empty, string.Empty);
            return hit;
        }

        /// <summary>"RaceMenu - RaceMenu Anniversary Edition v0-5-0-0" → "RaceMenu Anniversary Edition".</summary>
        public static string CleanName(string name)
        {
            string s = Regex.Replace(name.Replace('_', ' '), @"(?i)\s*[-–(]?\s*\b(?:v(?:er(?:sion)?)?\.?\s*)?\d+(?:[-. ]\d+)+[a-z]?\b\)?\s*$", string.Empty);
            s = Regex.Replace(s, @"(?i)\s*[-–(]\s*(?:NMM|FOMOD|BSA|Main File|SSE|SE|AE|SE AE|NMM Compatible|FOMOD Installer|All In One)\)?\s*$", string.Empty);
            string[] parts = Regex.Split(s, @"\s+-\s+");
            if (parts.Length == 2 && (parts[1].StartsWith(parts[0], StringComparison.OrdinalIgnoreCase) || parts[0].StartsWith(parts[1], StringComparison.OrdinalIgnoreCase)))
                s = parts[1].Length > parts[0].Length ? parts[1] : parts[0];
            s = Regex.Replace(s, @"\s+", " ").Trim(' ', '-', '–');
            return s.Length > 1 ? s : name;
        }

        /// <summary>Uzun açıklamadan ilk bir iki cümle; kartta sığacak uzunlukta, sözcük ortasında kesilmeden.</summary>
        public static string Shorten(string text, int max = 150)
        {
            text = Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(text ?? string.Empty, @"<[^>]+>|\[/?[a-z*]+[^\]]*\]", " ")), @"\s+", " ").Trim();
            if (text.Length <= max) return text;
            string best = string.Empty;
            foreach (Match m in Regex.Matches(text, @"[.!?](?=\s|$)"))
            {
                if (m.Index + 1 > max) break;
                best = text[..(m.Index + 1)];
            }
            if (best.Length >= 40) return best;
            int cut = text.LastIndexOf(' ', max - 1);
            return text[..(cut > 0 ? cut : max - 1)].TrimEnd(',', ';', ':', '-', ' ') + "…";
        }
    }
}
