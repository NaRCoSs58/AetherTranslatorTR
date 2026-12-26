using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Games;

namespace BethesdaTrTranslator.App
{
    /// <summary>Kardan adamın konuşma balonundaki sözler. Hepsi bu program için yazılmıştır; oyunlardan alıntı yapılmaz.</summary>
    internal static partial class SnowmanTalk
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

        private static string[] Of(AppVisualMode game) => Hero ? HeroOf(game) : game switch
        {
            AppVisualMode.Skyrim => new[]
            {
                "Skyrim ha! Tam benim havam. Ejderha görürsen söyle, ateşle aram yok.",
                "Dizim olmadığı için ok da yiyemem. Muhafızlar kıskansın!",
                "Boynuzlu miğfer yakıştı, değil mi? Şimdi avazım çıktığı kadar Türkçe bağıracağım.",
                "Ana görev beklesin. Önce şu peynirleri toplayalım, üstümüzde yük kalmasın.",
                "Atla dağa dik tırmanıyorsun ya… At da şaşkın, dağ da, ben de.",
                "Mağaraya girince önce sandığa mı bakıyorsun? Draugr'lar da öyle diyor.",
                "Bir modla başlar, bir bakmışsın üç yüz mod olmuş. Oyun mu? Onu sonra oynarız."
            },
            AppVisualMode.Fallout4 => new[]
            {
                "Çorak Topraklar'a hoş geldin! Yardım isteyen bir yerleşim daha varmış, şaşırdık mı?",
                "Biraz radyasyon alırsam parlayan kardan adam olurum. Gece lambasına gerek kalmaz.",
                "Bantları topla, hurdaları atma! Tenekenin değerini sığınaktan çıkan bilir.",
                "Köpeğin burnunu dallarımdan uzak tut, çubuk sanıyor!",
                "İki yüz yıl buzda uyumuşsun. Meslektaş sayılırız!",
                "Oğlunu arayacaktın, üç saattir duvar düzeltiyorsun. Duvar da güzel oldu ama.",
                "Güç zırhına sığar mıyım? Buz çekirdeğiyle çalışan modeli çıkarsa haber ver."
            },
            AppVisualMode.FalloutNV => new[]
            {
                "New Vegas! Zarlar soğuk, ben daha soğuğum.",
                "Çölde kardan adam… Bahsi kaybedince buraya geldim.",
                "Paketi teslim ederken arkana bak. Bu çölde posta işi tehlikeli.",
                "Kasaya güvenme, şansına güven. Kartlar bende!",
                "Kısa yol diye kuzeye gitme. Oradakilerin iğnesi uzun, sabrı kısa.",
                "Şapkasız dolaşma, Mojave güneşi başına geçer. Bana geçerse zaten biterim.",
                "Dört taraf da seni istiyor. Beni kimse istemiyor, eriyorum diye."
            },
            AppVisualMode.Fallout3 => new[]
            {
                "Fallout 3! Babanı ararken bana da bir havuç bul.",
                "Sığınağın kapısı ağır, dışarısı tozlu. Gözlüğümü boşuna takmadım.",
                "Radyoyu aç, yol uzun. Başkent seni bekler.",
                "Kasabanın ortasında patlamamış bomba var, herkes sakin. Ben biraz uzakta durayım.",
                "Metroda kayboldun mu? Merak etme, orada iki yüz yıldır herkes kayıp.",
                "Su arıyorsan söyle, ben biraz eririm. Hem de radyasyonsuz!"
            },
            AppVisualMode.OblivionClassic => new[]
            {
                "Klasik Oblivion! 2006'dan beri buradayım, bir kere bile erimedim.",
                "Yüzler biraz patates gibi, kabul. Ben de kar topuyum, birbirimizi yargılamayalım.",
                "Konuşma çarkını çevir: şaka, övgü, tehdit… Üçü de aynı anda, ne güzel sohbet!",
                "Muhafız geliyor! Çaldığın kaşığı yerine koy.",
                "Herkes sana dik dik bakıyorsa korkma, burada sohbet böyle başlar.",
                "Beceri atlamak için duvara doğru zıplayıp duruyordun, gördüm. Klasik taktik!",
                "Bu oyun eskimedi, demlendi. Çay gibi. Ben çay içemiyorum ama."
            },
            AppVisualMode.OblivionRemastered => new[]
            {
                "Remastered mı seçtin? Ben de yenilendim: aynı kar, daha çok ışık!",
                "Yeni grafikler harika. Kapılardan gelen sıcaklık bile daha gerçekçi, ben kaçtım.",
                "Yüzler artık patates değil, fırında patates. Kalite artmış!",
                "Ekran kartın ısınıyor mu? Yanına oturmayayım, eririm.",
                "Çimenler yeni, gölgeler yeni, tuhaf sohbetler aynı. Doğrusu da buydu.",
                "Klasiği bilen anlar: her şey değişmiş ama o garip bakışlar yerinde duruyor."
            },
            AppVisualMode.Fallout76 => new[]
            {
                "Fallout 76! Kampını kur, ben kapıda nöbet tutarım.",
                "Dağlar güzel, yaratıklar meraklı. Yanından bir arkadaş eksik etme.",
                "Etkinlik başlamadan mermini say. Sonra bana kartopu kalıyor.",
                "Senin kaydın sunucuda, oraya bakamam. Ne yaptığını sen anlat, ben dinlerim.",
                "Deposu dolu olan elini kaldırsın! Dallarımın ikisi de havada.",
                "Kampına konuk geldi: kapıyı kırmadı, eşyana dokunmadı. Demek ki iyi insanlar varmış."
            },
            _ => Idle
        };

