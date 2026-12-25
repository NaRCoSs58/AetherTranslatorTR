using System;
using System.Linq;

namespace BethesdaTrTranslator.App
{
    /// <summary>Kardan adamın konuşma balonundaki sözler. Hepsi bu program için yazılmıştır; oyunlardan alıntı yapılmaz.</summary>
    internal static class SnowmanTalk
    {
        private static readonly Random Rng = new();

        private static readonly string[] Hello =
        {
            "Merhaba! AetherTranslator'a hoş geldin. Bugün hangi oyunu Türkçe yapalım?",
            "Hoş geldin! Bir oyunun üstüne gel, şapkamı ona göre değiştireyim.",
            "Selam! Oyunu sen seç, çeviriyi bana bırak. Ben zaten hep soğukkanlıyım."
        };
        private static readonly string[] Idle =
        {
            "Bana bir kez tıklarsan kaçarım. İkinciyi hiç denemeseydin keşke…",
            "Sıcak çikolata mı? Teşekkürler, ben buzlu alayım.",
            "Kaloriferi biraz kıssak mı? Benim için sağlık meselesi.",
            "Çeviri bitince haber veririm. Sen çayını al gel."
        };
        private static readonly string[] Run = { "Yakala bakalım!", "Kartopundan hızlıyım!", "Bacağım yok ama koşuyorum!" };
        private static readonly string[] Back = { "Tamam, tamam… Yakaladın! Yine buradayım.", "Kar tanesi kar tanesi toplandım. Selam!", "Bir daha dağıtma, atkım yeni!" };
        private static readonly string[] NewYear = { "Yeni yılın kutlu olsun! Oyunların bol, hataların az olsun.", "Mutlu yıllar! Havai fişek benden." };

        private static string[] Of(AppVisualMode game) => game switch
        {
            AppVisualMode.Skyrim => new[]
            {
                "Skyrim ha! Tam benim havam. Ejderha görürsen söyle, ateşle aram yok.",
                "Dizim olmadığı için ok da yiyemem. Muhafızlar kıskansın!",
                "Boynuzlu miğfer yakıştı, değil mi? Şimdi avazım çıktığı kadar Türkçe bağıracağım.",
                "Ana görev beklesin. Önce şu peynirleri toplayalım, üstümüzde yük kalmasın."
            },
            AppVisualMode.Fallout4 => new[]
            {
                "Çorak Topraklar'a hoş geldin! Yardım isteyen bir yerleşim daha varmış, şaşırdık mı?",
                "Biraz radyasyon alırsam parlayan kardan adam olurum. Gece lambasına gerek kalmaz.",
                "Bantları topla, hurdaları atma! Tenekenin değerini sığınaktan çıkan bilir.",
                "Köpeğin burnunu dallarımdan uzak tut, çubuk sanıyor!"
            },
            AppVisualMode.FalloutNV => new[]
            {
                "New Vegas! Zarlar soğuk, ben daha soğuğum.",
                "Çölde kardan adam… Bahsi kaybedince buraya geldim.",
                "Paketi teslim ederken arkana bak. Bu çölde posta işi tehlikeli.",
                "Kasaya güvenme, şansına güven. Kartlar bende!"
            },
            AppVisualMode.Fallout3 => new[]
            {
                "Fallout 3! Babanı ararken bana da bir havuç bul.",
                "Sığınağın kapısı ağır, dışarısı tozlu. Gözlüğümü boşuna takmadım.",
                "Radyoyu aç, yol uzun. Başkent seni bekler."
            },
            AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => new[]
            {
                "Oblivion! O kapılardan sıcak geliyor, ben dışarıda bekleyeyim.",
                "Muhafız geliyor! Çaldığın kaşığı yerine koy.",
                "Herkes sana dik dik bakıyorsa korkma, burada sohbet böyle başlar."
            },
            AppVisualMode.Fallout76 => new[]
            {
                "Fallout 76! Kampını kur, ben kapıda nöbet tutarım.",
                "Dağlar güzel, yaratıklar meraklı. Yanından bir arkadaş eksik etme.",
                "Etkinlik başlamadan mermini say. Sonra bana kartopu kalıyor."
            },
            _ => Idle
        };

        private static string Pick(string[] lines, string last) => lines.Where(l => l != last).OrderBy(_ => Rng.Next()).FirstOrDefault() ?? lines[0];
        public static string Greeting(bool newYear, string last) => Pick(newYear && Rng.Next(3) == 0 ? NewYear : Hello, last);
        public static string For(AppVisualMode game, bool newYear, string last) => Pick(newYear && Rng.Next(5) == 0 ? NewYear : Rng.Next(4) == 0 ? Idle : Of(game), last);
        public static string Game(AppVisualMode game, string last) => Pick(Of(game), last);
        public static string Chase(string last) => Pick(Run, last);
        public static string Return(bool newYear, string last) => Pick(newYear && Rng.Next(2) == 0 ? NewYear : Back, last);
    }
}