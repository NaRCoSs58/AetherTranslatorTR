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
        public const int MaxPieceChars = 300;
        private const int MaxItemsPerRequest = 40;
        private const int MaxCharsPerRequest = 3500;

        private static readonly Regex SentenceBoundary = new(@"(?<=[.!?…][""')\]]?)\s+", RegexOptions.Compiled);

        private static readonly Regex EnglishWord = new(@"\b(the|and|of|that|was|were|which|with|have|has|been|this|those|their|from|are|is|but|who|his|her|they|not)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        private static int CountEnglishWords(string s) => EnglishWord.Matches(s).Count;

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

            // Aynı parça (silah listelerinde "- .44 Magnum Revolver" gibi) yalnız bir kez sorulur.
            // Toplu istek bozulursa ikiye bölünür: tek tek denemek uzun listelerde dakikalar sürüyordu.
            var done = new Dictionary<string, string>(StringComparer.Ordinal);
            async Task TranslateGroupAsync(List<string> texts)
            {
                ct.ThrowIfCancellationRequested();
                for (int attempt = 0; attempt < (texts.Count == 1 ? 2 : 1); attempt++)
                {
                    IList<string> response;
                    try { response = await translator.TranslateBatchAsync(texts, ct); }
                    catch (OperationCanceledException) { throw; }
                    catch { response = new List<string>(); }
                    if (response.Count != texts.Count || response.Any(string.IsNullOrWhiteSpace)) continue;
                    for (int r = 0; r < texts.Count; r++) done[texts[r]] = response[r];
                    return;
                }
                if (texts.Count == 1) return; // yalnızca bu parça İngilizce kalır (tüm kitap değil)
                int half = texts.Count / 2;
                await TranslateGroupAsync(texts.GetRange(0, half));
                await TranslateGroupAsync(texts.GetRange(half, texts.Count - half));
            }

            foreach (var job in jobs)
                if (TryKnownLine(job.Masked, out string known)) done[job.Masked.MaskedText] = known;

            // Sequential request chunks: the pipeline already runs several books in parallel.
            var unique = jobs.Select(j => j.Masked.MaskedText).Where(x => !done.ContainsKey(x)).Distinct(StringComparer.Ordinal).ToList();
            int k = 0;
            while (k < unique.Count)
            {
                int take = 0, chars = 0;
                while (k + take < unique.Count && take < MaxItemsPerRequest &&
                       (take == 0 || chars + unique[k + take].Length <= MaxCharsPerRequest))
                {
                    chars += unique[k + take].Length;
                    take++;
                }
                var group = unique.GetRange(k, take);
                await TranslateGroupAsync(group);
                if (!group.Any(done.ContainsKey)) return null;
                k += take;
            }
            var translated = jobs.Select(j => done.TryGetValue(j.Masked.MaskedText, out string? got) ? got : j.Masked.MaskedText).ToArray();

            // Motor bazı parçaları aynen geri veriyor (İngilizce kalıyor): o parçayı cümle cümle yeniden dene.
            for (int j = 0; j < jobs.Count; j++)
            {
                string srcPiece = jobs[j].Masked.MaskedText;
                if (srcPiece.Length < 80) continue;
                if (CountEnglishWords(translated[j]) < 3) continue;
                var sentences = SentenceBoundary.Split(srcPiece).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                if (sentences.Count < 1) continue;
                var outSent = new List<string>();
                foreach (string s in sentences)
                {
                    string got = s;
                    if (s.Any(char.IsLetter))
                    {
                        for (int attempt = 0; attempt < 3; attempt++)
                        {
                            try
                            {
                                var one = await translator.TranslateBatchAsync(new[] { s }, ct);
                                if (one.Count == 1 && !string.IsNullOrWhiteSpace(one[0]))
                                {
                                    got = one[0];
                                    if (CountEnglishWords(got) < 2 || s.Length < 40) break;
                                }
                            }
                            catch (OperationCanceledException) { throw; }
                            catch { }
                        }
                    }
                    if (s.Length >= 60 && CountEnglishWords(got) >= 2)
                    {
                        // Cümle hâlâ İngilizce: tire/virgül/noktalı virgül yan cümlelerine bölüp tek tek çevir.
                        var clauses = Regex.Split(s, @"(?<=,|;)\s+|\s+-\s+").Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
                        if (clauses.Count >= 2)
                        {
                            var outC = new List<string>();
                            foreach (string c in clauses)
                            {
                                string cg = c;
                                if (c.Any(char.IsLetter))
                                {
                                    try
                                    {
                                        var one = await translator.TranslateBatchAsync(new[] { c }, ct);
                                        if (one.Count == 1 && !string.IsNullOrWhiteSpace(one[0])) cg = one[0];
                                    }
                                    catch (OperationCanceledException) { throw; }
                                    catch { }
                                }
                                outC.Add(cg);
                            }
                            string joined = string.Join(" ", outC);
                            if (CountEnglishWords(joined) < CountEnglishWords(got)) got = joined;
                        }
                    }
                    outSent.Add(got);
                }
                translated[j] = string.Join(" ", outSent);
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

        private static readonly Regex ListLine = new(@"^([-+*]\s*)?(.+?)(?:(\s+-\s+)(.+))?$", RegexOptions.Compiled);

        /// <summary>Not listelerindeki "+ Uzun Namlu - Hasarı artırır" satırı, eşyanın kendi elle yazılmış adıyla aynı olsun.</summary>
        private static bool TryKnownLine(ProtectedText masked, out string turkish)
        {
            turkish = string.Empty;
            string line = masked.MaskedText.Trim();
            if (masked.Tokens.Count > 0 || line.Length > 200) return false;
            if (ModUiLabels.TryGetName(line, out turkish)) return true;
            Match m = ListLine.Match(line);
            if (!m.Success || !ModUiLabels.TryGetName(m.Groups[2].Value.Trim(), out string name)) return false;
            string detail = string.Empty;
            if (m.Groups[4].Success && !ModUiLabels.TryGetName(m.Groups[4].Value.Trim(), out detail)) return false;
            turkish = m.Groups[1].Value + name + m.Groups[3].Value + detail;
            return true;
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

