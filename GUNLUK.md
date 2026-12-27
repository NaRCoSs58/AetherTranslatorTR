# Güncelleme günlüğü

Neler eklendi, neler bilerek eklenmedi, sırada ne var. En yeni gün üsttedir. Sürüm numarası, program tamamlanana kadar **2.0.0** olarak kalır; indirme dosyası her güncellemede yenilenir.

## Sırada

**Yapılacaklar**
- [ ] Skyrim'de eski kayıt yüklenince oyunun donması / kapanması: takılan mod, donma anında alınan dökümle aranıyor.
- [ ] OStim: yeni Türkçe katmanın oyunda denenmesi (MCM, sahne menüsü, istatistikler, Anchor Align ayarları) ve kalan İngilizcelerin listelenmesi.
- [ ] Skyrim'de eski kayıt yüklenince oyunun donması / kapanması: modlar teker teker kapatılarak aranıyor. Çevrilen 98 eklenti ve betiklerin yapısı asıllarıyla karşılaştırıldı; bozulma yok.
- [ ] Mod yapılandırma bölümü: modların ayarını ve sırasını tek yerden düzenleme.
- [ ] Vortex'in "Plugin list changed outside Vortex" sorusunu susturan köprünün gerçek Vortex'te denenmesi.
- [ ] Nemesis / FNIS: hareket dosyalarını tek araçla, oyun klasöründen yeniden üretme.
- [ ] Fallout 3 Türkçe yamasının kurulup denenmesi.
- [ ] Görev metinlerini İngilizce / Türkçe yan yana gösterme; yeni eklenen modu fark etme.
- [ ] **Türkçe yamayı oyunda test etme:** oyun artık programdan açılıyor; yamanın oyunda durup durmadığı, Türkçe harfler ve menüler denetlenecek. Bütün oyunlar için.
- [ ] FPS ölçümünün ve önce / sonra ekranının gerçek oyunlarda denenmesi.
- [ ] Fallout 76'da metin onarımının oyun içinde denenmesi.

