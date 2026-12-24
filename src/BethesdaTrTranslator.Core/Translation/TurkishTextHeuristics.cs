using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Kaynağı zaten Türkçe olan (ASCII'ye indirgenmiş Türkçe dahil) satırları ve
    /// "Türkçe cümle + İngilizce artık" karışık çıktıları tespit eder.
    /// </summary>
    public static class TurkishTextHeuristics
    {
        private static readonly Regex WordRx = new(@"[A-Za-zÇĞİÖŞÜçğıöşü]+(?:'[A-Za-zçğıöşü]+)?", RegexOptions.Compiled);

        // İngilizcede hiç geçmeyen Türkçe harfler.
        private const string StrongTurkishLetters = "ğĞşŞıİ";
        private const string AnyTurkishLetters = "çÇğĞıİöÖşŞüÜ";

        // ASCII'ye indirgenmiş haller dahil; İngilizce kelimeyle çakışanlar (ben, sen, on, an...) bilerek yok.
        private static readonly HashSet<string> TurkishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "bir","bu","şu","su","ve","ile","için","icin","ama","fakat","ancak","değil","degil","evet","hayır","hayir",
            "tamam","elbette","iste","işte","şimdi","simdi","bunu","şunu","sunu","onu","bana","sana","beni","seni",
            "benim","senin","onun","bizim","sizin","nasıl","nasil","neden","niçin","nicin","çok","cok","daha","gibi",
            "kadar","olarak","olan","var","yok","mı","mi","mu","mü","misin","musun","miyim","lütfen","lutfen",
            "teşekkür","tesekkur","teşekkürler","tesekkurler","hakkında","hakkinda","altın","altin","satılık","satilik",
            "arazi","konuş","konus","konuşun","konusun","konuşalım","konusalim","şey","sey","biraz","belki","hemen",
            "sonra","önce","burada","orada","neler","ne","kim","nerede","hepsi","herkes","hiç","hic","yine",
            "dostum","efendim","peki","haydi","hadi","değilim","degilim","oldu","olur","yardım","yardim"
        };

        private static readonly Regex TurkishSuffixRx = new(
            @"(?:[ıiuü]yor(?:um|sun|uz|lar|du)?|m[ıiuü][sş]t[ıiuü]m?|m[ıiuü][sş]s[ıiuü]n|[ae]c[ae]k(?:s[ıi]n|[ıi]m)?|d[ıiuü]m|l[ae]r[ıi]n[ıi]?)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly HashSet<string> EnglishFunctionWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the","a","an","of","to","in","on","at","with","for","from","by","and","or","but","is","are","was","were",
            "be","been","you","your","i","me","my","we","our","they","them","their","he","she","it","its","his","her",
            "this","that","these","those","have","has","had","do","does","did","will","would","can","could","should",
            "not","no","what","who","where","when","how","why","if","so","than","then","there","here","about","into",
            "all","just","now","must","may","shall","let","us"
        };

        private static int TurkishWordScore(string text)
        {
            int score = 0;
            foreach (Match m in WordRx.Matches(text))
            {
                string w = m.Value;
                if (TurkishWords.Contains(w)) score++;
                else if (w.Length >= 5 && TurkishSuffixRx.IsMatch(w)) score++;
            }
            return score;
        }

        private static int EnglishFunctionScore(string text) =>
            WordRx.Matches(text).Count(m => EnglishFunctionWords.Contains(m.Value));

        /// <summary>Kaynak metin zaten Türkçe mi? (Türkçe harf veya ≥2 Türkçe kelime/ek, İngilizce işlev kelimelerinden fazla.)</summary>
        public static bool LooksTurkish(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string plain = TagProtector.TokenPattern.Replace(text, " ");
            int tr = TurkishWordScore(plain);
            int en = EnglishFunctionScore(plain);
            if (plain.IndexOfAny(StrongTurkishLetters.ToCharArray()) >= 0)
                return en < 3 || tr >= en;
            if (plain.IndexOfAny(AnyTurkishLetters.ToCharArray()) >= 0 && tr >= 1)
                return tr >= en;
            return tr >= 2 && tr > en;
        }

        /// <summary>Türkçe çıktıda ≥3 ardışık İngilizce kelimelik (en az 2'si işlev kelimesi) artık parça var mı?</summary>
        public static bool HasMixedEnglishClause(string? translated)
        {
            if (string.IsNullOrWhiteSpace(translated)) return false;
            string plain = StageNoteRx.Replace(TagProtector.TokenPattern.Replace(translated, " | "), " | ");
            bool hasTurkish = plain.IndexOfAny(AnyTurkishLetters.ToCharArray()) >= 0 || TurkishWordScore(plain) >= 1;
            if (!hasTurkish) return false;

            // Noktalama cümle parçalarını ayırır; her parçada ardışık ASCII kelime koşusu aranır.
            foreach (string segment in Regex.Split(plain, @"[.,;:!?""()\[\]|…]+"))
            {
                var run = new List<string>();
                foreach (string raw in segment.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string w = raw.Trim('\'', '-', '*');
                    bool englishLike = w.Length > 0 && w.All(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '-' || c == '\'')
                                       && !TurkishWords.Contains(w);
                    if (englishLike) { run.Add(w); if (IsEnglishRun(run)) return true; }
                    else run.Clear();
                }
            }
            return false;
        }

        private static bool IsEnglishRun(List<string> run)
        {
            if (run.Count < 3) return false;
            // Son 3+ kelimelik pencerede en az 2 işlev kelimesi: özel adlar ("Ulfric Stormcloak") tek başına tetiklemez.
            int fn = run.Count(w => EnglishFunctionWords.Contains(w));
            // "her on an", "it at", "he" Türkçede de var: en az biri yalnız İngilizcede bulunan bir kelime olmalı.
            return fn >= 2 && run.Any(w => OnlyEnglishRx.IsMatch(w));
        }

        private static readonly Regex OnlyEnglishRx = new(
            @"^(the|of|to|by|or|but|and|is|are|was|were|be|been|you|your|you're|you've|you'll|i'm|i've|i'll|i'd|it's|my|we|our|they|them|their|his|she|its|this|that|that's|these|those|have|had|does|did|didn't|don't|will|won't|would|can't|could|should|no|what|who|where|when|how|why|if|than|then|there|there's|here|about|into|just|now|must|may|with|for|from)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // "{Frazzled and annoyed}" seslendirme notudur; ekranda görünmez.
        private static readonly Regex StageNoteRx = new(@"\{[^{}]*\}", RegexOptions.Compiled);

        // Tırnak içindeki şarkı, kitap ve lakap adları özgün kalabilir.
        private static readonly Regex QuotedRx = new("[\"“][^\"“”\r\n]{1,80}[\"”]", RegexOptions.Compiled);

        private static readonly Regex StrayWordRx = new(
            @"(?<![\p{L}'’.\-])(your|you|with|have|which|and|from|were|was|been|they|their|this|would|could|should|what|Your|You|These|This)(?![\p{L}'’.\-])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// "Your sorunu", "Sven and Hilde'nin Evi", "The Kinect has başarısız": Türkçe metnin içinde tek başına kalmış
        /// İngilizce işlev kelimesi. Yalnız yeniden çeviri adayı seçer; özel ad olabilir, tek başına reddetmez.
        /// </summary>
        public static bool HasStrayEnglishWord(string? translated)
        {
            if (string.IsNullOrWhiteSpace(translated) || translated.Length > 600) return false;
            string plain = StageNoteRx.Replace(QuotedRx.Replace(TagProtector.TokenPattern.Replace(translated, " | "), " | "), " | ");
            return StrayWordRx.IsMatch(plain);
        }

        // Türkçede bulunmayan, özel ad olması da beklenmeyen sözcükler: "Pekâlâ, I'm off.", "Sorry. Unut gitsin."
        private static readonly Regex LeftoverRx = new(
            @"(?<![\p{L}'\u2019.\-])(?:(?:[Ii]|[Yy]ou|[Ww]e|[Tt]hey)['\u2019](?:m|re|ve|ll|d)|(?:[Dd]on|[Cc]an|[Ww]on|[Dd]idn|[Ii]sn)['\u2019]t|(?:[Ii]t|[Tt]hat|[Ll]et|[Ww]hat)['\u2019]s|[Tt]hanks|[Ss]orry|[Aa]lright|[Oo]kay|with|for|what|your|you|the|then|really|understand|going|please|something|nothing|anything)(?![\p{L}'\u2019\-])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>İngilizcesinde de geçen gündelik bir İngilizce sözcük Türkçe metinde kalmışsa true. Yalnız yeniden çeviri adayı seçer.</summary>
        public static bool HasLeftoverEnglish(string? source, string? translated)
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(translated) || source == translated || translated.Length > 600 || !LooksTurkish(translated) && translated.IndexOfAny("çğıöşüÇĞİÖŞÜâîû".ToCharArray()) < 0) return false;
            string plain = StageNoteRx.Replace(QuotedRx.Replace(TagProtector.TokenPattern.Replace(translated, " | "), " | "), " | ");
            foreach (Match m in LeftoverRx.Matches(plain))
                if (Regex.IsMatch(source, $@"(?<!\p{{L}}){Regex.Escape(m.Value)}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return true;
            return false;
        }

        /// <summary>Kaynakta soru yokken çeviri soru işaretiyle bitiyorsa (ifade soruya dönmüş) true.</summary>
        public static bool StatementTurnedIntoQuestion(string? source, string? translated)
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(translated)) return false;
            if (source.Contains('?') || source.Contains('¿')) return false;
            return translated.TrimEnd().TrimEnd('"', '\'', '”', ')').EndsWith("?", StringComparison.Ordinal);
        }
    }
}
