using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Translation for long, tag-heavy texts (books, notes). Only the plain-text runs BETWEEN tags/line breaks are
    /// sent to the engine; the tags themselves never leave the process, so tag parity holds by construction.
    /// Also the only practical route for very long books: web engines time out on 10k+ character requests
    /// (measured: &gt;2 minutes per book before giving up), whereas many ≤1000-character pieces go through
    /// the fast multi-line path. Context across tag boundaries is lost, so short texts only use it as a fallback.
    /// </summary>
    internal static class SegmentedTranslator
    {
        /// <summary>Texts longer than this skip the doomed whole-text request and are segmented up front.</summary>
        public const int UpFrontThresholdChars = 2500;
        public const int MaxPieceChars = 900;
        private const int MaxItemsPerRequest = 40;
        private const int MaxCharsPerRequest = 3500;

        private static readonly Regex SentenceBoundary = new(@"(?<=[.!?…][""')\]]?)\s+", RegexOptions.Compiled);

        public static bool ShouldSegmentUpFront(string text) => text.Length > UpFrontThresholdChars;

        /// <summary>Returns the rebuilt text, or null when the engine answered with a wrong item count.</summary>
        public static async Task<string?> TranslateAsync(
            string original, IOnlineTranslator translator, ProtectedNameSet? names, CancellationToken ct)
        {
            var parts = new List<(bool IsTag, string Text)>();
            int pos = 0;
            foreach (Match m in TagProtector.TokenPattern.Matches(original))
            {
                if (m.Index > pos) parts.Add((false, original.Substring(pos, m.Index - pos)));
                parts.Add((true, m.Value));
                pos = m.Index + m.Length;
            }
            if (pos < original.Length) parts.Add((false, original.Substring(pos)));

            // One job per ≤MaxPieceChars piece of every run that contains letters; edge whitespace is kept exactly.
            var jobs = new List<(int PartIndex, int PieceIndex, string Lead, string Trail, ProtectedText Masked)>();
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].IsTag) continue;
                string t = parts[i].Text;
                if (!t.Any(char.IsLetter)) continue;
                string core = t.Trim();
                int start = t.IndexOf(core, StringComparison.Ordinal);
                string lead = t.Substring(0, start);
                string trail = t.Substring(start + core.Length);
                var pieces = SplitIntoPieces(core);
                for (int p = 0; p < pieces.Count; p++)
                    jobs.Add((i, p, p == 0 ? lead : string.Empty, p == pieces.Count - 1 ? trail : string.Empty,
                        TagProtector.Mask(pieces[p], names)));
            }
            if (jobs.Count == 0) return original;

            // Sequential request chunks: the pipeline already runs several books in parallel.
            var translated = new string[jobs.Count];
            int k = 0;
            while (k < jobs.Count)
            {
                ct.ThrowIfCancellationRequested();
                int take = 0, chars = 0;
                while (k + take < jobs.Count && take < MaxItemsPerRequest &&
                       (take == 0 || chars + jobs[k + take].Masked.MaskedText.Length <= MaxCharsPerRequest))
                {
                    chars += jobs[k + take].Masked.MaskedText.Length;
                    take++;
                }
                var response = await translator.TranslateBatchAsync(
                    jobs.Skip(k).Take(take).Select(j => j.Masked.MaskedText).ToList(), ct);
                if (response.Count != take) return null;
                for (int r = 0; r < take; r++)
                {
                    if (string.IsNullOrWhiteSpace(response[r])) return null;
                    translated[k + r] = response[r];
                }
                k += take;
            }

            // Rebuild: pieces of one run are joined with single spaces, tags/line breaks come from the original.
            var byPart = new Dictionary<int, StringBuilder>();
            for (int j = 0; j < jobs.Count; j++)
            {
                string restored = TagProtector.Restore(translated[j], jobs[j].Masked.Tokens)
                    .Replace("\r", " ").Replace("\n", " ");
                if (!byPart.TryGetValue(jobs[j].PartIndex, out var sb))
                    byPart[jobs[j].PartIndex] = sb = new StringBuilder();
                else
                    sb.Append(' ');
                sb.Append(jobs[j].Lead).Append(restored).Append(jobs[j].Trail);
            }
            var result = new StringBuilder(original.Length + 64);
            for (int i = 0; i < parts.Count; i++)
                result.Append(byPart.TryGetValue(i, out var built) ? built.ToString() : parts[i].Text);
            return result.ToString();
        }

        /// <summary>Splits a long run at sentence boundaries into pieces of at most <see cref="MaxPieceChars"/>.</summary>
        internal static List<string> SplitIntoPieces(string core)
        {
            var pieces = new List<string>();
            if (core.Length <= MaxPieceChars) { pieces.Add(core); return pieces; }

            var current = new StringBuilder();
            void Flush() { if (current.Length > 0) { pieces.Add(current.ToString()); current.Clear(); } }
            foreach (string sentence in SentenceBoundary.Split(core))
            {
                string s = sentence;
                while (s.Length > MaxPieceChars)
                {
                    // No sentence boundary within the limit: cut at the last space before it.
                    Flush();
                    int cut = s.LastIndexOf(' ', MaxPieceChars - 1);
                    if (cut <= 0) cut = MaxPieceChars;
                    pieces.Add(s.Substring(0, cut).Trim());
                    s = s.Substring(cut).TrimStart();
                }
                if (s.Length == 0) continue;
                if (current.Length > 0 && current.Length + 1 + s.Length > MaxPieceChars) Flush();
                if (current.Length > 0) current.Append(' ');
                current.Append(s);
            }
            Flush();
            return pieces;
        }
    }
}
