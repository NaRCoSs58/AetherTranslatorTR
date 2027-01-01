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
            "Merhaba! Arvelion Translator'a hoş geldin. Bugün hangi oyunu Türkçe yapalım?",
            "Hoş geldin! Bir oyunun üstüne gel, şapkamı ona göre değiştireyim.",
            "Selam! Oyunu sen seç, çeviriyi bana bırak. Ben zaten hep soğukkanlıyım."
        };
        private static readonly string[] Idle =
        {
            "Bir oyuncu yaklaşıyor… Yok, sadece fareymiş. Devam et, izliyorum.",
            "Aklından bir oyun tuttun. Hangisi olduğunu biliyorum ama söylersem tadı kaçar.",
            "Sıcak çikolata mı? Teşekkürler, ben buzlu alayım.",
            "Kaloriferi biraz kıssak mı? Benim için sağlık meselesi.",
            "Bugün bir görev bitirecektin. Üç yan göreve sapacaksın, şimdiden görüyorum.",
            "Kar taneleri birbirine benzemez derler. Oyuncular da öyle, ama seni ayırt ederim."
        };
        private static readonly string[] Run = { "Yakala bakalım!", "Kartopundan hızlıyım!", "Bacağım yok ama koşuyorum!", "Tıklayacağını biliyordum!" };
        private static readonly string[] Caught = { "Tamam, yakaladın! Bunu bir tek ben tahmin edememiştim.", "Pes! Elin hızlıymış, not ettim.", "Yakalandım. Atkıma dikkat et, yenidir." };
        private static readonly string[] NewYear = { "Yeni yılın kutlu olsun! Oyunların bol, hataların az olsun.", "Mutlu yıllar! Yeni yılda da ana görevi erteleyeceksin, görüyorum." };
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
                "Çorak topraklar kalabalık ama seni kalabalıkta da tanırım.",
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

        // ---- Cin gibi tahmin: sorar, oyuncu Evet ya da Hayır der. Nereden bildiğini asla söylemez. ----
        internal sealed record Guess(string Ask, string Yes, string No);

        private static readonly string[] Opening =
        {
            "Şşş… Kıpırdama. Seni görüyorum.",
            "Dur bir dakika. Sen sıradan bir oyuncu değilsin…",
            "Gözlerimin içine bak. Kömür ama iş görür. Tahmin ediyorum…",
            "Karlar fısıldıyor… Senden söz ediyorlar.",
            "Aklından karakterini geçir. Geçirdin mi? Tamam, buldum."
        };
        private static readonly string[] More = { "Daha bitmedi. Bir şey daha görüyorum…", "Isındım. Yani soğudum. Devam ediyorum…", "Bekle, sis dağılıyor…" };
        private static readonly string[] Closing =
        {
            "Dahasını da biliyorum ama hepsini söylersem büyüsü kaçar.",
            "Bugünlük bu kadar. Sırlarını saklarım, erimediğim sürece.",
            "Nasıl bildiğimi sorma. Kar tanesi sır vermez."
        };
        private static readonly string[] Silent = { "Sustun. Demek ki doğru bildim.", "Cevap yok mu? Yüzünden okudum zaten." };
        private static readonly HashSet<string> Asked = new();

        internal static string Open(string last) => Pick(Opening, last);
        internal static string Go(string last) => Pick(More, last);
        internal static string Close(string last) => Pick(Closing, last);
        internal static string Quiet(string last) => Pick(Silent, last);

        /// <summary>Sıradaki tahmin: önce oyuncunun adı, sonra henüz sorulmamış olanlardan biri. Kalmadıysa null.</summary>
        internal static Guess? Next(AppVisualMode game)
        {
            var facts = Known(game);
            var own = facts == null ? new List<Guess>() : About(game, facts, DateTime.Now);
            var fresh = own.Where(g => !Asked.Contains(g.Ask)).ToList();
            var first = fresh.Count > 0 && fresh[0] == own[0] ? fresh[0] : null;
            if (fresh.Count == 0) fresh = Hunches(game).Where(g => !Asked.Contains(g.Ask)).ToList();
            var pick = first ?? fresh.OrderBy(_ => Rng.Next()).FirstOrDefault();
            if (pick != null) Asked.Add(pick.Ask);
            return Hero && pick != null ? Dry(pick) : pick;
        }

        internal static List<Guess> About(AppVisualMode game, SaveFacts s, DateTime now)
        {
            var list = new List<Guess>();
            void Add(string stat, int least, string ask, string yes, string no) { if (s[stat] >= least) list.Add(new(string.Format(Tr, ask, s[stat]), yes, no)); }

            string name = s.Player.Trim();
            if (name.Length is > 1 and < 25)
                list.Add(new($"Bir isim geliyor… İlk harfi {char.ToUpper(name[0], Tr)}… Yoksa sen {name}{Ending(name)}",
                    $"Biliyordum! {name}, namın senden önce geldi.", $"Değil misin? Tuhaf… Kar taneleri {name} diye yemin ediyor."));
            if (s.Location.Trim() is { Length: > 0 and < 40 } place && place != "Skyrim")
                list.Add(new($"Gözümün önüne bir yer geliyor: {place.Replace("İngiliz Milletler Topluluğu", "Commonwealth")}. Onu en son orada bıraktın, değil mi?", "Hâlâ orada, seni bekliyor. Arkasına da bakmıyor, ben olsam bakardım.", "Hayır mı? O zaman orada senin kılığında biri dolaşıyor."));
            list.Add(s.Level < 10 ? new($"Henüz yolun başındasın… {s.Level}. seviye, doğru mu?", "Acele etme. Ben de bir kar tanesiyle başladım.", "Alçak gönüllüsün. Ben yine de bildiğimi bilirim.")
                : s.Level < 40 ? new($"Güçlenmişsin… Tam {s.Level}. seviyesin, değil mi?", "Yaratıklar seni görünce artık iki kere düşünüyor.", "Değil mi? Bir daha say, ben beklerim.")
                : new($"Bu güç… {s.Level}. seviye. Doğru mu?", "Tahmin etmiştim. Son düşman bana seni sordu, evde yok dedim.", "İnkâr etme, ayak seslerinden belli."));
            if (s.Played is { TotalHours: >= 1 } played)
                list.Add(new($"Bu dünyada {(int)played.TotalHours} saatten fazla kaldın. Doğru mu?", "Ben o sürede üç kere eriyip dondum.", "Saat su gibi akıyor. Sana kısa gelmiş."));
            int days = (now.Date - s.SavedAt.Date).Days;
            if (days >= 7) list.Add(new($"Uzaklardaydın… {days} gündür uğramadın, değil mi?", "Karakterin hâlâ ayakta bekliyor. Dizleri ağrımıştır.", "Demek özlemi bana daha uzun geldi."));
            else if (days == 1) list.Add(new("Dün buradan ayrılıp o dünyaya geçtin. Doğru mu?", "Tam bırakılmayacak yerde bıraktın, onu da biliyorum.", "Öyleyse dün gece karakterin tek başına gezmiş."));
            else if (days == 0 && now >= s.SavedAt) list.Add(new($"Bugün saat {s.SavedAt:HH.mm} sularında bir macerayı yarım bıraktın, değil mi?", "Biliyordum. Aklın hâlâ orada.", "Saatler yalan söyler, kar söylemez."));
            if (now.Hour < 5) list.Add(new($"Saat {now:HH.mm}… ‘Son bir görev’ dedin, değil mi?", "Hep öyle başlar. Karakterin uyuyunca canı doluyor, bir de sen dene.", "Gözlerin öyle demiyor."));

            if (game == AppVisualMode.Skyrim)
            {
                Add("People Killed", 1, "Gölgeler sayıyorum… Tam {0:N0} kişi. Hepsi senin işin, değil mi?", "Ben kişi sayılmam, değil mi? Lütfen de.", "Gölgeler ısrarcı. Ben karışmam.");
                Add("Undead Killed", 5, "{0:N0} ölüyü bir kez daha öldürdün. Doğru mu?", "Mezarlık bekçisi fazla mesai istiyor.", "O zaman mezarlıkta senden bir tane daha var.");
                Add("Bunnies Slaughtered", 1, "Bir çığlık duyuyorum… Minik. {0:N0} tavşan. Sendin, değil mi?", "Biliyordum! Havucumu saklıyorum.", "Tavşanlar aralarında başka türlü konuşuyor.");
                Add("Food Eaten", 30, "Savaşın ortasında oyunu durdurup yemek yiyorsun, değil mi?", "Ağzın doluyken kılıç sallanır mı? Sen sallıyorsun.", "Peynir kırıntılarını kim döktü öyleyse?");
                Add("Most Gold Carried", 100000, "Bir şıngırtı… Cebinde {0:N0} altın taşıdın, doğru mu?", "Nasıl kazandığını da biliyorum. Kimseye söylemem.", "Cebin öyle demiyor, yürürken ses yapıyorsun.");
                Add("Books Read", 50, "{0:N0} kitap açtın. Ama çoğunu okumadın, değil mi?", "Beceri veriyor mu diye bakıp kapattın. Gördüm.", "Demek gerçekten okuyan biri çıktı. Şapka çıkarıyorum.");
                Add("Hours Slept", 1, "Dünyayı kurtarıyorsun ama toplam {0:N0} saat uyudun. Doğru mu?", "Göz altların zırhından koyu.", "Ayakta uyuduklarını saymadım tabii.");
                Add("Murders", 1, "Kapüşonlu biri görüyorum… {0:N0} cinayet. O sen misin?", "Atkımın arkasına saklanıyorum. Sakin ol, tanıdık çıktık.", "Peki… O kapüşon sende neden bu kadar iyi duruyor?");
                Add("Items Stolen", 1, "{0:N0} eşya sahibinden habersiz yer değiştirdi. Elin uzun, değil mi?", "Şapkam sayılı, ona göre.", "Hâkim de böyle bakmıştı.");
                Add("Locations Discovered", 20, "Ayağında {0:N0} yerin tozu var. Ama ana görev bekliyor, değil mi?", "Haritanın her yerini gördün, bir tek orayı görmedin.", "Demek bitirdin. Bak buna gerçekten şaşırdım.");
                Add("Dragon Souls Collected", 5, "İçinde bir kalabalık var… {0:N0} ejderha ruhu. Doğru mu?", "Gece hepsi birden konuşuyor mudur?", "Onlar kendini tanıttı bile.");
                Add("Weapons Improved", 20, "Bileği taşının sesini duyuyorum. {0:N0} silah biledin, değil mi?", "Dallarımdan uzak tut yeter.", "Örs başka birini anlatıyor demek.");
                Add("Wings Plucked", 5, "Kelebekler senden korkuyor. {0:N0} kanat kopardın, doğru mu?", "Toplantı yapıyorlar. Konu sensin.", "Kelebekler yalan söylemez.");
            }
            else if (game == AppVisualMode.Fallout4)
            {
                Add("People Killed", 1, "Sayıyorum… {0:N0} kişi yoluna çıktı, hiçbiri kalkmadı. Doğru mu?", "Ben yolunda durmuyorum, bak kenardayım.", "Çorak Topraklar başka türlü anlatıyor.");
                Add("Creatures Killed", 5, "{0:N0} yaratık indirdin, değil mi?", "Hamamböcekleri seni masal diye anlatıyor.", "O zaman hamamböcekleri çok abartıyor.");
                Add("Junk Collected", 500, "Cebin tıkırdıyor… {0:N0} parça hurda topladın. Atamıyorsun, değil mi?", "Bir gün lazım olur. Hep öyle dersin.", "Çantanı açtırma bana.");
                Add("Objects Built", 50, "Dünya yıkılmış, sen {0:N0} parça ev kurdun. Doğru mu?", "Perde seçerken üç saat geçti, onu da biliyorum.", "O zaman o yamuk duvarı kim ördü?");
                Add("Items Scrapped", 100, "{0:N0} eşyayı söküp hurdaya çevirdin, değil mi?", "Bana öyle bakma, vidam yok.", "Tornavida cebinden görünüyor.");
                Add("Stimpaks Taken", 10, "Kolunda {0:N0} iğne izi görüyorum. Siper almayı sevmiyorsun, değil mi?", "Kurşuna yürüyerek gidiyorsun. Cesurca. Biraz da pahalı.", "Kolun aksini söylüyor.");
                Add("Corpses Eaten", 1, "Bir sırrın var. {0:N0} kez… Yüksek sesle söyleyeyim mi?", "Yok, söylemeyeceğim. Afiyet olsun.", "Akıllıca. Aramızda kalsın.");
                Add("Pants Exploded", 1, "Birinin cebine bomba koydun. {0:N0} kez. Sendin, değil mi?", "İyi ki pantolonum yok.", "Dumanı hâlâ üstünde ama neyse.");
                Add("Fatman Deaths", 1, "Büyük bir patlama… Bombayı fazla yakına attın, değil mi?", "Bir dahaki sefere iki adım geri. Belki yirmi.", "Kaşların öyle demiyor.");
                Add("Locations Discovered", 20, "{0:N0} yer gezdin ama birini hâlâ aramadın. Oğlunu, değil mi?", "Yolda bir yerleşim daha yardım istedi, biliyorum.", "Buldun mu? O zaman yüzündeki o bakış anlaşıldı.");
                Add("Computers Hacked", 5, "Yeşil harfler görüyorum… {0:N0} bilgisayar kırdın, doğru mu?", "Benim şifremi sorma. İpucu: soğuk.", "Parmak uçların hâlâ yeşil.");
                Add("Most Caps Carried", 20000, "Cebinde bir ara {0:N0} kapak vardı, değil mi?", "Şıngırtıdan yerini herkes biliyordur.", "Demek hepsini harcadın. Mermiye, değil mi? Sus, biliyorum.");
            }
            else if (game == AppVisualMode.OblivionClassic)
                Add(SaveFacts.WorldDeaths, 10, "Dünyanda {0:N0} can eksildi. Bir kısmı sendin, değil mi?", "Dürüstlüğün için teşekkürler. Biraz uzakta dursam?", "Muhafızlar da aynı şeyi soruyordu.");
            return list;
        }

        // Adın sonundaki ünlüye göre soru eki: Loki misin, Ayla mısın, Umut musun, Gül müsün.
        private static string Ending(string name) => name.ToLower(Tr).LastOrDefault(c => "aıoueiöüâîû".Contains(c)) switch
        {
            'e' or 'i' or 'î' => " misin?", 'o' or 'u' or 'û' => " musun?", 'ö' or 'ü' => " müsün?", '\0' => " misin?", _ => " mısın?"
        };

        /// <summary>Oyuncu hakkında bir şey bilinmeyen oyunlarda sezgi: o oyunu oynayan herkesin gizlice yaptığı şeyler.</summary>
        private static Guess[] Hunches(AppVisualMode game) => game switch
        {
            AppVisualMode.Fallout76 => new Guess[]
            {
                new("Depon yine dolu. Neyi atacağına karar veremiyorsun, değil mi?", "Hiçbirini atmayacaksın. İkimiz de biliyoruz.", "Dolu değil mi? Seninle tanışmak bir onur."),
                new("Kampını üç kere taşıdın ve hâlâ içine sinmedi. Doğru mu?", "Dördüncüsü de sinmeyecek. Manzara güzel ama.", "O zaman ilk seferde bulan o efsane sensin."),
                new("Bir yabancıya karşılıksız eşya bıraktın, değil mi?", "Biliyordum. İyi kalpliler uzaktan belli olur.", "Bir gün bırakacaksın. Onu da görüyorum.")
            },
            AppVisualMode.OblivionRemastered => new Guess[]
            {
                new("Klasiğini de oynadın. Eski müziği duyunca içinden bir şey kıpırdadı, değil mi?", "Gözlerinden belli. Buğulandılar.", "Demek ilk gelişin. Muhafızlara selam ver, gerisi kolay."),
                new("Lağımdan çıkınca ana görevi bıraktın, başka yöne koştun. Doğru mu?", "Herkes öyle yapar. Ufuk çağırır.", "Görev adamı! Senden az var.")
            },
            AppVisualMode.FalloutNV => new Guess[]
            {
                new("Kumarhaneden atıldın. Çok kazandığın için, değil mi?", "Şans sende. Zarları bana uzatma, donar.", "O zaman henüz oraya varmadın. Varacaksın."),
                new("Kuzeye, kısa yola saptın ve pişman oldun. Doğru mu?", "O vızıltıyı hâlâ duyuyorsun, biliyorum.", "Tabelaları okuyan nadir insanlardansın.")
            },
            AppVisualMode.Fallout3 => new Guess[]
            {
                new("Metroda kayboldun. En az iki kere, değil mi?", "Çıkış hep girdiğin yerdeydi.", "Yalan söyleyince havucum uzuyor. Benimki. Garip."),
                new("Kasabadaki bombayla ne yapacağını uzun uzun düşündün. Doğru mu?", "Seçimini de biliyorum. Yüzüne vurmayacağım.", "Düşünmeden yaptın demek. Bir adım geri gidiyorum.")
            },
            AppVisualMode.Bethesda => Array.Empty<Guess>(),
            _ => new Guess[]
            {
                new("Çantan dolu ama hiçbir şeyi atamıyorsun, değil mi?", "Bir gün lazım olur. Olmayacak, ama olsun.", "Hafif gezen bir oyuncu! Müzelik."),
                new("Oyundan çok mod kurdun. Doğru mu?", "Bir mod daha, sonra oynayacaksın. Tabii.", "O zaman bugün başlayacaksın. Görüyorum.")
            }
        };
        // ---- Çeviri sırasında, bitince ve arada bir --------------------------------------
        internal const string Repository = "https://github.com/NaRCoSs58/ArvelionTranslator";
        /// <summary>Çeviri sürüyor.</summary>
        internal static bool Working { get; set; }
        private static readonly string[] Thanks =
        {
            "Arvelion Translator'ı tercih ettiğin için teşekkürler! Çeviri sürüyor, sen keyfine bak.",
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
        internal static string Done(string last) => Pick(Finished, last);

        private static string Pick(string[] lines, string last) => Lines(lines).Where(l => l != last).OrderBy(_ => Rng.Next()).FirstOrDefault() ?? lines[0];
        public static string Greeting(bool newYear, string last) => Pick(newYear && Rng.Next(3) == 0 ? NewYear : Hero ? HeroHello : Hello, last);
        public static string For(AppVisualMode game, bool newYear, string last) => Working && Rng.Next(3) > 0 ? Pick(Thanks, last) : Pick(newYear && Rng.Next(5) == 0 ? NewYear : Rng.Next(4) == 0 ? (Hero ? HeroIdle : Idle) : Of(game), last);
        public static string Game(AppVisualMode game, string last) { Known(game); return Pick(Of(game), last); }
        public static string Chase(string last) => Pick(Hero ? HeroRun : Run, last);
        public static string Stop(string last) => Pick(Caught, last);
    }
}