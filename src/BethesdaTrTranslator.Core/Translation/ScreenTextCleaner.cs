using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Yazmadan önceki son temizlik: oyun fontlarının çoğunda bulunmayan kıvrık tırnak, uzun tire ve üç nokta karakteri düz
    /// karşılığına çevrilir (yoksa ekranda kutucuk çıkar), Türkçe cümlede tek başına kalan İngilizce "The" silinir.
    /// </summary>
    public static class ScreenTextCleaner
    {
        private static readonly Regex ArticleRx = new(@"(?<![\p{L}\p{N}""“'’.\-]|\p{L} )[Tt]he (?=\p{Lu}\p{L})|(?<=\p{Ll} )[Tt]he (?=\p{Lu}\p{L})", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex EpithetRx = new(@"\p{Lu}[\p{L}'’]* the $", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static void Apply(IEnumerable<TranslatableEntry> entries, GameType? game = null) =>
            System.Threading.Tasks.Parallel.ForEach(entries, e =>
            {
                if (string.IsNullOrWhiteSpace(e.TranslatedText)) return;
                bool same = e.TranslatedText == e.OriginalText;
                // Çevrilmeyen kod adları (betik, dosya yolu) olduğu gibi kalır; ekranda görünen adlar temizlenir.
                if (same && (e.SourceKind == TextSourceKind.PapyrusScript || e.SubrecordType == "VMAD")) return;
                // <Kaşını kaldır.> gibi oyuncu seçimleri etikete benzediği için önceki adımlarda atlanabilir.
                string text = e.OriginalText.TrimStart().StartsWith('<') && ModUiLabels.TryGetName(e.OriginalText.Trim(), out string curated)
                    ? curated : Clean(e.OriginalText, e.TranslatedText, game);
                if (text != e.TranslatedText && TagProtector.IsEngineSafe(e.OriginalText, text))
                {
                    e.TranslatedText = text;
                    // Özgün bırakılan kişi adında da rütbe Türkçe olur: Private Edwards → Er Edwards.
                    if (same && !e.QualityValidated) { e.QualityValidated = true; e.Status = TranslationEntryStatus.GlossaryMatched; }
                }
            });

        public static string Clean(string english, string text, GameType? game = null)
        {
            if (game is { } n && FalloutTermUnifier.TryName(english, n, out string name)) return name;
            text = RuneText(PlainPunctuation(BookCover.Fix(english, ModUiLabels.ApplyPatches(english, FalseFriends(english, text)))));
            text = AngleNotes.Apply(text);
            if (game is { } t) text = FalloutTermUnifier.Fix(english, text, t);
            if (game == GameType.Fallout4) text = Performance.Fallout4Terms.Fix(english, text);
            if (game is { } g) text = LeftoverRules.For(g).Fix(text);
            if (text == PlainPunctuation(english)) return text;
            text = RuneText(QuestionMark(english, TurkishProofreader.KeepTitle(text, TurkishProofreader.Sentences(TurkishProofreader.Fix(SpellingFixer.Fix(NameSuffixFixer.Fix(text), english), english), english))));
            if (!TurkishTextHeuristics.LooksTurkish(text)) return text;
            // Tırnaklı adlar ("The Lusty..."), lakaplar ("Fryssa the Wide") ve etiketler korunur.
            var parts = Regex.Split(text, "(\"[^\"\\r\\n]*\"|<[^<>]*>)");
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0 && parts[i][0] != '"' && parts[i][0] != '<')
                    parts[i] = ArticleRx.Replace(parts[i], m => EpithetRx.IsMatch(parts[i][..(m.Index + m.Length)]) ? m.Value : string.Empty);
            return string.Concat(parts);
        }

        private static readonly Regex AskRx = new(@"(?i)(?:(?<!\p{L})m[ıiuü](?:s[ıiuü]n(?:[ıiuü]z)?|y[ıiuü]m|y[ıiuü]z|yd[ıiuü]\p{L}*)?$|^(?:neden|niye|nasıl|nerede|nereye|ne zaman|ne |kim|kimin|hangi|kaç)(?!\p{L}))", RegexOptions.Compiled);

        /// <summary>İngilizcesi soru olan kısa cevapta düşen soru işareti geri konur: "Neden şimdi" → "Neden şimdi?".</summary>
        internal static string QuestionMark(string english, string text)
        {
            string core = text.TrimEnd();
            if (core.Length is 0 or > 60 || text.Contains('?') || !english.TrimEnd().EndsWith('?') || english.Count(c => c == '?') != 1) return text;
            if (core.EndsWith("...", StringComparison.Ordinal) || core.TrimEnd('.').IndexOfAny(new[] { '.', '!', ':' }) >= 0) return text;
            string bare = core.TrimEnd('.', '_');
            return bare.Length > 0 && char.IsLetter(bare[^1]) && AskRx.IsMatch(bare) ? bare + "?" + text[core.Length..] : text;
        }

        private static readonly Regex VatsRx = new(@"\bV\.?A\.?T\.?S\b\.?", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex TaxRx = new(@"\bKDV\b(?:'(nin|de|den|yi|ye)\b)?", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Makine çevirisinin anlamsız karşılıkları: V.A.T.S. vergi (KDV), "Disabled" engelli, "invulnerability" güvenlik açığı değildir.</summary>
        internal static string FalseFriends(string english, string text)
        {
            if (text.Contains("KDV", StringComparison.Ordinal) && VatsRx.Match(english) is { Success: true } vats)
                text = TaxRx.Replace(text, m => vats.Value + m.Groups[1].Value switch { "nin" => "'ın", "de" => "'ta", "den" => "'tan", "yi" => "'ı", "ye" => "'a", _ => string.Empty });
            if (text.StartsWith("Engelli ", StringComparison.Ordinal) && english.StartsWith("Disabled ", StringComparison.Ordinal)) text = "Kapatıldı: " + text[8..];
            if (english.Contains("invulnerab", StringComparison.OrdinalIgnoreCase)) text = text.Replace("güvenlik açığı", "dokunulmazlık");
            return text;
        }

        private static readonly Regex MarkupRx = new(@"<[^<>]*>|\[pagebreak\]|[^<\[]+|[<\[]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex FaceRx = new(@"face\s*=\s*['""]\$?(\w+?)(Font)?['""]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Falmer, Daedra, Dwemer ve büyücü yazısı fontlarında yalnız A-Z vardır; bu fontla çizilen bölümde Türkçe harf ve
        /// noktalama kutucuk olur. Harfler o fontta bulunan karşılığına indirilir; normal fontla yazılan bölüme dokunulmaz.
        /// </summary>
        public static string RuneText(string text)
        {
            if (!text.Contains("$Falmer") && !text.Contains("$Daedric") && !text.Contains("$Dwemer") && !text.Contains("$MageScript")) return text;
            var faces = new Stack<string>();
            int paragraph = 0;
            var sb = new StringBuilder(text.Length);
            foreach (Match m in MarkupRx.Matches(text))
            {
                string part = m.Value;
                if (part.Length > 1 && part[0] is '<' or '[')
                {
                    if (part[0] == '[') { faces.Clear(); paragraph = 0; }
                    else if (part.StartsWith("<font", StringComparison.OrdinalIgnoreCase))
                        faces.Push(FaceRx.Match(part) is { Success: true } f ? f.Groups[1].Value : faces.Count > 0 ? faces.Peek() : string.Empty);
                    else if (part.StartsWith("</font", StringComparison.OrdinalIgnoreCase)) { if (faces.Count > 0) faces.Pop(); }
                    else if (part.StartsWith("<p", StringComparison.OrdinalIgnoreCase)) paragraph = faces.Count;
                    else if (part.StartsWith("</p", StringComparison.OrdinalIgnoreCase)) while (faces.Count > paragraph) faces.Pop();
                    sb.Append(part);
                    continue;
                }
                string face = faces.Count > 0 ? faces.Peek().ToLowerInvariant() : string.Empty;
                if (face is not ("falmer" or "daedric" or "dwemer" or "magescript")) { sb.Append(part); continue; }
                foreach (char c in part)
                {
                    int at = "çğıöşüâîûÇĞİÖŞÜÂÎÛ".IndexOf(c);
                    char k = at >= 0 ? "cgiosuaiuCGIOSUAIU"[at] : c;
                    if (face is "falmer" or "magescript") k = char.ToUpperInvariant(k);
                    if (k < 128 && char.IsLetter(k) || char.IsWhiteSpace(k) || face == "dwemer" && "!\",-.:;?".Contains(k)) sb.Append(k);
                }
            }
            return sb.ToString();
        }

        public static string PlainPunctuation(string text)
        {
            StringBuilder? sb = null;
            for (int i = 0; i < text.Length; i++)
            {
                string? plain = text[i] switch
                {
                    '\u201C' or '\u201D' or '\u201E' or '\u201F' or '\u2033' => "\"",
                    '\u2018' or '\u2019' or '\u201A' or '\u201B' or '\u2032' => "'",
                    '\u2013' or '\u2014' or '\u2015' or '\u2010' or '\u2011' or '\u2212' or '\u2022' => "-",
                    '\u2026' => "...",
                    '\u00A0' or '\u202F' or '\u2009' or '\u200A' or '\u2003' or '\u2002' => " ",
                    '\u200B' or '\u200C' or '\u200D' or '\u200E' or '\u200F' or '\u2060' or '\uFEFF' or '\u00AD' => string.Empty,
                    _ => null
                };
                if (plain == null) { sb?.Append(text[i]); continue; }
                sb ??= new StringBuilder(text, 0, i, text.Length + 8);
                sb.Append(plain);
            }
            return sb?.ToString() ?? text;
        }
    }
}
