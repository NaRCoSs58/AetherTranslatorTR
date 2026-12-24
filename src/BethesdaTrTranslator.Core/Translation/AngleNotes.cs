using System.Globalization;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Açılı ayraç içindeki ses ve durum notları (&lt;sigh&gt;, &lt;ACCESS DENIED&gt;, &lt;User "Bosco" signed in&gt;) motor etiketi değil,
    /// oyuncunun okuduğu yazıdır. "ses:" satırlarındaki karşılıklarıyla çevrilir; gerçek etiketler tabloda olmadığı için değişmez.
    /// </summary>
    public static class AngleNotes
    {
        private static readonly Regex Note = new(@"<(\s*)([A-Za-z0-9][^<>=\r\n]{1,70}?)([.!?]*)(\s*)>", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex SignedIn = new(@"^(?:User )?(""?)([^""]+)\1 signed in$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Give = new(@"^(?:(Give|Pay|Donate) )?(\d[\d,]*) caps(?: (needed|required))?$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Lazy<Dictionary<string, string>> Table = new(() =>
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in ModUiLabels.AllScriptTexts.Where(k => k.Key.StartsWith("ses:", StringComparison.Ordinal))) d[kv.Key[4..]] = kv.Value;
            return d;
        });

        public static string Apply(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return text;
            return Note.Replace(text, m =>
            {
                string? tr = Translate(m.Groups[2].Value);
                return tr == null ? m.Value : "<" + m.Groups[1].Value + tr + m.Groups[3].Value + m.Groups[4].Value + ">";
            });
        }

        private static string? Translate(string note)
        {
            if (SignedIn.Match(note) is { Success: true } s) return $"Kullanıcı {s.Groups[1].Value}{s.Groups[2].Value}{s.Groups[1].Value} oturum açtı";
            if (Give.Match(note) is { Success: true } g) return g.Groups[2].Value.Replace(',', '.') + " kapak" + (g.Groups[3].Success ? " gerekli" : g.Groups[1].Value.ToLowerInvariant() switch { "give" => " ver", "pay" => " öde", "donate" => " bağışla", _ => "" });
            if (note.StartsWith("User Login- ", StringComparison.Ordinal)) return "Kullanıcı Girişi- " + note[12..];
            if (!Table.Value.TryGetValue(note, out string? tr)) return null;
            if (note.Count(char.IsLetter) > 1 && !note.Any(char.IsLower)) return tr.ToUpper(Tr);
            return char.IsUpper(note[0]) ? char.ToUpper(tr[0], Tr) + tr[1..] : tr;
        }
    }
}
