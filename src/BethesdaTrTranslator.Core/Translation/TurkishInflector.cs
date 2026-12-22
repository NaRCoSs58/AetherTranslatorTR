using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Bir ismin ekini çözüp başka bir isme ünlü uyumuyla takar: "personeli" → "asası", "koğuşların" → "himayelerin".
    /// Yanlış anlamlı kelime değiştirilirken ek bozulmaz ("Büyü'sını" gibi yazı çıkmaz).
    /// </summary>
    public static class TurkishInflector
    {
        public enum Poss { None, My, Your, His, Our, YourPl }
        public enum Case { None, Acc, Dat, Loc, Abl, Gen, Ins, With, Without }

        public readonly record struct Form(bool Plural, Poss Poss, Case Case, string Tail);

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private const string Vowels = "aeıioöuü";
        private static readonly Form[] AllForms = Build().ToArray();

        private static IEnumerable<Form> Build()
        {
            foreach (bool plural in new[] { false, true })
                foreach (Poss poss in Enum.GetValues<Poss>())
                    foreach (Case c in Enum.GetValues<Case>())
                    {
                        if (c is Case.With or Case.Without && (poss != Poss.None || plural)) continue;
                        yield return new Form(plural, poss, c, "");
                        if (c == Case.Loc) yield return new Form(plural, poss, c, "ki");
                        if (c is Case.None or Case.Loc) yield return new Form(plural, poss, c, "dir");
                    }
        }

        public static string Inflect(string stem, Form f)
        {
            string w = stem;
            if (f.Plural) w += "l" + Low(w) + "r";
            switch (f.Poss)
            {
                case Poss.My: w = Join(w, "m"); break;
                case Poss.Your: w = Join(w, "n"); break;
                case Poss.His: w = EndsVowel(w) ? w + "s" + High(w) : Soften(w) is var s ? s + High(s) : w; break;
                case Poss.Our: w = Join(w, "m"); w += High(w); w += "z"; break;
                case Poss.YourPl: w = Join(w, "n"); w += High(w); w += "z"; break;
            }
            bool his = f.Poss == Poss.His, vowel = EndsVowel(w);
            string soft = vowel ? w : Soften(w);
            w = f.Case switch
            {
                Case.Acc => his ? w + "n" + High(w) : vowel ? w + "y" + High(w) : soft + High(w),
                Case.Dat => his ? w + "n" + Low(w) : vowel ? w + "y" + Low(w) : soft + Low(w),
                Case.Loc => his ? w + "nd" + Low(w) : w + Hard(w) + Low(w),
                Case.Abl => his ? w + "nd" + Low(w) + "n" : w + Hard(w) + Low(w) + "n",
                Case.Gen => vowel ? w + "n" + High(w) + "n" : soft + High(w) + "n",
                Case.Ins => vowel ? w + "yl" + Low(w) : w + "l" + Low(w),
                Case.With => w + "l" + High(w),
                Case.Without => w + "s" + High(w) + "z",
                _ => w
            };
            if (f.Tail == "ki") w += "ki";
            else if (f.Tail == "dir") w += Hard(w) + High(w) + "r";
            return w;
        }

        /// <summary>Kelimeyi eski gövdenin çekimi olarak çözer; birden çok çözüm varsa hepsi döner.</summary>
        public static List<Form> Parse(string word, string stem)
        {
            string w = word.Replace("'", "").Replace("’", "").ToLower(Tr), s = stem.ToLower(Tr);
            return AllForms.Where(f => Inflect(s, f) == w).ToList();
        }

        /// <summary>
        /// "personelin" → "asanın". <paramref name="compound"/>: kelime bir tamlamanın sonunda ("Yakma Personeli"), yani son -ı/-i iyeliktir.
        /// Ek çözülemezse null döner; çağıran metne dokunmaz.
        /// </summary>
        public static string? Transfer(string word, string oldStem, string newStem, bool compound, bool newIsPossessed = false, bool oldIsPossessed = false)
        {
            var forms = Parse(word, oldStem);
            if (oldIsPossessed) forms = forms.Where(f => f.Poss == Poss.His).ToList();
            if (forms.Count == 0) return null;
            Form pick = forms.OrderBy(f => Rank(f, compound)).First();
            if (oldIsPossessed && !compound) pick = pick with { Poss = Poss.None };
            if (newIsPossessed && pick.Poss == Poss.None) pick = pick with { Poss = Poss.His };
            string result = Inflect(newStem.ToLower(Tr), pick);
            // Özel adda kesme işareti korunur: "Vadiyurt'a" → "Vadikent'e".
            if (char.IsUpper(newStem[0]) && word.IndexOfAny(new[] { '\'', '’' }) > 0)
            {
                string stem = newStem.ToLower(Tr);
                string plain = result.StartsWith(stem, StringComparison.Ordinal) ? result : InflectHard(stem, pick);
                if (plain.Length > stem.Length && plain.StartsWith(stem, StringComparison.Ordinal)) result = stem + "'" + plain[stem.Length..];
            }
            string letters = new(word.Where(char.IsLetter).ToArray());
            if (letters.Length > 1 && letters.All(char.IsUpper)) return result.ToUpper(Tr);
            return char.IsUpper(letters[0]) || char.IsUpper(newStem[0]) // özel ad (Dwemer, Yitikelf) her yerde büyük harfle başlar
                ? string.Join(" ", result.Split(' ').Select((p, i) => i == 0 || !LowerInside(word) || char.IsUpper(newStem[0]) ? char.ToUpper(p[0], Tr) + p[1..] : p))
                : result;
        }

        /// <summary>Özel adın son harfi yumuşamaz ("Akçay'ı", "Irak'ı"); ek, yumuşamış biçimden alınıp olduğu gibi takılır.</summary>
        private static string InflectHard(string stem, Form f)
        {
            string soft = Soften(stem), done = Inflect(stem, f);
            return done.StartsWith(soft, StringComparison.Ordinal) ? stem + done[soft.Length..] : done;
        }

        // "Büyü puanı": yalnız ilk sözcüğü büyük yazılmış söz.
        private static bool LowerInside(string word)
        {
            int at = word.IndexOf(' ');
            return at > 0 && at + 1 < word.Length && char.IsLower(word[at + 1]);
        }

        private static int Rank(Form f, bool compound)
        {
            int r = f.Poss switch { Poss.None => 1, Poss.His => compound ? 0 : 2, _ => 4 };
            // "kitaplarını", "asasını": iyelik + belirtme her durumda en olası okuma; "personelin" ise "senin personelin" değil ilgi ekidir.
            return r * 2 + (f.Plural ? 1 : 0);
        }

        private static string Join(string w, string suffix) => EndsVowel(w) ? w + suffix : Soften(w) + High(w) + suffix;
        private static bool EndsVowel(string w) => w.Length > 0 && Vowels.Contains(w[^1]);
        // "kristal, metal" gibi ince l ile biten alıntılar ince ek alır: kristali, kristale.
        private static char LastVowel(string w) => w.EndsWith("kristal", StringComparison.Ordinal) || w.EndsWith("hayal", StringComparison.Ordinal)
            ? 'e' : w.LastOrDefault(c => Vowels.Contains(c), 'e');
        private static char Low(string w) => "aıou".Contains(LastVowel(w)) ? 'a' : 'e';
        private static char High(string w) => LastVowel(w) switch { 'a' or 'ı' => 'ı', 'o' or 'u' => 'u', 'ö' or 'ü' => 'ü', _ => 'i' };
        private static char Hard(string w) => w.Length > 0 && "fstkçşhp".Contains(w[^1]) ? 't' : 'd';

        // Çok heceli sözcüklerde sondaki k/ç ve "kılıç, ağaç, dolap" gibi sözcükler yumuşar; tek heceliler (ok, ırk) yumuşamaz.
        private static string Soften(string w)
        {
            string last = w[(w.LastIndexOf(' ') + 1)..];
            if (last.Count(c => Vowels.Contains(c)) < 2) return w;
            return w[^1] switch { 'k' => w[..^1] + "ğ", 'ç' => w[..^1] + "c", 'p' => w[..^1] + "b", _ => w };
        }
    }
}