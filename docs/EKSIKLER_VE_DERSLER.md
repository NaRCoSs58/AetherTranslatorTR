# Eksikler, Sorunlar ve Dersler (19.12.2026)

## Bugün çözülenler
- FO4 "65 eksik/şüpheli satır": denetleyici yanlış alarm veriyordu (Türkçe ek, "Bobby"). Düzeltildi.
- Skyrim "%0'da takılma": son İngilizce taraması sıralı ve zaman aşımı yoktu. Paralel + 60 sn sınır.
- Çözülemeyen satırlar artık hata penceresi değil: orijinal bırakılır, günlüğe yazılır.
- Mod UI yazıları: F4SE/SKSE `Plugins\*_en.txt`, betik etiket parçaları ("...:"), betik içeren BA2'ler çevriliyor.
- Fusion / Teams / Dual Wield menüleri: 395 kısa satır elle düzeltildi, hafızaya alındı.
- Skyrim: "SATEN AL", "Frost" (→ Ayaz), mastar düğme adları vb. 341 düzeltme hafızada.
- FO4: diyalog seçenekleri ("Sormak"→"Sor"), "CAST"→"OYUNCULAR", silah parçaları (Kabza, Tetik). 58 düzeltme.
- Açılışta her oyunda Otomatik Mod + Bağımsız klasör/ZIP; "Oyunu Çevir" bitince modlar otomatik çevrilir.
- Yapay Zeka Köprüsü (dışa aktar / içe aktar / doğrula), 1500 satırlık parçalar.
- GitHub: tag ile otomatik sürüm (zip), katkıda yalnızca NaRCoSs58.

## Bilinen eksikler (yarına / sonraya)
1. **Kısa yazılar en zayıf nokta.** Motor tek kelimeyi bağlamsız çeviriyor ("Clear"→"Temiz", "Back"→"Çanta").
   Her yeni oyun/mod için kısa satırları (≤3 kelime) köprüyle tarayıp sözlüğe eklemek gerekiyor.
   Kalıcı çözüm fikri: kısa UI satırlarını otomatik olarak yapay zeka doğrulamasına göndermek.
2. **Büyük harfe çeviren menüler** (Fusion başlıkları) "ı" harfini büyütemiyor → "SıFıRLA". Modun kendi kodu; metin baştan Türkçe büyük harfle yazılmazsa düzelmez (Skyrim görev adlarında böyle yapıldı).
3. **Oyundan atılma (FO4, 19.12)**: Çökme kaydı yok (Buffout 4 kurulu değil). Neden bilinmiyor. Tekrar olursa Buffout 4 gerekli.
4. **Skyrim 1.7.104 uyumsuz modlar**: Net Script Framework çalışmıyor (kullanıcı kapattı). Benzer eski SKSE eklentileri aynı hatayı verir — çeviriyle ilgisi yok.
5. **Google API anahtarı yanlış türde** (`AQ.` ile başlıyor, Cloud Translation `AIza` ister). DeepL anahtarı boş. Hız için geçerli ücretli anahtar gerekli.
6. **Skyrim 72.577 satırlık tam inceleme** yapılmadı; yalnızca en görünür hata türleri tarandı (49 parça dosyası hazır).
7. **Sonradan kurulan modlar** çevrilmez: mod ekleyince yeniden "Modları Çevir" (veya birleşik Oyunu Çevir) gerekir.
8. **Combined Arms bildirimleri**: Türkçe betikler gevşek dosya olarak Data\Scripts'e konuldu; oyunda doğrulanmadı.
9. **GitHub Actions sürüm işinin başarısı** doğrulanmadı (gh oturumu yok).
10. Bekleyen istekler: FO76 Quick Configuration bölümü, Creation Kit çevirisi, altyazı zamanlama, canlı MCP yapay zeka bağlantısı.

## Sonraki oyunlarda uygulanacak kontrol listesi (Fallout New Vegas dahil)
- Çeviri sonrası kısa satırları (≤3 kelime) dök, mastar/yanlış anlam/İngilizce kalanları düzelt, sözlüğe ekle.
- Marka/oyun adlarını sözlükte sabitle (Fallout, Elder Scrolls, Starfield, New Vegas, Vault...).
- Yer tutucuları ({}, %s, <Name>) çeviri öncesi/sonrası karşılaştır — DLL modlarında bozulursa oyun çöker.
- Mod menü dosyalarının (MCM, *_en.txt) asıl İngilizcesini Vortex indirme zip'inden al; yerindeki dosya çevrilmiş olabilir.
- Tuş adları (K, Clear, Unbound) çevrilirken anlamına dikkat: "Atanmamış", "Temizle".
- İş bitince: testler → yayınla (uygulamayı kapat, exe üstüne yaz) → GitHub'a gönder.

## Gece notu (19.12.2026, geç saat) - YARIN BURADAN DEVAM
- FO4 oyundan atma: Buffout 4 kuruldu, oyun YİNE çöktü. Yarın ilk iş: Documents\My Games\Fallout4\F4SE\crash-*.log (veya Buffout klasörü) dosyasını oku, suçlu modu bul.
  Şüpheliler: EFF.esp (Unlimited Companion Framework) + Fusion Teams birlikte; MetricWeaponRange.dll (yüklenmiyor); 3dscopes/Scopes/Ak5C çakışması.
- Çevirisi yapıldı sandığım ama doğrulanmamış: "Oyunu Çevir" yeniden çalıştırılmalı (stray ccbgsfo4030 strings dosyası silindi, yedeği ModBackups\stray_cc_strings).
- Mod menü dosyaları (Fusion/Teams/DualWield) elle düzeltildi; programa "zaten Türkçe kaynağı yeniden çevirme" kuralı eklendi. Fusion'da kalan bozuk satırlar olabilir (ekran görüntüsüyle bak).
- Windows bildirim kutucukları: metin temizleme eklendi, test edilmedi.
- Yarın: Fallout New Vegas; önce kısa satır taraması ders listesi (yukarıdaki kontrol listesi).
- Skyrim: Windows and Doors NG kapatıldı (hayalet NPC), Net Script Framework kapatıldı.

## YARIN BURADAN DEVAM (20.12.2026) - 'devam et' denince bu listeyi uygula
1. FO4 çökme: Kurulan Buffout4.dll ESKİ (2023) sürüm; F4SE 'no version data' diyor, YÜKLENMİYOR, o yüzden çökme kaydı yok.
   Çözüm: 'Buffout 4 NG' (Fallout 4 1.11.x / Next-Gen uyumlu) kurdurt, eskisini kaldır. Sonra çöktür, crash-*.log oku, suçlu modu söyle.
   MetricWeaponRange.dll de yüklenmiyor ('Weapon Range in Meters (Simplified Chinese)' modu) - kaldırılabilir.
