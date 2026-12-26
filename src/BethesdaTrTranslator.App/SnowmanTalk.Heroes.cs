using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.App
{
    /// <summary>Kış dışında gezen küçük kahramanların sözleri.</summary>
    internal static partial class SnowmanTalk
    {
        internal static bool Hero { get; set; }
        private static readonly Regex SnowWords = new(@"kar tane|eri[ry]|don(?:du|muş)|[Hh]avu[cç]|[Aa]tkı|[Şş]apkam|[Dd]allar|[Bb]acağım|vidam|pantolonum yok|Ben kişi sayılmam");

        private static readonly string[] HeroHello =
        {
            "Hoş geldin! Oyununu seç, kılığımı ona göre değiştireyim.",
            "Merhaba! Bugün hangi oyunu Türkçe yapalım?",
            "Kardan adam tatilde, nöbet bende. Nereye gidiyoruz?"
        };
        private static readonly string[] HeroIdle =
        {
            "Bana tıklarsan peşimdeki de uyanır, haberin olsun.",
            "Çeviri bitince haber veririm. Sen çayını al gel.",
            "Ben burada nöbetteyim. Yaratık görürsen sakin ol, o benim işim."
        };
        private static readonly string[] HeroThanks =
        {
            "Çeviri sürüyor. Sen keyfine bak, arkanı ben kollarım.",
            "Satır satır ilerliyoruz. Cephem dolu, moralim yerinde!",
            "Bir sorun görürsen GitHub'daki Issues sayfasından yaz. Hepsini okuyoruz.",
            "Çeviri sürerken oyunu açmasan iyi olur. Az kaldı, dayan!"
        };
        private static readonly string[] HeroRun = { "Kaç! Arkamda, arkamda!", "Bu planda yoktu!", "Stratejik geri çekilme bu, kaçmıyorum!" };
        private static readonly string[] HeroBack = { "Son kayıttan döndüm. Bu sefer hazırım!", "Üstümdeki toz geçer. Nerede kalmıştık?", "Yeniden buradayım. Bir daha tıklama, olur mu?" };

        private static string[] HeroOf(AppVisualMode game) => game switch
        {
            AppVisualMode.Skyrim => new[]
            {
                "Gökte bir gölge var… Bulut de, ne olur bulut de.",
                "Çelik kılıcım bilendi. Ejderha da bilenmiş, orası ayrı.",
                "Taç güzel ama rüzgârda uçuyor. Ejderha rüzgârında daha çok uçuyor.",
                "Önce şu mağara, sonra ana görev. Söz. Belki."
            },
            AppVisualMode.Fallout4 => new[]
            {
                "Commonwealth'te dört taraf var, hepsi bana iş veriyor.",
                "Pençe sesini duydun mu? Ben duydum. Koşalım mı?",
                "Bir yerleşim daha yardım istiyormuş. Haritayı saklıyorum.",
                "Lazerim dolu, bandım bol. Hazırım!"
            },
            AppVisualMode.FalloutNV => new[]
            {
                "Mojave'de devriye gezmek insana kışı özletiyor, kardan adamı da.",
                "Kum, güneş, akrep. Tatil köyü gibi, değil mi?",
                "Barajı ben beklerim, sen kasadan uzak dur.",
                "Akrep iğnesini kaldırdıysa selam vermiyordur."
            },
            AppVisualMode.Fallout3 => new[]
            {
                "Sığınak rahattı ama gökyüzü yoktu. Gökyüzü de biraz yeşil çıktı.",
                "Başkentte yol sorma, herkes metroyu tarif ediyor.",
                "Şu iri yeşil arkadaş selam mı veriyor, sopa mı sallıyor?"
            },
            AppVisualMode.Fallout76 => new[]
            {
                "Ormanda iki kırmızı ışık gördüm. Trafik lambası değilmiş.",
                "Kampı kurdum, şapkamı taktım. Appalachia bizden sorulur!",
                "Güvenin peşindeyim. Yok, düzeltiyorum: güve benim peşimde.",
                "Dağ havası güzel, radyasyonu hafif. Etkinliğe yetişelim!"
            },
            AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => new[]
            {
                "Kapı açılmış yine. Kim açık bıraktıysa kapatsın, içerisi sıcak!",
                "Boynuzlu komşular geldi. Kılıcımı alıp hoş geldin diyeyim.",
                "Pelerinim yanmaz kumaştan. En azından satıcı öyle söyledi.",
                "Bir kapı kapanır, iki kapı açılır. Bu diyarda kelimenin tam anlamıyla."
            },
            _ => HeroIdle
        };
    }
}