using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Türkçe yazım kurallarının son denetimi: çift yazılan bağlaç ("ve ve"), soru eki ve "de/da" uyumu ("geçmiyor mı", "testlere da"),
    /// sert ünsüzden sonraki ek ("prototipde") ve noktalama kayması ("tamam ,"). Yalnız tek doğrusu olan yanlışlara dokunur;
    /// etiketler, kod satırları, özel adlar, İngilizcede de geçen sözcükler ve alıntı sözcükler (saat de, hayal mi) korunur.
    /// </summary>
    public static class TurkishProofreader
    {
        private const RegexOptions Opt = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        private const string Vowels = "aeıioöuüâîû", Front = "eiöüî", Round = "oöuüû";
        private static readonly Regex TokenRx = new(@"<[^<>]*>|\{[^{}]*\}|\[[^\[\]]*\]|https?://\S+", Opt);
        // "::: ERR ,": terminal süsü ve bozuk ekran yazıları cümle değildir.
        private static readonly Regex ArtRx = new(@"[:=*#_~|\\]{3,}|(?<!\p{L})\p{Lu}+ ?[:=]{2}|[.!]\s[.!]\s|\p{L}\d\p{L}|\d\p{L}\d", Opt);
        private static readonly Regex TwiceRx = new(@"(?<![\p{L}\-])(ve|(?<!, )gibi|ki|kadar|ile|için|çünkü|senin) \1(?![\p{L}'\-])(?! yan)", Opt);
        private static readonly Regex EnglishTwiceRx = new(@"(?i)(?<!\p{L})(\p{L}+)[\s,.\-]+\1(?!\p{L})", Opt);
        private static readonly Regex AskRx = new(@"(?<![\p{L}'\-])(\p{Ll}{2,}) (m[ıiuü](?:s[ıiuü]n(?:[ıiuü]z)?|y[ıiuü][mz]|yd[ıiuü](?:[mnk]|n[ıiuü]z|lar|ler)?|ym[ıiuü]ş(?:s[ıiuü]n)?|d[ıiuü]r)?)(?![\p{L}'\-])", Opt);
        private static readonly Regex JoinedRx = new(@"(?<![\p{L}'\-])(\p{L}\p{Ll}*(?:yor|[ae]cak|m[ıiuü]ş|değil)|değil|öyle|doğru|var|yok)(m[ıiuü](?:s[ıiuü]n(?:[ıiuü]z)?|y[ıiuü][mz]|yd[ıiuü](?:[mnk]|n[ıiuü]z)?)?)(?![\p{L}'\-])", Opt);
        private static readonly Regex AlsoRx = new(@"(?<![\p{L}'\-])(\p{Ll}{2,}) da(?=\s+\p{L}|[,.?!;]|$)(?!\s+da(?!\p{L}))", Opt);
        private static readonly Regex HardRx = new(@"(?<![\p{L}'\-])(\p{Ll}*[aeıioöuü]\p{Ll}*[fstkçşp])d([ae]n?|[ıiuü](?:[mnk]|n[ıiuü]z|l[ae]r)?)(?![\p{L}'\-]|\.\p{L})", Opt);
        private static readonly Regex GapRx = new(@"(?<=\p{L}\p{Ll})[ \t]+([,;?!]|\.(?!\.))(?=\s|$)", Opt);
        private static readonly Regex MarkRx = new(@"(?<=\p{Ll}),[,.](?=\s|$)|(?<=\p{Ll})\?\.(?=\s|$)", Opt);

        // Ayrı yazılması gereken bitişikler: farketti → fark etti, birşey → bir şey, yada → ya da, şuanda → şu anda.
        private static readonly Regex VerbRx = new(@"(?<![\p{L}'\-])([Ff]ark|[Tt]erk|[Hh]ak|[Aa]lt|[Yy]ok|[Aa]rz)(e[td]\p{Ll}*)(?![\p{L}\-])(\s+\p{Lu})?", Opt);
        private static readonly Regex SplitRx = new(@"(?<![\p{L}'\-])(?:([Bb]ir)(şey\p{Ll}*|yer(?:de|den|e|i|in|ler\p{Ll}*)?|gün|kez|an|de)|([Hh]içbir)(şey\p{Ll}*|yer\p{Ll}*)|([Hh]iç)(kimse\p{Ll}*)|([Hh]er)(gün|zaman|an|şey\p{Ll}*|yer(?:de|den|e|i|in)?|biri\p{Ll}*)|([Şş]u)(an(?:da|a|ki|dan)?)|([Yy]a|[Hh]em|[Yy]ine|[Bb]elki)(d[ae])|([Vv]ar)(ol(?!uş)\p{Ll}+)|([Dd]emek)(ki)|(\p{L}+yor(?:um|sun|uz|lar|du)?)(da|de|ki))(?![\p{L}'\-])", Opt);
        private static readonly Regex SureRx = new(@"(?<![\p{L}'\-])([Tt])abii? ?ki(?![\p{L}'\-])", Opt);
        // "Bende geliyorum" → "Ben de geliyorum"; "Bende para var" olduğu gibi kalır.
        private static readonly Regex MeTooRx = new(@"(?<=^|[.,!?;:}>""\n] ?|(?<!\p{L})(?:ve|ama|çünkü|belki|keşke|bazen|bence|ki|gibi|için|yüzden|işte|arada|üzerine|olsam|elbette|evet|\p{L}+(?:rken|rsen|rsan|zsan)) )(?:([Bb]en)de(?= (?:(?!ol[adms]|efendim|ne |var|yok|kal|bul|bir şey|m[iı] )[\p{Ll}']+ ){0,5}?(?!efendim)\p{Ll}*(?:yor|[ae]ca[ğ]|[dt][ıiuü]|[ıiuü]r|ar|er|y?d[ıiuü])[ıiuü]?m(?:[.,!?]|$))|([Ss]en)de(?= (?:(?!ol[adms]|efendim|ne |var|yok|kal|bul|bir şey|m[iı] )[\p{Ll}']+ ){0,5}?\p{Ll}*(?:yorsun|[ae]ca?[ıie]?[kc]?s[ıi]n|m[ae]l[ıi]s[ıi]n)(?:[.,!?]|$)))", Opt);
        // "hala" babanın kız kardeşidir; "still" anlamı "hâlâ" yazılır.
        private static readonly Regex StillRx = new(@"(?<![\p{L}'\-])([Hh])(?:ala|alâ|âla)(?![\p{L}'\-])", Opt), AuntRx = new(@"(?i)\baunt|teyze|yeğen|(?<!\p{L})hala(?:m|n|s[ıi]|y[ıi]|n[ıi]n)", Opt);

        // Kalın ünlüyle bitse de ince ek alan alıntı sözcüklerin son harfleri; bunlarda "mi" doğru olabilir.
        private const string LoanEnds = "ltkbfr";
        private static readonly Regex TurkishTail = new(@"(?:yor|(?:[^l]|^)[dt][ıu]k?|m[ıu]ş|[ae]ca[kğ]|l[ae]r|sak|rsak|mak|l[ıu]k)$", Opt);
        private static readonly Regex ForeignRx = new("ch|sh|ss|ck|oo|ee|[qwx]", Opt);
        // Kökün kendisi "d" ile biter: ahit → ahde, nakit → nakden.
        private static readonly HashSet<string> SoftRoots = new(StringComparer.Ordinal) { "ak", "nak", "vak", "kas", "has", "rüş", "şak", "münak", "tak", "müc", "sek", "tas" };

        public static string Fix(string text, string? english = null)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(' ') < 0 || !TurkishTextHeuristics.LooksTurkish(text) || ContentAnalyzer.CollectMixedDovahzulWords(text).Count > 2) return text;
            bool art = ArtRx.IsMatch(TokenRx.Replace(text, " "));
            var words = english == null ? null : new HashSet<string>(Regex.Matches(english, @"\p{L}+").Select(m => m.Value), StringComparer.OrdinalIgnoreCase);
            bool twice = english == null || !EnglishTwiceRx.IsMatch(english);
            bool aunt = AuntRx.IsMatch(english + " " + text);
            int at = 0;
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (Match t in TokenRx.Matches(text))
            {
                sb.Append(Part(text[at..t.Index])).Append(t.Value);
                at = t.Index + t.Length;
            }
            return at == 0 ? Part(text) : sb.Append(Part(text[at..])).ToString();

            string Part(string s)
            {
                if (s.Length < 4) return s;
                if (twice) s = TwiceRx.Replace(s, "$1");
                s = VerbRx.Replace(s, m => Known(m.Value) ? m.Value : m.Groups[1].Value + " " + (m.Groups[3].Success && char.IsUpper(m.Value[0]) ? char.ToUpperInvariant(m.Groups[2].Value[0]) + m.Groups[2].Value[1..] : m.Groups[2].Value) + m.Groups[3].Value);
                s = SplitRx.Replace(s, m =>
                {
                    if (Known(m.Value)) return m.Value;
                    var g = m.Groups.Cast<Group>().Skip(1).Where(x => x.Success).ToArray();
                    string tail = g[1].Value;
                    if (tail is "da" or "de" && !g[0].Value.EndsWith("ir", StringComparison.Ordinal)) tail = IsFront(g[0].Value) ? "de" : "da";
                    return g[0].Value + " " + tail;
                });
                s = SureRx.Replace(s, "$1abii ki");
                s = MeTooRx.Replace(s, "$1$2 de");
                if (!aunt) s = StillRx.Replace(s, "$1âlâ");
                s = JoinedRx.Replace(s, m => Known(m.Value) ? m.Value : m.Groups[1].Value + " " + (Ask(m.Groups[1].Value, m.Groups[2].Value) ?? m.Groups[2].Value));
                s = AskRx.Replace(s, m => Known(m.Groups[1].Value) ? m.Value : Ask(m.Groups[1].Value, m.Groups[2].Value) is { } ask ? m.Groups[1].Value + " " + ask : m.Value);
                s = AlsoRx.Replace(s, m => Known(m.Groups[1].Value) || !IsFront(m.Groups[1].Value) ? m.Value : m.Groups[1].Value + " de");
                s = HardRx.Replace(s, m => Known(m.Value) || SoftRoots.Contains(m.Groups[1].Value) ? m.Value : m.Groups[1].Value + "t" + m.Groups[2].Value);
                if (art) return s;
                if (english == null || !GapRx.IsMatch(english)) s = GapRx.Replace(s, "$1");
                return english == null || !MarkRx.IsMatch(english) ? MarkRx.Replace(s, m => m.Value[0] == ',' && m.Value[1] == '.' ? "." : m.Value[..1]) : s;
            }

            bool Known(string word) => words != null && words.Contains(word);
        }

        private static readonly Regex StartRx = new(@"(?<=(\p{L}*\p{Ll}{3})[.!?] +)(?!(?:dedi|diye|demiş|der|diyor)\p{Ll}*)\p{Ll}[\p{L}'’]*(?![\p{L}<])", Opt), EnglishLowRx = new(@"[a-z][.!?][""”’)]? +[a-z]", Opt);
        private static readonly Regex MixedCaseRx = new(@"(?<!\p{L})\p{Lu}*\p{Lu}{2}(?:i\p{Lu}+)+(?!\p{L})", Opt);
        private static readonly HashSet<string> Shortened = new(StringComparer.OrdinalIgnoreCase) { "örn", "mak", "bkz", "müh", "yrd", "doç", "prof", "alb", "kapt", "çvş", "sayf", "ort", "yakl", "misc" };

        /// <summary>Cümle büyük harfle başlar ("Bitti. sonra" → "Bitti. Sonra"); büyük yazılmış sözcüğün içinde küçük i kalmaz ("ARŞiV" → "ARŞİV"). Özgününde küçük başlayan metne dokunulmaz.</summary>
        public static string Sentences(string text, string? english)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(english)) return text;
            var fields = TokenRx.Matches(text);
            bool Inside(Match m) => fields.Any(f => m.Index >= f.Index && m.Index < f.Index + f.Length);
            bool InEnglish(string word) => Regex.IsMatch(english, $@"(?<!\p{{L}}){Regex.Escape(word)}(?!\p{{L}})");
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            if (MixedCaseRx.IsMatch(text)) text = MixedCaseRx.Replace(text, m => Inside(m) || InEnglish(m.Value) ? m.Value : m.Value.Replace('i', 'İ'));
            if (!StartRx.IsMatch(text) || EnglishLowRx.IsMatch(english) || ArtRx.IsMatch(TokenRx.Replace(text, " ")) || !TurkishTextHeuristics.LooksTurkish(text)) return text;
            return StartRx.Replace(text, m => Inside(m) || InEnglish(m.Value) || Shortened.Contains(m.Groups[1].Value) ? m.Value : char.ToUpper(m.Value[0], tr) + m.Value[1..]);
        }

        private static readonly Regex WordStartRx = new(@"(?<![\p{L}'’\-])\p{L}[\p{L}'’]+", Opt);
        private static readonly HashSet<string> SmallWords = new(StringComparer.Ordinal) { "ve", "ile", "için", "de", "da", "ya", "ki", "mi", "mı", "mu", "mü" };

        /// <summary>Baş Harfleri Büyük adda ayrılan sözcük de büyük başlar: "Özel Birşey" → "Özel Bir Şey".</summary>
        public static string KeepTitle(string before, string after)
        {
            if (before == after || before.Length > 80) return after;
            var words = WordStartRx.Matches(before).Select(m => m.Value).Where(w => !SmallWords.Contains(w)).ToList();
            if (words.Count < 2 || words.Any(w => !char.IsUpper(w[0]))) return after;
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            return WordStartRx.Replace(after, m => SmallWords.Contains(m.Value) ? m.Value : char.ToUpper(m.Value[0], tr) + m.Value[1..]);
        }

        private static char LastVowel(string word) => word.LastOrDefault(c => Vowels.Contains(c));
        private static bool IsFront(string word) => LastVowel(word) is var v && v != default && Front.Contains(v);

        /// <summary>"geçmiyor" + "mı" → "mu". Alıntı sözcükten sonraki ince ek (hayal mi, saat mi) doğru kabul edilir ve boş döner.</summary>
        internal static string? Ask(string word, string particle)
        {
            char last = LastVowel(word);
            // "müdür" ad, "franchise" yabancı okunuşludur.
            if (last == default || last is 'â' or 'û' or 'î' || particle == "müdür" || ForeignRx.IsMatch(word)) return null;
            bool front = Front.Contains(last), round = Round.Contains(last), thin = particle[1] is 'i' or 'ü';
            if (!front && thin && LoanEnds.Contains(word[^1]) && !TurkishTail.IsMatch(word)) return null;
            char high = front ? round ? 'ü' : 'i' : round ? 'u' : 'ı', low = front ? 'e' : 'a';
            string good = string.Concat(particle.Select(c => "ıiuü".Contains(c) ? high : c is 'a' or 'e' ? low : c));
            return good == particle ? null : good;
        }
    }
}