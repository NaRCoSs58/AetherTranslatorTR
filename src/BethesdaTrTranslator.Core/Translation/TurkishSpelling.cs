using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Çeviri hafızasındaki Türkçe ve İngilizce kelime sıklıklarından öğrenilen yazım denetimi. Ağ kullanmaz.
    /// Türkçe harfleri düşmüş kelimeleri onarır ("Umarim" → "Umarım"), kaynağı zaten Türkçe olan mod satırlarını tanır
    /// (İngilizceye geri çevrilmesin) ve yarısı İngilizce kalmış çıktıyı yakalar.
    /// </summary>
    public sealed class TurkishSpelling
    {
        internal static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Regex WordRx = new(@"\p{L}+", RegexOptions.Compiled);
        // Etiket, değişken, dosya yolu ve kod adları (altçizgi/rakam/iç büyük harf) hiç ellenmez.
        internal static readonly Regex ProtectedRx = new(
            @"<[^<>]*>|\[[A-Za-z$][^\[\]\s]*\]|%[\d.]*[a-zA-Z]\b|\$\w+|\{[^{}]*\}|\\[nrt]|https?://\S+|[^\s<>\[\]]*[\\/][^\s<>\[\]]*\.\w{2,4}\b|\w*[_\d]\w*|\b\p{Lu}?\p{Ll}+\p{Lu}\w*",
            RegexOptions.Compiled);

        private readonly Dictionary<string, int> _tr = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _en = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _best = new(StringComparer.Ordinal);

        public TurkishSpelling(IEnumerable<KeyValuePair<string, string>> memory)
        {
            foreach (var (source, target) in memory)
            {
                if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase)) continue;
                if (TurkishTextHeuristics.LooksTurkish(source)) continue; // Türkçe kaynak İngilizce sözcük sayımını kirletmesin
                Count(source, _en, CultureInfo.InvariantCulture);
                Count(target, _tr, Tr);
            }
            foreach (var g in _tr.GroupBy(k => Fold(k.Key)))
            {
                var top = g.MaxBy(k => k.Value);
                if (top.Value >= 8) _best[g.Key] = top.Key;
            }
        }

        private static void Count(string text, Dictionary<string, int> into, CultureInfo culture)
        {
            foreach (Match m in WordRx.Matches(ProtectedRx.Replace(text, " ")))
            {
                if (m.Length < 2) continue;
                string w = m.Value.ToLower(culture);
                into[w] = into.TryGetValue(w, out int n) ? n + 1 : 1;
            }
        }

        internal static string Fold(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
                sb.Append(ch switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ç' => 'c', 'ö' => 'o', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u', _ => ch });
            return sb.ToString();
        }

        private int TrCount(string w) => _tr.TryGetValue(w, out int n) ? n : 0;
        private int EnCount(string w) => _en.TryGetValue(w, out int n) ? n : 0;

        /// <summary>Kaynak metin zaten Türkçe mi (Türkçe harfleri düşmüş olsa bile)?</summary>
        public bool IsTurkishSource(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            int turkish = 0, english = 0;
            foreach (Match m in WordRx.Matches(ProtectedRx.Replace(text, " ")))
            {
                if (m.Length < 2) continue;
                string w = m.Value.ToLower(Tr);
                int en = EnCount(m.Value.ToLowerInvariant());
                int tr = Math.Max(TrCount(w), _best.TryGetValue(Fold(w), out string? b) ? TrCount(b) : 0);
                if (tr >= 3 && tr > en * 4) turkish++;
                else if (en >= 3 && en > tr) english++;
            }
            return turkish >= 2 && turkish >= english * 3;
        }

        /// <summary>Çıktıda kaynaktan kalma, çevrilmemiş en az iki İngilizce kelime var mı ("power attacks do &lt;25&gt;% more Hasar")?</summary>
        public bool IsHalfEnglish(string? source, string? translated)
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(translated)) return false;
            if (string.Equals(source.Trim(), translated.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
            var sourceWords = WordRx.Matches(ProtectedRx.Replace(source, " ")).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
            var left = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in WordRx.Matches(ProtectedRx.Replace(translated, " ")))
            {
                string w = m.Value;
                if (w.Length < 3 || char.IsUpper(w[0]) || !sourceWords.Contains(w)) continue;
                if (EnCount(w) >= 5 && TrCount(w) * 4 < EnCount(w)) left.Add(w);
            }
            return left.Count >= 2;
        }

        /// <summary>
        /// Zaten Türkçe olan satırın onarılmış hali. Eldeki çeviri aynı cümlenin harfleri düzgün yazılmışıysa ondan başlanır;
        /// İngilizceye dönmüş ya da değiştirilmişse modun kendi metni esas alınır.
        /// </summary>
        public string RepairTurkishSource(string source, string? candidate)
        {
            static string Key(string s) => Regex.Replace(Fold(s.ToLower(Tr)), @"\s+", string.Empty);
            string start = !string.IsNullOrWhiteSpace(candidate) && Key(candidate) == Key(source) ? candidate : source;
            return Repair(source, start, sourceIsTurkish: true);
        }

        /// <summary>Türkçe harfi düşmüş kelimeleri onarır; İngilizce kaynakta aynen geçen kelime ve adlara dokunmaz.</summary>
        public string Repair(string? source, string turkish, bool sourceIsTurkish = false)
        {
            if (string.IsNullOrWhiteSpace(turkish) || _best.Count == 0) return turkish;
            HashSet<string>? sourceWords = null;
            string repaired = ReplaceWords(turkish, m =>
            {
                string word = m.Value;
                if (word.Length < 3) return word;
                bool caps = word.All(char.IsUpper);
                string lower = word.ToLower(Tr);
                // Tamamı büyük ve İ/ı ayrımı kaynak alfabede yitmiş kelime de aynı yoldan onarılır.
                if (!_best.TryGetValue(Fold(lower), out string? best))
                {
                    if (word.Length < 5 || caps || TrCount(lower) > 2 || (!sourceIsTurkish && (char.IsUpper(word[0]) || InSource(word)))) return word;
                    // Satırda "ı" varsa harfler düşmemiştir; doğru yazılmış kelime (karşılamayabilir) ellenmez.
                    if (turkish.Contains('ı')) return word;
                    string suffixed = HarmonizeSuffix(lower);
                    return suffixed == lower ? word : char.IsUpper(word[0]) ? word[0] + suffixed[1..] : suffixed;
                }
                if (best == lower || best.Length != lower.Length) return word;
                int have = TrCount(lower), want = TrCount(best);
                if (want < have * 8) return word;
                for (int i = 0; i < lower.Length; i++) // yalnızca düşmüş harf geri konur; var olan Türkçe harf silinmez
                    if (lower[i] != best[i] && lower[i] != Fold(best[i].ToString())[0] && !(i == 0 && lower[0] == 'ı' && best[0] == 'i')) return word;
                if (!sourceIsTurkish)
                {
                    if (InSource(word)) return word;
                    if (word.Length < 5 && (want < 50 || want < have * 20 || turkish.Contains('ı'))) return word; // "adli tabip"
                    if (!BreaksHarmony(lower) && (word.Length < 5 || want < Math.Max(20, have * 20) || lower != Fold(lower))) return word;
                }
                if (char.IsUpper(word[0]) && !caps && want < 20 && !sourceIsTurkish) return word; // özel ad olabilir
                if (caps) return best.ToUpper(Tr);
                return char.IsUpper(word[0]) ? char.ToUpper(best[0], Tr) + best[1..] : best;
            });
            return FixQuestionParticle(repaired);

            bool InSource(string word)
            {
                sourceWords ??= WordRx.Matches(source ?? string.Empty).Select(x => x.Value.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
                return sourceWords.Contains(word.ToLowerInvariant());
            }
        }

        // Kalın ünlüyle bitse de ince ek alan alıntı kelimeler: "saat mi", "dikkatini", "hayali".
        private static readonly Regex SoftLoanRx = new("(?:saat|hal|hayal|ihtimal|dikkat|hakikat|sadakat|seyahat|itaat|harf|kalp|kalb|şefkat|sefkat|kabahat|ziraat|cemaat|festival|normal|ideal|metal|sinyal|materyal|general)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ParticleRx = new(@"(?<=(\p{L}{2,}) )mi(?=(?:sin|siniz|yim|yiz|ydi|ydin|ydim|ydik|ydiniz)?(?!\p{L}))(\p{L}*)", RegexOptions.Compiled);

        // "Hazır misin?" → "Hazır mısın?"
        private static string FixQuestionParticle(string text) => ParticleRx.Replace(text, m =>
        {
            char last = m.Groups[1].Value.LastOrDefault(ch => "aıoueiöü".IndexOf(ch) >= 0);
            return last is 'a' or 'ı' && !SoftLoanRx.IsMatch(m.Groups[1].Value) ? m.Value.Replace('i', 'ı') : m.Value;
        });

        // Bilinen gövdeden sonraki ekte ünlü uyumu: "kiraladigi" → "kiraladığı", "hoşlanmadim" → "hoşlanmadım".
        private string HarmonizeSuffix(string lower)
        {
            int stem = 0;
            int shortest = Math.Max(4, (int)Math.Ceiling(lower.Length * 0.4));
            for (int n = lower.Length - 1; n >= shortest && stem == 0; n--)
                if (TrCount(lower[..n]) >= 10) stem = n;
            if (stem == 0 || SoftLoanRx.IsMatch(lower[..stem])) return lower;
            var w = lower.ToCharArray();
            char last = lower[..stem].LastOrDefault(ch => "aıoueiöü".IndexOf(ch) >= 0);
            for (int i = stem; i < w.Length; i++)
            {
                if ("aıoueiöü".IndexOf(w[i]) < 0) continue;
                // "-abil-" ve "-ki" eki ünlü uyumuna girmez: yapabilir, dünyadaki.
                bool fixedSuffix = i >= 2 && ((w[i - 1] == 'b' && w[i - 2] is 'a' or 'e' && i + 1 < w.Length && w[i + 1] == 'l') || (w[i - 1] == 'k' && w[i - 2] is 'a' or 'n'));
                if (w[i] == 'i' && (last is 'a' or 'ı') && !fixedSuffix) w[i] = 'ı';
                last = w[i];
            }
            string tail = Regex.Replace(new string(w, stem, w.Length - stem), "(?<=d[ıiuü])g(?=[ıiuü])|(?<=c[ae])g(?=[ıi])", "ğ");
            return lower[..stem] + tail;
        }

        // "umarim", "hayatimi": kalın ünlüden sonra gelen i neredeyse her zaman düşmüş ı'dır.
        private static bool BreaksHarmony(string w)
        {
            char last = '\0';
            foreach (char ch in w)
            {
                if ("aıoueiöü".IndexOf(ch) < 0) continue;
                if (ch == 'i' && (last is 'a' or 'ı')) return true;
                last = ch;
            }
            return false;
        }

        /// <summary>Korunan parçalar dışındaki her kelimeyi verilen işlevle değiştirir.</summary>
        internal static string ReplaceWords(string text, MatchEvaluator change)
        {
            var sb = new StringBuilder(text.Length + 8);
            int at = 0;
            foreach (Match p in ProtectedRx.Matches(text))
            {
                sb.Append(WordRx.Replace(text[at..p.Index], change)).Append(p.Value);
                at = p.Index + p.Length;
            }
            return sb.Append(WordRx.Replace(text[at..], change)).ToString();
        }
    }
}
