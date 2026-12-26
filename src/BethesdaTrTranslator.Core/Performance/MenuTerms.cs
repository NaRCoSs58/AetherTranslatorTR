using System.Globalization;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Menüde aynı kavram hep aynı sözcükle geçer: oyundaki eşya "öğe" ya da "ürün" değil "eşya"dır.</summary>
    internal static class MenuTerms
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private static readonly Dictionary<string, string> Words = new()
        {
            ["öğe"] = "eşya", ["öğeyi"] = "eşyayı", ["öğeye"] = "eşyaya", ["öğenin"] = "eşyanın", ["öğesi"] = "eşyası",
            ["öğeler"] = "eşyalar", ["öğeleri"] = "eşyaları", ["öğelerin"] = "eşyaların", ["öğelerle"] = "eşyalarla",
            ["öğelerini"] = "eşyalarını", ["öğelerinin"] = "eşyalarının", ["öğelerim"] = "eşyalarım",
            ["ürün"] = "eşya", ["ürünü"] = "eşyayı", ["ürünün"] = "eşyanın", ["ürünler"] = "eşyalar", ["ürünleri"] = "eşyaları",
            ["gulyabani"] = "hortlak", ["gulyabaniye"] = "hortlağa", ["gulyabaniler"] = "hortlaklar", ["gulyabanilere"] = "hortlaklara",
            ["ghoul"] = "hortlak", ["ghoullar"] = "hortlaklar", ["ghoullara"] = "hortlaklara",
            ["sıralamanız"] = "rütbeniz", ["sıralamanızı"] = "rütbenizi", ["sıralamasına"] = "rütbesine",
            ["ayrıcalık"] = "avantaj", ["ayrıcalıklar"] = "avantajlar", ["ayrıcalıkları"] = "avantajları", ["ayrıcalıklarınız"] = "avantajlarınız",
            ["mücadele"] = "meydan okuma", ["mücadeleyi"] = "meydan okumayı", ["mücadelesi"] = "meydan okuması", ["mücadelede"] = "meydan okumada",
            ["mücadeleler"] = "meydan okumalar", ["mücadeleleri"] = "meydan okumaları",
            ["keşif gezisi"] = "sefer", ["keşif gezisine"] = "sefere", ["keşif gezisini"] = "seferi", ["keşif gezisinde"] = "seferde",
            ["keşif gezisindeyken"] = "seferdeyken", ["keşif gezisindesiniz"] = "seferdesiniz", ["keşif gezilerini"] = "seferleri",
        };

        private static readonly Regex Word = new(@"\p{L}+(?:['’]\p{Ll}+)?", RegexOptions.Compiled);
        private static readonly Regex Trip = new(@"[Kk]eşif [Gg]ezi\p{L}+|KEŞİF GEZİ\p{L}+", RegexOptions.Compiled);

        private static readonly Regex Camp = new(@"(?<=C\.A\.M\.P\.')\p{Ll}+", RegexOptions.Compiled);
        private static readonly Regex Gap = new(@"(?<=[%¢\[(]) (?=\{\d+\})|(?<=\{\d+\}) (?=[\])])", RegexOptions.Compiled);

        /// <summary>Terimleri birleştirir, "C.A.M.P.'iniz" ekini "kamp" okunuşuna uydurur, {1} çevresine giren boşluğu siler.</summary>
        public static string Unify(string text) => Camp.Replace(Same(Gap.Replace(text, "")), m => m.Value.Replace('i', 'ı').Replace('e', 'a').Replace('ü', 'u'));

        private static string Same(string text) => Word.Replace(Trip.Replace(text, Swap), Swap)
            .Replace("C.A.M.P.s", "C.A.M.P.").Replace("K.A.M.P.", "C.A.M.P.").Replace("S.C.O.R.E.", "S.K.O.R."); // oyunun geri kalan metinleri de böyle yazar

        private static string Swap(Match m)
        {
            string key = m.Value.ToLower(Tr).Replace("'", "").Replace("’", "");
            if (!Words.TryGetValue(key, out var word)) return m.Value;
            if (!m.Value.Any(char.IsLower)) return word.ToUpper(Tr);
            return char.IsUpper(m.Value[0]) ? char.ToUpper(word[0], Tr) + word[1..] : word;
        }
    }
}
