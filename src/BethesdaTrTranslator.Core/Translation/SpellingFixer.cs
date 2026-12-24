using System.Globalization;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Kurulu yamalarda ve çevirilerde kalan yazım yanlışları ("göremiyrum", "Çilginlik", "varmı"). "yazim:" satırlarındaki
    /// sözcükler tek tek düzeltilir; İngilizce metinde de geçen sözcüğe (özel ad) ve etiketlerin içine dokunulmaz.
    /// </summary>
    public static class SpellingFixer
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Lazy<Dictionary<string, string>> Table = new(() => ModUiLabels.AllScriptTexts
            .Where(k => k.Key.StartsWith("yazim:", StringComparison.Ordinal)).ToDictionary(k => k.Key[6..], k => k.Value, StringComparer.Ordinal));
        private static readonly Regex WordRx = new(@"<[^<>]*>|\{[^{}]*\}|\[[^\[\]]*\]|(?<![\p{L}\p{N}'’\-._\\/&$%=])\p{L}{2,}(?![\p{L}\p{N}_=]|[.\-]\p{L})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static string Fix(string text, string? english = null)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return WordRx.Replace(text, m =>
            {
                string word = m.Value;
                if (word[0] is '<' or '{' or '[' || !Table.Value.TryGetValue(word.ToLower(Tr), out string? good)) return word;
                if (english != null && Regex.IsMatch(english, $@"(?<!\p{{L}}){word}(?!\p{{L}})", RegexOptions.CultureInvariant)) return word;
                if (word.Length > 1 && !word.Any(char.IsLower)) return good.ToUpper(Tr);
                return char.IsUpper(word[0]) ? char.ToUpper(good[0], Tr) + good[1..] : good;
            });
        }
    }
}