        // ---- Oyuncunun kaydına bakan sözler ------------------------------------------------
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly ConcurrentDictionary<AppVisualMode, (DateTime At, SaveFacts? Facts)> Saves = new();

        private static string? SaveFolder(AppVisualMode game) => game switch
        {
            AppVisualMode.Skyrim => "Skyrim Special Edition",
            AppVisualMode.Fallout4 => "Fallout4",
            AppVisualMode.FalloutNV => "FalloutNV",
            AppVisualMode.Fallout3 => "Fallout3",
            AppVisualMode.OblivionClassic => "Oblivion",
            _ => null // Fallout 76'nın kaydı sunucuda, Remastered'ın kaydı başka biçimde
        };

        /// <summary>Kaydı arka planda okur; hazır olana kadar null döner. İki dakikada bir tazelenir.</summary>
        internal static SaveFacts? Known(AppVisualMode game)
        {
            if (SaveFolder(game) is not string folder) return null;
            bool have = Saves.TryGetValue(game, out var entry);
            if (!have || DateTime.UtcNow - entry.At > TimeSpan.FromMinutes(2))
            {
                Saves[game] = (DateTime.UtcNow, entry.Facts);
                _ = Task.Run(() => { try { Saves[game] = (DateTime.UtcNow, SaveFacts.Latest(folder)); } catch { /* kayıt okunamazsa genel sözler kullanılır */ } });
            }
            return entry.Facts;
        }

