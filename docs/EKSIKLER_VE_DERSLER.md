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
2. **Büyük harfe çeviren menüler** (Fusion başlıkları) "ı" harfini büyütemiyor → "SıFıRLA". Modun kendi kodu; dosyadan düzeltilemez.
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

## 21.12 — Çeviri kalitesi: topluluk yaması hafızası
- Yeni: Core/Translation/CommunityPatchMemory + tools/CommunitySeeder. Oyunun ORİJİNAL İngilizce STRINGS'i ile eski topluluk yamasının Türkçe STRINGS'i dize kimliğiyle eşlenir; etiket/sayı/baş-son boşluğu tutmayan, çevrilmemiş ve çelişen satırlar alınmaz. Dize başına kodlama: UTF-8, değilse cp1254 (þ/ý/ð bozukluğu biter).
- Yerel önbelleğe yazıldı (engine=community-tm): FO4 (Nexus 81731) 119.288 satır (%100 kimlik eşleşmesi), Skyrim (70113) 70.660 satır. Eksi 2.264 bağlam satırı (" Çalınabilir" gibi). Yedek: translation_cache.db.yedek_20261221_community.
- Örnek: "Toy Rocketship" → "Oyuncak Roket", "Spin the mobile" → "Dönenceyi çevir".
- Topluluk dosyaları dağıtılmaz; hafıza yalnızca kullanıcının makinesinde üretilir.
- YAPILACAK: uygulama içinden (Ayarlar → topluluk yaması seç) çalıştırma; FO3 yaması yok; FO76 kaynakları bekleniyor.
- Bildirimler sıraya alındı (4 sn ara), aynı oyunun oyun+mod sonucu tek bildirim. Nexus'ta resmi olmayan modlar boşuna tekrar denenmez, kapak gösterilir.
- (21.12) Simple Relationships MCM İngilizce: mod uygulamada HİÇ çevrilmemişti (defter/yedek kaydı yok). Ayrıca betik çevirisi dar kalıyordu: SR_MCM.pex'te 92 metinden 54'ü. Yeni: MCM betiğinde yalnızca aynı betik içinde == ile karşılaştırılan/diziye konan sayfa adları ve menü seçenekleri çevrilir; birleştirilen cümleler ("Page {0} / {1}") bütün çevrilip parçalara bölünür (değişken sırası değişirse dokunulmaz). SR_MCM: 67 metin + 6 cümle. Kalan: renk etiketiyle (<font>) birleştirilen 2 cümle.
- Araç: tools/ModAudit <dosya.pex|.esp> — betikte çevrilen/atlanan metinler ve atlanma nedeni; eklentinin dili.
- (21.12) Renk etiketli cümleler de çevriliyor: şablon içindeki <font ...>, </font>, &amp; gibi parçalar aynen korunur, metin parçası çevrilir. Aynı parça birden çok cümlede ise (ör. "Remove ") öneriler birleştirilir. Şablon bölünemezse (Türkçede değişken sırası değişti) her parça tek başına çevrilmiş haliyle yazılır — İngilizce kalmaz. SR_MCM gerçek motorla uçtan uca: 9 cümlenin 8'i bütün olarak, 1'i parça çevirisiyle; harf içeren hiçbir metin İngilizce kalmadı. Kalan atlananlar yalnızca etiket/simge/dosya yolu.
- Araç: tools/ModAudit --e2e <dosya.pex> — betiği gerçek motorla çevirip oyunda görünecek cümleleri yazdırır.
- (21.12) Skyrim görev adları (QUST:FULL) Türkçe kurallarla BÜYÜK yazılır (topluluk yaması gibi): arayüzün toUpperCase'i i/ı bilmediği için "SıNıRSıZ", "EVCIL" çıkıyordu. <Alias=...> etiketleri korunur.
- (21.12) Betikler arası bildirim fonksiyonları: bir modun tüm betiklerinde parametresini Debug.Notification/MessageBox/MCM'e ileten fonksiyonlar (UINotifyPlayer gibi) ve fonksiyonların döndürdüğü sabitler bulunur; çağrıldıkları yerde metin çevrilir. Skyrim Scripts taraması: 412 → 438 tekil metin, 37 → 100 cümle. Defter v3: modlar yeni kurallarla bir kez yeniden değerlendirilir.
- Dovahzul (WOOP:FULL "Fus/Ro/Dah" ve satır içindeki ejderha dili sözcükleri) zaten korunuyor; anlamı (TNAM) çevriliyor.
- (21.12) Açılış: oyun çalışma alanı açılırken UI'ı ~3,2 sn donduran iki iş arka plana alındı — sözlük kurulumu (Skyrim ~66 bin terim + kalıp kuralları, 2,1 sn) ve eklenti/mod taraması (1,0 sn). Çeviri başlarken ikisinin bitmesi beklenir. Açılıştaki iş 4,3 sn → 1,1 sn (ölçüm: AETHER_STARTUP_TRACE=1, %TEMP%\aether_startup.log).
- (21.12) Açılış bitmeden yapılan tıklamalar yok sayılır (kuyruktaki tıklama "Taranan Dosya"/"Mod Kütüphanesi"ne geçirmiyordu); açılışta "Tek Tıkla Çevir" seçili kalır.
- (21.12) "Oyunu Çevir'e basınca modları da çevir" her oyuna ayrı kaydedilir; kaydı olmayan oyunda varsayılan açık (önceki oyunun değeri taşınmıyordu).
- (21.12) Sol oyun kartları: kart oranına önceden kırpılmış tile_*.jpg; Oblivion Klasik (2006 ekran görüntüsü) ve Remastered (yeni sanat) ayrı resim.
- (21.12) ÖNEMLİ: önbellek oyun başına (Games\<Oyun>\<kimlik>\translation_cache.db). Topluluk hafızası ilk seferde kök önbelleğe yazılmıştı (kullanılmıyor); FO4 (117.409) ve Skyrim (68.137) oyun önbelleklerine yeniden yazıldı. Yedekler: *.yedek_20261221.
- Araç: tools/ModAudit --scan <Data> — gevşek + tüm BSA/BA2 içindeki betikler; Skyrim: 20.082 betik, 192 metinli, 641 metin + 128 cümle çevriliyor; kalan adayların çoğu geliştirici kayıt/hata metni veya eklenti adı.

