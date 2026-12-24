using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Fallout: New Vegas ve Fallout 3'te aynı grubun, yerin ve rütbenin her satırda aynı adla geçmesini sağlar.
    /// "terim:İngilizce|yanlış,yanlış" → doğrusu (sonunda * varsa tamlama: "Topluluğu'na"), "unvan:Major" → Binbaşı.
    /// Yalnız İngilizcesinde o sözcük geçen satır değişir; ek yeni sözcüğe uydurulur.
    /// </summary>
    public static class FalloutTermUnifier
    {
        private sealed record Rule(Regex English, Regex Turkish, string Good, bool Possessive, bool Title);

        private static readonly Lazy<List<Rule>> Rules = new(() =>
        {
            var list = new List<Rule>();
            foreach (var (key, good) in ModUiLabels.AllScriptTexts)
            {
                if (key.StartsWith("unvan:", StringComparison.Ordinal))
                {
                    string en = Regex.Escape(key[6..]);
                    list.Add(new Rule(Rx($@"(?<!\p{{L}}){en} \p{{Lu}}"), Rx($@"(?<![\p{{L}}'])(?:{Regex.Escape(good)} )?{en}(?= \p{{Lu}})"), good, false, true));
                }
                else if (key.StartsWith("terim:", StringComparison.Ordinal) && key.IndexOf('|') is > 0 and var bar)
                {
                    string bad = string.Join('|', key[(bar + 1)..].Split(',').OrderByDescending(b => b.Length).Select(Regex.Escape));
                    list.Add(new Rule(Rx($@"(?i)(?<!\p{{L}}){Regex.Escape(key[6..bar])}s?(?!\p{{L}})"), Rx($@"(?<![\p{{L}}'\-])(?:{bad})('?)([a-zçğıöşü]*)(?![\p{{L}}'])"), good.TrimEnd('*'), good.EndsWith('*'), false));
                }
            }
            return list;
        });

        private static Regex Rx(string pattern) => new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static bool Applies(GameType? game) => game is GameType.FalloutNV or GameType.Fallout3;

        public static string Fix(string english, string text)
        {
            // Vegas ve Fallout 3 seçeneklerinde "[Attack] ..." tuş değil, saldırı cevabıdır.
            if (text.StartsWith("[Attack] ", StringComparison.Ordinal)) text = "[Saldır] " + text[9..];
            foreach (var rule in Rules.Value)
            {
                if (!rule.Turkish.IsMatch(text) || !rule.English.IsMatch(english)) continue;
                text = rule.Turkish.Replace(text, m =>
                {
                    if (rule.Title || m.Groups[2].Length == 0) return rule.Good;
                    string? suffix = Suffix(rule, m.Groups[2].Value);
                    if (suffix == null) return m.Value;
                    // Hortlak + ın → Hortlağın
                    bool soften = rule.Good.EndsWith('k') && suffix.Length > 0 && "ıiuüae".Contains(suffix[0]);
                    return (soften ? rule.Good[..^1] + "ğ" : rule.Good) + suffix;
                });
            }
            return text;
        }

        private static string? Suffix(Rule rule, string old)
        {
            string tail = rule.Good.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
            // Okunuşu bilinen özel ad kesmeyle yazılır: Projektör'den → Searchlight'tan.
            if (!rule.Possessive && ModUiLabels.AllScriptTexts.TryGetValue("ek:" + rule.Good[(rule.Good.LastIndexOf(' ') + 1)..], out string? spoken))
                return NameSuffixFixer.Harmonise(spoken, old) is { } s ? "'" + s : null;
            if (!rule.Possessive)
            {
                // Takipçiler + lerden: çoğul eki ikinci kez gelmez.
                if (Regex.IsMatch(tail, "l[ae]r$") && Regex.IsMatch(old, "^l[ae]r")) { old = old[3..]; if (old.Length == 0) return string.Empty; }
                return NameSuffixFixer.Harmonise(tail, old);
            }
            if (Regex.IsMatch(old, "^l[ae]r")) return null;
            // Tamlama eki almış ad: Topluluğu + nu / na / nda / ndan.
            string? plain = NameSuffixFixer.Harmonise(tail, old.Length > 2 && old[0] == 'n' && old[1] is 'd' or 't' ? old[1..] : old.TrimStart('n') is { Length: > 0 } rest && old.Length <= 2 ? rest : old);
            if (plain == null) return null;
            return plain[0] == 'd' ? "n" + plain : plain[0] == 'y' && plain.Length == 2 ? "n" + plain[1..] : plain;
        }
    }
}
