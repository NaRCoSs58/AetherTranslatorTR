using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Fallout 3 / New Vegas Credits.txt (yasal uyarı + jenerik): satır başındaki/sonundaki &lt;C:..&gt;, &lt;Y:..&gt;, &lt;F:..&gt;
    /// komutlarına dokunmadan yalnızca görünen metni çevirir. İnsan adları ve şirket adları çevrilmez;
    /// yalnızca unvan/başlık ve yasal metin çevrilir. Dosya Windows-1254 (Türkçe harfli) yazılır.
    /// </summary>
    public static class CreditsFileTranslator
    {
        private static readonly Regex LineRx = new(@"^(?<pre>(?:<[^>]*>)*)(?<text>[^<]*?)(?<post>(?:<[^>]*>)*)\s*$", RegexOptions.Compiled);

        private static readonly Regex RoleWord = new(
            @"\b(director|producer|producers|designer|designers|artist|artists|programmer|programmers|programming|manager|managers|lead|senior|assistant|engineer|engineers|tester|testers|testing|quality|assurance|design|art|sound|music|voice|cast|special|thanks|production|marketing|localization|support|writer|writing|animator|animation|animators|editor|editors|coordinator|coordinators|analyst|analysts|administrator|administration|technology|technical|services|operations|public|relations|business|development|community|legal|finance|human|resources|additional|published|developed|by|and|the|of|for|in|with|all|rights|reserved|copyright|trademarks|registered|software|uses|portions|license|licensors|video|facial|dialogue|dialog|effects|environment|character|concept|level|systems|interface|graphics|audio|executive|vice|president|chief|officer|creative|general|associate|internal|external|outsource|recording|casting|original|composed|orchestra|performed|studio|studios|mocap|motion|capture|localized|version|translation|translators|linguists|testers)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static bool ShouldTranslate(string text)
        {
            string t = text.Trim();
            if (t.Length < 3 || t.StartsWith("*", StringComparison.Ordinal)) return false;
            if (t.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0) return false; // zaten Türkçe
            if (!t.Any(char.IsLetter)) return false;
            // Kişisel teşekkür notları ("... - DA") imza baş harfleriyle biter; ad/baş harf bozulmasın diye çevrilmez.
            if (Regex.IsMatch(t, @"[-–]\s?[A-Z]{2,3}[,.]?$")) return false;
            if (t.Contains("http", StringComparison.OrdinalIgnoreCase) || t.Contains(".com", StringComparison.OrdinalIgnoreCase) && t.Length < 25) return false;
            return RoleWord.IsMatch(t);
        }

        /// <returns>Çevrilen satır sayısı. Dosya yazılmaz; yeni içerik <paramref name="translatedLines"/> olarak döner.</returns>
        public static async Task<(int Changed, string[] Lines)> TranslateAsync(
            string sourcePath, Func<IReadOnlyList<string>, Task<IReadOnlyList<string>>> translateBatch, CancellationToken ct = default)
        {
            Encoding enc1254 = CodePagesFallback();
            string[] lines = File.ReadAllLines(sourcePath, enc1254);
            var idx = new List<int>();
            var texts = new List<string>();
            var parts = new Dictionary<int, (string pre, string text, string post)>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("*", StringComparison.Ordinal)) continue;
                var m = LineRx.Match(lines[i]);
                if (!m.Success) continue;
                string text = m.Groups["text"].Value;
                if (!ShouldTranslate(text)) continue;
                idx.Add(i); texts.Add(text.Trim());
                parts[i] = (m.Groups["pre"].Value, text, m.Groups["post"].Value);
            }
            int changed = 0;
            if (texts.Count > 0)
            {
                // Aynı metinleri bir kez çevir.
                var unique = texts.Distinct(StringComparer.Ordinal).ToList();
                var tr = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int o = 0; o < unique.Count; o += 40)
                {
                    ct.ThrowIfCancellationRequested();
                    var batch = unique.Skip(o).Take(40).ToList();
                    var res = await translateBatch(batch);
                    for (int k = 0; k < batch.Count && k < res.Count; k++)
                        if (!string.IsNullOrWhiteSpace(res[k])) tr[batch[k]] = res[k].Trim();
                }
                for (int n = 0; n < idx.Count; n++)
                {
                    int i = idx[n];
                    if (!tr.TryGetValue(texts[n], out string? t) || t == texts[n]) continue;
                    var p = parts[i];
                    lines[i] = p.pre + t + p.post;
                    changed++;
                }
            }
            return (changed, lines);
        }

        public static void Save(string path, string[] lines) =>
            File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", CodePagesFallback());

        private static Encoding CodePagesFallback()
        {
            try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); return Encoding.GetEncoding(1254); }
            catch { return Encoding.GetEncoding(28599); }
        }
    }
}
