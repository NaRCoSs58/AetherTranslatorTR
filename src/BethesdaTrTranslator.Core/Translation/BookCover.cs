using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Skyrim kitaplarının kapak sayfası ("A Brief History / of the Empire / Part One / by / Stronach k'Thojj III").
    /// Çeviri hizmeti kısa kapak satırlarını tek tek çevirince "ile", "tarafından", "Sert Gamboge" gibi anlamsız kapaklar
    /// çıkıyordu. Kapak, İngilizce düzeninden satır satır yeniden kurulur; başlıklar kitap_kapaklari_tr.txt'den gelir.
    /// Bilinmeyen başlıkta yalnız "by" satırı ve yazar adı düzeltilir.
    /// </summary>
    public static class BookCover
    {
        private static readonly Regex CoverRx = new(@"\A(?:\s|\[pagebreak\]|<font[^<>]*>)*<p align=['""]center['""]>.*?</p>", RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex PieceRx = new(@"<[^<>]*>|\[pagebreak\]|\r?\n|[^<\[\r\n]+|[<\[\r]", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex ByRx = new(@"^by:?$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex InlineByRx = new(@"^by\s+(?:by\s+)?(.+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex WrongByRx = new(@"^(?:ile|İle|İLE|[Tt]arafından|[Yy]azan|[Yy]azar|,\s*[Yy]azar|[Bb]y|,|[Kk]aydeden):?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex VolumeRx = new(@"^(Book|Volume|Vol\.?|Part|Chapter)\s+(\w+)(:?)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Dictionary<string, string> Ordinals = new(StringComparer.OrdinalIgnoreCase)
        {
            ["One"] = "Birinci", ["Two"] = "İkinci", ["Three"] = "Üçüncü", ["Four"] = "Dördüncü", ["Five"] = "Beşinci", ["Six"] = "Altıncı",
            ["Seven"] = "Yedinci", ["Eight"] = "Sekizinci", ["Nine"] = "Dokuzuncu", ["Ten"] = "Onuncu", ["Eleven"] = "On Birinci",
            ["Twelve"] = "On İkinci", ["Eighteen"] = "On Sekizinci"
        };

        private static readonly Lazy<(Dictionary<string, string[]> Rows, int Longest)> Titles = new(() =>
        {
            var d = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            int longest = 1;
            using Stream? s = typeof(BookCover).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.kitap_kapaklari_tr.txt");
            if (s == null) return (d, longest);
            using var r = new StreamReader(s, Encoding.UTF8);
            while (r.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split('\t');
                if (p.Length != 2) continue;
                // "Alduin/Akatosh" gibi tek satırdaki eğik çizgi: satır sayısı tutmaz, anahtar yine tam metinle bulunur.
                d[p[0].Trim()] = p[1].Trim().Split('/');
                longest = Math.Max(longest, p[0].Count(c => c == '/') + 1);
            }
            return (d, longest);
        });

        internal static IReadOnlyDictionary<string, string[]> Rows => Titles.Value.Rows;

        public static string Fix(string english, string turkish)
        {
            if (!english.Contains("center", StringComparison.OrdinalIgnoreCase)) return turkish;
            Match en = CoverRx.Match(english), tr = CoverRx.Match(turkish);
            if (!en.Success || !tr.Success || en.Length > 1200) return turkish;
            string? cover = Rebuild(en.Value) ?? FixAuthor(en.Value, tr.Value);
            return cover == null || cover == tr.Value ? turkish : cover + turkish[tr.Length..];
        }

        private static List<string> Pieces(string cover) => PieceRx.Matches(cover).Select(m => m.Value).ToList();
        private static bool IsText(string piece) => piece[0] is not ('<' or '\r' or '\n') && !piece.StartsWith("[pagebreak]", StringComparison.OrdinalIgnoreCase) && piece.Trim().Length > 0;
        private static string Put(string piece, string text) => piece.Replace(piece.Trim(), text);

        private static string? Rebuild(string cover)
        {
            var pieces = Pieces(cover);
            var at = Enumerable.Range(0, pieces.Count).Where(i => IsText(pieces[i])).ToList();
            var lines = at.Select(i => ScreenTextCleaner.PlainPunctuation(pieces[i]).Trim()).ToList();
            bool author = false, any = false;
            for (int i = 0; i < lines.Count;)
            {
                int used = 1;
                string[]? found = null;
                if (ByRx.IsMatch(lines[i])) { found = new[] { "Yazan:" }; }
                else if (InlineByRx.Match(lines[i]) is { Success: true } inline)
                    found = new[] { (i > 0 && ByRx.IsMatch(lines[i - 1]) ? "" : "Yazan: ") + (Lookup(inline.Groups[1].Value) is { Length: 1 } known ? known[0] : inline.Groups[1].Value) };
                else
                {
                    for (int n = Math.Min(Titles.Value.Longest, lines.Count - i); n >= 1 && found == null; n--)
                        if (Lookup(string.Join("/", lines.Skip(i).Take(n))) is { } hit)
                        {
                            if (n == 1 && hit.Length > 1) hit = new[] { string.Join("/", hit) };
                            if (hit.Length == n) { found = hit; used = n; }
                        }
                    if (found == null && Volume(lines[i]) is { } volume) found = new[] { volume };
                    if (found == null && author) found = new[] { lines[i] };
                    any |= !author && found != null;
                }
                if (found == null) return null;
                string whole = string.Concat(lines.Skip(i).Take(used));
                bool caps = whole.Length > 2 && whole.Any(char.IsLetter) && !whole.Any(char.IsLower);
                for (int n = 0; n < used; n++)
                {
                    string text = caps && !author ? found[n].ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) : found[n];
                    pieces[at[i + n]] = Put(pieces[at[i + n]], text);
                }
                author = ByRx.IsMatch(lines[i]) || lines[i].EndsWith(" by", StringComparison.OrdinalIgnoreCase);
                i += used;
            }
            return any ? string.Concat(pieces) : null;
        }

        private static string[]? Lookup(string key) => Titles.Value.Rows.TryGetValue(key, out var hit) ? hit : null;

        private static string? Volume(string line)
        {
            Match m = VolumeRx.Match(line);
            if (!m.Success) return null;
            string kind = char.ToUpperInvariant(m.Groups[1].Value[0]) switch { 'B' => "Kitap", 'V' => "Cilt", _ => "Bölüm" };
            string number = m.Groups[2].Value;
            if (Ordinals.TryGetValue(number, out string? word)) return $"{word} {kind}{m.Groups[3].Value}";
            return number.All(c => char.IsDigit(c) || "IVXL".Contains(c)) ? $"{kind} {number}{m.Groups[3].Value}" : null;
        }

        // Başlığı listede olmayan (mod) kitabı: yalnız "ile", "tarafından", "," satırı ve onu izleyen yazar adı.
        private static string? FixAuthor(string english, string turkish)
        {
            var en = Pieces(english).Where(IsText).Select(p => p.Trim()).ToList();
            int by = en.FindIndex(l => ByRx.IsMatch(l));
            if (by < 0 || by + 1 >= en.Count) return null;
            var pieces = Pieces(turkish);
            var at = Enumerable.Range(0, pieces.Count).Where(i => IsText(pieces[i])).ToList();
            int found = at.FindIndex(i => WrongByRx.IsMatch(pieces[i].Trim()));
            if (found < 0 || found + 1 >= at.Count) return null;
            string name = ScreenTextCleaner.PlainPunctuation(en[by + 1]);
            pieces[at[found]] = Put(pieces[at[found]], "Yazan:");
            if (at.Count - found == en.Count - by)
                pieces[at[found + 1]] = Put(pieces[at[found + 1]], Lookup(name) is { Length: 1 } known ? known[0] : name);
            return string.Concat(pieces);
        }
    }
}
