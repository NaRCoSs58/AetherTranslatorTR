using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>Kendi dil dosyası ayrı tutulan modların elle yazılmış Türkçesi (dictionaries\mod_dilleri_tr.txt).</summary>
    public static class ModTexts
    {
        private static readonly Regex Suffix = new(@"^(.+?)\s*(\(\{\{\}\}\)|\(anal\)|\(left\)|\(right\)|\[[MF]+\])$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> All = new(() =>
        {
            using var s = typeof(ModTexts).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.mod_dilleri_tr.txt")!;
            var all = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string>? section = null;
            foreach (string line in new StreamReader(s, Encoding.UTF8).ReadToEnd().Replace("\r", "").Split('\n'))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length == 1 && line[0] == '[' && line[^1] == ']') all[line[1..^1]] = section = new(StringComparer.Ordinal);
                else if (p.Length == 2 && section != null) section[p[0]] = p[1];
            }
            return all;
        });

        /// <summary>Satırın elle yazılmış karşılığı; önce anahtara, sonra İngilizce metne bakılır. Alanları tutmayan karşılık kullanılmaz.</summary>
        public static string? Find(string section, string? key, string english)
        {
            if (!All.Value.TryGetValue(section, out var map)) return null;
            string? tr = key != null && map.TryGetValue(key, out string? byKey) ? byKey : ByText(map, english);
            return tr != null && SameFields(english, tr) ? tr : null;
        }

        private static string? ByText(Dictionary<string, string> map, string english)
        {
            if (map.TryGetValue(english, out string? tr)) return tr;
            var m = Suffix.Match(english);
            return m.Success && ByText(map, m.Groups[1].Value) is { } root ? $"{root} {m.Groups[2].Value.Replace("left", "sol").Replace("right", "sağ")}" : null;
        }

        /// <summary>Mod, {} ve &lt;...&gt; alanlarını oyunda kendisi doldurur; sayıları ve kendileri aynı kalmalıdır.</summary>
        public static bool SameFields(string english, string turkish) => Fields(english).SequenceEqual(Fields(turkish));

        private static IEnumerable<string> Fields(string s) => Regex.Matches(s, @"\{[^{}]*\}|<[^<>]+>").Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal);
    }
}
