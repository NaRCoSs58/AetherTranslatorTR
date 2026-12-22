using System.Globalization;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Yazmadan önceki son düzen: büyük/küçük harf İngilizcenin düzenine uyar. "Lazer Izgarayı Devre-Dışı BIRAK" gibi
    /// bir tarafı büyük bir tarafı küçük, "Bİyolojik" gibi ortası bozuk yazı kalmaz. Metin tamamı büyükse tamamı büyük olur.
    /// </summary>
    public static class TextPolisher
    {
        private static readonly CultureInfo Tr = TurkishSpelling.Tr;
        private static readonly Regex WordRx = new(@"\p{L}+", RegexOptions.Compiled);
        private static readonly Regex TitleWordRx = new(@"(?<![\p{L}'’])\p{L}+", RegexOptions.Compiled);
        private static readonly Regex RomanRx = new(@"^[IVXLCM]+$", RegexOptions.Compiled);
        private static readonly Regex PercentAfterRx = new(@"(?<!%)(<[^<>]+>|(?<![\w.,<])\d+(?:[.,]\d+)?)\s*%(?![\w%])", RegexOptions.Compiled);
        private static readonly Regex PrintfRx = new(@"%[-+ 0-9.]*[a-zA-Z]|%%", RegexOptions.Compiled);
        private static readonly HashSet<string> SmallWords = new(StringComparer.Ordinal)
        {
            "ve", "ile", "veya", "ya", "da", "de", "ki", "mi", "mı", "mu", "mü", "için", "gibi", "kadar", "ne"
        };

        private static readonly HashSet<string> SmallEnglish = new(StringComparer.Ordinal)
        {
            "a", "an", "the", "of", "and", "or", "to", "in", "on", "at", "for", "by", "as", "up", "nor", "but", "vs", "s", "t", "re", "ll", "ve", "d", "m"
        };

        public static int Apply(IEnumerable<TranslatableEntry> entries, TurkishSpelling? spelling, bool skyrim = false)
        {
            int changed = 0;
            System.Threading.Tasks.Parallel.ForEach(entries, e =>
            {
                if (!e.QualityValidated || string.IsNullOrWhiteSpace(e.TranslatedText) || string.IsNullOrWhiteSpace(e.OriginalText)) return;
                if (e.SourceKind == TextSourceKind.PapyrusScript && !e.OriginalText.Contains(' ')) return;
                if (TagProtector.IsEnginePathOrIdentifier(e.OriginalText)) return;
                string text = e.TranslatedText;
                bool turkishSource = spelling?.IsTurkishSource(e.OriginalText) == true;
                if (spelling != null && (turkishSource || text != e.OriginalText))
                    text = turkishSource ? spelling.RepairTurkishSource(e.OriginalText, text) : spelling.Repair(e.OriginalText, text);
                if (!turkishSource && text != e.OriginalText)
                    text = Polish(e.OriginalText, text, IsName(e));
                if (skyrim && IsShownInCapitals(e)) text = Capitals(e.OriginalText, text);
                if (text == e.TranslatedText || !TagProtector.IsEngineSafe(e.OriginalText, text)) return;
                e.TranslatedText = text;
                System.Threading.Interlocked.Increment(ref changed);
            });
            return changed;
        }

        /// <summary>Eşya, büyü, yer, düğme adı gibi başlık olarak görünen kısa metin mi (konuşma ve görev adımı değil)?</summary>
        private static bool IsName(TranslatableEntry e)
        {
            string type = e.RecordType ?? string.Empty;
            string record = type.Length >= 4 ? type[..4] : type;
            if (record is "INFO" or "DIAL" or "QUST" or "BOOK") return false;
            return GamebryoUiText.IsMenuText(e) || type.Contains(":FULL", StringComparison.Ordinal) ||
                string.Equals(e.SubrecordType, "FULL", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Skyrim bu adları ekranda kendisi büyütür (hudmenu ShowNotification, görev günlüğü, yetenek ağacı) ama "ı" ve "i"
        /// harflerini Türkçe büyütemez: "KıLıÇ USTASI". Ad baştan Türkçe büyük harfle yazılırsa oyunun büyütmesi bir şey bozmaz.
        /// </summary>
        private static bool IsShownInCapitals(TranslatableEntry e)
        {
            string type = e.RecordType ?? string.Empty;
            return type.Length >= 4 && type[..4] is "QUST" or "AVIF" or "PERK" &&
                (type.Contains(":FULL", StringComparison.Ordinal) || string.Equals(e.SubrecordType, "FULL", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Türkçe büyük harf; İngilizcede aynen geçen özel adlar (Riften, Blackreach) kendi alfabesiyle büyür.</summary>
        public static string Capitals(string english, string turkish)
        {
            var same = new HashSet<string>(WordRx.Matches(Visible(english)).Select(m => m.Value), StringComparer.Ordinal);
            return TurkishSpelling.ReplaceWords(turkish, m => same.Contains(m.Value) ? m.Value.ToUpperInvariant() : m.Value.ToUpper(Tr));
        }

        public static string Polish(string english, string turkish, bool isName)
        {
            string en = Visible(english), tr = Visible(turkish);
            var enWords = WordRx.Matches(en).Select(m => m.Value).ToList();
            var trWords = WordRx.Matches(tr).Select(m => m.Value).ToList();
            if (enWords.Count == 0 || trWords.Count == 0) return turkish;

            // Mk.II, Z4K-97B: yalnızca harf boyu değişmiş ad/kod aslına döner.
            if (string.Equals(english.Trim(), turkish.Trim(), StringComparison.OrdinalIgnoreCase)) return english;

            bool enCaps = AllCaps(en), trCaps = AllCaps(tr);
            string text = turkish;
            if (enCaps && !trCaps)
            {
                if (enWords.Any(w => w.Length > 2)) text = TurkishSpelling.ReplaceWords(text, m => m.Value.ToUpper(Tr));
                return FixPercent(english, text);
            }
            if (enCaps) return FixPercent(english, text);

            // İngilizcedeki yazılışlar (özel ad, kısaltma) korunur.
            var known = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string w in enWords) known.TryAdd(w.ToLowerInvariant(), w);
            bool title = IsTitle(en, enWords);

            if (trCaps && trWords.Any(w => w.Length > 3) && enWords.Count(w => w.Length > 1 && w.All(char.IsUpper)) * 2 < enWords.Count)
            {
                bool first = true;
                text = TurkishSpelling.ReplaceWords(text, m =>
                {
                    string w = m.Value;
                    if (known.TryGetValue(w.ToLowerInvariant(), out string? same) || known.TryGetValue(TurkishSpelling.Fold(w.ToLower(Tr)), out same)) { first = false; return same; }
                    if (RomanRx.IsMatch(w) && w.Length < 5 && known.ContainsValue(w)) return w;
                    if (w.Length < 7 && w.IndexOfAny("AIİOÖUÜE".ToCharArray()) < 0) { first = false; return w; } // GZBHO gibi kısaltma
                    string lower = w.ToLower(Tr);
                    bool up = first || (title && !SmallWords.Contains(lower));
                    first = false;
                    return up ? Capital(lower) : lower;
                });
                // Kesme işaretinden sonraki ek küçük kalır: "Haydut'Un" olmaz.
                text = Regex.Replace(text, @"(?<=\p{L}['’])\p{Lu}(?=\p{Ll}*)", m => m.Value.ToLower(Tr));
            }
            else
            {
                bool enHasAcronym = Regex.IsMatch(en, @"\b\p{Lu}{2,}s?\b|(?:\p{Lu}\.){2}");
                bool quoted = false;
                text = TurkishSpelling.ReplaceWords(text, m =>
                {
                    string w = m.Value;
                    if (w.Length < 3 || known.ContainsValue(w)) return w;
                    // Ortası bozuk: "ELbette", "Vİcdani", "gerçekten mİ"
                    if (w.Length > 4 && char.IsUpper(w[0]) && char.IsUpper(w[1]) && w.Skip(2).All(char.IsLower) &&
                        !enHasAcronym && !Regex.IsMatch(w, @"^\p{Lu}{2}(?:l[ae]r|n[ıiuü]n|y[ae]|d[ae]|s[ıi])"))
                        return Capital(w.ToLower(Tr));
                    // Cümlenin içinde tek başına büyük kalmış kelime: "Devre-Dışı BIRAK"
                    if (w.Length > 3 && !enHasAcronym && w.All(char.IsUpper))
                    {
                        if (w == "KAHİN") return w; // P.A.M. adlı robotun Türkçe kısaltması
                        quoted |= turkish.Contains("\"" + w, StringComparison.Ordinal);
                        return title || quoted ? Capital(w.ToLower(Tr)) : w.ToLower(Tr);
                    }
                    return w;
                });
            }

            text = MatchFirstLetter(en, text);
            if (isName && title && english.Length <= 60) text = TitleCase(text, known);
            return FixPercent(english, text);
        }

        private static string Visible(string s) => TurkishSpelling.ProtectedRx.Replace(s, " ");

        private static bool AllCaps(string s) => s.Count(char.IsLetter) > 1 && !s.Any(char.IsLower);

        // "Iron Sword of Fire": üç harften uzun bütün kelimeler büyük başlıyor ve cümle noktası yok.
        private static bool IsTitle(string en, List<string> words)
        {
            if (en.TrimEnd().EndsWith('.') || en.Contains(". ")) return false;
            var big = words.Where(w => w.Length > 3 && w is not ("that" or "with" or "from" or "into" or "over")).ToList();
            // "Which one was the rat?" cümledir; başlıkta yalnızca bağlaç ve edatlar küçük kalır.
            return big.Count > 0 && big.All(w => char.IsUpper(w[0])) && words.All(w => w.Length > 3 || char.IsUpper(w[0]) || SmallEnglish.Contains(w));
        }

        private static string Capital(string w) => w.Length == 0 ? w : char.ToUpper(w[0], Tr) + w[1..];

        private static string TitleCase(string text, Dictionary<string, string> known)
        {
            var sb = new System.Text.StringBuilder();
            int at = 0;
            bool first = true;
            string Part(string part) => TitleWordRx.Replace(part, m =>
            {
                string w = m.Value;
                bool keep = !char.IsLower(w[0]) || (!first && SmallWords.Contains(w)) || known.ContainsValue(w);
                first = false;
                return keep ? w : Capital(w);
            });
            foreach (Match p in TurkishSpelling.ProtectedRx.Matches(text))
            {
                sb.Append(Part(text[at..p.Index])).Append(p.Value);
                at = p.Index + p.Length;
                first = false;
            }
            return sb.Append(Part(text[at..])).ToString();
        }

        // Yalnızca metin doğrudan harfle (ya da tırnak/ayraçla) başlıyorsa; "<Alias=X> adlı" ve "%s ruhu" ellenmez.
        private static string MatchFirstLetter(string en, string text)
        {
            Match e = Regex.Match(en, @"^[\s""'“‘(*\-]*(\p{L})");
            Match t = Regex.Match(text, @"^[\s""'“‘(*\-]*(\p{Ll})");
            if (!e.Success || !t.Success || !char.IsUpper(e.Groups[1].Value[0])) return text;
            Match guard = TurkishSpelling.ProtectedRx.Match(text);
            int i = t.Groups[1].Index;
            if (guard.Success && guard.Index <= i) return text;
            return text[..i] + char.ToUpper(text[i], Tr) + text[(i + 1)..];
        }

        // Türkçede yüzde işareti sayıdan öncedir: "<mag> %" → "%<mag>".
        private static string FixPercent(string english, string text)
        {
            if (!english.Contains('%') || PrintfRx.IsMatch(english)) return text;
            return PercentAfterRx.Replace(text, "%$1");
        }
    }
}
