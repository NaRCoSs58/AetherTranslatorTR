using System.Globalization;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Menü yazılarının oyundaki kutusuna sığması için son adım. Oyunun yazı tipine, boyutuna ve menü dosyalarına
    /// dokunulmaz; yalnızca İngilizcesinden belirgin biçimde uzun kalan Türkçe, aynı anlamdaki kısa söyleyişe çevrilir.
    /// Metin hiçbir zaman ortasından kesilmez.
    /// </summary>
    public static class MenuTextFitter
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private static readonly (Regex Long, string Short)[] Rules = new (string, string)[]
        {
            (@"istediğin(?:iz)?(?:den|e) emin misin(?:iz)?", "istiyor musun"),
            (@"(?<=^\W*)öğleden sonra(?=\W*$)", "ÖS"),
            (@"devre dışı bırak(?!\w)", "Kapat"),
            (@"favorilere ekle(?!\w)", "Favorile"),
            (@"yeniden adlandır(?!\w)", "Adlandır"),
            (@"yeniden yükleniyor", "Yükleniyor"),
            (@"hepsini görüntüle|tümünü görüntüle|tümünü gör(?!\w)", "Tümü"),
            (@"görüntüle(?!\w)", "Göster"),
            (@"yeniden sırala(?!\w)", "Sırala"),
            (@"yeniden şarj et(?!\w)", "Doldur"),
            (@"satın al(?!\w)", "Al"),
            (@"lütfen bekle(?:yin(?:iz)?)?(?!\w)", "Bekle"),
            (@"hassasiyeti(?!\w)", "Hassaslığı"),
            (@"otomatik(?= \w)", "Oto."),
        }.Select(r => (new Regex(@"(?<!\w)" + r.Item1, RegexOptions.Compiled | RegexOptions.CultureInvariant), r.Item2)).ToArray();

        /// <summary>İngilizcesi bu uzunluktaysa Türkçesi en çok kaç harf olmalı (kutular genelde %30-35 pay bırakır).</summary>
        public static int Budget(string english) => (int)Math.Ceiling(english.Trim().Length * 1.35) + 3;

        public static string Fit(string english, string turkish)
        {
            if (string.IsNullOrWhiteSpace(english) || string.IsNullOrWhiteSpace(turkish)) return turkish;
            int budget = Budget(english);
            string text = turkish;
            foreach (var (pattern, replacement) in Rules)
            {
                if (text.Trim().Length <= budget) break;
                // Büyük İ/I ayrımı için arama Türkçe küçük harfte yapılır (uzunluk değişmez), kesit asıl metinden alınır.
                string source = text;
                string lower = source.ToLower(Tr);
                if (lower.Length != source.Length) break;
                text = Rebuild(source, pattern.Matches(lower), replacement);
            }
            return TagProtector.IsEngineSafe(english, text) ? text : turkish;
        }

        public static int Apply(IEnumerable<TranslatableEntry> entries)
        {
            int changed = 0;
            foreach (var e in entries)
            {
                if (!GamebryoUiText.IsMenuText(e)) continue;
                if (GamebryoUiText.TryGetCurated(e, out string curated))
                {
                    // Sonraki denetim adımları elle hazırlanmış kısa karşılığı değiştirmiş olabilir.
                    if (e.TranslatedText == curated) continue;
                    e.TranslatedText = curated;
                    e.QualityValidated = true;
                    if (e.Status is TranslationEntryStatus.Error or TranslationEntryStatus.SkippedBrokenTag)
                        e.Status = TranslationEntryStatus.Verified;
                    changed++;
                    continue;
                }
                if (!e.QualityValidated || e.TranslatedText == e.OriginalText) continue;
                string fitted = Fit(e.OriginalText, e.TranslatedText);
                if (fitted == e.TranslatedText) continue;
                e.TranslatedText = fitted;
                changed++;
            }
            return changed;
        }

        private static string Rebuild(string source, MatchCollection matches, string replacement)
        {
            var sb = new System.Text.StringBuilder();
            int at = 0;
            foreach (Match m in matches)
            {
                sb.Append(source, at, m.Index - at).Append(MatchCase(source.Substring(m.Index, m.Length), replacement));
                at = m.Index + m.Length;
            }
            return sb.Append(source, at, source.Length - at).ToString();
        }

        private static string MatchCase(string source, string replacement)
        {
            if (source.Length == 0 || replacement == "ÖS") return replacement;
            if (source == source.ToUpper(Tr)) return replacement.ToUpper(Tr);
            return (char.IsLower(source[0]) ? char.ToLower(replacement[0], Tr) : char.ToUpper(replacement[0], Tr)) + replacement[1..];
        }
    }
}
