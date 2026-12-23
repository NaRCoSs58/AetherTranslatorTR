using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    public enum ContentDisposition
    {
        Translate,
        SkipDragonOrNonEnglish,
        SkipCodeOrTechnical
    }

    public sealed class AnalysisReport
    {
        public int TotalScanned { get; set; }
        public int ToTranslateCount { get; set; }
        public int GlossaryReadyCount { get; set; }
        public int SkippedDragonCount { get; set; }
        public int SkippedTechnicalCount { get; set; }
        public int ProtectedCharacterNameCount { get; set; }
    }

    /// <summary>
    /// Pre-translation analyzer for shared technical noise plus family-scoped Skyrim Dovahzul protection.
    /// Ordinary dialogue and player-readable text remain translatable in every supported game.
    /// </summary>
    public static class ContentAnalyzer
    {
        private static readonly HashSet<string> DovahzulWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "aam", "aav", "aaz", "ag", "ah", "ahrk", "ak", "al", "alduin", "alok", "alun", "an", "aq", "ar",
            "aus", "baan", "bah", "balaan", "beh", "bey", "bo", "bok", "bol", "bood", "brah", "brey", "brii",
            "brit", "brod", "brom", "bruniik", "daan", "daar", "dah", "dein", "dii", "diin", "diiv", "do",
            "dok", "dov", "dovah", "dovahkiin", "dreh", "drem", "drey", "dro", "drun", "du", "dul", "dun",
            "dur", "durnehviir", "duum", "eh", "ei", "ek", "enook", "ensosin", "er", "ey", "faad", "faal",
            "faas", "fah", "fahdon", "feim", "fel", "fen", "fey", "feyn", "fiik", "filok", "fin", "fo",
            "fok", "fol", "fonaar", "for", "fos", "fot", "frin", "frod", "fron", "frul", "ful", "fun",
            "fundein", "fus", "gaan", "gaar", "gah", "gahvon", "gein", "gel", "giin", "go", "gol", "golt",
            "govey", "graan", "grah", "gral", "greh", "grind", "gro", "grohiik", "gron", "gut", "haal",
            "haas", "haav", "hab", "hah", "hahkun", "hahnu", "hev", "hevnoraak", "hi", "him", "hin", "hok",
            "hokoron", "hon", "hor", "horvut", "hul", "hun", "hus", "iiz", "in", "jer", "joor", "jor",
            "joriin", "jun", "kaal", "kaan", "kaaz", "kah", "keizaal", "kel", "kendov", "kest", "key",
            "keyn", "kii", "kiin", "kiir", "klo", "klov", "ko", "kod", "kol", "konahrik", "koor", "kopraan",
            "kos", "krah", "krent", "krii", "kriid", "krif", "kril", "krilot", "kron", "krosis", "kruziik",
            "kruziikrel", "kul", "kun", "kuur", "laan", "laas", "laat", "lah", "lahney", "lahvu", "lain",
            "lein", "liiv", "lin", "lingrah", "liz", "lo", "lok", "lol", "lon", "los", "lot", "lovaas",
            "lu", "luk", "lun", "luv", "ma", "maar", "mah", "mahfaeraak", "mal", "malur", "med", "mei",
            "mey", "meyz", "mid", "miin", "mir", "mirmulnir", "mod", "monah", "moro", "morokei", "mot",
            "motmah", "mu", "mul", "mun", "muz", "naak", "naal", "nah", "nahgah", "nahkip", "nahkriin",
            "nahl", "nahlot", "nau", "naus", "nav", "ne", "neh", "nei", "ney", "ni", "nid", "nii", "niin",
            "nik", "nil", "nir", "nis", "nivahriin", "no", "nok", "nol", "nom", "non", "nos", "nu", "nus",
            "nuv", "oblaan", "od", "odahviing", "ofan", "oh", "ok", "ol", "om", "on", "onik", "ont", "orin",
            "os", "osos", "ot", "otar", "ov", "paak", "paar", "paarthurnax", "pah", "pal", "peyt", "pindaar",
            "pogaan", "praan", "prem", "prodah", "pruzah", "pur", "qah", "qeth", "qethsegol", "qo", "qol",
            "qoth", "raan", "rah", "rahgol", "rahgot", "ran", "relonikiv", "rii", "riik", "ril", "rin",
            "ro", "rok", "ron", "roth", "ru", "rul", "run", "ruz", "sa", "sah", "sahloknir", "sahqo",
            "sahrot", "sahrotar", "sahsunaar", "sahun", "seid", "sel", "sen", "shaan", "shal", "shul",
            "siiv", "sil", "sin", "sinon", "sios", "sizaan", "skul", "slen", "smoliin", "snum", "sod",
            "sol", "sos", "sot", "sov", "spaan", "stin", "strun", "su", "sul", "suleyk", "sum", "sun",
            "suur", "taaz", "tah", "tahrodiis", "tey", "thur", "thuum", "thu'um", "tiid", "tinvaak", "tol",
            "toor", "tu", "tul", "tur", "un", "unaan", "unslaad", "unt", "ur", "uz", "vaaz", "vah",
            "vahriin", "vahrukiv", "vahzah", "val", "van", "vey", "viik", "viing", "viintaas", "viir",
            "vokul", "vokun", "vol", "volsung", "volun", "vonun", "vor", "vos", "voth", "vul", "vulon",
            "vur", "wah", "wen", "wiin", "wuld", "wund", "wundunne", "yah", "yol", "yor", "yoriik",
            "zah", "zahkrii", "zahrahmiik", "zey", "zeymah", "zii", "zil", "zin", "zindro", "zok", "zol",
            "zoor", "zun", "zu'u"
        };

        private static readonly HashSet<string> CommonEnglishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "or", "is", "are", "was", "were", "be", "been", "to", "of", "in", "for", "on",
            "with", "as", "by", "at", "from", "this", "that", "it", "you", "your", "i", "my", "we", "our",
            "they", "their", "he", "she", "his", "her", "will", "would", "can", "could", "should", "must",
            "have", "has", "had", "do", "does", "did", "not", "no", "yes", "what", "who", "where", "when",
            "why", "how", "all", "some", "any", "more", "most", "new", "old", "good", "bad", "one", "two",
            "three", "dragon", "force", "fire", "frost", "storm", "sword", "shield", "armor", "magic",
            "health", "stamina", "magicka", "quest", "find", "kill", "speak", "talk", "open", "close",
            "take", "give", "return", "enter", "leave", "read", "book", "key", "gold", "iron", "steel",
            "hello", "greetings", "welcome", "please", "thank", "sorry", "help", "wait", "follow", "stop",
            "power", "vault", "activate", "unlock", "press", "use", "search", "transfer", "scrap"
        };

        private static readonly HashSet<string> DebugWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "TEST", "DEBUG", "UNUSED", "TODO", "DNT", "PH", "PLACEHOLDER", "DUMMY", "DEPRECATED", "TEMP", "WIP"
        };

        private static readonly Regex WordRx = new(@"[A-Za-z']+", RegexOptions.Compiled);
        private static readonly Regex SoundWordRx = new(
            @"^(?:a+[hrg]*|u+[ahr]*|h+(?:m+|n+g*h*|r+m*|uh*|a+h*|o+h*)|g+r+[argh]*|o+h*|e+[hr]*|h?m+|n+g+[ha]*|w+[ao]+h*|y+a+h*|a+r+g+h*|s+h+|p+f+t*|t+s+k*|h+a+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex AssetExtEndRx = new(
            @"(?:^|[\\/])[A-Za-z0-9_\-\. ]+\.(nif|dds|bgsm|bgem|hkx|wav|fuz|xwm|lip|fus|bik|bk2|tri|lod|bto|btr|uvd|pex|psc|swf|bsa|ba2|esm|esp|esl|txt|ini|xml|json)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex IdentifierRx = new(@"^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private static readonly Regex CamelCodeRx = new(@"^[a-z]{2,}[A-Z][A-Za-z0-9]+$", RegexOptions.Compiled);
        // Single PascalCase token with 3+ humps, or 2+ humps followed by digits.
        private static readonly Regex PascalIdentifierRx = new(
            @"^(?:[A-Z][a-z]+(?:[A-Z][a-z0-9]+){2,}\d*|[A-Z][a-z]+(?:[A-Z][a-z]+)+\d{1,3})$", RegexOptions.Compiled);
        private static readonly Regex HexTokenRx = new(@"^0x[0-9A-Fa-f]{4,}$", RegexOptions.Compiled);
        private static readonly Regex UrlRx = new(@"^(https?://\S+|www\.\S+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex RomanNumeralRx = new(@"^(?:I{2,3}|IV|VI{1,3}|IX|XI{1,3}|XV|XX)$", RegexOptions.Compiled);
        private static readonly Regex PlaceholderLabelRx = new(@"^(\(none\)|<empty>|<missing>|n/a|--+|==+|\*\*+|x+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex BracketDebugPrefixRx = new(
            @"^\[(?:TEST|DEBUG|UNUSED|TODO|DNT|PH|TEMP|WIP|DEPRECATED|DELETED|PLACEHOLDER|DO\s*NOT\s*(?:USE|TRANSLATE))\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static ContentDisposition Classify(TranslatableEntry entry, bool skipDragonAndNonEnglish) =>
            Classify(entry, skipDragonAndNonEnglish, GameFamily.Skyrim);

        public static ContentDisposition Classify(TranslatableEntry entry, bool skipDragonAndNonEnglish, GameFamily family)
        {
            bool protectSkyrimDragonLanguage = skipDragonAndNonEnglish && family == GameFamily.Skyrim;
            string text = entry.OriginalText?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
                return ContentDisposition.SkipCodeOrTechnical;

            // Explicit Word of Power Dovahzul word record (WOOP:FULL)
            if (entry.RecordType.StartsWith("WOOP:FULL", StringComparison.OrdinalIgnoreCase))
                return protectSkyrimDragonLanguage ? ContentDisposition.SkipDragonOrNonEnglish : ContentDisposition.Translate;

            if (PlaceholderLabelRx.IsMatch(text))
                return ContentDisposition.SkipCodeOrTechnical;

            // Elle Türkçesi hazırlanmış ekran yazısı (Wait/Follow, [Back], VoiceTypes) her zaman çevrilir.
            if (ModUiLabels.TryGetScreenText(entry, out _)) return ContentDisposition.Translate;

            string stripped = TagProtector.TokenPattern.Replace(text, " ").Trim();
            if (string.IsNullOrWhiteSpace(stripped))
                return ContentDisposition.SkipCodeOrTechnical;

            // Skip asset paths (both compact and spaced paths ending with engine file extensions)
            if ((stripped.Contains('\\') || stripped.Contains('/') || !stripped.Contains(' ')) && AssetExtEndRx.IsMatch(stripped))
                return ContentDisposition.SkipCodeOrTechnical;

            if (UrlRx.IsMatch(stripped) || HexTokenRx.IsMatch(stripped))
                return ContentDisposition.SkipCodeOrTechnical;

            // Skip bracketed debug / internal QA markers ([TEST], [DEBUG], [TEST] Unused cell, [DO NOT TRANSLATE], etc.)
            if (BracketDebugPrefixRx.IsMatch(stripped))
                return ContentDisposition.SkipCodeOrTechnical;

            if (stripped.StartsWith("[") && stripped.EndsWith("]"))
            {
                string upper = stripped.ToUpperInvariant();
                if (DebugWords.Any(dw => upper.Contains(dw, StringComparison.Ordinal)) || upper.Contains("DO NOT"))
                    return ContentDisposition.SkipCodeOrTechnical;
            }

            if ((stripped.StartsWith("DNT:", StringComparison.OrdinalIgnoreCase) ||
                 stripped.StartsWith("TEST:", StringComparison.OrdinalIgnoreCase) ||
                 stripped.StartsWith("DEBUG:", StringComparison.OrdinalIgnoreCase)))
            {
                return ContentDisposition.SkipCodeOrTechnical;
            }

            // Skip technical snake_case / camelCase variable names (e.g., mq_stage_01, playerRefAlias)
            if (!stripped.Contains(' '))
            {
                if (stripped.Contains('_') && IdentifierRx.IsMatch(stripped))
                    return ContentDisposition.SkipCodeOrTechnical;

                if (CamelCodeRx.IsMatch(stripped))
                    return ContentDisposition.SkipCodeOrTechnical;

                // Tint/preset identifiers such as HumanSkinBaseTan, OrcSkin03, DragonFire01 (never shown as words).
                if (PascalIdentifierRx.IsMatch(stripped))
                    return ContentDisposition.SkipCodeOrTechnical;

                // Isolated single capital key glyph (e.g., "E", "X") or Roman numeral ("IV", "XII")
                if (stripped.Length == 1 && char.IsLetter(stripped[0]) && !ModUiLabels.IsTimeUnit(entry))
                    return ContentDisposition.SkipCodeOrTechnical;

                if (RomanNumeralRx.IsMatch(stripped))
                    return ContentDisposition.SkipCodeOrTechnical;
            }

            // Skip internal TEMP_/DEBUG_ EditorID placeholders when text itself is clearly dummy text
            if (!string.IsNullOrEmpty(entry.EditorId) &&
                (entry.EditorId.StartsWith("zz", StringComparison.OrdinalIgnoreCase) ||
                 entry.EditorId.StartsWith("TEMP_", StringComparison.OrdinalIgnoreCase) ||
                 entry.EditorId.StartsWith("DEBUG_", StringComparison.OrdinalIgnoreCase)) &&
                WordRx.Matches(stripped).Count <= 3 &&
                WordRx.Matches(stripped).Cast<Match>().Any(m => DebugWords.Contains(m.Value)))
            {
                return ContentDisposition.SkipCodeOrTechnical;
            }

            var words = WordRx.Matches(stripped).Select(m => m.Value).ToList();
            // Yalnızca ses/ünlem satırları ("Aah!", "Hnnngh...", "Uah, uah!", "Grrr"): çevrilmez, olduğu gibi kalır.
            if (words.Count > 0 && words.Count <= 6 && words.All(w => SoundWordRx.IsMatch(w)))
                return ContentDisposition.SkipCodeOrTechnical;

            // Latin harf yoksa ama başka alfabeden harf varsa (Kiril, Yunan, Çince…) satır yabancı dil metnidir: çevrilir.
            if (words.Count == 0)
                return stripped.Any(char.IsLetter) ? ContentDisposition.Translate : ContentDisposition.SkipCodeOrTechnical;

            if (!protectSkyrimDragonLanguage)
                return ContentDisposition.Translate;

            if (IsDragonSpeech(words))
                return ContentDisposition.SkipDragonOrNonEnglish;

            return ContentDisposition.Translate;
        }

        /// <summary>
        /// Dovahzul words in <see cref="DovahzulWords"/> that are also ordinary English words or fragments
        /// ("Go on.", "Oh. Hi.", "Hi Ma!"). They never prove a line is dragon speech on their own.
        /// </summary>
        private static readonly HashSet<string> AmbiguousDovahzulWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "ag", "ah", "al", "an", "ar", "bo", "do", "dun", "eh", "er", "for", "fun", "go", "hi", "him", "in",
            "key", "lo", "lot", "ma", "mid", "mod", "no", "oh", "ok", "on", "ran", "run", "sin", "sol", "sum",
            "sun", "un", "van"
        };

        /// <summary>English words that appear next to Dovahzul in mixed lines but are missing from the short common list.</summary>
        private static readonly HashSet<string> MixedLineEnglishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "now", "once", "then", "quickly", "here", "there", "just", "come", "back", "away", "fast", "hurry",
            "listen", "stay", "so", "if", "but", "up", "out", "let", "me", "us", "them", "oh", "hi"
        };

        private static readonly HashSet<string> DovahzulEnglishCollisions = new(StringComparer.OrdinalIgnoreCase) { "grind" };

        /// <summary>
        /// Unambiguous Dovahzul words (exact casing) inside a mixed line such as "Kruziikrel! Relonikiv! Now!".
        /// The caller keeps them verbatim so the translation engine never mangles dragon speech inside normal sentences.
        /// Pure dragon-speech lines are skipped elsewhere; lines without any English word return nothing.
        /// </summary>
        public static IReadOnlyList<string> CollectMixedDovahzulWords(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
            string stripped = TagProtector.TokenPattern.Replace(text, " ");
            var found = new List<string>();
            bool hasEnglish = false;
            foreach (Match m in WordRx.Matches(stripped))
            {
                string w = m.Value.Trim('\'');
                if (w.Length == 0) continue;
                bool inSet = DovahzulWords.Contains(w);
                if (inSet && w.Length >= 5 && !AmbiguousDovahzulWords.Contains(w) && !DovahzulEnglishCollisions.Contains(w) &&
                    !CommonEnglishWords.Contains(w) && !MixedLineEnglishWords.Contains(w))
                    found.Add(w);
                else if (!inSet && (CommonEnglishWords.Contains(w) || MixedLineEnglishWords.Contains(w)))
                    hasEnglish = true;
            }
            return hasEnglish ? found : Array.Empty<string>();
        }

        private static bool IsDragonSpeech(List<string> words)
        {
            int strong = 0, weak = 0, english = 0;

            foreach (string w in words)
            {
                bool inSet = DovahzulWords.Contains(w);
                if (inSet && !AmbiguousDovahzulWords.Contains(w)) strong++;
                else if (inSet) weak++;
                // Ambiguous short words ("in", "do", "no") already counted as weak Dovahzul above, not as English evidence.
                if (!inSet && (CommonEnglishWords.Contains(w) || MixedLineEnglishWords.Contains(w))) english++;
            }

            // At least one unambiguous Dovahzul word is required; "Go on." / "Oh no..." are plain English.
            if (strong == 0)
                return false;

            // A single Dovahzul-looking word may also be a normal spoken line/name.
            // Only the explicit WOOP record above is sufficient evidence for a one-word record.
            if (words.Count == 1)
                return false;

            // Lines that also contain real English words are mixed ("At once. Zu'u fen al."): translate them.
            double dovahRatio = (double)(strong + weak) / words.Count;
            return dovahRatio >= 0.60 && english == 0;
        }
    }
}
