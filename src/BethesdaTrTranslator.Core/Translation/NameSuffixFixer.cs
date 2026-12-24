using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Kesme işaretinden sonraki ekleri okunuşa uydurur: "Caesar'nin" → "Caesar'ın", "Benny'i" → "Benny'yi", "3'de" → "3'te".
    /// Yabancı adların okunuşu "ek:Ad" satırlarındaki son hecedir (betik_yazilari_tr.txt); sayılarınki rakamdan bulunur.
    /// Tabloda olmayan ada ve tanınmayan eke dokunulmaz.
    /// </summary>
    public static class NameSuffixFixer
    {
        private static readonly Regex Rx = new(@"(?<![\p{L}\p{N}.\-'])([\p{L}\p{N}](?:[\p{L}\p{N}.,:\-]*[\p{L}\p{N}])?)'([a-zçğıöşü]{1,9})(?![\p{L}\p{N}'])", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex NumberRx = new(@"\d+(?:\.\d{3})*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly string[] Ones = { "sıfır", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz" };
        private static readonly string[] Tens = { "", "on", "yirmi", "otuz", "kırk", "elli", "altmış", "yetmiş", "seksen", "doksan" };

        public static string Fix(string text)
        {
            if (text.IndexOf('\'') < 0) return text;
            return Rx.Replace(text, m =>
            {
                string? tail = Tail(m.Groups[1].Value);
                string? suffix = tail == null ? null : Harmonise(tail, m.Groups[2].Value);
                return suffix == null ? m.Value : m.Groups[1].Value + "'" + suffix;
            });
        }

        private static string? Tail(string word)
        {
            if (!char.IsDigit(word[^1])) return ModUiLabels.AllScriptTexts.TryGetValue("ek:" + word, out string? tail) ? tail : null;
            // Saat ve kesirli sıfırların okunuşu belirsizdir (9.00'da, 8:00'de).
            if (Regex.IsMatch(word, @"[.,:]0{1,2}$")) return null;
            string number = NumberRx.Match(word).Value.Replace(".", "");
            if (number.Trim('0').Length == 0) return Ones[0];
            int zeros = number.Length - number.TrimEnd('0').Length;
            return zeros switch { 0 => Ones[number[^1] - '0'], 1 => Tens[number[^2] - '0'], 2 => "yüz", < 6 => "bin", < 9 => "milyon", _ => "milyar" };
        }

        private const string Vowels = "aeıioöuüâîû";

        internal static string? Harmonise(string tail, string suffix)
        {
            char last = tail.LastOrDefault(c => Vowels.Contains(c));
            if (last == default) return null;
            bool open = Vowels.Contains(tail[^1]), front = "eiöüî".Contains(last), round = "oöuüû".Contains(last), hard = "çfhkpsşt".Contains(tail[^1]);
            string a = front ? "e" : "a", i = front ? round ? "ü" : "i" : round ? "u" : "ı", d = hard ? "t" : "d";
            string shape = string.Concat(suffix.Select(c => "ae".Contains(c) ? 'A' : "ıiuü".Contains(c) ? 'I' : c == 't' ? 'd' : c));
            switch (shape)
            {
                case "In" or "nIn": return (open ? "n" : "") + i + "n";
                case "I" or "yI": return (open ? "y" : "") + i;
                case "A" or "yA": return (open ? "y" : "") + a;
                case "lA" or "ylA": return (open ? "y" : "") + "l" + a;
                case "dA" or "dAn": return d + a + shape[2..];
                case "dIr": return d + i + "r";
                case "lI": return "l" + i;
                case "lIk": return "l" + i + "k";
                case "lAr": return "l" + a + "r";
            }
            if (shape.StartsWith("lAr", StringComparison.Ordinal) && shape.Length > 3)
                return Harmonise("l" + a + "r", suffix[3..]) is { } more ? "l" + a + "r" + more : null;
            // Mürverimiz → Kıdemlimiz, Mürverinizin → Kıdemlinizin, Mürver'inin → Kıdemlisinin.
            if (shape.StartsWith("ImIz", StringComparison.Ordinal) || shape.StartsWith("InIz", StringComparison.Ordinal))
            {
                string own = (open ? "" : i) + shape[1] + i + "z";
                return shape.Length == 4 ? own : Harmonise(own, suffix[4..]) is { } rest ? own + rest : null;
            }
            // Keplerimi → kapaklarımı, keplerinden → kapaklarından (iyelik + hâl).
            if (Regex.Match(shape, "^I([mn])(I|A|In|dA|dAn)?$") is { Success: true } o && shape is not ("In" or "InIn"))
            {
                string stem = (open ? "" : i) + o.Groups[1].Value, end = o.Groups[2].Value.Replace("d", "D");
                return stem + end.Replace("I", i).Replace("A", a).Replace("D", "d");
            }
            if (shape == "InIn") return (open ? "s" : "") + i + "n" + i + "n";
            // "-daki"den sonrası her zaman ince okunur: Vegas'takilerin.
            return shape.StartsWith("dAkI", StringComparison.Ordinal) ? d + a + suffix[2..] : null;
        }
    }
}
