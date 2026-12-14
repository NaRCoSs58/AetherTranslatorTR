using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    public sealed class ProtectedText
    {
        public string MaskedText { get; init; } = string.Empty;
        public List<string> Tokens { get; init; } = new();
    }

    /// <summary>
    /// Masks and restores Skyrim/Fallout engine tags, HUD global variables, BBCode, format specifiers,
    /// and line breaks so online translation never corrupts game variables or UI markup.
    /// </summary>
    public static class TagProtector
    {
        // Order matters: longest/most specific patterns first.
        internal static readonly Regex TokenPattern = new(
            @"(<[^>]+>%?|\[pagebreak\]|\[/?(?:b|i|u|font[^\]]*|color[^\]]*)\]|\\n|\\r|\r\n|\n|\t|%(?:\d+\$)?[+\-#0]*(?:\d+|\*)?(?:\.(?:\d+|\*))?[hlL]?[diuoxXfFeEgGaAcspn%]|\{\d+(?:,[^}]+)?(?::[^}]+)?\}|\$[A-Za-z][A-Za-z0-9_]{1,})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex RestorePattern = new(
            @"ZXT[\s_-]*(\d+)[\s_-]*ZX",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static ProtectedText Mask(string input) => Mask(input, null);

        /// <summary>
        /// Masks engine tags and, when given, protected character names. Names get unpadded placeholders so
        /// Turkish suffixes can attach to them ("ZXT1ZX'ın" → "Hadvar'ın").
        /// </summary>
        public static ProtectedText Mask(string input, ProtectedNameSet? names)
        {
            if (string.IsNullOrEmpty(input))
                return new ProtectedText { MaskedText = input ?? string.Empty };

            var tokens = new List<string>();
            string masked = TokenPattern.Replace(input, match =>
            {
                int idx = tokens.Count;
                tokens.Add(match.Value);
                return $" ZXT{idx}ZX ";
            });

            if (names != null && !names.IsEmpty)
            {
                masked = names.Replace(masked, match =>
                {
                    int idx = tokens.Count;
                    tokens.Add(match.Value);
                    return $"ZXT{idx}ZX";
                });
            }

            masked = Regex.Replace(masked, @"[ ]{2,}", " ").Trim();

            return new ProtectedText
            {
                MaskedText = masked,
                Tokens = tokens
            };
        }

        public static string Restore(string translatedMasked, IReadOnlyList<string> tokens)
        {
            if (tokens == null || tokens.Count == 0 || string.IsNullOrEmpty(translatedMasked))
                return translatedMasked ?? string.Empty;

            string restored = RestorePattern.Replace(translatedMasked, match =>
            {
                if (int.TryParse(match.Groups[1].Value, out int idx) && idx >= 0 && idx < tokens.Count)
                    return tokens[idx];
                return match.Value;
            });

            restored = restored
                .Replace(" \r\n ", "\r\n")
                .Replace(" \r\n", "\r\n")
                .Replace("\r\n ", "\r\n")
                .Replace(" \n ", "\n")
                .Replace(" \n", "\n")
                .Replace("\n ", "\n")
                .Replace(" [pagebreak] ", "[pagebreak]");

            // Trim only padding spaces: a line-break/tab token at the edge belongs to the original text.
            return restored.Trim(' ');
        }

        // A half-eaten placeholder ("%ZX", "ZXT 3") that Restore could not map back means the engine garbled the line.
        private static readonly Regex PlaceholderResidue = new(@"ZXT|ZX(?![A-Za-z])", RegexOptions.Compiled);

        public static bool ValidateTagParity(string original, string translated)
        {
            if (PlaceholderResidue.IsMatch(translated ?? string.Empty) &&
                !PlaceholderResidue.IsMatch(original ?? string.Empty))
                return false;

            var origMatches = TokenPattern.Matches(original ?? string.Empty);
            var transMatches = TokenPattern.Matches(translated ?? string.Empty);

            if (origMatches.Count != transMatches.Count)
                return false;

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in origMatches)
            {
                counts.TryGetValue(m.Value, out int c);
                counts[m.Value] = c + 1;
            }

            foreach (Match m in transMatches)
            {
                if (!counts.TryGetValue(m.Value, out int c) || c <= 0)
                    return false;
                counts[m.Value] = c - 1;
            }

            return true;
        }
    }
}
