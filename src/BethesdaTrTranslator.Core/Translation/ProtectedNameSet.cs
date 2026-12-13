using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Character names that must appear verbatim in every translated line (dialogue, books, notes).
    /// Matching is case-sensitive and whole-word; longer names win over names they contain.
    /// </summary>
    public sealed class ProtectedNameSet
    {
        public static readonly ProtectedNameSet Empty = new(Array.Empty<string>());

        private readonly Regex? _rx;

        public IReadOnlyList<string> Names { get; }
        public bool IsEmpty => _rx == null;

        public ProtectedNameSet(IEnumerable<string> names)
        {
            Names = names
                .Select(n => n?.Trim() ?? string.Empty)
                .Where(n => n.Length >= 2)
                .Distinct(StringComparer.Ordinal)
                .OrderByDescending(n => n.Length)
                .ToList();

            if (Names.Count > 0)
            {
                string alternation = string.Join("|", Names.Select(Regex.Escape));
                _rx = new Regex($@"(?<![\p{{L}}\p{{N}}])(?:{alternation})(?![\p{{L}}\p{{N}}])",
                    RegexOptions.Compiled | RegexOptions.CultureInvariant);
            }
        }

        /// <summary>Replaces each name occurrence with <paramref name="replacement"/>'s result.</summary>
        public string Replace(string text, MatchEvaluator replacement) =>
            _rx == null || string.IsNullOrEmpty(text) ? text : _rx.Replace(text, replacement);

        /// <summary>True when every protected name in <paramref name="original"/> survives in <paramref name="translated"/> at least as often.</summary>
        public bool Preserved(string original, string translated)
        {
            if (_rx == null || string.IsNullOrEmpty(original))
                return true;

            var needed = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in _rx.Matches(original))
                needed[m.Value] = needed.GetValueOrDefault(m.Value) + 1;
            if (needed.Count == 0)
                return true;

            foreach (Match m in _rx.Matches(translated ?? string.Empty))
            {
                if (needed.TryGetValue(m.Value, out int c))
                    needed[m.Value] = c - 1;
            }
            return needed.Values.All(c => c <= 0);
        }
    }
}