- [ ] Kış dışında oyuna ve mevsime göre değişen özgün bir karakter ve oyunun havasında konuşma kutusu; daha sonra kıyafet, zırh ve silah seçimi, olabilirse kayıttaki donanımın yansıtılması.
- [ ] Temiz bir Windows 11 bilgisayarında açılış denemesi (geliştirme Windows 10'da yapılıyor).
- [ ] **Fallout 76 Türkçe denemesi (26.12, ilk iş):** hazırlık bitti, adımlar [docs/FALLOUT76_PLANI.md](docs/FALLOUT76_PLANI.md) içinde.
- [ ] Mod kurarken eksik gereksinimleri tamamlama; Nexus bilgisi ile programın önerisi ayrı, disk boyutu ve çakışma uyarısıyla.
- [ ] En son: dosyaların imzalanması, kurulumlu ve kurulumsuz (taşınabilir) sürüm.

**Düşünülenler**
- [ ] Çeviri metinlerini dışarıdaki bir yapay zekâ programına doğrudan bağlama.
- [ ] Türkçe seslendirme.
- [ ] Starfield desteği.
- [ ] Linux: Wine / Proton altında deneme. Bilinen Wine sorunu: bu tür (WPF) pencerelerde siyah menü ve geç çizim.

## Bilerek eklenmeyenler

| Ne | Neden |
|---|---|
| "+%23 hızlandı" gibi sayılar | Ölçülmeden yazılan sayı yanıltır; yapılan ayarın sayısı gösterilir |
| Bellek boşaltma | Boşaltılan veri yeniden yüklenirken oyun takılabilir |
| Ekran kartı hız aşırtma | Donanımı zorlar, bilgisayarı kilitleyebilir |
| Sürücüyü kendiliğinden kurma | Yanlış sürücü riski; yalnız üreticinin sayfası açılır |
| Windows XP, Vista ve 32 bit Windows | Programın altyapısı (.NET 6) ve 64 bit derleme bu sistemlerde çalışmaz |
| Windows 7 / 8.1 sözü | Altyapı izin verse de denenmedi; Steam bu sistemlerde artık açılmıyor |
| SignPath imza başvurusu | Vazgeçildi; dosya projenin kendi sertifikasıyla imzalanır |
| Fallout 76 çevirisi (şimdilik) | Çevrim içi oyun; deneme planı hazır, dosyaları henüz değiştirilmedi |
| Kardan adamın ölüm sayını söylemesi | Oyunlar oyuncunun kaç kez öldüğünü kayda yazmıyor |
| Fallout 76 ve Oblivion Remastered kaydını okuma | Fallout 76 kaydı sunucuda; Remastered kurulu olmadığı için biçimi denenemedi |
| Oyuncuların sesini taklit etme | Yapay sesler hazır ve serbest seslerdir |
| Çevrim dışı Mozilla çeviri modeli | Denendi, çeviri kalitesi yetersiz kaldı |

## 27.12.2026

- "Mod çakışmalarını tara": aynı dosyayı getiren modlar da listelenir; hangi mod hangisini eziyor, kaç betik, animasyon, model, kaplama ya da ses, oyunu etkiler mi. Vortex ve Mod Organizer 2.
- Hata yakalayıcı: Skyrim, Fallout 4, New Vegas ve Fallout 3 çökerse ya da donarsa oyun kapanınca nedeni ve biliniyorsa sorumlu mod Türkçe gösterilir. Fallout 76'ya dokunmaz.
- Mod kapatırken ya da kaldırırken, ona bağlı eklentiler ve son kaydın o modu kullanıp kullanmadığı söylenir.
- Vortex köprüsü 1.2.0: oyunun kendi yazdığı eklenti listesi yüzünden çıkan soruyu kendisi yanıtlar (gerçek Vortex'te henüz denenmedi).

## 26.12.2026

- **Oyunun küçük kahramanları:** ilkbahar, yaz ve sonbaharda kardan adamın yerine 13 kahraman gezer; oyununa göre giyinir, düşmanından kaçar ve onunla dövüşür. Çizimler bu program için yapıldı. Kışın kardan adam kalır.
- **Fallout 76 Türkçesi:** kullanıcının indirdiği yamadan yalnız `Data\strings` içine kurulur; oyun güncellemesini kendisi izler, bozuk etiketleri ve eski değerleri onarır, yeni satırları sessizce çevirir. Menü ve arayüz yazılarının 900'den fazlası elle yazıldı, aynı kavram her yerde aynı sözcükle geçer. Oyunda henüz denenmedi.
- **OStim Türkçesi ayrı katmanda:** modun dört İngilizce dil dosyası aslında kalır. Sahne, yer, gezinme, istatistik ve ayar menüsü yazıları elle yeniden yazıldı ("Kuyruk İşi", "Yalan Söylemek" gibi kaba çeviriler gitti). Oyunda denenmedi.
- **OStim ek paketleri:** Anchor Align menüsünün 216 yazısı ayrı Türkçe dosyada; Survivor Series konuşmalarında 275 yanlış satır için düzeltme.
- **Mod taraması Türkçeyi kabul yolunu da buluyor:** modun kendi dil dosyası, modla gelen Türkçe metin, ayrı dosya ya da olağan yedekli çeviri. Güvenli yol yoksa o dosya İngilizce kalır ve nedeni yazılır.
- **{} alanları:** modun oyunda doldurduğu alanı eksik ya da fazla olan menü satırı artık yazılmaz.
- **Modları programdan yönetme (Vortex ve Mod Organizer 2):** mod kartlarında durumu gösteren renkli bir düğme var: yeşil Etkin, siyah Devre Dışı, kırmızı Kaldırıldı. Yanındaki okla durum değiştirilir. Kaldırılan mod kartı durur, Etkin seçilince geri gelir; Sil düğmesi modu tamamen siler. Vortex'te işi Vortex'in kendisi yapar (küçük bir bağlantı eklentisiyle), MO2'de profil listesi değişir; yönetici ile oyun aynı kalır. Oyun açıkken hiçbir şey değiştirilmez.
- **Uyarılar ve sorular programın kendi görünümünde:** Windows kutuları kalktı; soru, uyarı ve bildirimler seçili oyunun renkleriyle açılıyor.
- **Çevrilenler ana menüde kalıyor:** süren işler alttaki şeritte görünüyor, bitenler de program kapanana kadar orada duruyor.
- **Oyun kutucukları:** Fallout 76 ve Fallout 3 için yüksek çözünürlüklü, sade çark simgeleri çizildi. Oblivion'un altında "Classic" yazıyor. Kapakların yanındaki ince çerçeveler kalktı.
- **Gökkuşağı çerçeve:** oyun kutularının çerçevesinde renkler yana doğru akıyor; pencere arkadayken ve oyun açıkken durur.
- **Özel gün süsleri:** yılbaşında kutulara kar, ışık ve çoban püskülü, ana ekrana yılbaşı topları; Cadılar Bayramı'nda (24 - 31 Ekim) örümcek ağı, bal kabağı ve yarasa. Diğer mevsim temaları kaldırıldı.
- **Game Optimizer düğmesi** müzik çubuğundan üst köşeye taşındı. Küçük yazılar büyütüldü; büyük harfli başlıklarda İ ve Ü noktaları artık kaybolmuyor.
- **Oyundaki "parça parça" takılmanın bir nedeni bulundu:** ekranı doğrudan harici karta bağlı dizüstülerde, boşta uyuyan dahili ekran birimi her uyandığında görüntü 80-100 ms donuyordu. Program artık oyun boyunca onu uyanık tutuyor. Fallout 4 ana menüsünde 19 saniyede 5 olan donma 25 saniyede 0 oldu; uzun oyun oturumunda henüz ölçülmedi.
- **Akıcılık testi:** Game Optimizer'da yeni düğme. Ekranda gerçekten görünen kareleri sayar, izin istemez; oyun sürerken arka planda da kısa örnekler alır ve oyun kapanınca sonucu yazar. Fallout 76'da çalışmaz.
- Ekran kartı boşken görülen takılma yüzünden grafik ayarı artık düşürülmüyor.
- **Kendi kendine kapanan anahtarlar düzeldi:** oyun değiştirilirken önceki oyunun anahtarları yeni oyunun kaydına yazılıyordu. Artık her oyun kendi ayarını korur.
- **Oyun kutucukları:** sol alttaki kareler için yeni kare resimler hazırlandı; figür ortada ve bütün, boş bant yok. Her çerçeve kendi oyununun renginde, fareyle üstüne gelince parlar.
- **Oblivion Remastered yeni görünümde:** siyah ve kızıl renkler, düz yazı tipi, başlığın altında alevli süs. Eski Oblivion parşömen ve altın renklerinde kaldı. Rakamların farklı boyda çıkması (2025) düzeldi.
- **New Vegas'a** iskambil işaretleri, **Fallout 76'ya** dönen Vault 76 çarkı ve güncel oyun sürümü eklendi.
- **Donanım taraması** bellek türünü (DDR4, DDR5) ve diskin gerçek yazma, okuma hızını da gösterir. Hız yalnız fişteyken bir kez ölçülür.
- **Mod resimleri:** Nexus numarası bilinmeyen modlar adıyla aranıyor; yalnız adı tutan modun resmi alınır.
- **Fallout 76 ekranı:** Mod Organizer 2 yerine Quick Configuration geldi; mod listesi oradan okunuyor. "Modları Çevir" ve Mod Kütüphanesi eklendi: yazısı olan yardımcı modlar yedek alınarak çevrilir, hile modları ve yazısı olmayanlar atlanır, nedeni kütüphanede yazar. LOOT düğmesi bu oyunda gizli.
- **Pencere düğmeleri:** küçült, büyüt ve kapat simgeleri yazı tipi harfi yerine ekranın piksellerine oturan ince çizgilerle çiziliyor.
- **Kardan adam cin gibi tahmin ediyor:** adını, seviyeni ve oyunda yaptıklarını sorarak bilir; Evet ya da Hayır diye cevap verirsin, en çok üç tahminden sonra susar. Dağılma ve havai fişek kaldırıldı; tıklayınca yalnız kaçar, yakalanınca güler.
- **Fallout 4'ün takılması:** oyun 144 Hz ekranda kendini 48 kareye kilitliyor, bir kare gecikince 36'ya düşüyordu (ölçülen kare süreleri 20,8 / 27,8 / 34,7 ms). Kilit açıldı, kare hızı NVIDIA sürücüsünün kendi sınırıyla 60'a sabitlendi. Uzaktaki her nesneyi tam ayrıntıyla çizdiren "En Yüksek" satırları da oyunun kendi Orta değerlerine indi.
- **Dizüstü ve masaüstü ayrı ayarlanıyor:** kasa türü, ekran kartının gerçek gücü (watt), hızlı çekirdek sayısı ve diskler taranıyor. Aynı adlı kart dizüstünde ve masaüstünde farklı ayar alır.
- **Fiş durumu izleniyor:** fişteyken normal ayar ve en çok 60 FPS, pildeyken hafif ayar ve en çok 40 FPS. Grafik ayarı oyun kapalıyken, güç planı hemen değişir.
- Oyun açılınca program simge durumuna iner; arkada çizilen pencere ekran kartından pay alıyordu.
- Oyun seçme ekranındaki kapaklar genişletildi: Skyrim ambleminin kanatları, Fallout 4'te Vault Boy'un iki kolu, Fallout 3'te silah ve zırh, New Vegas'ta kolcunun iki eli ve Fallout 76'daki figürler artık tam görünüyor. Sol menüdeki küçük oyun kartları da figüre göre ortalandı.
- **OStim çevirisi iyileşti:** ayar menüsü hazır bir Türkçe yamadan, eksik satırlar ve sahne menüleri bizim düzeltmemizden; yaklaşık 690 satır daha doğal. Yamanın metinleri depoya ve indirme dosyasına konmadı, yalnız bilgisayarda kaynak olarak kullanılır.
- **Kardan adam büyüdü:** seçim ekranında ve oyun seçildikten sonra aynı boydadır; üst şeridin çevresindeki boşluğu da kullanır; yazıların ve düğmelerin üstüne yine gelmez.

## 25.12.2026

- **Kayıt denetimi:** son kayıtta kullanılan bir mod kapatılmış ya da silinmişse oyun başlatılmadan önce adıyla uyarılır.
- **Mod taraması genişledi:** oyunun sürümüne uymayan SKSE / F4SE eklentisi, birlikte açık iki kadın vücudu modu ve eksik vücut fiziği modu adıyla gösterilir.
- **Oyun içi gösterge:** köşede küçük, yarı saydam bir kutu; bütün yazılar aynı boyda ve kısa. Tam, yalnız FPS, FPS + sıcaklık ya da kapalı seçilir; dört köşeden biri belirlenir (Game Optimizer, Canlı izleme).
- **Kendi dil dosyasını denetleyen modlar (OStim):** modun İngilizce dosyası aslında kalır, Türkçesi yanına ayrı dosya olarak konur; modun açılıştaki "dosyalar değiştirilmiş" uyarısının nedeni kalktı.
- **Pencere ve kardan adam:** pencere son boyutunda açılır, ilk açılışta ekranı kaplar. Kardan adam artık üst şeritteki boşlukta gezer, yazıların ve düğmelerin üstüne gelmez. Klasik Oblivion'da sade kızıl, Remastered'da işlemeli başlık takar.
- **Teşekkür ve bitiş sözleri:** çeviri sürerken destek için GitHub'ı gösterir, bitince haber verir; üç çeviride bir yıldız ister, tıklanınca bir daha sormaz.
- **Açılış öncesi denetim:** Address Library ya da SKSE / F4SE oyunun sürümüne uymuyorsa oyun açılmadan önce uyarır.
- **Sol oyun kartları:** resimler asıl figürü gösterecek biçimde ortalandı.
- **Kardan adam oyunu tanıyor:** her oyunun kendi şakaları var; klasik Oblivion ile Remastered ayrı. Skyrim, Fallout 4, New Vegas, Fallout 3 ve klasik Oblivion'da son kaydı yalnız okuyup seviyene, yerine, alt ettiklerine, topladıklarına göre konuşur. Kayıt değiştirilmez, hiçbir yere gönderilmez.
- **Ayarlar menüsü yenilendi:** Genel, Görünüm, Çeviri, Modlar ve ses, Müzik, API anahtarları ve Yapay zekâ bölümleri. Her satırda ad ve açıklama solda, eşit genişlikteki denetim sağda.
- **Program kendi sertifikamızla imzalı:** dosyanın değişmediğini gösterir. Windows'un "bilinmeyen yayıncı" uyarısı yine çıkabilir. İndirme sayfasında SHA-256 özeti de var.
- **Game Optimizer her oyunu kendi sistem gereksinimine göre ayarlıyor.** Fallout 4 ve Skyrim Special Edition: 4 - 6 GB ekran belleğinde Dengeli, 8 GB ve üstünde Kaliteli. Fallout 3, New Vegas, Oblivion (2 GB) ve eski Skyrim (4 GB): Kaliteli.
- Seçilen oyunun en düşük ve önerilen sistemi ekranda yazıyor; ekran kartı listesi de oyuna göre değişiyor.
- **Oyunu programdan başlatma:** seçilen oyun doğru yerden açılır: Mod Organizer 2, Vortex, script yükleyicisi (SKSE, F4SE, NVSE, FOSE, OBSE), Quick Configuration (yalnız Fallout 76) ya da modsuz oyunda normal. Script modu olan oyun asla eklentisiz açılmaz. FPS ölçümü de aynı düğmeyle başlar.
- **İngilizce kalanları bulma (yeni):** Game Optimizer > Denetim ve yedek. Oyunun ve modların bütün metinlerini birkaç saniyede okur, Türkçe olmayan satırları mod mod listeler, tam listeyi dosyaya yazar. Skyrim, Fallout 4, Fallout 3, New Vegas ve Oblivion için.
- **Eksik çeviriler tamamlandı:** Skyrim, Fallout 4, New Vegas ve Oblivion'da taramanın bulduğu İngilizce ve yarım kalmış satırlar düzeltildi. Kalanlar özel adlar, terminal kodları ve bilerek yabancı dilde olan sözlerdir. Tarama artık ana oyun, DLC, Creation Club ve modları ayrı yüzdelerle gösterir; "Bulunanları düzelt" düğmesi önce yedek alır.
- **Dağlardaki bulanık düzlükler (Skyrim):** en olası nedeni olan uzak görünüm ayarı artık her seçimde doğru değere çekiliyor. Dengeli ayar, Steam'deki en düşük ve önerilen sistemin ortasına getirildi; NVIDIA ve AMD kartlar için aynı biçimde çalışır.
- **Ayarlar korunuyor:** başka bir program oyunun grafik ayarını topluca değiştirirse seçilen ayar geri yazılır.
- **Ekran kartına göre ayrıntılı ayar:** kart marka, nesil, model ve dizüstü / masaüstü olarak tanınır (GTX 700 - RTX 50, RX 400 - RX 9000, Arc). Önerilen ayarda her satır, yorduğu parçaya (kart gücü, ekran belleği, işlemci) göre ayrı seçilir.
- **Kendiliğinden tamamlama:** modlar değişince yarım kalmış çeviri satırları arka planda yedekli tamamlanır; oyunu çökertecek eksik modlar adıyla bildirilir.
- **Kardan adamın konuşma balonu:** karşılama ve oyuna özel sözler. İlk tıklamada kaçar, ikincide dağılır; yılbaşında havai fişek patlar. Otomatik temada 1 Ocak'tan sonra gizlenir, Ayarlar'dan yeniden açılabilir.
- **Türkçe dil denetimi (yeni):** her çeviri, oyunda ve modlarda, yazılmadan önce yazım kurallarından geçer: soru eki ("geçmiyor mı" → "mu"), adların ekleri ("Sığınak'da" → "Sığınak'ta", "Kalesi'u" → "Kalesi'ni"), ayrı yazılanlar ("yada", "farketti", "birşey", "bende geliyorum"), çift sözcükler, harf kaymaları ve noktalama.
- **Anlam denetimi (yeni):** çeviri motorunun ters anlam ya da farklı sayı verdiği satır kabul edilmez, ikinci motora gönderilir.
- **Kurulu yamalar düzeltildi:** Fallout 4'te 2.909, Oblivion'da 1.466, New Vegas'ta 490 satır. İkinci okumada düzeltilecek satır kalmadı.
- **Çökme ve takılma nedeni arama (yeni):** Skyrim ve Fallout 4'te modların gösterdiği ama var olmayan kayıtlar (ırk, davranış, nesne, çimen) bulunur; son çökme kaydı ve betik gecikme raporu Türkçe özetlenir. Fikir kaynağı: Nexus'taki "Crash and Bug Fix Bundle" (204915) ve "Script and DLL Lag Recorder" (203822); kodları kullanılmadı.
- **Kendi dil dosyası olan modlar:** "Script and DLL Lag Recorder" menüsü ve raporu Türkçe olur.
- **Bilerek kapatılan eklenti kapalı kalır:** oyuncunun kapattığı mod ve ona bağlı yama yeniden açılmaz.
- **Kardan adam (yeni):** kış temasında alt kenarda gezer, fareyi gözleriyle izler. Tıklayınca kaçar; kaçarken yakalanırsa dağılır, yeniden toplanıp el sallar. Başlığı, atkısı ve eldivenleri oyuna göre değişir. HD, ışıklı ve gölgeli çizim; tasarım tamamen özgündür.
- **Mevsim teması (yeni):** baloncuklar kalktı. Yılbaşı, kış, ilkbahar, yaz ve sonbahar; Ayarlar'dan seçilir, otomatik bırakılır ya da kapatılır.
- Oyunun üstündeki FPS göstergesi küçüldü ve sağ üst köşeye alındı.

## 24.12.2026

**Game Optimizer (yeni)**
- Ekran kartını, sürücüsünü, işlemciyi, belleği ve ekranı tanır; oyuna uygun ayarı tek tuşla yapar, tek tuşla geri alır.
- Üç ayar: Performans, Dengeli, Kaliteli. Ekran belleğine göre kart listesi, isteyene satır satır elle ayar.
- Neon tarama çarkı; altta oyun logoları. Renk ve arka plan seçilen oyuna göre değişir.
- Canlı işlemci, ekran kartı, bellek ve FPS izlemesi; oyun açıkken geçici destek.
- **Önce / sonra:** ayar değiştirilmeden önceki ve sonraki oyun oturumları yan yana; ortalama FPS, en yavaş anlar, takılma, ekran belleği. Fikir kaynağı: [SCSKiller](https://github.com/BlueHeisenberg/SCSKiller) (yalnız fikir, kodu alınmadı).
- **En iyi ayar ölçümle seçilir:** oyun takıldıysa bir alt ayar önerilir; kendiliğinden daha ağır ayara çıkılmaz.
- Ölçüm motoru yenilendi: kareleri C++ toplar, hesabı Rust yapar.
- Mod çakışması taraması ve oyun kapandıkça alınan güvenli noktalar.
- Fallout 4: 8 GB'tan az ekran belleğinde HD doku paketi kapatılır (silinmez, geri açılır).

**Çeviri ve modlar**
- Kurulan Türkçe yama; Vortex, MO2, Quick Configuration ya da Steam dosyaları değiştirse de oyunda kalır.
- Kapalı ESM / ESP / ESL dosyaları kendiliğinden etkinleşir (Ayarlar'dan kapatılabilir).
- Mod kütüphanesi Türkçe ad, özet ve resimlerle hemen açılır.
- Sesi eksik mod konuşmaları tamamlanır; kaydı hiç olmayanlar için isteğe bağlı yapay ses.
- Skyrim için isteğe bağlı küçük hancı hikâyesi.
- Fallout 4, New Vegas ve Oblivion'da yaklaşık 4.200 yazım, ad ve İngilizce kalmış satır düzeltildi.
- New Vegas'ın resimli menüleri ve seçim kutuları Türkçe.
- Fallout 76'da eskiyen metin dosyasının "LOOKUP FAILED" görünen eksik satırları tamamlanır.

**Görünüm**
- Ana ekranda fare hangi oyunun üstündeyse arka plan o oyuna döner; oyun başına en çok 24 görsel.

**Düzeltilenler**
- Mod çevirisi bittiği hâlde "oyuna kurulmadı" yazıyordu.
- Yapay ses üretimi, oyun açıkken işlemciyi yoruyordu.

## 23.12.2026

- Modlar, program çeviri sırasında kapanınca İngilizceye dönmüyor.
- Mod betikleri, takipçi menüleri, eşya adları ve arşiv içindeki konuşmalar çevriliyor.
- Yarısı İngilizce kalan satırlar yakalanıp onarılıyor; Skyrim kitap kapakları yenilendi.
- Oblivion menü sözcükleri kutulara sığan, anlamlı karşılıklarla değişti.
- New Vegas modlarında düğme resimleri korunuyor.

## 22.12.2026

- Yeni dişli logo; oyun seçme ekranında kapaklar ve oyuna özel renkler.
- Fallout 3, New Vegas ve Oblivion menüleri ile yazı tipleri Türkçe.
- Menü yazıları kutulara sığacak biçimde seçiliyor; büyük / küçük harf tutarlı.
- Oyun içi mod menüleri (MCM, SKSE Menu Framework) Türkçe.
- Biten her iş için bildirim ve ses.
- Sessiz mod konuşmaları oyunun kendi kayıtlarıyla tamamlanıyor (Skyrim SE).

## 19 - 21.12.2026

- Mod çeviri sistemi, mod kütüphanesi ve Yapay Zeka Köprüsü.
- Çeviri motorları birlikte çalışıyor; kısa satırlar kendiliğinden onarılıyor.
- İlerleme yüzdesi, kalan süre ve Windows bildirimleri.
- Oyun sürümüyle uyumsuz SKSE / F4SE eklentilerini bulan sağlık denetimi.
- Kurulumdan önce var olan Türkçe dosyalar silinmiyor, kenara kopyalanıyor.

## 13 - 17.12.2026

- İlk sürüm: oyun tarama, çeviri, denetim, yedekli kurulum ve kaldırma aracı.
- Karakter adlarının korunması, betik metinleri ve eski oyunların yazı tiplerine Türkçe harf.
- Oyuna özel arayüz temaları, arka plan seçici ve müzik.

---

Teknik ayrıntılar ve öğrenilenler: [docs/EKSIKLER_VE_DERSLER.md](docs/EKSIKLER_VE_DERSLER.md)
