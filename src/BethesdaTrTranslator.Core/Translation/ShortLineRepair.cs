using System;
using System.Collections.Generic;
using System.Linq;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Kısa (≤3 kelime) arayüz/diyalog satırlarındaki bilinen makine çevirisi hatalarını düzeltir:
    /// mastar ("Sormak" → "Sor"), marka adı bozulması ve sözlük sabitleri. Deterministiktir, ağ kullanmaz.
    /// </summary>
    public static class ShortLineRepair
    {
        // "-mak/-mek" ile biten ama fiil olmayan sözcükler.
        private static readonly HashSet<string> NounExceptions = new(StringComparer.OrdinalIgnoreCase)
        {
            "kaymak","yemek","ekmek","kazmak","kaşmak","ırmak","parmak","bıçak","sancak","dirsek","kabak","kulak","çakmak","kaymak",
            "yatak","yastık","tırmık","tırmak","çamak","kurmak","çekmek","yakmak","tıkmak","damak","pamuk","tırnak"
        };

        private static readonly Dictionary<string, string> Brands = new(StringComparer.OrdinalIgnoreCase)
        {
            ["FALLOUT 4"] = "FALLOUT 4", ["Fallout 4"] = "Fallout 4", ["FALLOUT 3"] = "FALLOUT 3", ["Fallout 3"] = "Fallout 3",
            ["FALLOUT: NEW VEGAS"] = "FALLOUT: NEW VEGAS", ["Fallout: New Vegas"] = "Fallout: New Vegas", ["New Vegas"] = "New Vegas",
            ["Skyrim"] = "Skyrim", ["Starfield"] = "Starfield", ["Elder Scrolls"] = "Elder Scrolls", ["Fusion"] = "Fusion"
        };

        // Emir ya da mastar sanılıp yanlış çevrilen kısa sözler.
        private static readonly Dictionary<string, string> Fixed = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Done!"] = "Tamamdır!", ["Done."] = "Tamamdır.", ["Weaken"] = "Zayıflatma"
        };

        public static int WordCount(string s) => s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

        /// <summary>Düzeltme gerekiyorsa true döner ve düzeltilmiş çeviriyi verir.</summary>
        public static bool TryFix(string source, string translation, out string fixedTr)
        {
            fixedTr = translation;
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(translation)) return false;
            string src = source.Trim();
            if (WordCount(src) > 3) return false;

            // Marka/oyun adı: kaynağı birebir koru.
            if (Brands.ContainsKey(src) && !string.Equals(translation.Trim(), src, StringComparison.Ordinal))
            {
                fixedTr = src;
                return true;
            }

            if (Fixed.TryGetValue(src, out string? known))
            {
                if (translation.Trim() == known) return false;
                // Yalnız bilinen yanlış biçim düzeltilir; elle yazılmış başka karşılığa dokunulmaz.
                string low = translation.Trim().TrimEnd('!', '.').ToLowerInvariant();
                if (low is "tamamla" or "tamamlamak" or "yapmak" or "bitirmek" or "zayıfla" or "zayıflamak") { fixedTr = known; return true; }
                return false;
            }

            // Tek/iki kelimelik İngilizce emir fiili ("Ask", "Take bribe") → Türkçe mastar yerine emir kipi.
            // "-ing" ile biten kaynaklar (konu başlıkları: "Saving humanity") mastar kalır.
            if (WordCount(src) <= 2 && !src.Split(' ').Any(w => w.EndsWith("ing", StringComparison.OrdinalIgnoreCase)))
            {
                string full = translation.Trim();
                string punct = full.Length > 0 && ".!?".IndexOf(full[^1]) >= 0 ? full[^1].ToString() : string.Empty;
                string t = punct.Length > 0 ? full[..^1] : full;
                if (WordCount(t) <= 3 && (t.EndsWith("mek", StringComparison.OrdinalIgnoreCase) || t.EndsWith("mak", StringComparison.OrdinalIgnoreCase)))
                {
                    string last = t.Split(' ').Last();
                    if (!NounExceptions.Contains(last) && last.Length >= 5 && !IsLikelyNoun(src))
                    {
                        string result = t.Substring(0, t.Length - 3) + punct;
                        if (!string.Equals(result, translation, StringComparison.Ordinal)) { fixedTr = result; return true; }
                    }
                }
            }
            return false;
        }

        // İngilizce kaynağın isim olduğu bariz durumlar (-ing'siz, büyük harfli tamlama vb.) değil; kısa liste.
        private static bool IsLikelyNoun(string src)
        {
            string[] nouns = { "Bread", "Management", "Compound", "Cooking", "Drinking Buddy", "Comfort Grip", "Grip" };
            return nouns.Any(n => string.Equals(n, src, StringComparison.OrdinalIgnoreCase));
        }
    }
}
