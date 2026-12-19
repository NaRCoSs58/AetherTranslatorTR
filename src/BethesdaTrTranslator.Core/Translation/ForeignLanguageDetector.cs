using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Cheap source-language check: true when a line is clearly NOT English (other scripts, or several words without a
    /// single common English word plus foreign accents). Such lines are translated with automatic source-language
    /// detection instead of the fixed English source, so non-English language packs / mods can be Turkishized too.
    /// </summary>
    public static class ForeignLanguageDetector
    {
        private static readonly Regex WordRx = new(@"\p{L}+", RegexOptions.Compiled);
        private static readonly Regex OtherScriptRx = new(@"[\u0370-\u03FF\u0400-\u04FF\u0590-\u06FF\u0900-\u0DFF\u0E00-\u0E7F\u3040-\u30FF\u3400-\u9FFF\uAC00-\uD7AF]", RegexOptions.Compiled);
        private static readonly char[] ForeignAccents = "àâäåæáãçéèêëíîïñóôöõøúùûüýÿßœ".ToCharArray();

        private static readonly HashSet<string> EnglishCommon = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "of", "to", "a", "an", "in", "is", "you", "for", "with", "on", "your", "it", "that", "this", "are", "be",
            "or", "as", "at", "by", "from", "not", "will", "have", "can", "has", "was", "were", "if", "when", "all", "no", "yes", "my", "me", "we", "he", "she", "they", "i"
        };

        public static bool IsLikelyNonEnglish(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (OtherScriptRx.IsMatch(text)) return true;
            var words = WordRx.Matches(text).Select(m => m.Value).ToList();
            if (words.Count < 4) return false;
            bool hasEnglish = words.Any(EnglishCommon.Contains);
            if (hasEnglish) return false;
            // Turkish lines are never sent for translation; here only other Latin-script languages matter.
            if (text.IndexOfAny(new[] { 'ı', 'İ', 'ş', 'Ş', 'ğ', 'Ğ' }) >= 0) return false;
            return text.IndexOfAny(ForeignAccents) >= 0 || words.Count >= 6;
        }
    }
}
