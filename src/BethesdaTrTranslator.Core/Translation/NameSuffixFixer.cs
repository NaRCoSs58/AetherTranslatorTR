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
                string? suffix = Owned(m.Groups[1].Value, m.Groups[2].Value) ?? (Tail(m.Groups[1].Value) is { } tail ? Harmonise(tail, m.Groups[2].Value) : null);
                return suffix == null ? m.Value : m.Groups[1].Value + "'" + suffix;
            });
        }

        private static string? Tail(string word)
        {
            if (!char.IsDigit(word[^1])) return ModUiLabels.AllScriptTexts.TryGetValue("ek:" + word, out string? tail) ? tail : TurkishRx.IsMatch(word) ? word : null;
            // Saat ve kesirli sıfırların okunuşu belirsizdir (9.00'da, 8:00'de).
            if (Regex.IsMatch(word, @"[.,:]0{1,2}$")) return null;
            string number = NumberRx.Match(word).Value.Replace(".", "");
            if (number.Trim('0').Length == 0) return Ones[0];
            int zeros = number.Length - number.TrimEnd('0').Length;
            return zeros switch { 0 => Ones[number[^1] - '0'], 1 => Tens[number[^2] - '0'], 2 => "yüz", < 6 => "bin", < 9 => "milyon", _ => "milyar" };
        }

        // Türkçe harf taşıyan ya da Türkçeye çevrilmiş adlar yazıldığı gibi okunur: Sığınak'da → Sığınak'ta, Kolej'ın → Kolej'in.
        private static readonly Regex TurkishRx = new(@"^\p{Lu}\p{Ll}*[çğıöşü]\p{Ll}*$|^[ÇĞİÖŞÜ]\p{Ll}{2,}$|^(?:\p{Lu}\p{Ll}+(?:kent|yurt|koru|diyar|konak)|Kolej|Lejyon|Lonca|Kral|Kurye|Kale|Kaya|Kovboy|Tomar|Saray|Vadi|Baraj|Patron|Sentetik|\p{Lu}\p{Ll}{3,}(?:lar|ler)|Cumhuriyet|Tapınak|Mahzen|Kont|Kasaba|Orman|Liman|Kuzey|Meclis|Konsey|Tarikat|Mabet|Mabed)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        // Tamlama adları araya "n" alır: Kalesi'a → Kalesi'ne, Kampı'ta → Kampı'nda.
        private static readonly Regex OwnedRx = new(@"(?:Kalesi|Salonu|Testi|Ruhu|Kurdu|Kampı|Koleji|Hanı|Höyüğü|Tepesi|Kulesi|Adası|Zırhı|[Oo]cağı|[Aa]na(?:sı|ları)|Çocukları|Toprakları|Simsarları|Animusları|Konağı|Koruluğu|Kardeşliği|Alanı|Tezg[aâ]hı|İzcisi|İşaretçisi|Dövüşçüsü|Gözcüsü|Aslanı|Gölü|Çölü|Nişanı|Çetesi|Kayası|Çiftliği|Bölgesi|Direnişi|[Çç]eşmesi|Doruğu|Çağrısı|Lügatı|Yıldızı|Mülkü|Hazinesi|Kapanı|Kulübü|Geçidi|Işığı|Laboratuvarı|Isırığı|Tuzağı|Konyağı|[Şş]arabı|Bayırı|Duvarı|Çekirdeği|Köyü|Şehri|Madeni|Mabedi|Tapınağı|Sarayı|Kapısı|Mağarası|Loncası|Lejyonu|Barajı|Köprüsü|Limanı|Ormanı|Vadisi|Meclisi|Konseyi|Malikanesi|Şafakmuhafızı|Harabeleri|Kabri|İstasyonu|Şirketi|[Mm]ührü)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static string? Owned(string word, string suffix)
        {
            if (!OwnedRx.IsMatch(word)) return null;
            char last = word[^1];
            string a = last is 'i' or 'ü' ? "e" : "a", i = last.ToString();
            string shape = string.Concat(suffix.Select(c => "ae".Contains(c) ? 'A' : "ıiuü".Contains(c) ? 'I' : c == 't' ? 'd' : c));
            return shape switch
            {
                "A" or "yA" or "nA" => "n" + a,
                "I" or "yI" or "nI" => "n" + i,
                "In" or "nIn" or "InIn" => "n" + i + "n",
                "dA" or "ndA" => "nd" + a,
                "dAn" or "ndAn" => "nd" + a + "n",
                "lA" or "ylA" => "yl" + a,
                _ when shape.StartsWith("dAkI", StringComparison.Ordinal) => "nd" + a + suffix[2..],
                _ => null
            };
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