        internal static List<string> About(AppVisualMode game, SaveFacts s, DateTime now)
        {
            var lines = new List<string>();
            void Add(string stat, int least, string text) { if (s[stat] >= least) lines.Add(string.Format(Tr, text, s[stat])); }

            if (s.Player.Trim().Length is > 0 and < 25) lines.Add($"Sen {s.Player.Trim()} değil misin? Kaydından tanıdım. Merak etme, yalnız baktım, dokunmadım.");
            if (s.Location.Trim() is { Length: > 0 and < 45 } place && place != "Skyrim") lines.Add($"Son kaydın şurada: {place.Replace("İngiliz Milletler Topluluğu", "Commonwealth")}. Ben senin yerinde olsam arkama bakardım.");
            lines.Add(s.Level < 10 ? $"Daha {s.Level}. seviyedesin. Acele etme, ben de bir kar tanesiyle başladım."
                : s.Level < 40 ? $"{s.Level}. seviye olmuşsun! Yaratıklar artık seni görünce iki kere düşünüyordur."
                : $"{s.Level}. seviye mi? Oyunun sonundaki düşman bana seni sordu, evde yok dedim.");
            if (s.Played is { TotalHours: >= 1 } played) lines.Add($"Kaydında {(int)played.TotalHours} saat oynadığın yazıyor. Ben o sürede üç kere eriyip dondum.");
            int days = (now.Date - s.SavedAt.Date).Days;
            if (days >= 7) lines.Add($"Son kaydından bu yana {days} gün geçmiş. Karakterin hâlâ aynı yerde, ayakta bekliyor!");
            else if (days == 0 && now >= s.SavedAt) lines.Add($"Bugün saat {s.SavedAt:HH.mm} sularında kaydetmişsin. Nereden mi biliyorum? Bilgisayarında oturuyorum ya!");
            if (now.Hour < 5) lines.Add($"Saat {now:HH.mm} olmuş. Karakterin uyuyunca canı doluyor, bir de sen denesen?");

            if (game == AppVisualMode.Skyrim)
            {
                Add("People Killed", 1, "{0:N0} kişiyi alt etmişsin. Ben kişi sayılmam, değil mi?");
                Add("Undead Killed", 5, "{0:N0} ölüyü yeniden öldürmüşsün. Mezarlık bekçisi fazla mesai istiyor.");
                Add("Bunnies Slaughtered", 1, "{0:N0} tavşan… Tavşan ne yaptı sana? Havucumu saklıyorum.");
                Add("Food Eaten", 30, "{0:N0} kez yemek yemişsin. Savaşın ortasında oyunu durdurup yiyorsun, biliyorum.");
                Add("Most Gold Carried", 100000, "Üstünde {0:N0} altın taşımışsın. Kazandın mı, konsolu mu açtın? Kimseye söylemem.");
                Add("Books Read", 50, "{0:N0} kitap açmışsın. Okudun mu, yoksa beceri veriyor mu diye mi baktın?");
                Add("Hours Slept", 1, "Oyunda toplam {0:N0} saat uyumuşsun. Dünyayı kurtaran biri için pek az!");
                Add("Murders", 1, "Kaydında {0:N0} cinayet yazıyor. Atkımın arkasına saklanıyorum.");
                Add("Items Stolen", 1, "{0:N0} eşya çalmışsın. Şapkam sayılı, ona göre.");
                Add("Locations Discovered", 20, "{0:N0} yer keşfetmişsin. Ana görev haritanın hangi ucunda kaldı?");
                Add("Dragon Souls Collected", 5, "{0:N0} ejderha ruhu toplamışsın. İçin kalabalık olmalı.");
                Add("Weapons Improved", 20, "{0:N0} silah bilemişsin. Dallarımdan uzak tut!");
                Add("Wings Plucked", 5, "{0:N0} kanat koparmışsın. Kelebekler toplantı yapıyor, konu sensin.");
            }
            else if (game == AppVisualMode.Fallout4)
            {
                Add("People Killed", 1, "{0:N0} kişiyi alt etmişsin. Ben kişi sayılmam, değil mi?");
                Add("Creatures Killed", 5, "{0:N0} yaratık indirmişsin. Hamamböcekleri seni masal diye anlatıyor.");
                Add("Junk Collected", 500, "{0:N0} hurda toplamışsın. Kıyamet koptu, temizlik sana kaldı!");
                Add("Objects Built", 50, "{0:N0} parça inşa etmişsin. Dünya yıkılmış, sen perde seçiyorsun.");
                Add("Items Scrapped", 100, "{0:N0} eşyayı söküp hurdaya ayırmışsın. Bana öyle bakma, vidam yok.");
                Add("Stimpaks Taken", 10, "{0:N0} stimpak kullanmışsın. Biraz da siper kullansak?");
                Add("Corpses Eaten", 1, "Kaydında {0:N0} tane… Yok, bunu yüksek sesle söylemeyeceğim. Afiyet olsun.");
                Add("Pants Exploded", 1, "{0:N0} pantolon patlatmışsın. İyi ki pantolonum yok.");
                Add("Fatman Deaths", 1, "Kaydın, büyük bombayla biten {0:N0} macerandan söz ediyor. Biraz daha uzaktan at!");
                Add("Locations Discovered", 20, "{0:N0} yer keşfetmişsin. Oğlun hâlâ bekliyor, hatırlatayım dedim.");
                Add("Computers Hacked", 5, "{0:N0} bilgisayar kırmışsın. Bu bilgisayarın şifresini sorma, söylemem.");
                Add("Most Caps Carried", 20000, "Cebinde {0:N0} kapak taşımışsın. Şıngırtıdan yerini herkes biliyordur.");
            }
            else if (game == AppVisualMode.OblivionClassic)
                Add(SaveFacts.WorldDeaths, 10, "Dünyanda şimdiye kadar {0:N0} can eksilmiş. Hepsi sen değilsindir herhâlde… değil mi?");
            // Kar, buz, havuç ve atkı sözleri kardan adamındır; kahraman söylemez.
            if (Hero) lines.RemoveAll(l => SnowWords.IsMatch(l));
            return lines;
        }

