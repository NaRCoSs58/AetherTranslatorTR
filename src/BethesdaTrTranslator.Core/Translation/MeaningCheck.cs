using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Çevirinin İngilizcesiyle aynı şeyi söyleyip söylemediğine bakar: ters anlam ("Open" → "Kapat"), değişmiş sayı ve başka satırdan
    /// kaymış özel ad. Yalnız açık çelişkiyi bildirir; emin olunamayan satır geçerli sayılır.
    /// </summary>
    public static class MeaningCheck
    {
        private const RegexOptions Opt = RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

        // İngilizce iki zıt söz ve Türkçe karşılıklarının gövdeleri.
        private static readonly (Regex EnA, Regex EnB, Regex TrA, Regex TrB)[] Opposites = new[]
        {
            ("open|opens|opened|unlock|unlocked", "close|closes|closed|shut|locked", "aç(?:ı[kl]|ma|tı|ar|$)", "kapa(?:t|l|n)|kilitle|kapalı"),
            ("enable|enabled|activate|activated", "disable|disabled|deactivate|deactivated", "etkinleş|etkin$|açık|aç$|aktif", "devre dışı|kapat|kapalı|pasif"),
            ("increase|increases|increased", "decrease|decreases|decreased|reduce|reduces|reduced", "art(?:ır|ar|tı|ış|ma)|yüksel", "azal|düşür|düşer"),
            ("buy|buying|bought", "sell|selling|sold", "satın al|alış", "sat(?:ış|ıyor|ar|tı|mak|abil|$)"),
            ("start|begin|started", "stop|stopped|finish|finished", "başla", "dur(?:dur|$)|bitir|bitti"),
            ("left", "right", "sol(?:da|a|dan|daki|un|$)", "sağ(?:da|a|dan|daki|ın|$)"),
            ("north|northern", "south|southern", "kuzey", "güney"),
            ("east|eastern", "west|western", "doğu", "batı"),
            ("day|daytime", "night|nighttime", "gündüz", "gece"),
            ("hot|heat", "cold|frost", "sıcak", "soğuk"),
            ("light", "dark|darkness", "ışık|hafif|aydınlık", "karanlık|koyu"),
            ("up|above|upper", "down|below|lower", "yukarı|üst", "aşağı|alt"),
            ("friend|friendly|ally", "enemy|hostile", "dost|arkadaş|müttefik", "düşman"),
            ("always", "never", "her zaman|daima|hep", "asla|hiçbir zaman"),
            ("alive|living", "dead", "canlı|sağ|yaşayan|hayatta", "ölü|ölmüş"),
            ("success|succeeded|successful", "failure|failed|fail", "başarılı|başarı$", "başarısız"),
            ("male|man|men", "female|woman|women", "erkek|adam", "kadın|dişi"),
            ("first", "last", "ilk|birinci", "son(?:uncu|$)"),
            ("before", "after", "önce", "sonra"),
            ("young|new", "old", "genç|yeni", "yaşlı|eski"),
            ("full", "empty", "dolu|tam", "boş"),
            ("strong|stronger", "weak|weaker", "güçlü", "zayıf|güçsüz"),
            ("equip", "unequip", "kuşan|tak", "çıkar"),
        }.Select(p => (En(p.Item1), En(p.Item2), Tr(p.Item3), Tr(p.Item4))).ToArray();

        private static Regex En(string words) => new($@"(?<!\p{{L}})(?:{words})(?!\p{{L}})", Opt);
        private static Regex Tr(string stems) => new($@"(?<!\p{{L}})(?:{stems.Replace("$", @"(?!\p{L})")})", Opt);

        private static readonly Regex NumberRx = new(@"(?<![\p{L}\d.,:])\d{2,}(?![\p{L}\d]|[.,:]\d)", Opt);
        private static readonly Regex NameRx = new(@"(?<![\p{L}'])(\p{Lu}[a-z]{3,})'(?=[a-zçğıöşü]{1,6}(?!\p{L}))", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public enum Fault { None, Opposite, Number, Name }

        public static Fault Find(string english, string turkish)
        {
            if (english.Length == 0 || turkish.Length == 0 || english == turkish) return Fault.None;
            string en = TagProtector.TokenPattern.Replace(english, " "), tr = TagProtector.TokenPattern.Replace(turkish, " ");
            // Uzun cümlede iki taraf da geçebilir; zıt anlam yalnız kısa ve açık satırda güvenle anlaşılır.
            if (en.Length <= 48)
                foreach (var o in Opposites)
                {
                    bool a = o.EnA.IsMatch(en), b = o.EnB.IsMatch(en);
                    if (a == b) continue;
                    bool ta = o.TrA.IsMatch(tr), tb = o.TrB.IsMatch(tr);
                    if (a ? tb && !ta : ta && !tb) return Fault.Opposite;
                }
            var n1 = NumberRx.Matches(en).Select(m => m.Value).ToHashSet();
            var n2 = NumberRx.Matches(tr).Select(m => m.Value).ToHashSet();
            if (n1.Count > 0 && n1.Count == n2.Count && !n1.Overlaps(n2)) return Fault.Number;
            return Fault.None;
        }

        /// <summary>Türkçede geçen ama İngilizcesinde bulunmayan özel adlar; satır kaymasının işaretidir.</summary>
        public static IEnumerable<string> StrayNames(string english, string turkish) =>
            NameRx.Matches(turkish).Select(m => m.Groups[1].Value).Distinct().Where(n => !english.Contains(n[..Math.Min(4, n.Length)], StringComparison.OrdinalIgnoreCase));
    }
}