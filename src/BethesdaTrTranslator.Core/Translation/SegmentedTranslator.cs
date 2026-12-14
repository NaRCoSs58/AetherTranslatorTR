using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Last-resort translation for long, tag-heavy texts (books, notes) whose placeholders a web engine keeps
    /// dropping or merging. Only the plain-text runs BETWEEN tags/line breaks are sent to the engine; the tags
    /// themselves never leave the process, so tag parity holds by construction. Context across tag boundaries is
    /// lost, which is why this runs only after the normal single-line retry has failed.
    /// </summary>
    internal static class SegmentedTranslator
    {
        /// <summary>Returns the rebuilt text, or null when the engine answered with a wrong item count.</summary>
        public static async Task<string?> TranslateAsync(
            string original, IOnlineTranslator translator, ProtectedNameSet? names, CancellationToken ct)
        {
            var parts = new List<(bool IsTag, string Text)>();
            int pos = 0;
            foreach (System.Text.RegularExpressions.Match m in TagProtector.TokenPattern.Matches(original))
            {
                if (m.Index > pos) parts.Add((false, original.Substring(pos, m.Index - pos)));
                parts.Add((true, m.Value));
                pos = m.Index + m.Length;
            }
            if (pos < original.Length) parts.Add((false, original.Substring(pos)));

            // Translate only runs that contain letters; keep their edge whitespace exactly.
            var jobs = new List<(int PartIndex, string Lead, string Core, string Trail, ProtectedText Masked)>();
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].IsTag) continue;
                string t = parts[i].Text;
                if (!t.Any(char.IsLetter)) continue;
                string core = t.Trim();
                int start = t.IndexOf(core, StringComparison.Ordinal);
                string lead = t.Substring(0, start);
                string trail = t.Substring(start + core.Length);
                jobs.Add((i, lead, core, trail, TagProtector.Mask(core, names)));
            }
            if (jobs.Count == 0) return original;

            var response = await translator.TranslateBatchAsync(jobs.Select(j => j.Masked.MaskedText).ToList(), ct);
            if (response.Count != jobs.Count) return null;

            var sb = new StringBuilder(original.Length + 64);
            var byPart = new Dictionary<int, string>();
            for (int k = 0; k < jobs.Count; k++)
            {
                if (string.IsNullOrWhiteSpace(response[k])) return null;
                string restored = TagProtector.Restore(response[k], jobs[k].Masked.Tokens);
                byPart[jobs[k].PartIndex] = jobs[k].Lead + restored.Replace("\r", " ").Replace("\n", " ") + jobs[k].Trail;
            }
            for (int i = 0; i < parts.Count; i++)
                sb.Append(byPart.TryGetValue(i, out string? tr) ? tr : parts[i].Text);
            return sb.ToString();
        }
    }
}