2. YENİ ÖZELLİK (kullanıcı istedi): Mod uyumluluk kontrolü. Modlar çevrilmeden önce/sonra: oyun sürümüne (FO4 1.11.240 vs eski 1.10.x),
   F4SE/SKSE DLL sürüm verisine, master eksiklerine bakıp 'uyumsuz / yüklenmiyor / çöktürebilir' listesi çıkar; kullanıcıya silmesi gerekenleri söyle (mod sürümü <-> oyun sürümü).
   Hazır altyapı: GameHealthService, f4se/skse log okuma. Skyrim örnekleri: Net Script Framework (1.7.104'te yok), Windows and Doors NG (hayalet NPC).
3. 'Oyunu Çevir'i yeniden çalıştır (stray CC strings silindi), Fusion kalan satırlar, Windows bildirim kutucukları testi.
4. Fallout New Vegas testi (kısa satır taraması + mod menüleri + bu liste).
5. Her güncellemede GitHub'a otomatik gönder (kod + docs); sürüm etiketi için v* tag. Eksikleri bu dosyaya yazmaya devam et.

- (20.12 gece) Buffout 4 NG 1.38.5 kuruldu ama F4SE hâlâ 'disabled, incompatible with current version of the game' (oyun 1.11.240). Buffout bu oyun sürümünü desteklemiyor.
  Yarın: Nexus'ta Buffout 4 NG sayfasında 1.11.240 için ayrı dosya/sürüm var mı bak; yoksa alternatif: 'Crash Logger'/'Trainwreck' (1.11.x destekli) veya Windows olay günlüğü + oyun sonrası F4SE kayıtları. 'Evet' (oyundan çık) uyarısı bu DLL yüzünden çıkıyor; Buffout kaldırılırsa uyarı da kalkar.
- Kullanıcı: Desert Eagle (Combined Arms, Dank_GunLLInject betikleri) eklenince oyun çöküyormuş - güçlü şüpheli; yarın CombinedArmsNV.esp ve Türkçe .pex dosyalarını (Data\Scripts\Dank_GunLLInject*.pex) ilk iş test et (yedek: aether_mcm_trial\out\scripts orijinalleri Vortex'te).

- (20.12) Mod uyumluluk kontrolü eklendi: Sağlık taramasında F4SE/SKSE kaydından 'uyumsuz / sürüm verisi yok' DLL'ler 'Eklenti uyumu' olarak listelenir (kayıt okuma, salt okunur). Kalan: master eksik/sürüm kontrolü, kısa satır otomatik taraması (hâlâ elle).

- (20.12) Otomatik kısa satır taraması eklendi (ShortLineRepair): çeviri başında önbellekteki ≤2 kelimelik mastar hataları ve marka adı bozulmaları otomatik düzeltilir. Sınır: 'Clear→Temiz' gibi anlam hataları hâlâ sözlük/AI köprüsüyle elle.

- (20.12) NV ilk çeviri: 'Doğrudan kurulum ESM/ESP değiştiremez' hatası. Çözüm: FO3/NV/Oblivion'da Oyunu Çevir artık yalıtılmış mod çıktısı (+ZIP) üretir; Vortex/MO2'ye eklenir.

- (20.12) İlerleme çubuğu: aşama başına sabit aralık ([1] 0-10, [2] 10-85, [3] 85-100), geri düşmez (sıfıra dönme düzeltildi) + geçen/kalan süre tahmini. Kalan süre = geçen/ilerleme; ilk 20 sn 'hesaplanıyor'. Uygulamada gerçek çeviriyle doğrulanmadı.

- (20.12) Bildirim: gerçek Windows toast (AUMID kayıt defteri) + oyuna özel ~5 sn bitiş sesi (Sounds klasörü, orijinal mp3 kesilmeden, sonu kısılır). Test edilmedi; NV sesi baştan çalar (güzel bölüm ofseti ayarlanabilir).

## New Vegas bulguları (20.12)
- Program ZIP/klasör üretmişti ama oyuna KURMAMIŞTI; oyun İngilizce kaldı. Yeni: FO3/NV/Oblivion'da 'Oyunu Çevir' çeviri %100 onaylanınca yedekli kurar (PluginGameInstaller; ESM tarihleri korunur, Aether_Geri_Al.bat). Başarısızsa 'OYUNA KURULAMADI, oyun hâlâ İngilizce' yazar.
- Topluluk yaması (Nexus 77290) yapısı: FalloutNV-TR.esp/DeadMoney-TR.esp/HonestHearts-TR.esp (override ESP), değiştirilmiş LonesomeRoad/OldWorldBlues.esm, Menus\*.xml (arayüz), textures (tabela/fontlar), Credits.txt, Fallout.ini'de collodin fontları (Karakter düzeltme).
- AÇIK: Menus\*.xml (ana menü Continue/New/Load...) çevrisi programda yok -> eklenecek. Oyunda doğrulanmadı.

- (20.12) NV yasal metin + jenerik = Data\Credits.txt/CreditsWacky.txt (komutlara dokunmadan çevrilir, cp1254, kişisel teşekkür notları atlanır). Ana menü yazıları ESM GMST içinde (çevrildi). Kalan: Menus\*.xml gerekirse, Fallout 3 aynı yöntem.

## Tam istek denetimi (20.12 öğleden sonra) - HİÇ UNUTULMAYACAK LİSTE
Yapıldı: oyun seçimi kilitlenmiyor; sol altta oyun geçiş simgeleri (Steam süresine göre); kısa oyun adı + "Mod Çevirisi"; müzik dışarıdan ses varken çalmaz; sade bildirim (simge + kısa metin + ses); çalışan oyuna dönünce düğme durumu yenilenir; ilerleme/süre; NV kurulum+Credits.
YAPILMADI / SIRADA (kullanıcı istedi):
1. Özel oyun simgeleri: Oblivion portal, FO3 Power Armor/Enclave, FO4 yıldırım ya da Atomic Boy (şimdilik müzik rozetleri).
2. Mod uyumluluk kontrolü tamamlanacak: mod sürümü <-> oyun sürümü uyarısı, master eksik, "bu mod sorunlu" uyarısı, hangi modun hangisini ezdiği (çakışma) raporu.
3. Mod günlüğü: çöken oyunda hangi mod şüpheli, otomatik tespit (çökme kaydı yoksa F4SE/olay günlüğü + son eklenen modlar).
4. FO4 çökme (kayıt/yeni oyun/seviye atlama) nedeni bilinmiyor; modsuz Türkçe yama testi bekliyor. Takipçi modu: UCF Next Gen Update (Nexus 111008) önerildi.
5. NV: topluluk yaması (77290) çevirilerini önbelleğe tohumlama (hız); Menus\*.xml çevirisi.
6. Eski notlar: FO76 Quick Configuration, MO2/Vortex otomatik profil tespiti, mod çeviri ayrı kutu, sürüme göre otomatik güncelleme, Creation Kit, altyazı zamanlama, canlı MCP bağlantısı, Skyrim tam inceleme.
7. Toast/ses/ilerleme süresi gerçek çeviride henüz doğrulanmadı.

- (20.12) Hız planı: NV topluluk yaması (77290) satırları yalnızca İngilizcesi birebir eşleşirse önbelleğe alınacak (sürüm uyumu), eksikler motorla. Ücretsiz anahtarlı kotalar: Azure F0 2M karakter/ay, DeepL Free 500K/ay, Google Cloud 500K/ay (kullanıcı hesap açıp anahtar girer). Yandex anahtarsız denenebilir. Yerel motor (NLLB/OPUS-MT/Argos, ekran çevirisi) yeni laptopta.

- (20.12) NV önbelleğine topluluk yamasından 56.851 satır eklendi (FormID+kayıt+alan eşleşmesi, orijinal İngilizce yedekten, etiket/sayı kontrolü). Atlananlar: 1.264 sürüm farkı, 1.999 etiket/sayı uyuşmaz, 3.745 çelişen. DB yedeği translation_cache.db.yedek_20261220.

- (20.12) NV ana menü İngilizce kalmasının nedeni: Continue/New/Load/Settings/Credits/DLC yazıları FalloutNV.esm'de değil, oyun exe'sinin varsayılan GMST'leri; çevirmek için yeni GMST kaydı içeren eklenti gerekir. Yasal ekran (dağ/gök) bir resim: textures\interface\loading\loading_screen_legal.dds. Elle kuruldu: AetherTR_Arayuz.esp (topluluk yamasından 1.362 GMST) + 2 doku + plugins.txt; geri al: ModBackups\nv_arayuz_*\Geri_Al.bat. YAPILACAK: programa entegre et (exe varsayılan GMST listesi + eklenti üretimi), FO3 için de.

- (20.12) NV eksik çeviri kök nedeni: (1) çeviri kaynağı önceki kurulumun Türkçe ESM'si oluyordu -> İngilizce kalanlar 'değişmeden onaylı' sayıldı (48.584). Düzeltme: FO3/NV/Oblivion'da çeviri öncesi ilk yedekteki orijinal İngilizce dosyalar geri konur. (2) motorun İngilizceyi aynen döndürdüğü 31.546 önbellek kaydı kabul ediliyordu -> artık reddedilip yeniden çevrilir. (3) topluluk yamasından yarı İngilizce 541 satır silindi. sDefaults 'Sıfırla' yapıldı (Geri ile çakışma).

- (20.12) NV kalanlar elle çevrildi: <...> içindeki diyalog/terminal seçenekleri + genel NPC adları (437 farklı metin, 767 satır; yedek ModBackups\nv_kalanlar_*). YAPILACAK: programa ekle - (a) tamamı <...> olan oyuncu seçenekleri 'teknik' sayılmasın, iç metin çevrilip parantez korunsun; (b) NPC_ FULL'da 'NCR Ranger' gibi genel unvanlar karakter adı koruması dışında kalsın; (c) kişi adları (Elijah) ve DLC adları (Dead Money) çevrilmesin.

- (20.12 akşam) Skyrim/FO4 önbellek denetimi: Skyrim 170.169 kayıt, FO4 173.325 kayıt. Yarı İngilizce / çevrilmemiş cümle olarak silinen: Skyrim 34, FO4 18 (yeniden 'Oyunu Çevir' ile düzelir). Yankı kuralı daraltıldı (özel adlar sonsuz döngüye girmesin). Mod dosyaları tek tek oyunda doğrulanmadı. YARIN: NV kalan kuralları programa ekle, Skyrim/FO4 Oyunu Çevir yeniden, mod sistemi.

- (20.12 gece) Kalıcı kurallar programa eklendi (tüm oyunlar): parantezli oyuncu/terminal seçenekleri çevrilir (parantez korunur, Alias=/::/debug hariç); genel unvanlar (NCR Ranger vb.) ad korumasından çıkar; 'Wait.'->'Bekle.' noktalı kısa emirler; motorun İngilizce yankısı reddedilir. 11 yeni test (491 geçti).

- (20.12 gece) Doğrulandı: Oyunu Çevir ve Modları Çevir aynı TranslationPipeline'ı kullanıyor (MainWindow tek RunAsync çağrısı) -> bugünkü tüm kurallar (parantezli seçenek, genel unvan, noktalı emir, yankı reddi, kısa satır) mod çevirisinde de geçerli.
- YOL HARİTASI: Tek oyunculu oyunlar önce (Skyrim, FO4, NV, FO3, Oblivion). Fallout 76 en son ve en zor: online, sunucu dosyaları/güncellemeler çeviriyi ezer, BA2 Strings + her yamada yeniden kurulum gerekir.
- YARIN: (1) Skyrim/FO4 'Oyunu Çevir' yeniden (silinen 52 yarım satır + yeni kurallar), (2) FO4 mod sistemi: uyumluluk/master/sürüm uyarısı, çökme şüphelisi tespiti, (3) FO3 ana menü GMST (NV ile aynı yöntem) programa, (4) README ekran görüntüleri.

## 2026-12-20 Ajan denetimi (Skyrim / FO4 / NV / mod sistemi)
KRİTİK: Modları Kurtar güncellenmiş modu eski sürüme döndürebilir (CombinedArmsNV) -> geri yüklemeden önce mevcut SHA = manifest NewSha kontrolü; yedekte bozuk zlib kaydı -> yedek alırken doğrula.
YÜKSEK: [Activate] vb. tuş etiketleri ve [SURV=..] içi çevriliyor (Skyrim 354, FO4) -> korunan token.
YÜKSEK: Türkçe (harfsiz) kaynak İngilizceye çevriliyor (~100) -> Türkçe kaynak tespiti, atla.
YÜKSEK: Yarı İngilizce satırlar (Skyrim 35, FO4 19, NV ~10) -> karışık dil kontrolü + yeniden çeviri.
YÜKSEK: Önbellekte 239 bozuk etiket (<Alias=Kurye>) -> önbelleğe yazmadan önce TagProtector doğrulaması.
YÜKSEK: NV DLC ESM'leri plugins.txt'de yok -> kurulumdan sonra uyarı.
YÜKSEK: ModInPlaceWriter dosya tarihini korumuyor (FNV/FO3/Oblivion yükleme sırası bozulur) -> tarih koru.
YÜKSEK: Aynı NexusId'li kartlar resmi atlıyor -> paylaşsın; log Cached() da yazsın.
YÜKSEK: Yabancı dilli çeviri modları çevriliyor (Advisor:58,74) -> atla.
ORTA: BSA metin kontrolü yok (Advisor:127); NV yedeklerinde Türkçe kopya; Credits.txt orijinali kayıp; önbellekte oyun ayrımı yok.
DÜŞÜK: Soruya dönen cümleler (78), yer adları çevrilmemiş (~900), Nexus .none işareti oturum hatasında yazılmıyor, "Font yaması kapalı" yanlış log, FO4 yanlış çeviriler (Courser->"Daha kaba").

## 2026-12-22 Menü yazıları + mod kapsamı + arayüz turu
YAPILDI:
- Fallout 3 / New Vegas / Oblivion: exe içindeki varsayılan menü yazıları (Oblivion ~830, FO3 ~1180, NV ~1160) ve Oblivion `menus\strings.xml` (268 satır) artık taranıyor. Elle hazırlanmış karşılıklar: `dictionaries/gamebryo_ui_tr.txt` (anahtar + İngilizce metnin özeti + Türkçe). Çıktı: `AetherTR_Arayuz.esp`; kurulumda plugins.txt'ye eklenir (yedekli), oyunda önceden olan aynı adlı eklentinin diğer satırları korunur.
- Hiç taranmayan alanlar eklendi: NV etkileşim yazısı (XATO), VATS özel saldırı adı (VANM), düşük beceri diyalog seçeneği (TDUM), FO4 KYWD/FLST/SCOL adları.
- Oblivion `fonts\` klasörü kurulumda atlanıyordu (Türkçe harfler kutucuk çıkardı) -> kuruluyor.
- Mod seçimi: kategori (ENB, iskelet, animasyon, araç) artık tek başına atlatmıyor; yalnızca betik genişletici/altyapı, başka dilin çeviri paketi, zaten Türkçe olan ya da hiç yazısı olmayan mod atlanır. Eklentisiz menü modları ve yarım çevrilmiş modlar da çevrilir.
- Portal: renkler ilk çizimden önce hazır, görünmeyen kart resimleri artık çözülmüyor, küçük pencerede alt sıra kesilmiyor. FO3 camgöbeği, NV turuncu, Oblivion siyah deri + altın, Remastered kor kızılı; düğme biçimleri ayrı. Oblivion kartında iki sürümün kendi kapağı var.
- Oyun Sağlığı ekranındaki İngilizce iletiler Türkçeleşti.

AÇIK KALANLAR:
1. Menü yazıları oyun içinde gözle doğrulanmadı (çıktı dosyaları ve testler doğrulandı). FO3 ve Oblivion'da "Oyunu Çevir" bir kez yeniden çalıştırılmalı.
2. NV karavan oyunu, Oblivion simya ve FO3 kilit açma ekranlarında menü XML'ine gömülü birkaç yazı (Raise, Accept, Exit, Cards in Deck...) taranmıyor; oyun çoğunu GMST ile değiştiriyor olabilir, oyunda bakılacak.
3. NV'de MCM kullanan modların derlenmiş betik (SCDA) içine gömülü menü yazıları çevrilmiyor; betik bozulma riski var.
4. Skyrim / Fallout 4 exe varsayılan GMST'leri denetlenmedi (bu oyunlarda menü yazıları Interface\Translate dosyasından geliyor).
5. Fallout 76 ve Oblivion Remastered çevirisi programda bilerek kapalı (çevrimiçi/hile koruması; Remastered metinleri Unreal .locres içinde). Açılması ayrı iş.
6. Vortex, plugins.txt'yi kendisi yeniden yazabilir; o zaman AetherTR_Arayuz.esp Vortex'in Eklentiler sekmesinden açılmalı.
7. FO3/NV'de gevşek yazı tipi dosyaları için Fallout.ini'de `bInvalidateOlderFiles=1` gerekir; Vortex bunu açıyor, program henüz denetlemiyor.
8. Resme gömülü yazılar (NV yasal ekranı, bazı afiş ve yükleme dokuları) çevrilemez; ayrı görsel düzenleme ister.
9. Önceki listeden sürenler: mod çakışma raporu, çöken oyunda şüpheli mod tespiti, mod sürümü <-> oyun sürümü uyarısı, FO76 Quick Configuration, yapay zekâ bağlantısı, sürüm notları içeriği.
- Açılış ve oyuna giriş: sözlük kurulumu ve mod taraması arka plana alındı (15 MB dış sözlükle arayüz ~3,8 sn donuyordu, şimdi ~0,2 sn).

### Menü yazılarının kutuya sığması (2026-12-22)
- Skyrim bekleme ekranındaki tarih kutudan taşıyordu: "PM" → "ÖĞLEDEN SONRA", " of " → "ile ilgili". Artık "24. Son Cemre", "ÖS".
- Skyrim/Fallout 4 menü yazıları (GMST ve `$` anahtarları) da `dictionaries/gamebryo_ui_tr.txt` içindeki kısa karşılıkları kullanır.
- `MenuTextFitter`: sınır İngilizce uzunluk × 1,35 + 3 harf. Bilinen uzun kalıplar kısaltılır; metin kesilmez, fonta dokunulmaz.
- Metin tablosu yazılırken baştaki/sondaki boşluk korunur; aksi halde oyun sözcükleri yapıştırıyordu.
- Kalan: sınır harf sayısına göredir, gerçek kutu genişliği ölçülmez. Mod menülerinde yalnızca kalıp kısaltması çalışır.

### Oyun içi mod menüleri, harf düzeni, eksik modlar (2026-12-22)
- `MenuJsonCodec`: `MCM\Config\<Mod>\config.json` (MCM Helper, Fallout 4 MCM) ve `SKSEMenuFrameworkStrings*.json` hiç taranmıyordu → çevriliyor. Yalnızca görünen metin değişir; `$ANAHTAR` ve metin olarak saklanan seçenekler ellenmez.
- SKSE Menu Framework Türkçe harfleri `EnableTurkish = true` olmadan yüklemez; çeviriyle birlikte açılır.
- `TurkishSpelling` / `TextPolisher`: düşmüş Türkçe harf onarımı, yarı İngilizce hafıza satırlarının atılması, kaynağı zaten Türkçe olan modun İngilizceye dönmemesi, büyük/küçük harfin İngilizce düzenine uyması. Ders: ünlü uyumu "-abil-", "-ki" ve "saat/dikkat/metal" gibi kelimelere uygulanmaz.
- `MissingModFinder`: modların istediği ama bulunmayan ana dosya, betik genişletici ve Address Library listelenir (Mod Kütüphanesi → Eksik modlar). İndirmeyi kullanıcı onaylar, kurulumu mod yöneticisi yapar.
- Hata: oyun değiştirilirken eski oyunun mod listesiyle çeviri başlatılabiliyordu; Skyrim'in 147 dosyası Fallout 4 Data'ya yazılmıştı. Artık liste oyunla eşleşmiyorsa başlatılmaz, başka oyunun eklentisi de yazılmaz.
- Kalan: mod sesi tamamlama / Türkçe dublaj (sonraki iş). DLL içine gömülü (JSON/TXT kullanmayan) mod menüleri çevrilemez.

### Eksik sesler (2026-12-22)
- `VoiceCompletion`: sessiz mod satırları oyunun kendi kayıtlarıyla tamamlanır (Skyrim SE). Dosya adı kuralı: görev+konu 25 harfi geçerse görev 10'a, konu kalan yere kısalır; kural Skyrim'in ses arşiviyle sınandı.
- Ders: konuşmanın görevi ana oyundaysa görev adı ana dosyadan okunur, yoksa ses dosyası yanlış ad alır.
- Kalan: oyunda kaydı olmayan cümleler için yapay ses; Fallout oyunları.

### Logo, bildirim ve menü çizgileri (2026-12-22)
- Bitiş bildirimi ve müziği yalnızca ekranda açık oyun için çalışıyordu; artık her iş kendi bildirimini alır. Müzikler `CompletionSoundQueue` ile sırayla çalar, üçü birden biterse tek ortak ses.
- Ders: New Vegas ve Oblivion sesleri diğerlerinin onda biri kadar kısıktı; ses yüksekliği çalarken eşitlenir.
- Geç biten tarama, portala dönülmüşken eski oyunun temasını geri getiriyordu; portal açıkken oyun teması uygulanmaz.
- Ders: yuvarlak köşeli kartın içindeki gölge katmanı da yuvarlak olmalı, yoksa köşede çerçeve çizgisi kopar.

### Kapaklı kartlar, oyun temaları, canlı Fallout 76 görselleri (2026-12-22)
- Giriş kartlarının hepsi sürüm başına kendi kapağını gösterir; kapağa basmak düğmeye basmakla aynıdır.
- Fallout 76: Steam'deki son duyuruların geniş görselleri açılışta ve 3 saatte bir denetlenir (`SyncOnlineEventArtAsync`), oyun kapağı 12 saatte bir. Bakım duyuruları atlanır; internet yoksa eldekiler kalır.
- Fallout 3 gri yeşil, New Vegas neon ışıklı. Üst çizgi oyun renginde kayar.
- Ders: WPF aynı adla yenilenen resmi bellekten eski gösterir; `IgnoreImageCache` gerekir.

### Görev başlama yazılarında küçük kalan "ı" (2026-12-22)
- Kök neden: Skyrim `hudmenu.swf` `ShowNotification`, `quest_journal.swf` ve `statsmenu.swf` yazıyı `toUpperCase` ile büyütür; "ı" küçük kalır, "i" noktasız büyür.
- Düzeltme: Skyrim'de görev, yetenek ve yetenek özelliği adları (QUST/AVIF/PERK FULL) `TextPolisher.Capitals` ile Türkçe büyük harfle yazılır. Mod defteri sürümü 4.
- Açık: "KEŞFEDİLDİ" yer adları ve eşya kartı başlıkları da büyütülür. Bunlar haritada/listede normal harfle de göründüğü için değiştirilmedi.
- Fallout 4: görev bildirimi büyütülmüyor; yalnız düğme ipuçları, taşınabilir kap adı ve seviye ekranı (`GlobalFunc.SetText`) büyütülüyor, oyunda denetlenmedi. FO3/NV/Oblivion denetlenmedi.

### Nexus çeviri araçları incelemesi: Plugin / Dialogue Auto Translator (203849, 204122) (2026-12-22)
- İkisi de hazır çeviri değil, oyun içinde çalışan çevrimdışı çeviri aracı (Bergamot + Mozilla Firefox modelleri). Türkçe paketi yok; "English" paketi metni İngilizceye çevirir.
- Kapsam: Plugin aracı 22 kayıt türünde yalnız FULL/DESC okur, ESL ve metni ayrı tabloda duran eklentileri atlar. Bizim `RecordSubrecordRules` hepsini zaten kapsıyor; eklenecek alan çıkmadı.
- Risk: Dialogue aracının dil algılama kuralı kurulu Skyrim Türkçe altyazılarında 34.164 satırın 241'ini İspanyolca/Portekizce/İtalyanca sanıyor ("ele", "ya", "ç"). Kural Python'a aktarılarak ölçüldü, oyunda denenmedi. Türkçe yamayla birlikte kullanılmamalı.
- Denendi, eklenmedi: Mozilla'nın en-tr modeli (tiny, 17 MB, MPL-2.0). 300 Skyrim satırı 2,9 sn, 138 MB RAM; hızlı ama kalitesi yetersiz. Anlam tersine dönüyor ("I hope it was worth it" -> "Umarım buna değmez"), adlar bozuluyor ("Hallowed Elven War Axe" -> "Cadılar Bayramı Elven Savaş Baldası", "Solitude" -> "Kelilik"), bazı eşya adları İngilizce kalıyor, 300 satırın 10'unda etiket denetimi geçmiyor (font face -> font yüz). Daha büyük bir en-tr modeli çıkarsa yeniden bakılabilir.

## 2026-12-22 — Yanlış anlamlı kelimeler, anlatım profili, modların kaynağı
- **Anlatım profili hiçbir şey yapmıyordu:** yalnız DeepL bağlamına gidiyor, önbellek kapsamını değiştirdiği için de her şeyi baştan çevirtiyordu. Artık çeviriden sonra `NarrationStyle` uygular (konuşma, kitap, not, terminal, görev); kapsam profilden bağımsız.
- **Modlar oyunun kendi Türkçesini kullanmıyordu:** aynı satır oyunda varsa (`LoadReference`) o alınır; yalnız harf büyüklüğü farklı satır da eşleşir. Oyunda Türkçesi olan özel ad (Tekgöz Olaf) oyundaki gibi yazılır.
- **Sözlük oyunla çelişiyordu:** Riften=Vadiyurt gibi 150 kadar terim oyunun kendi satırlarında sayılarak düzeltildi. Yeni terim eklerken önce oyun metninde kaç kez hangi karşılıkla geçtiğine bak.
- **Yanlış anlam onarımı (`SenseRepair`):** Staff→personel, ward→koğuş, Vault→kasa, stock→stok, VATS→KDV. Kural İngilizce kaynağa bakar; ek `TurkishInflector` ile yeni kelimeye uydurulur. Uzun metinde yalnız oyuna özgü terimler değişir.
- **Yeniden çevrilen modun kaynağı eski Türkçemizdi:** düzeltmeler modlara hiç ulaşmıyordu ve "ZATEN TÜRKÇE" diye atlanıyordu. `ModOriginalSession` çeviri süresince yedekteki orijinale döner; yazılmayan dosyaya eski Türkçesi geri konur.
- **Plugin/Dialogue Auto Translator incelemesi:** okudukları alanlar bizim okuduklarımızın alt kümesi. Tek alınan fikir: hâlâ kaynak alfabesinde dönen çıktının reddi.
- **Bilinen sınır:** genel cümle kalitesi hâlâ motorun çevirisidir ("Hayat Musluğu" gibi mecazlar kaçabilir); kural listesi yalnız bilinen yanlışları yakalar.

## 22.12.2026 (akşam) – Fallout 4 çökmesi ve kayan zeminler
- **Red Rocket / Dogmeat çökmesi:** `po3_FloatingSubtitlesF4.dll` 1.1.7 (Nexus 103153), oyun 1.11.240. Günlüğü köpeğin ilk altyazısında kesiliyor; aynı şikâyet mod sayfasında da var. Eklenti `.dll.kapali` yapıldı (oyun + Vortex staging). Oyunda yeniden denenmedi.
- **Kayan yeşil zemin:** 19.12 ekran görüntülerinde düzgün, 20.12'den sonra kayık. Aradaki fark `bFull Screen=1` (exclusive). Bu kipte `HUDGlassFlat.nif` 1920 yerine 1876 piksele çiziliyor (menü resminde x=22 ve x=1898 kenarları görünüyor). Çözüm: `bFull Screen=0`, `bBorderless=1` -> `SubtitleSettings.AlignFallout4Backgrounds`. SWF/NIF'e dokunma.
- FO3/NV `sDefaults`: "Varsayılanlar" düğmeye sığmayıp "Geri" ile çakışıyordu -> "Sıfırla".
- Google çevirisi araya U+200B koyabiliyor (oyunda kutucuk): son adımda tüm görünmez karakterler temizleniyor.
- İki takipçi modu birlikte kurulu (EFF 2.22 + Unlimited Companion Framework): ikisi de `followersscript.pex` işine karışır; çökme sürerse ilk bakılacak yer.

## 23.12.2026 – Oblivion: topluluk yamaları ve menü yazıları
- **Kaynak yamalar (Nexus 50761, 2021):** GOTY ve Deluxe `TurkceYama.esp` bayt bayt aynı; Deluxe yalnız ek paket .esp'lerini de getirir. Deluxe, Oblivion Remastered (2025) değildir. Metinler yalnız kullanıcının kendi bilgisayarındaki çeviri hafızasında (`community-tm`), depoya konmaz.
- Yama özel harf düzeni kullanır: í=ı, ñ=ş, è/ò=ğ, Í=İ, Ñ=Ş, È=Ğ. Resmî olmayan yamaların (UOP/USIP) Türkçesi normal cp1254.
- **Türkçe Windows'ta `RegexOptions.IgnoreCase`:** "I" ile "i" eşleşmez; `<IMG>`, `<DIV>` etiketleri tanınmıyor, 277 kitap reddediliyordu. İngilizce/teknik kalıplarda her zaman `CultureInvariant` ekle.
- **Kitap düzeni (`TagProtector.TrustBookLayout`):** çevirmen satır sonu, hizalama ve süslü harfi değiştirebilir; yalnız bunlar farklıysa çeviri kabul edilir. Sonraki yazım düzeltmesi metni değiştirince güven kayboluyor, kitap İngilizceye dönüyordu; artık asıl metin de hatırlanır.
- **Köşeli parantezli notlar** ("[Sigh.]"): çevirmen atınca satır İngilizce kalıyordu, düzeltildi.
- **Düğme genişliği (kingthings_regular):** button_long 177, button_short 109, button_xtralong 255 piksel. "Varsayılanlar" 226 -> "Sıfırla" 104. "Dön" -> "Geri". `sSkillLevelMaster` "Ana Ses" -> "Usta".
- **Oblivion Remastered:** yalnız algılanıyor, çevirisi kapalı (.locres/.pak desteği gerekir).

## 23.12.2026 – Skyrim: takipçi (Lydia) menülerinde ve betiklerde İngilizce kalan yazılar
- **Nerede:** Immersive Citizens takipçi seçme kutusu (Aela, Lydia… "Cancel/Disable"), Nether's Follower Framework ("Wait/Follow", "[Back]", "has learned"), SimpleRelationships, Skyrim Cheat Engine, DSer Archery, Serana Dialogue Add-On.
- **Nedenler:** "Kelime/Kelime" dosya yolu sanılıyordu; köşeli parantezli düğme motor etiketi sanılıyordu; parçalardan kurulan betik cümleleri atlanıyordu; aynı adlı betikte yükleme sırası yerine alfabeye bakılıyordu.
- **Betik çözümlemesi (`PexFileCodec.ObjectFlow`):** birleştirilen parçalar, liste dizileri, fonksiyon parametreleri izlenir. Bir değer veriye (karşılaştırma, kayıt, başka betik) ulaşıyorsa dokunulmaz. MCM `Pages` yalnız `OnConfigOpen` içinde yeniden kuruluyorsa çevrilir (kayıtlı oyunda eski ad kalırsa sayfa açılmaz).
- **Elle yazılmış karşılıklar:** `dictionaries/betik_yazilari_tr.txt` (İngilizce<TAB>Türkçe, `vmad:` = eklentiye gömülü MCM adı).
- **Betik kaynağı:** Data'daki gevşek betik arşivdekini ezer. Eskiden yalnız arşiv okunuyor, çeviri gevşek dosyanın üstüne yabancı sürümle yazılıyordu (`cwscript.pex`: 148.968 baytlık yeni sürüm yerine eskisi). Artık kaynak, geri alınmış gevşek dosyadır. Mod yöneticisi klasörü olmayan modların Data'daki betikleri de eklentide geçen adlarından bulunup çevrilir.
- **Bilerek bırakılanlar:** kişi/yer adları, ses ve ejderha dili satırları, `$` anahtarları (karşılığı Türkçe dosyada), sr_core geçmiş metinleri (oyuncuya gösteren yer bulunamadı).
- **Eşya, kişi ve menü adları:** çeviri hizmeti bazı adları İngilizce geri veriyor ("Sticker - NCR", "Cape - Talos", "ITO LOCKER"), bazılarını yanlış anlıyor (Solitude -> "Yalnızlık", Buckler -> "Toka"). `ad:` satırları her şeyden önce uygulanır; "Spell Tome: X" ve "Scroll of X" aynı karşılığı kullanır.
- **Bozuk bayt (`LenientUtf8`):** bazı modlar UTF-8 dosyaya Windows-1252 kesme işareti yazıyor; satır "I�ve" diye okunup çevrilmeden kalıyordu (NukaWorldPlus görev günlüğü). Yalnız geçersiz baytlar 1252 olarak okunur, çevrilmeyen adlar da düzgün baytla yazılır.
- **`[SURV=…]`:** hayatta kalma kipinin eşya açıklaması; etiketin içi oyuncuya gösterilen cümledir, artık çevrilir.
- **Fallout tuş resimleri (`&sXBDPadRight;`):** korunmuyordu, "Right" çevrilip `&sXBDPadSağ` oluyordu (FNV Mod Yapılandırma Menüsü). Artık etiket sayılır. `<<Başlık>>` ise etiket değil, okunan yazıdır.
- **FNV Weapon Mods Expanded:** 300 silah parçası elle adlandırıldı ("Satır: Silikon Kabza"); not listeleri aynı adları kullanır.
- **Uzun notlar:** 12.000 karakterlik silah listesi çeviri hizmetini dakikalarca oyalıyordu. Yinelenen satır bir kez sorulur, bozulan toplu istek ikiye bölünür (5+ dakika -> 73 sn).

## 23.12.2026 – Atlanan diyaloglar, kutucuk çıkan notlar, bozuk cümleler
- **Atlanan mod diyalogları (Lucia, "I could adopt you…"):** HearthfireMultiKid ve kinggathcreations_fev metin tablolarını kendi BSA'sında taşıyor. Tablo çevriliyor ama Data\Strings altında eskisi olmadığı için kurulmuyordu. `ModInPlaceWriter.Plan` artık arşivdeki tabloyu gevşek dosya olarak ekler; kaldırınca silinir.
- **Denetim dersi:** yalnız eklentiye gömülü metne bakmak yetmez; `gevşek yok` olan tablolar da listelenmeli.
- **Kutucuk:** kitap yazı tiplerinde ” “ ‘ ’ … – — yoktu; eksikse eklenir. Rün yazıları (Falmer, Daedric, Dwemer) yalnız A–Z içerir, o parçalar sadeleştirilir (`ScreenTextCleaner`). El yazısında ş'nin çengeli elle çizildi.
- **Yarım çeviriler:** içinde tek İngilizce sözcük kalan satır artık kabul edilmez (`HasStrayEnglishWord`). `{…}` seslendirme notları ekranda görünmediği için sayılmaz.
- **Kurulu oyunun onarımı:** `InstalledTableRefresher` (Skyrim, Fallout 4 tabloları) ve `InstalledPluginTextFixer` (New Vegas, Fallout 3, Oblivion; `kurulu:` satırları) düzeltmeleri oyunu yeniden çevirtmeden uygular. Oyun açıkken yazmaz.
- **`yama:` satırları:** uzun metinde yalnız hatalı parçayı düzeltir (`yama:İngilizce parça|yanlış Türkçe<TAB>doğrusu`).
- **Oblivion "Dokuzlar" gibi mod/yama metinleri:** `and içmek` yemin etmektir, İngilizce "and" sayılıp düzeltilmemeli.
- **Program kapatılınca modların İngilizceye dönmesi:** yeniden çeviri sırasında mod dosyaları geçici olarak orijinaline döner (`ModOriginalSession`). Pencere kapatılınca otomatik iş durdurulmuyor, Türkçesi geri konmuyordu. Artık kapanışta ve oyun açılınca hemen geri konur; çökme/elektrik kesintisi için kopyalar `ModBackups\_cevrim_surerken` içinde tutulur ve sonraki açılışta uygulanır.
- **Çok satırlı `ad:` satırları:** kayıtta satır sonu `\r\n` ise karşılık güvenlik denetiminden geçmiyordu; satır sonu düzeni artık korunur.
- **Kitap kapakları (`BookCover`):** kapak satırları tek tek çevrilince "ile / Sert Gamboge" gibi anlamsız kapaklar çıkıyordu (424 kapaktan 378'i). Kapak artık İngilizce düzeninden kurulur; başlıklar `dictionaries/kitap_kapaklari_tr.txt` içinde.
- **Modun taşıdığı oyun metni (`UseInstalledGameTexts`):** modlar oyunun kitap ve konuşmalarını kopyalayarak taşıyor (Book Covers Skyrim, resmî olmayan yama). Bunlar yeniden çevrilmez, kurulu oyunun Türkçesi kullanılır; hem hızlanır hem de İngilizceye düşmez.
- **Yarım İngilizce başlıklar (23.12):** Fallout 4 terminal başlıkları ("Security System Status") ve Skyrim yetenek satırları ("derecesi by %60") atlanmıştı; ~380 elle yazılmış `ad:`/`yama:` satırıyla düzeltildi. `yama:|yanlış` biçiminde İngilizce koşulu boş bırakılabilir.
- **Yarım çevirileri makineye yeniden sormak denendi, bırakıldı:** kişi ve yer adlarını ("Jun Long" → "Haziran Uzun") ve ejder dilini bozuyordu. Bu tür satırlar elle yazılır.
- **Anlamsız karşılıklar (`FalseFriends`):** makine V.A.T.S. için "KDV", Disabled için "Engelli", invulnerability için "güvenlik açığı" yazıyordu; İngilizcesine bakılarak düzeltilir. Tarama: kurulu metinleri dök, cümle cümle İngilizce oranına bak (uzun kitapta tek İngilizce cümle de yakalanır).
- **Vegas resimli yazılar (24.12):** Vit-o-Matic, form, Pip-Boy ve yükleme ekranı yazıları DDS resminin içindedir. `TextureTextLocalizer` yalnız yazılı bölümü değiştirir, `GamebryoMenuLocalizer` kurar. SPECIAL adı ve S P E C I A L harfleri aynen kalır; Türkçe harf uydurulmaz.
- **Sığmayan seçim kutusu:** ana menüde "Hayır" kesiliyordu; onay kutusunun kaydırması ve kırpması XML'de düzeltilir (`WidenConfirmBox`).
- **Ek uyumu (`NameSuffixFixer`):** yabancı adın eki okunuşa göre yazılır (Caesar'ın, NCR'nin, 3'te). Okunuş `ek:Ad<TAB>son hece` satırındadır; listede olmayan ada dokunulmaz.
- **Ad kayması (`FalloutTermUnifier`):** Vegas/Fallout 3'te grup, yer ve rütbe tek karşılıkla geçer (`terim:`, `unvan:`). Yeni ad eklenince İngilizcesi satırda aranır.
- **Açılı ayraç:** `<Say nothing.>` ve `<sigh>` etiket sanılıp İngilizce kalıyordu. Notlar `ses:` satırlarından çevrilir (`AngleNotes`).
- **Tek bozuk önbellek turu:** Vegas'taki yarım İngilizce adların çoğu 21.12 16:00 çevirisinden geliyordu. Yeniden çeviriden önce önbellekteki bozuk satırlar silinmeli; yoksa aynı hata geri gelir.
- **Fallout 76:** çevrim içi oyun olduğu için dosyaları elle değiştirilmez; topluluk yaması yalnız bu bilgisayarda çeviri belleği olarak kullanılır, depoya konmaz.
- **Yama oyunda kalır (`PatchGuard`, 24.12):** Vortex, MO2, Quick Configuration ya da Steam dosyayı İngilizceye çevirir veya silerse Türkçesi 30 saniyelik denetimde geri konur; bu programların açık ya da kurulu olması gerekmez. Kaynak, yedek listeleri ve `PatchGuard\kopya` içindeki kopyalardır.
  - Güncellenen ya da kaldırılan moda, oyun açıkken hiçbir dosyaya dokunulmaz. Bilerek kaldırılan yama geri gelmez (`geri_alindi.txt`).
  - Kurulu dosyayı sonradan düzelten her kod yedek listesine yeni özeti yazmalı (`PatchGuard.RecordRewrite`); yoksa dosya "yabancı" sayılır. Oblivion'da 4 dosya böyle kalmıştı.
  - Fallout 76'ya program yama kurmaz; koruma yalnız orada zaten Türkçe olan `Data\strings` dosyası içindir ve Quick Configuration'da kapatılan mod geri konmaz. Diğer oyunlar Vortex/MO2 iledir.
- **Mod kütüphanesi kartları (24.12):** resimler ve özetler diskteki kopyadan açılır, "Yenile" gerekmez. Türkçe ad ve kısa özet `dictionaries/mod_kartlari_tr.txt` içinde; listede olmayan modun özeti Nexus açıklamasından kendiliğinden çevrilir. Eksik mod ve eksik ses düğmeleri yok, iş otomatik.
- **Yazım yanlışları (`SpellingFixer`):** kurulu topluluk yamalarında binlerce harf hatası vardı ("varmı", "Çilginlik"). `yazim:yanlış<TAB>doğrusu` satırları sözcüğün tamamını değiştirir. Satır eklerken geçtiği cümleye bak: "azız", "asama", "kursunlar" doğru sözcüktür; "marus" → "maruz", "Marcus" değil.
- **Fallout 4 adları:** `terim4:` satırları (Elmasşehir, Komşuköy, Hortlak, Silahşor, Parlayan Deniz ...). Tamlama olan karşılığın sonuna `*` konur; yoksa "Yengeçleriye" gibi yanlış ek çıkar. Soru eki de yeni ada uyar.
- **İnternet kesilince İngilizce kalan satırlar:** onarım yine de "bitti" sayılıyordu; Fallout 4'te 180 terminal yazısı böyle kalmıştı. İşaret artık `imza#deneme` olur, sonraki açılışlarda en çok 4 kez yeniden denenir.
- **Uygulanmayan `kurulu:` satırı:** `<...>` notunun karşılığı `ses:` tablosunda yoksa güvenlik denetimi satırı sessizce reddeder. `CuratedScriptTexts_AreSafeAndTurkish` testi böyle satırları listeler.
- **Kapalı eklentiler (`PluginAutoEnabler`, Rust `src/aether_eklenti`):** 30 saniyede bir `plugins.txt` denetlenir, kapalı ESM/ESP/ESL açılır (Ayarlar'dan kapatılır). Vortex bu dosyayı izler; ilk satırdaki "Automatically generated by Vortex" kalırsa değişikliği sormadan listesine alır, silinirse uyarı penceresi açar. Gereken dosyası eksik eklenti açılmaz, oyun açıkken ve Fallout 76'da dokunulmaz.
- **Rattle:** derleyicisi yalnız x86-64 Linux programı üretir ve kendi sayfasında gerçek kullanım için önerilmez; Windows programına eklenemez. Yerine Rust kullanılır, işlevlerin sözleşmesi (`requires` / `ensures`) açıklama olarak yazılır ve testle sınanır.
- **"Modları Çevir" çalışmıyor sanılıyordu (24.12):** dosyalar yazılıyordu ama sonuç "OYUNA KURULMADI" diyordu; mod çevirisi yerinde yazıldığı için bu ileti yalnız oyun yamasına aittir. Oyun açıksa iş bekletilir, kullanıcıya söylenir, oyun kapanınca 30 saniye içinde başlar.
- **Hep yeniden sorulan satırlar:** denetimin şüpheli bulduğu satırlar önbelleğe girmediği için her çalışmada baştan soruluyordu. Bütün aşamalardan geçen son hâl `yerlesik1|yıl-ay|...` kapsamında saklanır (`RememberSettled`); satırların çoğu aynen kaldıysa (internet kesintisi) değişmeyenler yazılmaz.
- **Mod sesleri:** ses tamamlama internete ve otomatik çeviri ayarına bağlı değildir, koruma turunda ve "Modları Çevir" sonunda çalışır. Aynı cümlenin kaydı yoksa benzer cümleyi koymak anlamsız konuşma üretir (43.600 kayıtla denendi); kalan satırlar yalnız yapay sesle tamamlanabilir.
- **Yapay ses (`VoiceSynthesizer`, 24.12):** kaydı olmayan satırlar Piper + LibriTTS-R ile İngilizce okunur; oyuncu sesi taklit edilmez, ses tipine perde ve tını ölçümüyle yakın 15 hazır ses eşlendi. Klipler `Ses\hazir` içinde saklanır, aynı klip ses tiplerine sabit bağlantıyla verilir (yer kaplamaz). Oyun açıkken klipler tek işlemle hazırlanır, `Data`'ya oyun kapanınca yazılır.
  - Oyunun biçimi: FUZ içinde xWMA, 44,1 kHz tek kanal, 4000 bayt/sn, blok 1487. Windows'un WMA kodlayıcısı aynısını üretir; `dpds` tablosu çözücüden bir kare (2048 örnek) ileri yazılır.
  - Koşulun "kime bakıyor" alanı (CTDA 20. bayt) 0 değilse koşul oyuncuyadır; konuşanın sesi ondan çıkarılmaz ("Efendim" / "Hanımım" satırları).
- **Ek hikâye (`StoryMod`):** `AetherHikaye.esp` kodla üretilir, ESL işaretlidir. Başta çalışan görev `Seq\*.seq` dosyasında yazmazsa konuşma eski kayıtlarda görünmez.
- **Performans Merkezi (24.12, `Core/Performance`):** her değişiklik önce `Performans\` altına yedeklenir ve geri alınır. Yalnız oyunun kendi başlatıcısının yazdığı anahtarlar değişir; oyunun yazmadığı anahtar eklenmez. FPS ölçümü PresentMon'un yöntemidir (ETW), oyuna kod sokmaz ama Windows yönetici izni ister.
- **Yapay ses oyunu yavaşlatıyordu:** Piper oyun açıkken işlemcinin %60'ını kullanıyordu. Oyun açıkken tek işçiyle ve yalnız son iki iş parçacığında çalışır (`Start(gentle)`).
- **Fallout 76 "LOOKUP FAILED" (`OnlineTextTable`):** nedeni bozuk mod değil, eski metin tablosudur. `Data\strings` içindeki ya da mod arşivindeki tablo oyunun güncel tablosunun önüne geçer; güncellemeyle gelen kimlikler onda yoktur (24.12'de 49.188 satır). Yalnız eksik kimlikler eklenir, kimlik sırası korunur; ini ve .ba2 dosyalarına dokunulmaz.
- **Game Optimizer (24.12):** eski adı Performans Merkezi. Renk ve arka plan alttaki şeritte seçilen oyundan gelir (`ApplyColour`). Çarkın katmanları (`NeonDial`) önbelleğe bir kez çizilir, yalnız döndürülür. Sahte "+%23 hızlandı" gibi sayılar yazılmaz; yalnız yapılan ayarın sayısı gösterilir. Bellek boşaltma ve hız aşırtma eklenmedi: ilki oyunu takıltır, ikincisi donanımı riske atar.
- **Fallout 4 takılması (24.12):** nedeni yaklaşık 58 GB'lık HD doku paketiydi (`DLCUltraHighResolution`); 8 GB ekran belleği ister, kart 4 GB. `TexturePack` arşivlerin adını `.aether_kapali` yapar, boş .esm yerinde kalır (kayıt uyarı vermez). Steam "bütünlüğü doğrula" ya da bir oyun güncellemesi paketi yeniden indirebilir. Dengeli, oyunun kendi Medium.ini değerlerine yakındır.
- **Kare ölçümü C++ + Rust (24.12, `src/aether_eklenti`):** Windows olaylarını C++ (`cpp/olcum.cpp`) sabit boyutlu kuyruğa yazar, hesabı Rust (`kare.rs`) yapar, C# yalnız sonucu okur. `build.rs` ek paket indirmeden `cl` ile derler; derleyen bilgisayarda Visual Studio C++ araçları gerekir. Toplu iş dosyası `.\derle.bat` diye çağrılmalıdır; yalın ad bazı bilgisayarlarda bulunmaz.
- **Önce / sonra (`PlaySessions`):** en az 3 dakikalık oturumlar `Performans\<Oyun>\oturumlar.json` içinde tutulur. FPS ölçülmediyse sayı uydurulmaz, boş kalır. Öneri ölçüme göre yalnız aşağı iner (45 FPS altı, en yavaş anlar 28 altı ya da dakikada 6 takılma); başka ekran kartıyla yapılmış ölçüm sayılmaz.
- **Önizleme görüntüleri testlerle aynı anda alınmaz:** işlemci doluyken geçişler bitmeden çekiliyor, pencere görünmüyor.
- **Oyuna göre ayar (25.12, `GameNeeds`):** gereksinimler Steam sayfalarından alındı; New Vegas ve Oblivion için önerilen sistem yayımlanmamış, boş bırakıldı. 8 GB eşiği yayıncının değil programın eşiğidir (resmî önerilen 3 - 4 GB). Eski oyunlarda kartın gücü değil belleği belirler.
- **Ayarlar dışarıdan değişebilir (25.12):** Dengeli yazılan Skyrim ve Fallout 4 dosyaları ertesi gün çok ağır değerlerle bulundu. Program bunları yazmıyor; o sırada NVIDIA App ve Vortex açıktı, hangisinin yazdığı kanıtlanmadı.
- **Oyun başlatma (25.12, `GameLauncher`):** Vortex'in "oyunu başlat" komutu dışarıdan çağrılamaz; Vortex modları oyun klasörüne koyup script yükleyicisini çalıştırdığı için aynı dosya doğrudan açılır. MO2 `moshortcut://Kurulum:Ad` ile çağrılır. Steam kapalıyken script yükleyicisi çalıştırılırsa Steam oyunu eklentisiz yeniden açabilir; önce Steam oturumu beklenir. 4 GB yamalı New Vegas NVSE'yi kendisi yükler. MO2 yolu yalnız otomatik testle denendi, bu bilgisayarda MO2 yok.
- **İngilizce kalan tarayıcısı (25.12, `RemainingEnglishScanner`):** `PluginScanner` metni özgün arşivden okur; oyun ise `Data` içindeki gevşek tabloyu gösterir, denetim gevşek kopyaya bakmalıdır. Türkçe harfi olmayan Türkçe satırlar ("Teskin Etme") hafızayla eşleşince İngilizce sanılıyordu; sözcüğün çevirilerde geçme oranı ayırır. "İçinde İngilizce sözcük" listesinin bir kısmı özel addır, kendiliğinden düzeltilmez. FO3, NV ve Oblivion menüleri exe içinden okunduğu için sayılmaz.
- **Dağların üstündeki bulanık düzlükler (25.12, Skyrim):** `uLargeRefLODGridSize` 5'ten büyükse, modların değiştirdiği büyük kayaların uzak kopyası asıl kayanın üstünde kalır (bilinen motor hatası). Ayar her seçimde 5 yazılır. En olası neden budur; oyunda gözle doğrulanması kullanıcıya kaldı.
- **Seçilen ayar korunur (25.12):** `GraphicsTuner.Keep` yalnız 5 ve daha çok satır birden değişmişse yazar; birkaç satır oyuncunun kendi değişikliği sayılır. Değerler NVIDIA App'in topluca iyileştirmesinden şüpheli, kanıtlanmadı.
- **Kalanları düzeltme (25.12, `LeftoverRules` + `LeftoverFixer`):** doğrular `dictionaries/kalanlar_tr.txt` içindedir (`=` bütün satır, `~` parça, `!` özgün kalan ad) ve yeni çevirilere de uygulanır. Yazma yedeklidir, dosya tarihi korunur, yama koruması ve mod defteri güncellenir.
- **Sekmeli menü satırları (25.12):** Fallout 4'ün `Translate_en.txt` dosyasında bazı değerlerin içinde fazladan sekme vardır; `InterfaceTextCodec.Write` bunları etiket denetiminde geri çevirir. `LeftoverFixer` sekmeleri koruyarak ayrıca yazar.
- **Core DLL'i PowerShell'den çağırırken** `null` metin boş metin olarak gider; belge klasörü açıkça verilmelidir.
- **Kardan adam (25.12, `Snowman.cs`):** yalnız gövdesi tıklanır (`HitTestCore`), altındaki düğmeler çalışır; oyun açıkken ve pencere arkadayken durur. Fare karttan çıkınca başlık değişmesin diye son oyun saklanır. Karakterler özgün çizilir; oyunların karakter, simge ve animasyonları kopyalanmaz.
- **HD kardan adam (25.12, `tools/KardanCizim`):** parçalar üç boyutlu hesaplanıp `Assets/Snowman` altına PNG yazılır (yaklaşık 15 sn, ek paket yok); program yalnız bu parçaları birleştirip oynatır. Değişiklikten sonra araç yeniden çalıştırılıp dosyalar kopyalanır. Oyun açıkken duraklar, önizleme kipi bu kuralın dışındadır.
- **Kart tablosu (25.12, `GpuCatalog`):** güç basamakları programın kendi kaba gruplamasıdır; yayımlanmış ölçümlere (Tom's Hardware, Technical City, Notebookcheck) bakılarak yapıldı, sayılar kopyalanmadı. Dizüstü sürümleri bir basamak aşağıdadır. `GraphicsBudget` yalnız önerilen ayarda uygulanır; `Keep` aynı donanım bilgisiyle denetlemelidir, yoksa kendi yazdığını yabancı sanır.
- **Ekran belleği DXGI'den okunur (25.12):** Windows'un AdapterRAM değeri 4 GB'ta kesilir, kullanılmaz. RTX 3050 Laptop'ta DXGI, nvidia-smi ve kayıt defteri aynı sonucu (4 GB, 621.47) verdi.
- **Kendiliğinden tamamlama (25.12, `LeftoverFixer.CompleteIfChanged`):** mod ve metin dosyalarının özeti `Raporlar\<Oyun>_tamamlama.txt` içinde tutulur; değişiklik yoksa okuma yapılmaz.
- **Dil denetimi (25.12, `TurkishProofreader`, `NameSuffixFixer`):** 539 bin kurulu metin okunarak yazıldı. Sıklığa bakıp kendiliğinden harf düzeltmek güvenli değildir ("ölçmeye" → "ölmeye" önerir); yanlışlar elle seçilip `yazim:` satırı yapıldı. Yabancı adların okunuşu (`ek:`) metinlerdeki çoğunluktan çıkarıldı. "hala" yalnız teyze / yeğen geçmeyen metinde "hâlâ" olur.
- **Rün yazısı:** Daedra, Dwemer ve Falmer yazı tipli bölümlerde Türkçe harf yoktur; yazım düzeltmesinden sonra `RuneText` yeniden çalışmalıdır, yoksa kutucuk çıkar.
- **Anlam denetimi (25.12, `MeaningCheck`):** 354 bin İngilizce - Türkçe çiftte yaklaşık 40 satır işaretledi, yarısı gerçek yanlıştı. Bu yüzden yalnız ilk makine çevirisini ikinci motora gönderir; elle yapılmış çeviriyi değiştirmez. Satır kayması aramasında gerçek kayma bulunmadı, işaretlenenler Türkçeye çevrilmiş adlardı.
- **Mod nedeni arama (25.12, `ModDoctor`):** yalnız çöktürdüğü bilinen bağlara bakar (NPC_ RNAM / PKID, REFR ve ACHR NAME, LTEX GNAM); son yükleyen eklentinin kaydı geçerlidir. Çökme kaydı okuyucu gerçek bir Crash Logger dosyasıyla denenmedi, örnek biçimle test edildi.
- **Kapalı eklentiler (25.12):** `ModLedger\eklenti_durumu\<Oyun>.txt` son durumu tutar. Bir denetimde en çok 5 eklenti kapanmışsa oyuncunun seçimi sayılır; daha çoğu mod yöneticisinin işidir. Vortex açıkken `plugins.txt` dışarıdan değişirse Vortex bunu kendi listesine alır (doğrulandı).
- **Ayarlar ekranı (25.12):** satır biçimi `SettingsRow` (Header = ad, Tag = açıklama, Content = denetim). Yeni ayar bu biçimle uygun bölüme eklenir; kaydırma çubuğu içeriğin üstünde durduğu için satırlar kaymaz. `--ui-preview` her bölümü `07_ayarlar_*.png` olarak çeker.
- **İmza (25.12):** tek dosyalık exe imzalandıktan sonra da açılıyor (deneme sertifikasıyla sınandı). Çekirdek sürücüsü olmadığı için sürücü imzası gerekmez. Ayrıntı: `docs/IMZALAMA.md`.
- **Kayıt okuma (25.12, `SaveFacts`):** Skyrim SE gövdesi LZ4 bloğudur, yalnız ilk 4 MB açılır; istatistikler genel veri tablosu 1, tür 0 içindedir (adları her dilde İngilizce). Fallout 4 aynı yapıdadır, sıkıştırılmaz. Klasik Oblivion'da ölüm sayaçları dünyadaki bütün ölümlerdir, oyuncunun değil. New Vegas ve Fallout 3'te yalnız başlık okunur; Fallout 3 gerçek kayıtla denenmedi (bu bilgisayarda kaydı yok).
- **Üst şerit (25.12):** kardan adam `AddSnowman` ile başlık yazısı ve düğmeler arasındaki boşluğa konur; aralık her karede ölçülür, sığmazsa görünmez. İçerik alanını daraltmaz.
- **Address Library (25.12, `LaunchCheck`):** eklenti dll'inde `Plugins/version` yazısı varsa oyunun tam sürümüne ait .bin dosyası gerekir. ArrowArc.dll (SnipeX modu), dosya kurulu olduğu hâlde bir kez "failed to open address library file" verdi; nedeni kesinleşmedi. Mod kapatılınca oyun açıldı.
- **Önizleme:** oyun açıkken görüntüler 45 yerine 100 saniyeye çıkabilir; bütün ekranlar için `06_fallout76_modern.png` beklenir.
- **Denetlenen dil dosyaları (25.12, `CheckedLanguageFiles`):** OStim, `ONav_ENGLISH.txt` ve `OScenes_ENGLISH.txt` dosyalarının özetini `OStim\integrity\translations` ile karşılaştırır (küçük harfli dosya adı + içerik, içeriğin uzunluğu kadar baytın MD5'i). `*_ENGLISH.txt` dosyalarını ada göre okur ve ilk karşılığı kullanır; Türkçe bu yüzden `AetherTR_` önekli dosyadadır. Denetim dosyasına dokunulmaz.
- **Skyrim ana menüsü:** "YENİLİKLER" başlığı oyunun metnidir (Türkçe); altındaki haber yazıları Bethesda sunucusundan gelir, dosyalarda yoktur.
- **Kapalı modlu kayıt (25.12, `LaunchCheck.SaveWarning`):** Skyrim 1.7.104, kapalı eklentiye bağlı kaydı açarken o eklentileri kendisi açar, `Plugins.txt` dosyasını kendi başlığıyla yeniden yazar ve veriyi oyun içinde yeniden yükler (aynı kayıt SKSE günlüğünde iki kez açılmış görünür). Bu yüzden oyuncunun kapattığı mod "kendiliğinden" açılmış olur. Kayıtta kullanılan mod kapatılmamalıdır.
- **Donma dökümü:** oyun kapanmayıp donuyorsa `MiniDumpWriteDump` ile alınan küçük dökümde en çok işlemci kullanan iş parçacığının yığını, takılan .dll dosyasını gösterir.
- **Ayrı dil katmanı (26.12, `LanguageLayer`):** SKSE, `plugins.txt` sırasıyla her etkin eklenti için `<eklenti>_ENGLISH.txt` arar ve bir anahtarın ilk karşılığını tutar (SKSE kaynağından okundu; oyunda doğrulanacak). MCM Türkçesi bu yüzden OStim'den önce gelen, kendi metin dosyası ve arşivi olmayan bir eklentinin adıyla yazılır; yeni eklenti eklenmez. Dosyanın ilk satırı `; AetherTranslatorTR` işaretidir. Yükleme sırası değişince koruma turunda yeri yeniden seçilir.
- **Elle yazılmış mod metinleri (`dictionaries/mod_dilleri_tr.txt`, `ModTexts`):** bölüm = dosya adı. `{{}}` yerine kişi adı geldiği için ek yazılmaz, hedef iki noktadan sonra gelir ("elini tut: {{}}"). SKSE satırı 512 harfte keser.
- **Türkçeyi kabul yolu (`TurkishRoute`):** denetim dosyası, modun klasöründe adı integrity / checksum / md5 / sha olan ve metin dosyasının adını anan dosyadır. DLL içine gömülü denetim bulunamaz. Ayrı dosya yalnız Skyrim SE'de kullanılır; Fallout 4'te aynı anahtarın hangi dosyadan alındığı doğrulanmadı.
- **Kapsam sınırı:** OStim'in sahne JSON dosyaları `integrity\scenes` ile denetlenir ve değiştirilmez. Eklenti (.esp) ve betik metinleri ayrı katmanda değildir, yedekli olarak yerinde çevrilir.
- **Modun Türkçe kaynakları:** yalnız modla birlikte gelen `_TURKISH.txt` / `_tr.txt` ve şablon dosyaları kullanılır; Nexus'taki ayrı Türkçe çeviri sayfaları kendiliğinden aranmaz.

## 26.12.2026: Fallout 4 kare kilidi ve dizüstü ayrımı

- Fallout 4 `iPresentInterval=1` iken ekran hızını böler: 144 Hz'de 48 FPS, geciken karede 36. Kare süreleri hep 6,94 ms'nin katıysa neden budur, kartın gücü değil.
- `iPresentInterval=0` yalnız çalışan bir kare sınırıyla birlikte yazılır; 60'ın üstü bu motorda fiziği bozar. Sınır yazılamazsa oyunun satırına dokunulmaz.
- AMD ve Intel kartlarda sürücü sınırı yazılmıyor; program 60 Hz seçmeyi önerir.
- Kart adı yetmez: "RTX 3050" dizüstünde ve masaüstünde ayrı güçtedir. Masaüstü de kesintisiz güç kaynağıyla pil bildirebilir; önce kasa türüne bakılır.
- Oyun içi sonuç henüz yeniden ölçülmedi.

### Takılmanın kaynağı ölçüldü (26.12.2026, akşam)

- Oyunun gönderdiği kare ile ekranda görülen kare aynı şey değildir. Oyun 60 kare üretirken ekranda 37 kare görüldü; aradaki fark 75-100 ms süren donmalardı. Bunu yalnız masaüstü kopyalama ölçümü (`ScreenPacing`) gösterir, FPS sayacı göstermez.
- Neden: ekran doğrudan NVIDIA karta bağlı. Boştaki Intel birimi uyuyor; onu uyandıran her arka plan programı Windows'un görüntüyü birleştirmesini 80-100 ms durduruyor. Ana menüde aynı açılışta: normal 5 donma / 19 sn, birim uyanık tutulunca 0 / 25 sn, bırakınca yine 4 / 19 sn.
- Suçlu çıkmayanlar, tek tek denendi: SCSKiller, oyun kolu taraması, NVIDIA güç kipi, grafik ayarı. Oyunun işlemci işi donma sırasında kesilmiyor.
- Böyle bir dizüstünde programın kendisini Intel birimine almak ters teper; o satır artık yalnız ekran Intel'e bağlıysa yazılır.
- 60 FPS, 144 Hz ekranda 2 ve 3 yenilemelik karelerle dağılır (hafif titreme). `iPresentInterval=1` düzgün ama 48 FPS verir. 60 Hz ekran + dikey eşitleme + sürücünün 60 sınırı birlikte 33 FPS'e düşürür; sınırsız 60 Hz denenmedi.
- Düzeltme oyun içinde, uzun oturumda henüz ölçülmedi.
- Kullanıcı bilgisayardayken oyuna fare ya da tuş gönderen deneme yapılmaz; fare kendi kendine kayıyor sanılır.

## Vortex modları (26.12.2026)

- Vortex'in kurduğu modu oyun klasöründen silmek yetmez: Vortex listesi eski kalır ve sonraki dağıtımda dosya geri gelir. Açma, kapama ve kaldırma Vortex eklentisiyle (`tools\vortex`) yapılır.
- MO2 açıkken `modlist.txt` değiştirilmez: MO2 kapanırken kendi listesini üstüne yazar. Kapatılan modun eklentisi `plugins.txt`ten çıkar, aynı eklentiyi başka açık mod veriyorsa kalır.
- Vortex yalnız o an açık olan oyuna dağıtım yapar; başka oyunun modunda kullanıcıya dağıtması söylenir.

## Fallout 76 modları (26.12.2026)

- Fallout 76 Mod Organizer kullanmaz; mod listesi Quick Configuration'ın `Mods\managed.xml` dosyasındadır (`Pending isEnabled`).
- `seventysix_en` metin tablosu değiştiren mod, mod çevirisine değil oyun çevirisine aittir.
- Yalnız `.swf` içeren mod yazısını oyunun tablosundan alır; `.swf` içine gömülü yazı çevrilmiyor.
- Pencere simgesi yazı tipi harfiyle yapılırsa %125 ölçekte bozulur; piksele oturan çizgi kullanılır.

## 27.12.2026 listesi (kullanıcının istekleri, sırasıyla)
- **Kapaklar HD (26.12, kullanıcı):** 183 kapak oyunun özgün çözünürlüğünde ya da üstünde (94 tanesi 1024/1024, 88 tanesi 1024/özgün 512), tam mipmap. `liveandlove14` (büyük) kaynakta 512 olduğu için konmadı: özgünü 1024. Yeniden BC7 yapılmadı, kaynak zaten sıkıştırılmış, ayrıntı kazandırmaz. `OnlineCovers` kapakları Quick Configuration listesinde tutar; dokular programla dağıtılmaz. Çizilecek 202 kapak da en az özgün çözünürlükte olacak.
- **Fallout 76 mağaza/haber ekranı (26.12, kullanıcı onayladı, oyunda denenmedi):** `atomicshopmenu.swf` ve `mainmenu.swf` içinde ekrana yazılan ad/açıklama, gömülü listeden (ENTM kayıtlarından 14.571 çift, satır parçalarıyla 20.357) Türkçeye çevrilir; kullanılmayan `GlobalFunc.TrimZeros` gövdesi değiştirildi. Araç: `tools/fallout76_ekran`. Çıkan dosyalar `…\turkce\ekran` içinde, `PlaceArchive` resmî ekran dosyası değişmediyse arşive koyar. Listede olmayan paket adları ve haber metni İngilizce kalır: metinleri fotoğraftan yazılıp `yap.py`ye eklenmeli.
- **Fallout 76 kitap/dergi kapakları (26.12):** Fallout 4 Türkçe dergi modunun (Nexus 33471) 192 dokusundan 184'ü Fallout 76'da aynı yolda, aynı resimle var; `Mods\AetherTR_Kapaklar`a kondu (başlık DX10 sRGB: oyun 72 kullanır). Modda olmayan 202 kapak/arka yüz kaldı: Grognak, Guns and Bullets, RobCo Fun, Tales (Fallout 76'ya özgü), La Coiffe, Hot Rodder, arka kapaklar. Doku depoya konmaz. Uzun metinlerden yalnız ~500'ü iki oyunda ortak ve Fallout 76 çevirisi daha düzgün: değiştirilmedi.
- **Fallout 76 oyunda denendi (26.12, 19:39):** ana menü ve mağazanın sol menüsü Türkçe çıktı; `Localization.ba2` yöntemi çalışıyor. **Kalan İngilizce:** haber metni; mağazada ürün adları ve açıklamaları (ifadeler, simgeler, fotoğraf modu, barınaklar, sakinler, paketler).
- **Kalanların nedeni:** oyun dosyalarında bu gruplar %100 Türkçe (C.A.M.P. eşyası 3014, giysi 815, oyuncu simgesi 470, fotoğraf çerçevesi 119, poz 73, ifade 116, barınak 28). "No Mic", "Let's Cook!" dosyada Türkçe, mağazada İngilizce: ekran bunları tablodan değil, sunucunun gönderdiği `StoreData`/`MotdData` metninden yazıyor. **Olası yol (yapılmadı, onay ister):** `atomicshopmenu.swf` ve `mainmenu.swf` içinde ekrana yazılan metni, menü dosyamıza eklenen İngilizce→Türkçe listeden çevirmek; belleğe ve ağa dokunmaz. Yeni haber her değiştiğinde listeye girmeli.
- **Kullanıcı kararları (26.12):** C.A.M.P. özgün yazılır (K.A.M.P. değil). Kutulu mağaza yazıları kısa tutulur; elle kısaltılan 50 satır `fallout76_menu_tr.txt` sonunda. Fikir: rozet/avantaj kartı görünümü için kendi modumuz.
- **Skyrim "Mod Kontrol Paneli" menüleri İngilizce (26.12, Fallout 76'dan sonra yapılacak):** yazılar mod DLL'lerinin içinde gömülü (EclipseEvent, OStimAnchorAlign, AccuratePenetration, ProceduralPosture, SimpleBabyMaking, Xray); dil dosyaları yok, bu yüzden dosya taraması göremiyor. Hepsi `SKSEMenuFramework.dll`in dışa açtığı `ig…` çizim işlevlerini kullanıyor. Yol: bu işlevlerin önüne giren küçük bir SKSE eklentisi, İngilizce etiketi sözlükten Türkçesiyle değiştirir; `##`/`###` kimlik parçası ve `%s` gibi işaretler korunur. Mod DLL'leri değişmez. `EnableTurkish = true` zaten açık.
- **Fallout 76 menü yöntemi (kaynak yamadan):** topluluk yaması resmî `SeventySix - Localization.ba2`yi değiştiriyor (translate_en, fonts_en, fontconfig_en, tablolar). 26.12'de kullanıcı onayıyla yerine kondu (`OnlineTurkish.PlaceArchive`); özgünü `…\Fallout76\turkce\resmi` içinde, İngilizce oradan okunur, oyun güncellenince arşiv yeniden kurulur. Oyunda görülmesi bekleniyor.
- **Fallout 76 kuralları (26.12, kullanıcı):** %100 Türkçe, satır atlanmaz, LOOKUP FAILED görünmez. Temel Fallout 4 Türkçesi; ek kaynak verilen Fallout 76 yaması. Eşya adı anlamına uymuyorsa özgün kalır. Yazım TDK'ye göre. Oyun güncellenince (Steam, Epic, GOG) yama yenilenir. Sonra Fallout 76 performans ayarları, Fallout 4'teki sistemle. Starfield ve The Elder Scrolls Online en son (yaza doğru ya da yeni bilgisayarla).
- **Fallout 76 menüsü neden İngilizceydi (büyük ihtimalle, oyunda doğrulanmadı):** `translate_en.txt` açılış arşivlerinden okunuyor; paketimiz `sResourceArchive2List` içinde geç kalıyordu. Kullanıcı onayıyla `Fallout76Custom.ini` `[Archive]` altına `sResourceStartUpArchiveList` (sonunda `AetherTR_Arayuz.ba2`) eklendi.
- **Fallout 76 LOOKUP FAILED adayı:** `ff2_[unknowncheats.me]_.ba2` içinde eski bir `seventysix_en.DLSTRINGS` var (16.523 satır, güncel tabloda 21.265; 6.579 satır eksik). Tam tablolarımız `Data\strings` içinde duruyor; oyunda hangisinin kazandığı doğrulanacak. Uzantı büyük harfle yazılmış: Türkçe kültürde küçük harfe çevirince `ı` olur, karşılaştırma Ordinal/Invariant yapılmalı.
1. **Fallout 76**: Türkçe metin tabloları 26.12 akşamı kuruldu (yedekli, eksik satır yok). Kalan: `AetherTR_Arayuz.ba2` paketi Quick Configuration'a eklenecek; oyun oradan açılıp menü, Pip-Boy, terminal harfleri ve konuşmalara birlikte bakılacak.
2. **Karakter çizimleri (76'dan hemen sonra)**: kukla görünümü istenmiyor. Gerçeğe yakın, Full HD; Ejderdoğan'da taç yerine boynuzlu miğfer. Kardan adam da Full HD / 4K olacak, koşarken kolları sallanacak.
3. **Öteki oyunlar**: New Vegas, Fallout 3, Skyrim ve Oblivion'da silah, mermi, eşya ve karakter adları ile anlamı bozulan satırlar taranacak; anlam bozuluyorsa özgün ad kalır. Örnek kurallar: `Performance/ItemTerms.cs` (76), `Performance/Fallout4Terms.cs` (4).
   - Türkçe yazım kuralları (ek uyumu, ayrı/bitişik yazım, "Unvan", İ/ı, cümle başı büyük harf, noktalama) artık bütün oyunlarda son denetimden geçiyor; Fallout 76'da ilk kez uygulandı. New Vegas, Fallout 3 ve Oblivion eklentileri de aynı denetimle taranacak.
   - Skyrim'de "Alduin, thur! kruziik..." ejderha dili satırı Türkçeye çevrilmiş ("Alduin, perşembe! ... satın aldınız mı?"); özgün hâline dönmeli, benzerleri aranmalı.
4. **OStim** Türkçesine oyunda bakılacak.
5. **En son**: kardan adam ve petlerin ipuçları, petin anlattığı öğretici ekranlar.

### Fallout 4 için bulunanlar (26.12)
- "P.", "D.", "A.", "V.", "E.", "Cep.": topluluk yamasının kendi kısaltmaları; "eklemler" ise makine çevirisiydi. İkisi de `Fallout4Terms` ile düzeltiliyor.
- "[Unlock Security Gate]": "Oyunu Çevir" tabloları baştan yazınca programın onardığı satırlar gidiyor, onarım 10 dakikalık turu bekliyordu; oyun o arada açılmıştı. Artık çeviri biter bitmez çalışıyor.
- "Hoş": terminal fontunda ş'nin çengeli nokta kadardı; "ç"ninki kalınlığında yeniden çizildi.
- Altyazı: 96.719 konuşma satırında eksik ya da boş satır yok. Floating Subtitles'ın eklentisi oyunu çökerttiği için kapalı, oyunun kendi altyazısı kullanılıyor. Kaybolan altyazı ve hızlı tıklama sorunu çeviri dosyasından gelmiyor; nedeni bulunmadı.

Ders: bir oyun açıkken `LeftoverTests` içindeki iki deneme başarısız olur; program açık oyunun dosyasına yazmaz, hata değildir. `PlayerDisabledPluginAndItsPatchStayOff` bütün denemeler birlikte çalışırken ara sıra düşüyor, nedeni bulunmadı.

## 27.12.2026: Fallout 76 ikinci oyun denemesi, eksik listesi
Türkçe olanlar: mağaza alt şeridi, sol menü, ürün sayfası düğmeleri, haber başlığı.
- [x] YAZI TİPİ (düzeltildi, oyunda bakılacak; mağazanın etiket fontunda ç ö ü hiç yoktu, yama yalnız ğ ı ş İ ekliyordu): mağaza etiketlerinde Ü çizilmiyor ("SINIRLI S?RE! 17 G?N", "SADECE ?YELER"). Bütün Türkçe harfler denetlenecek.
- [x] "SADECE ÜYELER" → "SADECE V.I.P." (kullanıcının önerisi; diğer önerisi "Ayrıcalıklardan Faydalan").
- [ ] Haberler (sağ köşe ve T ekranı): Happy Holidays, Holiday Scorched, Seasonal Fish - Winter, RobCo Christmas Bundle, Pet Trainer Bundle and Deathclaw Pet Bundle ve açıklamaları.
- [ ] Mağaza ürün adları (RobCo Christmas Bundle, Mountain Base Shelter, Mechanical Feline Bundle...), NEW etiketi, ürün açıklamaları, "İçerir" sonrası öğe adları.
- [ ] Afiş yazıları: Christmas with RobCo, Battle for Anchorage, Greatest Hits, Weekend Sale, S.P.E.C.I.A.L Free and Special Offers.
- [ ] YASAL UYARI: "C.A.M.P. ITEMS APPEAR WHILE IN C.A.M.P. MODE."
- [ ] Fallout 1st tanıtım ekranı: bütün yazılar ve madde listesi (resim içinde olan varsa ayrıca yazılacak).
- [x] Dergi kapakları (oyunda bakılacak): 92 kapak oyunun kendi asıl kapağından yeniden çizildi (`tools/fallout76_kapak`), FO4 modunun bozuk yazıları kalktı; yalnız Total Hack'in 3 kapağı moddan. "Dövmeler", "Kuru Et", "Ahşap Çitler" metin tablosuyla aynı. Mirelurk adı ve gerçek olmayan marka/isimler özgün. Eski kapaklar `Performans\Fallout76\yedek_kapak_eski` içinde.
- [ ] Kalan ~202 kapak (Grognak, Guns and Bullets, RobCo Fun, Tales, La Coiffe, Hot Rodder, arka yüzler) aynı araçla çizilecek.
- Mağaza/haber ekranı neden İngilizce kaldı: adların çoğu listede vardı, buna rağmen ekranda İngilizceydi; yamalı ekran dosyası metin arşivinden okunmuyor olmalı. 27.12'de ayrıca AetherTR_Arayuz paketine kondu (ekran modlarının okunduğu liste). Oyunda görülmeden kesin sayılmaz; belirti: köşedeki "NEW" etiketi "YENİ" olduysa ekran dosyamız okunuyor demektir.
- Sunucudan gelen yazılar tools/fallout76_ekran/sunucu_yazilari.txt içinde; yeni paket/haber çıkınca buraya satır eklenip yap.py çalıştırılır.

## 27.12.2026: yeni sıra ve Skyrim kayıt sorunu
Bütün iş tek oturumda. Sıra: (1) Skyrim kaydı yüklenince siyah ekran/donma, Vortex "plugin list changed" sorusu; (2) Fallout 4: Commonwealth ve yer adları, Muşta / Güç Yumruğu, HP birliği, Pip-Boy "Envanter" sığsın; (3) Fallout 76 mağaza/haber/Fallout 1st; (4) kullanıcının oyun denemesi; (5) altyazısız sesler, çok kişili konuşma altyazısı. Sonra çeviri motoru doğrulama raporu, mod denetimi, mod yöneticisi; Fallout 3, New Vegas, Oblivion.
- Skyrim bulguları: 21-25.12 arasındaki kayıtların paketi sağlam, kayıtta olup şimdi eksik olan eklenti yok, eksik ana dosya yok. Son kayıttan (25.12 20:02) sonra 37 eklenti eklendi (OStim ve ekleri, RaceMenu gövde ekleri, XPMSE, SimpleBabyMaking, FlowerGirls, Chanterelle, Triumvirate dışındaki yeni büyüler...). Windows olayı çökme değil donma ("Application Hang", 26.12 19:16 ve 27.12 08:51). Suçlu daha bulunmadı.
- [x] Fallout 76 "Wasteland Survival Guide" kapakları "Çölhisar'da Sağ Kalma Rehberi".
## Skyrim çökme araştırması (27.12.2026)

- Skyrim ana menüye her gelişte `Plugins.txt` dosyasını kendi başlığıyla yeniden yazar; Vortex bunu dışarıdan değişiklik sanıp sorar.
- Kayıt yüklenince donma, betik motorunda bozuk bir nesnede sonsuz dönmedir; olay günlüğüne hata düşmez. Yeni oyun aynı modlarla açılıyor.
- Bozuk nesnenin ait olduğu mod çoğu zaman kurbandır; suçlu, belleği bozan başka bir ek kod olabilir. Tek dökümle suçlu ilan edilmez, kapatarak denenir.
- Kullanıcı bilgisayardayken yapılan kapatma denemesi geçersizdir: tuşlar karışır, oyunu kullanıcı kapatmış olabilir.
- Çeviri denetimi: çevrilen eklentide kayıt sayısı, bayraklar ve alt kayıt sırası; betikte metin tablosundan sonraki baytlar asılla aynı olmalı.
- Skyrim çökmesi: 27.12 09:05'teki çökme dökümünde kayıt yüklenirken SimpleRelationships'in ayar menüsü betiği (`SR_MCM.OnGameReload`) çalışıyordu; hata oyunun betik motorunda. 09:11'de Vortex'ten SimpleRelationships ve RaceMenu kapatıldıktan sonra aynı karakter açıldı ve 09:13'te yeni otomatik kayıt oluştu. RaceMenu'nün de payı var mı ayrıca denenmedi. Kayıt yedeği: `Yedekler\Skyrim_kayit_20261227_090248`.
- `PlayerDisabledPluginAndItsPatchStayOff` denemesinin düşme nedeni bulundu: Skyrim açıkken program eklenti açmaz; oyun kapalıyken geçer.
- [x] Fallout 4 (27.12): Commonwealth 54+ satırda düzeldi, ~95 yer adı, Pip-Boy "EŞYA" ve "HP", terminal yazılarının başındaki "[T]" silindi. Power Fist ve Muşta zaten doğruydu. Yedek: `Yedekler\FO4_yazi_*`. Fallout 76'da aynı terimler ve "Çölhisar'da Sağ Kalma Rehberi" adı kapakla eşitlendi.
- [ ] Fallout 4 terminal ve kitap metinlerinin dili bozuk ("Kanıt KAYDiNi GiREN", "CiSiM"): plan 3.9 ile düzeltilecek. Kayıt koruması ve Vortex "plugin list changed" sorusu bekliyor.

## 27.12.2026: ajan hattı, Ghidra ve satır kanıtı (EN ÖNCELİKLİ)
**Plana eklenen kural:** her yama işi beş adımdan geçer: Çözümleyici → Çevirmen → Denetçi → Doğrulayıcı → Güncelleyici. Hata bulunursa iş bir önceki adıma döner. Tanımlar `~/.claude/agents` içinde (cozumleyici, cevirmen, denetci, dogrulayici, guncelleyici); yeni oturumda adlarıyla çağrılır.
- **Araçlar zaten kurulu, indirme gerekmedi:** Ghidra 12.2 (`C:\Tools\ghidra_12.2_PUBLIC`), JDK 25, JPEXS, xEdit, Champollion. Ghidra'yı REA adlı MCP sunucusu kullanıyor (`provider_id: ghidra`). Ayrı GhidraMCP eklentisi Ghidra 12.1.4 içindir, gerek yok.
- **Ghidra denemesi:** `SimpleBabyMaking.dll` açıldı: 2.853 işlev, 1.817 metin. Ayar menüsünün yüzden fazla İngilizce yazısı DLL'in içinde; dosya taraması bunları göremez. Skyrim mod menüleri işinin girdisi budur.
- **Satır kanıtı:** `tools/satir_kaniti`. `kanit.py` oyunun dosyalarını programın kodunu kullanmadan okur ve programla karşılaştırır; `kalan_ingilizce.ps1` İngilizce kalanı sayar; `bozulma.py` çevrilmiş eklentiyi yedekteki asliyla alan alan karşılaştırır; `onar.py` bozulan alanı aslına döndürür; `ezilen_satirlar.py` oyunun satırını ezen modun Türkçesini kurulu yamadan bulur.

### Kanıtın bulduğu hatalar
- [x] **Kayıt numarası metin sanılıyordu:** `RACE:RNAM` ve `LSCR:TNAM` kayıt numarasıdır; bayt değeri harfe benzeyince program UTF-8'e çeviriyor, numara bozuluyordu. Fallout 4'te 5 modda 44 alan (yükleme ekranı), Skyrim'de 5 modda 13 alan (USSEP, Apocalypse, Ordinator, Triumvirate, SimpleBabyMaking ırkları). Kural kaldırıldı, ikili veriye hiç yazılmıyor. Fallout 4'tekiler onarıldı (yedek `Yedekler\FO4_alan_onarimi_20261227`). Bunun Skyrim çökmesine payı olup olmadığı kanıtlanmadı.
- [x] Skyrim'deki 13 alan da onarıldı (yedek `Yedekler\Skyrim_alan_onarimi_20261227`); 100 çevrilmiş eklentide bozuk alan 0. Oyunda görülmedi.
- [x] Program iki yazı türünü hiç görmüyordu: yeteneğin çıkardığı seçenek (`PERK:EPFD`, EPFT 7: "Rip Heart Out") ve New Vegas kısa cephane adı (`AMMO:QNAM`).
- [ ] **Fallout 4 modları:** 100.478 satır İngilizce. En büyükleri Sim Settlements 2 (52.796), Unofficial Fallout 4 Patch (18.284), America Rising 2 (10.995). Unofficial Patch oyunun kendi Türkçesini de eziyor; satırlarının 18.021'i kurulu yamadan bulundu, 1.100 farklı satır çevriliyor.
- [ ] Fallout 76: tablo eksiği 0, ama 1.661 satır İngilizce, 2.089 satır yarım ("Scorchbeast", "Mothman"...). Bir kısmı iç ad ve bilerek bırakılmış ad; ayıklanacak.
- [ ] Skyrim: 170 İngilizce, 100 yarım satır (Input Wait Menu 79, Proteus 53).
- [ ] New Vegas 16 + 5, Oblivion 4 + 11 satır. Fallout 3 daha çevrilmedi (48.790).
- Metin tablosu eksiği: Skyrim'de " of " bağlacı dışında bütün oyunlarda 0. SWF içi yazılar, DLL menüleri ve sesler bu sayılarda yok.

### Mod yöneticisine eklenen istek (27.12)
- [ ] Mod kurulurken gereksinim ve eksik parça denetlenir; eksik olan Vortex, MO2 ya da Nexus üzerinden tamamlanır; kütüphane kurulu / eksik / çakışan diye gösterir; ayrıca plugins.txt'yi program değiştirince Vortex'in "plugin list changed" sorusu çıkmamalı.

### Vortex "Plugin list changed outside Vortex" sorusunun kaynağı (27.12, Vortex'in kendi kodundan okundu)
- Soru yalnız iki şey birlikte olunca çıkar: `plugins.txt`nin ilk satırında "generated by Vortex" yok **ve** liste Vortex'in son yazdığından farklı. Skyrim ana menüde dosyayı kendi başlığıyla yeniden yazar; liste birebir aynıysa soru çıkmaz.
- Demek ki oyunun yazdığı liste Vortex'inkinden farklı. Hangi satırın farklı olduğu, soru ekrandayken `plugins.txt` ile `loadorder.txt` karşılaştırılarak bulunacak; kalıcı çözüm o farkı gidermektir.
- "Revert / Geri al" Vortex'in listesini geri yazar, "Keep / Sakla" oyunun yazdığını kabul eder. Mod düzenini Vortex yönettiği için doğru seçim Geri al'dır.

### Fallout 76 haberleri nerede (27.12, bütün dosyalar arandı)
- `her_yerde_ara.py` 1.400 dosya ve arşivlerin içindeki 164.404 dosyayı açarak 13 sözü aradı (UTF-8, UTF-16, sıkıştırılmış, base64; ses, model ve doku hariç). Haber ve paket adları hiçbirinde yok; `Fallout76.exe` içinde yalnız "Holiday Scorched" etkinlik adı var. Ekranların `MotdData` / `StoreData` alanı exe'den geliyor: metin sunucudan anlık gelir, diske yazılmaz (şifreli bir dosyada olması dışlanamaz).
- Haber **resimleri** diske iner: `%LOCALAPPDATA%\Fallout76\associated_media\textures\motd_media` (66 dds) ve `atomic_shop_media` (172 dds; json'lar yalnız ürün sırası). Bazılarında yazı resmin içinde ("Launch Trailer", "Pet Trainer Bundle"). Oyunun bu dosyayı `manifest` ile denetleyip yeniden indirip indirmediği bilinmiyor; değiştirmeden önce kullanıcıya sorulur.
- Yöntem: metin için menü dosyamızdaki `sunucu_yazilari.txt` listesi. Yeni haber çıkınca listeye satır eklenir.
- [ ] Kayıt koruması (kullanıcı, 27.12): online olmayan bütün oyunlarda oyundan önce kayıt yedeği, eksik mod uyarısı, mod kaldırmadan önce uyarı.
- [x] Unofficial Fallout 4 Patch: 18.631 satır kuruldu (yedek `ModBackups\20261227_094339_938`); oyunda görülmedi.
- [ ] Haber resmi denemesi (kullanıcı onayladı, 27.12): yalnız `FO76_PetTrainer_DeluxeBundle_1920x870_01.dds` Türkçe yazıldı (`tools/fallout76_ekran/haber_resmi.py`), `manifest` değişmedi; yedek `Yedekler\FO76_haber_resmi_20261227`. Yeni dosyanın SHA256 başı 253CA0FA1871. Oyundan sonra dosya hâlâ aynıysa oyun geri çevirmiyor demektir.

### Fallout 76: harita geç açılıyor ve oyun kasıyor (27.12, inceleme)
- Harita ekranı (`mapmenu.swf`) oyunun kendi dosyası; paketimizde yok. Yazı tipi paketinin adları ve sayısı özgünle aynı. `ControlMap_Custom.txt` 21.11 tarihli ve M ile ESC kayıtlı. Yamanın haritayı geciktirdiğine dair iz yok; oyunda yamasız deneme yapılmadı.
- Oyun klasöründe imzasız ve Themida ile kilitli bir `dxgi.dll` var (24-25.12). Bize ait değil. Oyunun görüntüsüne araya giren türden; ilk şüpheli, kanıtlanmadı.
- Bizim payımız: program bir oyun açıkken başka oyunların modlarını ve yeni Fallout 76 satırlarını çeviriyordu. Artık herhangi bir oyun açıkken arka plan çevirisi durur, kapanınca sürer.
- Ollama açık ama içinde model yok; ekran kartını yapay zekâ kullanmıyor.
- Uzak görüş ayarları (oyuncu 10,3 / eşya 10 / nesne 12) oyunun "Yüksek" ayarının üstünde; 4 GB kart için oyunun kendi "Orta" değerleri 7 / 3 / 7.
## 27.12.2026 akşam: üç oyunluk sıra ve "tamamlanmadı" uyarısı
- **Sıra (`GameTurnQueue`):** en fazla 3 oyun; biri çalışır, ötekiler "Sırada" kartıyla bekler. Bitiş, hata ya da durdurma sırayı bırakır; hata penceresi açık kalsa da sıradaki başlar. Fallout 76 aynı sıradadır. Git geçmişinde daha önce böyle bir sıra yoktu: oyunlar aynı anda çalışıyordu.
- **Modlara geçiş:** oyun bitince mod çevirisi yalnız o oyun ekranda açıksa başlıyordu. Artık mod listesi ve ayarlar başlarken alınır, ekranda başka oyun olsa da sürer.
- **Fallout 4 "tamamlanmadı":** eksik satır yoktu. Doğrudan kurulumda denetim bütün Data klasörüne bakıyor, Dear Modding UI modunun kendi `DearModdingUI_de.txt` dosyasını (UTF-8) hata sayıyordu. Artık yalnız programın yazdığı dosyalar denetlenir.
- **Sırada beklerken açılan oyun:** sıra gelince oyunun açık olup olmadığına yeniden bakılır; açıksa dosyasına dokunulmaz.
- [x] Yama koruması aynı 4 dosyayı durmadan yeniden yazıyordu. Convenient Scrap: Data ve Vortex yolu aynı dosyaya bağlı, korumada iki ayrı sürüm kayıtlıydı; ikisi artık en yeni Türkçeyi bekliyor (28.12, testli). OStim: AetherTR_*_ENGLISH dosyaları 326c1fb ile geri yazılmıyor (çıkarım; günlükle doğrulanmadı).