### 21.12 akşam kontrolü (kullanıcının yaptığı çeviriler)
- Skyrim %100 (96.147 satır), 4 hata: CREDITS "THE ELDER SCROLLS V: SKYRIM" (oyun adı, kalabilir), "What do you mean by \"discreet.\"" (tırnak içinde nokta doğrulamayı bozuyor), "La la la, do do do..." (şarkı ünlemi).
- FO4 %100 (169.623), 6 hata: "Hotel Rexford" x3 (yer adı → "Rexford Oteli" olmalı; isim koruması yanlış), "Confessor Martin" (→ "Günah Çıkarıcı Martin"), "Why is this happening" (noktasız kısa cümle), uzun INFO cümlesi.
- NV %100 (86.683), 5 hata: "Terminal 1/2/3" (sayı+tek kelime doğrulama), "Who are you anyway." , "138.u84d.983.we.r" (kod, atlanmalı).
- DERS: başarısızların çoğu "güvenli çeviri doğrulanamadı" = doğrulayıcı aşırı sıkı. Yarın: kısa/numaralı satırlar ve tırnaklı cümleler için doğrulama gevşetilecek, kod benzeri TERM satırları teknik sayılacak, "Hotel X"/"Confessor X" karışık isim kuralına girecek.

- DERS 21.12: Convenient Horses dahil 33 Skyrim eklentisi hiç çevrilmemişti; kategori/çerçeve tahmini İngilizce metinli modu atlatıyordu. Artık İngilizce metin varsa mod her durumda çevrilir. Görünmez U+200B karakterleri kare yapıyordu; her çeviriden silinir.
