# AetherTranslatorTR — Eksikler ve yapılacaklar (13.12.2026)

Durum etiketleri: [YAPILDI] bu oturumda kodda değişti · [DOĞRULANMADI] kod okundu, oyunda/derlemede denenmedi · [AÇIK] yapılacak.

## Çeviri kapsamı (hedef: %100)
1. [YAPILDI] Eklentiye gömülü (yerelleştirilmemiş) mod/CC metinlerinde `LCTN` (konum adları), `OMOD`, `CMPO` kayıtları çıkarılmıyordu. `RecordSubrecordRules.cs` içine eklendi, testi var (`RecordRulesCoverageTests`).
   - Not: Yerelleştirilmiş eklentilerde (Skyrim.esm vb.) `.STRINGS` dosyalarındaki TÜM metinler zaten çıkarılıyor; bu kural yalnızca gömülü metinleri etkiler.
2. [KISMEN] Papyrus betikleri (`.pex`): `PexFileCodec` okuyucu/yazıcı hazır (Skyrim big-endian, FO4/FO76 little-endian; biçim Champollion `Pex::FileReader` ile aynı, FO76 v3.15'teki fazladan durum listesi 7.308 gerçek dosyadan çıkarıldı). Yalnızca dizge tablosu yeniden yazılır, kodun geri kalanı bayt bayt korunur.
   - Çevrilen: yalnızca oyuncuya görünen çağrılara akan sabitler (`Debug.Notification/MessageBox`, `SetDisplayName`, SkyUI MCM `AddTextOption`, `SetInfoText`, `ShowMessage` vb.; `strcat`/`assign`/`cast` üzerinden fonksiyon içi veri akışı izlenir). Aynı sabit karşılaştırma, veri anahtarı, başka çağrı, özellik, dizi veya ad olarak da kullanılıyorsa çevrilmez ("riskli").
   - Doğrulama: 4 Skyrim CC + 7.308 FO76 gerçek `.pex` hatasız okunur ve değişmeden yazılınca bayt bayt aynıdır; çevrilmiş örnek Champollion ile açılıp doğru metin görüldü. Testler: `PexFileCodecTests` (gerçek dosya testleri `AETHER_PEX_SAMPLES` ortam değişkeniyle çalışır).
   - [YAPILDI] Hatta bağlandı: Skyrim ve FO4 ailelerinde `Data\Scripts\**\*.pex` (gevşek dosyalar arşivdekini geçersiz kılar) ve BSA/BA2 içindeki `Scripts\*.pex` taranır; yalnızca çevrilebilir metni olan betikler `PapyrusScript` kaynağıyla çeviri hattına girer, çevrilmiş betik mod çıktısına/ZIP'e `Scripts\` altında yazılır, orijinaller değişmez. Uyumluluk testi çıktıdaki her `.pex`'i yeniden ayrıştırır (bozuksa yama onaylanmaz). Kapsam raporunda kaynak adı `PAPYRUS`. Doğrudan kurulum (DirectInstall) modunda betik çıkarılmaz/yazılmaz. Testler: `PapyrusPipelineTests`.
   - Bilinçli kısıt: `strcat` ile birleştirilen parçalar ("You found " + n + " gold"), kenarında boşluk olan sabitler ve `$Anahtar` biçimli SkyUI çeviri anahtarları çevrilmez (parça parça çeviri Türkçe sözdizimini bozar, boşluk kaybolur; anahtarlar `Interface\Translations` ile çözülür). Bunlar `SkippedRisky` listesinde kalır. [AÇIK] cümle düzeyinde yeniden kurma (`"{0} altın buldun"`) ve `Interface\Translations\*_ENGLISH.txt` desteği.
   - Not: betik taraması seçili eklentilerden bağımsız olarak kurulu tüm arşiv/gevşek betikleri kapsar.
   - [AÇIK] MCM sayfa adları (`Pages[]` dizisi) ve `ModName` henüz kapsam dışı (dizi/özellik ataması riskli sayılıyor).
   - [DOĞRULANMADI] SSE'de `.pex` dizgelerinin UTF-8 okunduğu varsayıldı; oyun içinde Türkçe karakterle denenmedi.
3. [KISMEN] MCM / mod arayüz metinleri: `Interface\Translations\<Mod>_ENGLISH.txt` (Skyrim/SkyUI) ve `_en.txt` (FO4) dosyaları artık taranır (gevşek dosyalar arşivdekini geçersiz kılar), `$Anahtar<TAB>metin` değerleri çevrilir, UTF-16 LE BOM ve yorum/boş satırlar korunur. Çıktı: ReplaceEnglishFiles stratejisinde aynı adla, AddTurkishLanguage stratejisinde `<Mod>_TURKISH.txt`; mod kendi dosyası değişmez. Kapsam raporunda `INTERFACE` altında görünür. Doğrudan kurulumda taranmaz. Testler: `ModTranslationFilesTests`. Bu dosyalar, betiklerde atlanan `$Anahtar` sabitlerinin gerçek çeviri yeridir.
   - [AÇIK] FO4 MCM `Data\MCM\Config\<mod>\config.json` (ve `keybinds.json`) içindeki doğrudan metinler; UTF-8/UTF-16 olmayan çeviri dosyaları (atlanır); oyun içi doğrulama (`sLanguage` Turkish olmadığı için AddTurkishLanguage seçeneği oyunda kullanılamayabilir).
4. [YAPILDI — gerçek veriyle ÖLÇÜLMEDİ] Kapsam raporu: `TranslationCoverageReport` her satırı bir kez sayar (çevrildi / değişmeden onaylı / korunan ad / Nida / teknik / etiket hatası / hata), kaynak türü (STRINGS, DLSTRINGS, ILSTRINGS, EMBEDDED, INTERFACE) ve kayıt türüne göre ayırır, her atlanan kategoriden 50 örnek tutar. Uygulama her çeviriden sonra `%LOCALAPPDATA%\AetherTranslatorTR\CoverageReports\kapsam_*.json` yazar ve özetini günlüğe ekler. Gerçek Skyrim kurulumuyla ilk ölçüm bekliyor.
4b. [YAPILDI] Karakter adı koruması: Skyrim/FO4'te `NPC_` `ACBS` Unique bayrağı (0x20), FO3/NV/Oblivion'da "eklentide tek NPC'de geçen ad" kuralı. Ad en az bir özel isim sözcüğü içermeli; "Imperial Captain", "Bandit Chief" gibi unvanlar çevrilmeye devam eder. Ayar: `TranslationOptions.ProtectCharacterNames` (varsayılan açık). Testler: `CharacterNameProtectionTests`.
4c. [YAPILDI] Ad tutarlılığı: korunan adlar her çalıştırmada toplanır (`ProtectedNameSet`) ve (1) çeviri motoruna yer tutucuyla maskeli gider, (2) sözlüğün çeviri sonrası tutarlılık geçişi adlara dokunmaz, (3) adı kaybeden çeviri (motor, önbellek, eski çıktı veya sözlük kaynaklı) onaylanmaz; satır yeniden çevrilir ya da İngilizce kalır. Sözlükte 5 karakter adı orijinale döndürüldü (Ulfric Stormcloak, Jarl Balgruuf the Greater, Kodlak Whitemane, Aela the Huntress, Farengar Secret-Fire); `AetherTranslatorTR\dictionaries` kopyası da aynı. Testler: `NameConsistencyTests`.
   - Bilinen risk: tek kelimelik ve aynı zamanda İngilizce sözcük olan benzersiz adlar (ör. FO4 "Strong") cümle içinde büyük harfle geçtiğinde İngilizce kalır. Gerçek veride kapsam raporundaki örneklerle kontrol edilecek.
5. [DOĞRULANMADI] `ContentAnalyzer` ve `TranslationQualityGuard` bazı geçerli metinleri "teknik" sayıp atlıyor olabilir. Atlananlar sayılmalı ve örnekle incelenmeli.
6. [DOĞRULANMADI] Yazı tipi: Türkçe karakter (`ı ş ğ İ`) SWF yaması Skyrim için var; oyun içinde görsel doğrulama yapılmadı.

## Gerçek Skyrim SE ölçümü (14.12.2026, ağsız, 80 eklenti)
Çalıştırma: `AETHER_RUN_LIVE_TESTS=1` ile `LiveCoverageMeasurementTests` (ham döküm `%TEMP%\aether_live`). Tarama 2,1 sn, **99.941 metin**: STRINGS 49.092 · ILSTRINGS 44.259 (diyalog) · DLSTRINGS 5.661 (kitap/görev) · arayüz 861 · Papyrus 68 (37 betik).
Çeviri öncesi karar (düzeltmelerden sonra): sözlük/kalıp 6.638 · **çevrilecek ~90.138 (tekil 72.998)** · korunan karakter adı 1.486 · Dovahzul 230 · teknik 1.449.
Ölçümün bulduğu ve düzeltilen hatalar (hepsi `LiveFindingsRegressionTests` içinde):
- [YAPILDI] "Go on.", "Oh. Hi.", "Hi Ma!", "Oh no...", "At once. Zu'u fen al." gibi **İngilizce satırlar Dovahzul sayılıp çevrilmiyordu** (137 satır). Kısa belirsiz sözcükler artık tek başına kanıt değil; en az bir kesin Dovahzul sözcük ve hiç İngilizce sözcük yoksa satır korunur.
- [YAPILDI] Güç Sözcüğü adları (`Fus`, `Zol`, `D6`, `V3r` …) yerelleştirilmiş eklentilerde bağlamsız kalıp çeviriye gidiyordu; `WOOP:FULL` bağlamı artık kaydediliyor ve korunuyor.
- [YAPILDI] 1.500 "korunan ad"ın bir kısmı yaratık/unvan tanımıydı ("Mudcrab", "Dwarven Armored Mudcrab", "Ghostly Apparition", "The Guardian"); sözlük ve genişletilmiş sözcük listesiyle ayrılıyor.
- [YAPILDI] `HumanSkinBaseTan`, `OrcSkin03`, `CreatureDialogueWerewolf`, `AudioTemplate…` gibi gösterilmeyen PascalCase tanımlayıcılar teknik sayılıyor (+1.240 satır çeviri maliyetinden çıktı); incelenen örneklerde gerçek metin yok.
- [KISMEN] Çevrilecek ~90 bin satırın tamamı ağ üzerinden çevrilmedi (kota/süre ölçülmedi). Ama **14 küçük CC eklentisiyle gerçek ağ denemesi yapıldı** (`LiveTranslationTrialTests`, `AETHER_RUN_LIVE_TRANSLATE=1`, 1.273 satır, çıktı geçici klasöre): 989 tekil satır Google clients5 ile ≈5–10 sn'de çevrildi (BingLLM 0–1); oyun uyumluluk testi geçti.
  İlk denemede **7 satır "bozuk etiket" diye atlandı** (kapsam %99,44) ve üç kök neden bulundu, hepsi düzeltildi (`TagRobustnessTests`): (1) `% absorb` gibi "yüzde+boşluk+harf" printf belirteci sanılıp sözcük ortadan bölünüyordu; (2) `Restore` sondaki `\r\n` etiketlerini kırpıyordu; (3) uzun kitaplarda (2–6 bin karakter) motor `ZXT…ZX` yer tutucularını düşürüyordu → yeni `SegmentedTranslator` yalnızca etiketler arasındaki düz metin parçalarını çevirir, etiketler dışarı hiç çıkmaz. Ek olarak `<mag>%` tek etiket sayılıyor ve yarım kalmış yer tutucu artıkları (`%ZX`) doğrulamada hata veriyor. Yeniden denemede 1.273/1.273 doğrulandı, kapsam %100.
  Kalan kalite sınırı (motor kaynaklı): `<15>% ... direnç` gibi sayı etiketli cümleleri Google bazen dilbilgisel bozuyor ("<15>%'e ateşe direnç kazandırıldığında"); `Trapdoor → Tuzak Kapısı` gibi bağlamsız kısa etiket hataları var. Çözüm adayı: etiketi çeviri sırasında gerçek bir sayıyla değiştirip sonra geri koymak; kısa donanım/oyun terimleri için sözlük girdileri.
- [AÇIK] "Hand Kydren Indobar", "Watchman Sindras", "Curate Melita" gibi unvan+ad satırları bütün olarak korunuyor (unvan çevrilmiyor); "Elytra Nymph" gibi CC yaratık adları korunan listede kalıyor.
- [YAPILDI] Karma satırlarda ("Kruziikrel! Relonikiv! Now!") kesin Dovahzul sözcükleri artık korunan ad gibi maskelenir ve çeviri sonrası doğrulanır (`ContentAnalyzer.CollectMixedDovahzulWords`, `MixedDovahzulTests`).

## Creation Club
7. [AÇIK] Satın alınmış CC içeriği çevrilecek ama oyun her açılışta indiriyor. Kesin bir "indirme kapat" ayarı bulunamadı. Denenecek yol: oyunu Steam yerine SKSE/mod yöneticisi üzerinden açmak, Steam otomatik güncellemeyi kapatmak. Oyun kurulunca test edilecek.

## Fallout 76
8. [AÇIK] Metinler `SeventySix - Localization.ba2` içinde; topluluk Rusça/Çince çeviriyi bu dosyayı değiştirerek yapmış. Bethesda 76'da mod desteklemiyor ve üçüncü taraf araçlar yüzünden ban raporları var. Risk hesap sahibinde. En sona bırakıldı, ayrı fizibilite.
9. [DOĞRULANMADI] Kodda 76 için "çeviri ağ isteğinden önce engellenir" testi var (`Fallout76TranslationIsBlockedBeforeAnyNetworkRequest`); 76 desteği bilerek kapalı.

## Motor ve performans
10. [DOĞRULANMADI] Motorlar (Google clients5, Bing, MyMemory) gayriresmi uç noktalar; kopma/kota riski var. Resmî DeepL anahtarı isteğe bağlı. Gerçek ağ performans testi hiç yapılmamış.
11. [YAPILDI] Gerçek Skyrim SE tam çalıştırması (14.12.2026): ~100 bin satırın ~88 bini sözlük+önbellekten, ~3 bini ağdan. Bulgular: (a) 11–25 bin karakterlik kitaplar tek istek olunca web motorları dakikalarca takılıyordu → `SegmentedTranslator` ile ≤900 karakterlik parçalara bölünüyor (~5 sn). (b) Tek IP'den çok hacimli istek Google clients5'te HTTP 429 doğuruyor; eskiden bekleme sonrası tüm işçiler aynı anda saldırıp bekleme 60 sn'ye çıkıyor, trafik yavaş Bing'e düşüyordu → artık 429'dan sonra istek başlangıçları aralıklanıyor (250 ms→3 sn, 20 başarıda %25 gevşer) ve bekleme tavanı 20 sn. (c) Kalıcı önbellek sayesinde çalıştırma kesilse de kaldığı yerden devam eder. Sonuç (31,3 dk): 99.941 girdi, kapsam %99,9, çevrilen 94.798, değişmeyen 1.885, korunan isim 1.486, bozuk etiket 0, çevrilemeyen 93 (uzun kitap parçaları; yeniden çalıştırınca önbellekten devam). Motor: GoogleC5 9.117, Bing 1.925, MyMemory 4. Oyun uyumluluk testi geçti. Çıktı: STRINGS/DLSTRINGS/ILSTRINGS + 37 .pex + Interface. [AÇIK] oyun içi görsel test; 93 satır.
11b. [YAPILDI] `Aether_Yama_Kaldir.bat` eskiden sadece uyarı basıyordu. Artık yanındaki `Aether_Yama_Kaldir.ps1` ile uygulamasız çalışır: yedek manifestini okur, hash doğrular, hepsi-ya-hiç geri yükler; kurulum sonrası kullanıcı tarafından değiştirilen dosyaya dokunmaz; tekrar çalıştırılabilir; savelere dokunmaz (3 test). Varsayılan mod (MO2/Vortex mod klasörü) oyun dosyasına hiç yazmaz; kaldırmak için modu devre dışı bırakmak/silmek yeterli.

## Arayüz
12. [YAPILDI] Düğmeler: basma animasyonu, hover geçişi, klavye odak halkası, üst ışık degradesi. Menü (sol sekmeler): seçili işaret oku, hover dolgusu.
13. [YAPILDI] Oyuna göre menü dili (renkler/temalar aynı): Skyrim keskin ve ince; Fallout 3 / New Vegas Pip-Boy köşe ayraçları; Fallout 4 / 76 ters renkli seçim; Oblivion çift çerçeve. Köşe yuvarlaklığı Skyrim 4, Fallout 3 ve NV 3 oldu.
14. [YAPILDI] Arayüz UiAuditRunner ile 18 ekranda render edilip gözle kontrol edildi. Düzeltilenler: eksik `Assets/Fonts` (oyuna özel yazı tipleri Segoe UI'ye düşüyordu) ve eksik `Assets/Slides` görselleri; müzik kutusu genişletildi, kapaklı dönen plak, başlık plağın üstüne binmiyor, + düğmesi kesilmiyor; tuş atamaları fiziksel tuş görünümünde; ayarlar "Kapat" düğmesine ad verildi (denetim kapatamıyordu).

## Test durumu
- Bu ortamda (Linux, .NET 8) 139 test geçti, 7 başarısız. 7'si Windows'a özgü yol/BSA davranışından olabilir; Windows'ta önceki notlara göre 132 geçiyordu. Windows'ta `dotnet test` ile doğrulanmalı.

## Mod desteği (MO2 / Vortex) — bu oturum
- `ModManagerLocator`: MO2 (kurulu + taşınabilir, profil modlist.txt'de yalnız etkin modlar) ve Vortex (deployment manifest + hazırlama klasörü) modlarını salt-okunur bulur.
- Oyun sayfasında "Modları da Türkçe yap" kutusu + "Mod klasörü ekle..." (kalıcı: `mod_sources.json`); Kaynak sütunu mod/oyun ayrımını gösterir.
- Mod .esp/.esl/.esm, string, Papyrus ve MCM metinleri taranır; çıktı her zaman ayrı mod/ZIP — mod dosyalarına dokunulmaz.
- UI: vektör (HD) buton ikonları (`ButtonIcon.Data`), tema rengini oyun temasından alır.
- Açık: sağlık sayfası butonlarına ikon, Pip-Boy/Vault Boy'a özel ikon seti, çeviri motoru maddeleri (yukarıdaki açık liste) yapılmadı.

15. [YAPILDI] Mod çıktısı için ayrı kaldırıcı: varsayılan (mod klasörü) modda Aether_Mod_Kaldir.bat + .ps1 + Aether_Mod_Manifest.json mod klasörüne yazılır (ZIP'e girmez). Yalnızca SHA-256'sı manifestle eşleşen kendi dosyalarını siler; kullanıcının değiştirdiği/yabancı dosyalara dokunmaz; oyun klasörünü reddeder; başarıda kendini siler. Mod yöneticisi durumu (MO2/Vortex) ModManagerLocator ile gösterilir. Testler: ModOutputUninstallerTests.
   - [AÇIK] <15>% gibi sayı etiketli satırların dil bilgisi, unvan+ad satırları, FO4 MCM config.json, MCM Pages[]/ModName.

- [YAPILDI] Harici mod (SkyUI örneği) testi: yalnızca mod seçilince oyunun kendi arayüz/betik metinleri artık karışmıyor (modsOnly); mod-only çıktı uyumluluk testi (arayüz .txt UTF-16 BOM + betik) geçiyor; SkyUI kısa etiketleri için özel tablo (ModUiLabels: ARM→ZRH, DAM→HSR, d/h/m/s→g/sa/dk/sn…); literal \n çevrilince boşluk eklenmesi giderildi.

## Aşama 1 — Oyun hazırlık doğrulaması (çevrimdışı sahte çevirmenle, oyun klasörleri dokunulmadan)
- Test: `GameReadinessProbeTests` (`AETHER_READINESS=1`, isteğe `AETHER_READINESS_GAME`). Tüm kurulu oyun klasörü önce/sonra anlık görüntüyle karşılaştırılır (hepsinde değişmedi), çıktı ayrı modda üretilir, geri okuma doğrulanır.
- Skyrim SE: STRINGS gidiş-dönüş 99.012 kayıt, 0 hata. Fallout 4: 170.326 kayıt, 0 hata.
- Fallout 3 (66.012), New Vegas (90.854), Oblivion Classic (50.980): eklenti metni CP1254 ile yazılıp geri okundu; 0 eksik, 0 yanlış, Türkçe karakterler korundu.
- Düzeltilenler: sıkıştırılmış ilgisiz kayıtlar artık bayt bayt kopyalanıyor (FNV çökmesi); Oblivion Classic tam destek; FNV paket DLC'leri; FNV yeni kayıt tipleri (CHAL, RCPE, CCRD, HAIR, IMOD…); Gamebryo bitmap fontları (FO3/FNV/Oblivion) için gerçek `.fnt`+`.tex` Türkçe yaması (parlama/gölge ve yalnız-büyük-harf fontları dahil; `daedric_font` bilerek yamalanmaz).
- [AÇIK] FO4 terminal metni `BoS_Prydwen_Terminal_IngramSub02` etiket nedeniyle atlanıyor (kasıtlı koruma). Oyun içi gerçek açılış testi yapılamadı. VR sürümleri (SkyrimVR/Fallout4VR) kurulu değil, doğrulanmadı.

## Aşama 2 — Harici mod kategori kuralı
- `ModMetadata.IsFramework`: SKSE/SKSE64/F4SE/NVSE/FOSE/OBSE, Address Library, PapyrusUtil, Engine Fixes vb. ad ile veya yükleyici/`versionlib` dosyasıyla tanınır; çevrilmez, varsayılan seçili gelmez. SkyUI gibi arayüz modları çevrilmeye devam eder.
- `IsNonTextCategory`: kategori adı biliniyorsa (ENB, ReShade, kayıt, iskelet, animasyon, shader) seçili gelmez. Çeviri/dil yaması modları da seçili gelmez (önceden vardı).
- Karar yalnızca mod adı + MO2 meta.ini (kategori/Nexus kimliği) üzerinden; uygulama içinde canlı Nexus sorgusu yok. Neden, Eklenti Dosyası hücresinin ipucunda (tooltip) görünür; kullanıcı kutuyu elle işaretleyebilir.
- Testler: ModMetadataTests (307 test geçiyor).
- [AÇIK] MO2 `category` çoğu zaman sayısal kimlik olduğundan kategori kuralı yalnızca metin kategori olduğunda çalışır; belirsiz modlarda karar kullanıcıya bırakılır. VR sürümleri doğrulanmadı.

## Sonraki oturum (kullanıcı not aldırdı, henüz yapılmadı)
- [AÇIK] "Modları da Türkçe yap" + "Mod klasörü ekle" hızlı çeviri motoru bölümünden çıkarılıp ayrı bir kutuya/bölüme taşınacak; ana oyun çevirisi ile mod çevirisi ayrı.
- [AÇIK] Mod çevirisi oyun/mod sürümüne göre yapılacak; güncelleme gelince Türkçesi otomatik güncellenecek.
- [AÇIK] Kalite kontrol/onarım (Parça 2, adım 2.4) gözden geçirilecek.
- [AÇIK] Kurulum: Vortex veya MO2 kurulu ve oyun orada yönetiliyorsa çıktı o yöneticiye mod olarak kurulacak.
- [AÇIK] Fallout 76: yalnız Vortex (MO2 yok); Quick Configuration aracı üzerinden kurulum düzeltilecek.
- [AÇIK] Çeviri sürerken oyun değiştirilince "arka planda Skyrim çevirisi sürüyor" uyarısı (iş zaten doğru oyunda devam ediyor).
- [AÇIK] Portal arka planlarına daha iyi hazır görseller (tema olarak), seçili oyunun renk paleti slayt tarzıyla yansısın.
- [AÇIK] Oyun seçilince müzik otomatik başlasın.
- [AÇIK] Müzik play tuşundaki beyaz daire kaldırılsın; düz, temaya uygun renkte play ikonu.

## KRİTİK — Skyrim SE yükleme ekranında çökme (2026-12-15, oyunda doğrulandı)
- Belirti: Türkçe yama Data'ya kurulunca ana menü açılıyor, oyuna girişte yükleme ekranında oyun kapanıyor.
- Tanı (`InstalledPatchDiagnosticsTests`, `AETHER_DIAG=1`): 166 Strings tablosu orijinalle aynı ID kümesinde, DL/IL uzunlukları doğru; 37 .pex betiğin dize tablosu dışındaki baytları orijinalle aynı → bunlar temiz.
- HATA `SwfTurkishFontPatcher` (fonts_en.swf):
  1. Yeni glifler (Ş ş Ğ ğ İ ı) DefineFont3 kod tablosunun SONUNA ekleniyor; tablo artan sırada olmalı (Futura, Eurostile, SkyrimBooks: "2122->11E" sıralama bozuk). Scaleform ikili arama yapar.
  2. DefineFontAlignZones (tag 73) güncellenmiyor: glif 206→212 olurken bölge kaydı 206 kalıyor → yeni glif çizilince tag dışı okuma → çökme. Yükleme ekranı ipuçları Türkçe harfli ilk metin.
  3. Gereksiz: Daedric/Dwemer/Controller Buttons gibi süs/simge fontlarına da Türkçe glif ekleniyor.
- Düzeltme: glifleri koda göre sıralı ekle (şekil, ofset, advance, bounds, align-zone birlikte), AlignZones'a temel harfin kaydını kopyala, süs fontlarını atla; `ValidateStructure` ve GameCompatibilityTester bu iki kuralı denetlesin; birim testi ekle.
- Kullanıcıda kurulu yama: `Skyrim Special Edition\BethesdaTrTranslator_ElleKurulum_20261215_215245\Turkce_Yamayi_Kaldir.bat` ile kaldırılabilir.
## Yama sonu düzeltmeleri (2026-12-20, kullanıcı bildirdi)
- Düzeltildi: "Oyunu Çevir'e basınca modları da çevir" açıkken MO2/Vortex mod listesi (seçili mod eklentisi) yoksa seçenek otomatik kapanır, yalnız oyun çevrilir; kısa Windows bildirimi gösterilir. "Seçim Yok" mod uyarısı artık MessageBox değil bildirim.
- Düzeltildi: Paketleme/test aşamaları (`[3]`) ilerleme çubuğunu %0'a çekiyordu (Completed=0/Total=1). Artık %100'de kalır; yama onaylanınca bitişte de %100.
- Düzeltildi: Bitiş bildirimi yalnızca yama işinin çalışma alanı açıkken gösteriliyordu; artık her zaman gösterilir, tıklanınca pencere açılır, hata günlüğe yazılır.
- [AÇIK] Windows'ta Odak Yardımı/Rahatsız Etme açıksa balon bildirimi görünmeyebilir; gerçek Windows'ta doğrulanmadı (bu ortamda derleme/çalıştırma yapılamadı).