        private static string? FromSave(AppVisualMode game, string last)
        {
            var facts = Known(game);
            if (facts == null) return null;
            var lines = About(game, facts, DateTime.Now);
            return lines.Count == 0 ? null : Pick(lines.ToArray(), last);
        }
        // ---- Çeviri sırasında, bitince ve arada bir --------------------------------------
        internal const string Repository = "https://github.com/NaRCoSs58/AetherTranslatorTR";
        /// <summary>Çeviri sürüyor.</summary>
        internal static bool Working { get; set; }
        private static readonly string[] Thanks =
        {
            "AetherTranslator'ı tercih ettiğin için teşekkürler! Çeviri sürüyor, sen keyfine bak.",
            "Bir sorun görürsen GitHub'daki Issues sayfasından yaz. Hepsini okuyoruz.",
            "Satır satır çeviriyorum. Dallarım yoruldu ama moralim yerinde!",
            "Çeviri sürerken oyunu açmasan iyi olur. Ben de o sırada kar taneleriyle sohbet ederim.",
            "Aklına takılan bir çeviri olursa not al, GitHub'dan bildir; birlikte düzeltelim."
        };
        private static readonly string[] Finished =
        {
            "Türkçe yaman hazır! Hadi oyuna gir, bir dene. Beğenmediğin yer olursa GitHub'dan yaz.",
            "Bitti! Artık anlamadım bahanesi yok, görevler seni bekliyor. İyi oyunlar!",
            "Çeviri tamam. Oyunu aç, biriyle konuş, bir kitap oku. Tuhaf bir cümle görürsen bana haber uçur.",
            "Yama hazır, ben de hazırım. Sen oyna, ben burada kapıyı beklerim. Soğuğa alışığım!"
        };
        internal const string Star = "Beni ya da programı sevdiysen GitHub'da bir yıldız verir misin? Bu balona tıklaman yeter. Kar tanesi de olur.";
        internal static string Done(string last) => Pick(Hero ? Finished[..3] : Finished, last);

        private static string Pick(string[] lines, string last) => lines.Where(l => l != last).OrderBy(_ => Rng.Next()).FirstOrDefault() ?? lines[0];
        public static string Greeting(bool newYear, string last) => Pick(newYear && Rng.Next(3) == 0 ? NewYear : Hero ? HeroHello : Hello, last);
        public static string For(AppVisualMode game, bool newYear, string last) => Working && Rng.Next(3) > 0 ? Pick(Hero ? HeroThanks : Thanks, last) : (Rng.Next(2) == 0 ? FromSave(game, last) : null) ?? Pick(newYear && Rng.Next(5) == 0 ? NewYear : Rng.Next(4) == 0 ? (Hero ? HeroIdle : Idle) : Of(game), last);
        public static string Game(AppVisualMode game, string last) { Known(game); return Pick(Of(game), last); }
        public static string Chase(string last) => Pick(Hero ? HeroRun : Run, last);
        public static string Return(bool newYear, string last) => Pick(newYear && Rng.Next(2) == 0 ? NewYear : Hero ? HeroBack : Back, last);
    }
}