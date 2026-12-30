using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Fallout: New Vegas ve Fallout 3'te aynı grubun, yerin ve rütbenin her satırda aynı adla geçmesini sağlar.
    /// "terim:İngilizce|yanlış,yanlış" → doğrusu (sonunda * varsa tamlama: "Topluluğu'na"), "unvan:Major" → Binbaşı.
    /// Yalnız İngilizcesinde o sözcük geçen satır değişir; ek yeni sözcüğe uydurulur.
    /// </summary>
    public static class FalloutTermUnifier
    {
        private sealed record Rule(Regex English, Regex Turkish, string Good, bool Possessive, bool Title, bool Name = false);

        // Fallout 4 ailesinin yer ve grup adları başka bir yamadan geldiği için kendi listesi ("terim4:") vardır.
        private static readonly Lazy<List<Rule>> Rules = new(() => Load("terim:"));
        private static readonly Lazy<List<Rule>> Fallout4Rules = new(() => Load("terim4:").Concat(Load("ozgun:")).ToList());
        // Fallout 3, New Vegas listesini paylaşır; özgün kalan adlarda ("ozgun:") New Vegas'ın karşılığı uygulanmaz.
        private static readonly Lazy<List<Rule>> Fallout3Rules = new(() =>
        {
            var original = Load("ozgun:");
            return Rules.Value.Where(r => !original.Any(o => r.English.ToString() == o.English.ToString())).Concat(original).ToList();
        });

        private static List<Rule> Load(string prefix)
        {
            var list = new List<Rule>();
            foreach (var (key, good) in ModUiLabels.AllScriptTexts)
            {
                if (prefix == "terim:" && key.StartsWith("unvan:", StringComparison.Ordinal))
                {
                    string en = Regex.Escape(key[6..]);
                    list.Add(new Rule(Rx($@"(?<!\p{{L}}){en} \p{{Lu}}"), Rx($@"(?<![\p{{L}}'])(?:{Regex.Escape(good)} )?{en}(?= \p{{Lu}})"), good, false, true));
                }
                else if (key.StartsWith(prefix, StringComparison.Ordinal) && key.IndexOf('|') is > 0 and var bar)
                {
                    string bad = string.Join('|', key[(bar + 1)..].Split(',').OrderByDescending(b => b.Length).Select(Regex.Escape));
                    list.Add(new Rule(Rx($@"(?i)(?<!\p{{L}}){Regex.Escape(key[prefix.Length..bar])}s?(?!\p{{L}})"), Rx($@"(?<![\p{{L}}'\-{(prefix == "terim:" ? "" : @"\[")}])(?:{bad})('?)([a-zçğıöşü]*)(?![\p{{L}}'])"), good.TrimEnd('*'), good.EndsWith('*'), false));
                }
            }
            return list;
        }

        // Ad sözlüğü (ad_sozlugu_tr.tsv): oyun, İngilizce ad, Türkçe ad, tür, eski karşılıklar.
        private static readonly Lazy<Dictionary<GameType, (Dictionary<string, string> Exact, List<Rule> Sentence)>> Names = new(LoadNames);

        private static Dictionary<GameType, (Dictionary<string, string>, List<Rule>)> LoadNames()
        {
            var all = new Dictionary<GameType, (Dictionary<string, string> Exact, List<Rule> Sentence)>();
            using var stream = typeof(FalloutTermUnifier).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.ad_sozlugu_tr.tsv");
            if (stream is null) return all; // ad sözlüğü depoda yok: kurallar onsuz çalışır
            using var reader = new System.IO.StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                var c = line.Split('\t');
                if (c.Length < 5) continue;
                GameType game = c[0] == "Skyrim" ? GameType.SkyrimSE : Enum.Parse<GameType>(c[0]);
                if (!all.TryGetValue(game, out var names)) all[game] = names = (new(StringComparer.Ordinal), new());
                names.Exact[ScreenTextCleaner.PlainPunctuation(c[1])] = c[2];
                // Cümle içinde yalnız yer, kişi ve grup adı değişir: eşya adları sıradan sözcük olabilir.
                if (c[3] is not ("yer" or "kisi" or "grup") || c[1].Length < 4 || !char.IsUpper(c[1][0])) continue;
                var bad = c[4].Split('|').Where(b => b.Length >= 4 && char.IsUpper(b[0]) && !c[2].Contains(b, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(b => b.Length).Select(Regex.Escape).ToList();
                if (bad.Count == 0) continue;
                bool compound = c[2].Contains(' ') && "ıiuü".Contains(c[2][^1]);
                names.Sentence.Add(new Rule(Rx($@"(?<!\p{{L}}){Regex.Escape(c[1])}(?!\p{{L}})"),
                    Rx($@"(?<![\p{{L}}'\-])(?:{string.Join('|', bad)})('?)([a-zçğıöşü]*)(?![\p{{L}}'])"), c[2], compound, false, true));
            }
            foreach (var names in all.Values) names.Sentence.Sort((a, b) => b.English.ToString().Length - a.English.ToString().Length);
            return all;
        }

        private static GameType NameGame(GameType game) => game is GameType.SkyrimLE or GameType.SkyrimVR ? GameType.SkyrimSE : game;

        /// <summary>Satırın tamamı sözlükteki bir adsa kararlaştırılan Türkçesi.</summary>
        public static bool TryName(string english, GameType game, out string turkish)
        {
            turkish = string.Empty;
            return Names.Value.TryGetValue(NameGame(game), out var names) && names.Exact.TryGetValue(ScreenTextCleaner.PlainPunctuation(english), out turkish!);
        }

        private static Regex Rx(string pattern) => new(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static bool Applies(GameType? game) => game is GameType.FalloutNV or GameType.Fallout3 or GameType.Fallout4;

        public static string Fix(string english, string text, GameType game = GameType.FalloutNV)
        {
            bool four = game == GameType.Fallout4;
            // Vegas ve Fallout 3 seçeneklerinde "[Attack] ..." tuş değil, saldırı cevabıdır.
            if (!four && text.StartsWith("[Attack] ", StringComparison.Ordinal)) text = "[Saldır] " + text[9..];
            IEnumerable<Rule> rules = !Applies(game) ? Array.Empty<Rule>() : (four ? Fallout4Rules : game == GameType.Fallout3 ? Fallout3Rules : Rules).Value;
            if (Names.Value.TryGetValue(NameGame(game), out var names)) rules = rules.Concat(names.Sentence);
            foreach (var rule in rules)
            {
                if (!rule.Turkish.IsMatch(text) || !rule.English.IsMatch(english)) continue;
                text = rule.Turkish.Replace(text, m =>
                {
                    if (rule.Title || m.Groups[2].Length == 0) return rule.Good;
                    string old = m.Groups[2].Value;
                    // "Bataklık Yengeçleri", "Ölümpençelerine" tamlama adıdır; özgün ada iyelik eki taşınmaz: Mirelurk'lar, Deathclaw'lara.
                    if (m.Value.StartsWith("Bataklık Yengeç", StringComparison.Ordinal) || m.Value.StartsWith("Öl", StringComparison.Ordinal))
                        old = Regex.Replace(old, "^(l[ae]r)(?:in(?=[aeıidn])|[ıi])", "$1");
                    string? suffix = Suffix(rule, old);
                    if (suffix == null) return m.Value;
                    // Sözlük adı özel addır: ek kesmeyle gelir, sessiz yumuşamaz (Dusk'ım, Bay Crowley'e).
                    if (rule.Name) return suffix.Length == 0 || suffix[0] == '\'' ? rule.Good + suffix : rule.Good + "'" + suffix;
                    // Hortlak + ın → Hortlağın
                    bool soften = rule.Good.EndsWith('k') && suffix.Length > 0 && "ıiuüae".Contains(suffix[0]);
                    return (soften ? rule.Good[..^1] + "ğ" : rule.Good) + suffix;
                });
                // "Silahşörler mi?" → "Silahşorlar mı?": soru eki yeni sözcüğe uyar.
                if (!rule.Title)
                    text = Question(rule.Good).Replace(text, m => m.Groups[1].Value + " m" + HighVowel(Spoken(rule.Good) + m.Groups[2].Value));
            }
            return text;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> Questions = new();
        private static Regex Question(string good) => Questions.GetOrAdd(good, g => Rx($@"(?<!\p{{L}})({Regex.Escape(g)}(?:'?([a-zçğıöşü]+))?) m[ıiuü](?!\p{{L}})"));

        private static string Spoken(string good) => ModUiLabels.AllScriptTexts.TryGetValue("ek:" + good[(good.LastIndexOf(' ') + 1)..], out string? s) ? s : good;

        private static char HighVowel(string word) => word.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")).LastOrDefault(c => "aıoueiöü".Contains(c)) switch
        {
            'a' or 'ı' => 'ı', 'o' or 'u' => 'u', 'ö' or 'ü' => 'ü', _ => 'i',
        };

        private static string? Suffix(Rule rule, string old)
        {
            string tail = rule.Good.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
            // Okunuşu bilinen özel ad kesmeyle yazılır: Projektör'den → Searchlight'tan.
            if (!rule.Possessive && ModUiLabels.AllScriptTexts.TryGetValue("ek:" + rule.Good[(rule.Good.LastIndexOf(' ') + 1)..], out string? spoken))
                return (NameSuffixFixer.Harmonise(spoken, old) ?? (old.Length > 1 && old[0] == 'n' ? NameSuffixFixer.Harmonise(spoken, old[1..]) : null)) is { } s ? "'" + s : null; // Topluluğu'nda → Commonwealth'te
            if (!rule.Possessive)
            {
                // Takipçiler + lerden: çoğul eki ikinci kez gelmez.
                if (Regex.IsMatch(tail, "l[ae]r$") && Regex.IsMatch(old, "^l[ae]r")) { old = old[3..]; if (old.Length == 0) return string.Empty; }
                return NameSuffixFixer.Harmonise(tail, old);
            }
            if (Regex.IsMatch(old, "^l[ae]r")) return null;
            // Tamlama eki almış ad: Topluluğu + nu / na / nda / ndan.
            string? plain = NameSuffixFixer.Harmonise(tail, old.Length > 2 && old[0] == 'n' && old[1] is 'd' or 't' ? old[1..] : old.TrimStart('n') is { Length: > 0 } rest && old.Length <= 2 ? rest : old);
            if (plain == null) return null;
            return plain[0] == 'd' ? "n" + plain : plain[0] == 'y' && plain.Length == 2 ? "n" + plain[1..] : plain;
        }
    }
}
