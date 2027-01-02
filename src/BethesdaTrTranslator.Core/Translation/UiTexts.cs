using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation;

/// <summary>
/// Programın kendi yazıları: dictionaries/arayuz.tsv (ilk sütun Türkçe asıl, diğer her sütun bir dil).
/// Yeni dil için yalnız dosyaya sütun eklenir. Bir dilde olmayan yazı İngilizce, o da yoksa Türkçe görünür.
/// </summary>
public sealed class UiTexts
{
    public const string Auto = "auto", Turkish = "tr";
    /// <summary>Yazıların en az bu kadarı hazır olmayan dil listede "hazırlanıyor" diye görünür ve kendiliğinden seçilmez.</summary>
    public const double ReadyShare = 0.95;

    private readonly Dictionary<string, string[]> _rows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _upper = new(StringComparer.Ordinal);
    private readonly List<(Regex Pattern, string Key, int Fixed)> _patterns = new();
    private readonly Dictionary<(string, string), string?> _cache = new();
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Regex Hole = new(@"\{\d+\}", RegexOptions.Compiled);

    public IReadOnlyList<string> Languages { get; }
    private static readonly Lazy<UiTexts> Shared = new(() =>
    {
        using Stream s = typeof(UiTexts).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.arayuz.tsv")!;
        using var reader = new StreamReader(s, Encoding.UTF8);
        return new UiTexts(reader.ReadToEnd());
    });
    public static UiTexts Default => Shared.Value;

    public UiTexts(string tsv)
    {
        string[] lines = tsv.Split('\n');
        Languages = lines[0].Trim().Split('\t');
        var all = lines.Skip(1).Select(l => l.TrimEnd('\r').Split('\t').Select(Unescape).ToArray()).Where(c => c[0].Length > 0).ToList();
        // ", sürücü {0}" gibi ekler cümle içinden ayrılınca noktalamasız aranır.
        var known = all.Select(c => c[0]).ToHashSet(StringComparer.Ordinal);
        all.AddRange(all.Where(c => Regex.IsMatch(c[0], @"^[,.;:] ") && known.Add(c[0][2..])).Select(c => c.Select(v => Regex.Replace(v, @"^[,.;:] ", "")).ToArray()).ToList());
        foreach (string[] row in all)
        {
            string[] cells = row;
            Array.Resize(ref cells, Languages.Count);
            _rows[cells[0]] = cells;
            _upper.TryAdd(cells[0].ToUpper(Tr), cells[0]);
            if (!Hole.IsMatch(cells[0])) continue;
            int letters = Hole.Replace(cells[0], "").Count(char.IsLetter);
            if (letters < 3) continue;
            string pattern = string.Concat(Regex.Split(cells[0], @"(\{\d+\})").Select(p => Hole.IsMatch(p) ? "(.*?)" : Regex.Escape(p)));
            _patterns.Add((new Regex("^" + pattern + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), cells[0], letters));
        }
        _patterns.Sort((a, b) => b.Fixed.CompareTo(a.Fixed));
    }

    public double Share(string language)
    {
        int i = Index(language);
        return i == 0 ? 1 : i < 0 || _rows.Count == 0 ? 0 : _rows.Values.Count(r => !string.IsNullOrEmpty(r[i])) / (double)_rows.Count;
    }

    /// <summary>Kaydedilen seçim ve Windows görüntü dilinden gösterilecek dil. Elle seçim üstündür; desteklenmeyen dilde İngilizce.</summary>
    public string Resolve(string? preference, CultureInfo windows)
    {
        string wanted = (preference ?? Auto).Split('-')[0].ToLowerInvariant();
        if (wanted != Auto && Index(wanted) >= 0) return wanted;
        wanted = windows.TwoLetterISOLanguageName;
        return Index(wanted) >= 0 && Share(wanted) >= ReadyShare ? wanted : "en";
    }

    /// <summary>Türkçe program yazısının karşılığı; tanınmayan yazıda null.</summary>
    public string? Find(string text, string language)
    {
        if (language == Turkish || Index(language) < 0 || string.IsNullOrWhiteSpace(text) || !text.Any(char.IsLetter)) return null;
        if (_cache.TryGetValue((language, text), out string? known)) return known;
        if (_cache.Count > 20000) _cache.Clear();
        return _cache[(language, text)] = Look(text, language, 0);
    }

    private string? Look(string text, string language, int depth)
    {
        string core = text.Trim();
        if (core.Length == 0) return null;
        string? found = Cell(core, language);
        if (found == null && core.Length > 1 && core == core.ToUpper(Tr) && _upper.TryGetValue(core, out string? key))
            found = Cell(key, language)?.ToUpper(CultureInfo.GetCultureInfo(language));
        if (found == null && core.Length > 1 && (core[^1] is ':' or ';' or '.') && Cell(core[..^1], language) is { } label) found = label + core[^1];
        if (found == null && Regex.Match(core, @"^(\d[\d.,]*) (\D.*)$", RegexOptions.Singleline) is { Success: true } counted && Cell(counted.Groups[2].Value, language) is { } unit)
            found = counted.Groups[1].Value + " " + unit;
        if (found == null && depth < 6 && core.Length < 2000)
        {
            foreach (var (pattern, row, _) in _patterns)
            {
                Match m = pattern.Match(core);
                if (!m.Success || m.Groups.Cast<Group>().Skip(1).Any(g => g.Value.Contains("   ") || g.Value.Contains('\n')) || Cell(row, language) is not { } shape) continue;
                var order = Hole.Matches(row).Select(h => h.Value).ToList();
                found = Hole.Replace(shape, h =>
                {
                    int i = order.IndexOf(h.Value);
                    string value = i < 0 ? h.Value : m.Groups[i + 1].Value;
                    return Look(value, language, depth + 1) ?? value;
                });
                break;
            }
            found ??= Parts(core, language, depth);
        }
        return found == null ? null : text.Replace(core, found);
    }

    // Kodda birleştirilen yazılar: satırlar, sonra "•", "·", ": " ve cümle sınırları ayrı ayrı aranır.
    private string? Parts(string text, string language, int depth)
    {
        foreach (string cut in new[] { @"(\n+)", @"(\s{2,})", @"(\s+[•·|—]\s+)", @"(?<=[.!?…])(\s+)", @"(?<=[:;])(\s+)", @"(,\s+)" })
        {
            string[] parts = Regex.Split(text, cut);
            if (parts.Length < 3) continue;
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Any(char.IsLetter) && Look(parts[i], language, depth + 1) is { } t) { parts[i] = t; any = true; }
            if (any) return string.Concat(parts);
        }
        return null;
    }

    private string? Cell(string key, string language)
    {
        if (!_rows.TryGetValue(key, out string[]? row)) return null;
        string? own = row[Index(language)];
        if (!string.IsNullOrEmpty(own)) return own;
        int en = Index("en");
        return en > 0 && !string.IsNullOrEmpty(row[en]) ? row[en] : null;
    }

    private int Index(string language)
    {
        for (int i = 0; i < Languages.Count; i++) if (Languages[i] == language) return i;
        return -1;
    }

    private static string Unescape(string s) => s.Contains('\\') ? Regex.Replace(s, @"\\(n|\\)", m => m.Value == "\\n" ? "\n" : "\\") : s;
}