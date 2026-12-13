# İlerleme

## Aşama 0 — Mevcut paketi tanıma (26.11.2026)

- Tamamlandı: ekli geçmiş, sürüm notları, dosya yapısı, sürüm bilgisi ve sözlüklerin JSON okunabilirliği incelendi.
- Doğrulandı: exe sürümü 2.4.0.0; Skyrim sözlüğü 492, Fallout sözlüğü 226 giriş.
- Engelleyici: uygulamanın kaynak kodu ve test projesi mevcut klasörde yok. Motor/analiz uygulaması ve önceki test iddiaları henüz doğrulanamadı.
- Kod değişikliği yapılmadı; yalnızca proje bağlamı ve devir notları yazıldı.

## Sonraki aşama

Kaynak kodunun konumunu belirleyip çeviri/analiz hattının mevcut davranışını ölçmek. Kaynak gelene kadar uygulama mimarisine veya test başarısına ilişkin varsayım yapma.

**Güncelleme:** Kaynak 26.11.2026 tarihinde Antigravity `scratch/BethesdaTrTranslator` altında bulundu; aşağıdaki Aşama 2 kaydı geçerlidir.

## Aşama 1 — Paket temel doğrulaması (26.11.2026)

- Tamamlandı: kaynak kodu masaüstü proje klasörlerinde ve bağlı GitHub depo aramasında arandı; bulunamadı. Kullanıcıdan kaynak yolu/depo bağlantısı istendi.
- Geçti: iki JSON sözlük okunuyor; sırasıyla 492 ve 226 giriş, yinelenen anahtar veya boş/metin dışı değer yok.
- Geçti: örnek mod ZIP içinde 7 giriş var; CRC okuma hatası ve güvensiz göreli yol saptanmadı.
- Derleme ve motor testleri engelli: dağıtım klasöründe `.csproj`, `.sln` ve uygulama kaynakları yok. Kod ve exe değiştirilmedi.
- Ayrıntı: `ASAMA_1_RAPOR.md`.

## Aşama 2 — Kaynağı bulma ve derleme temeli (26.11.2026)

- Gerçek kaynak kökü: `C:\Users\umutb\.gemini\antigravity\scratch\BethesdaTrTranslator`.
- Çözüm ve istenen WPF/çeviri/analiz dosyaları doğrulandı. Kaynakta Git deposu yok.
- Kaynakların geçici kopyasında uygulama Release derlemesi başarılı: 0 uyarı, 0 hata.
- Test projesi derlendi; 20 testin 17'si geçti, 3'ü başarısız. Gözlenen nedenler: `GameArchives` dizinine yazma erişimi reddi ve canlı internet denetiminin başarısızlığı. Bu ortamda tam test başarısı iddia edilmez.
- Orijinal kaynak, yayımlanmış uygulama ve oyun dosyaları değiştirilmedi. Ayrıntı: `ASAMA_2_RAPOR.md`.

## Aşama 3 — Güvenli temel ve sınırlı çeviri paralelliği (26.11.2026)

- Kaynak kökünün 531 dosyalık, 216.089.869 baytlık yedeği aynı Antigravity `scratch` dizininde `BethesdaTrTranslator_backup_20261126_1715` olarak oluşturuldu; dosya sayısı, toplam boyut ve çözüm SHA-256 eşleşti.
- Yerel Git başlatıldı. Derleme çıktıları, kişisel ayarlar, anahtar ve önbellek dosyaları `.gitignore` kapsamına alındı. İlk kaynak commit'i `f0319a9`; uzak sunucuya gönderim yapılmadı.
- Üç test hatası ayrıştırıldı: iki test gerçek kullanıcı `GameArchives` alanına yazmaya çalışınca izin reddi alıyor; canlı Skyrim testi internet kontrolünde duruyor. Bu testler atlanmadı veya başarılı gösterilmedi.
- Çeviri hattında bütün toplu işleri bir anda `Task` olarak açıp semaforda bekleten yapı, en çok `MaxConcurrency` işçi çalıştıran `Parallel.ForEachAsync` ile değiştirildi. İptal token'ı işçilere aktarılıyor, mevcut `finally` önbellek yazımı korunuyor.
- Hedefli paralellik/iptal ve çapraz onarım testleri 2/2 geçti; uygulama Release derlemesi 0 uyarı, 0 hata. Tam test paketi önceki çevre sınırlamaları nedeniyle 17/20 durumunda.
- Çalışan dağıtım `.exe` ve oyun dosyaları değiştirilmedi. Ayrıntı: `ASAMA_3_RAPOR.md`.

## Aşama 4 — Test yalıtımı ve canlı doğrulamanın ayrılması (26.11.2026)

- Test kurulumu için `TranslationOptions.SystemArchiveRoot` eklendi; arşiv ve oyun durumu manifesti bu kökten çalışabiliyor. Varsayılan kullanıcı arşiv yolu uygulama için korunuyor.
- Doğrudan kurulum ve otomatik fallback testleri arşivlerini kendi geçici dizinlerinde oluşturuyor; kullanıcı `AppData\Local\AetherTranslatorTR\GameArchives` konumuna yazmıyor.
- Gerçek Skyrim/İnternet testi `Category=Live` olarak ayrıldı; varsayılan çalışmada etkin değil, `AETHER_RUN_LIVE_TESTS=1` ile opt-in. Mod paketi geçici dizine yazılıyor ve test sonunda siliniyor. Ayrı canlı koşuda Skyrim SE bulundu (v1.7.104.0), internet kontrolü başarılı, 320 satırlık çeviri denemesi ve uyumluluk doğrulaması geçti.
- Doğrulama: test paketi 21/21 geçti; Release uygulama derlemesi 0 uyarı/0 hata. Çalışan dağıtım EXE'si ve kurulu oyun dosyaları değiştirilmedi.
- Ayrıntı: `ASAMA_4_RAPOR.md`.

## Aşama 5 — Sınırlı onarım işçileri ve motor yükü (26.11.2026)

- Çapraz motor onarımının her batch için görev oluşturup semaforda bekleyen yapısı kaldırıldı; ana çeviriyle aynı bounded worker runner kullanılıyor, cancellation token işçilere aktarılıyor ve tamamlanan onarımların önbellek flush'ı korunuyor.
- Uygulama varsayılanı ve UI seçenek değeri 8 paralel batch işçisine indirildi; ana ve onarım hattı da üst sınırı 8 olarak uyguluyor.
- Hedefli doğrulama: bounded worker/iptal ve çapraz onarım testleri 2/2 geçti. Ayrıntı: `ASAMA_5_RAPOR.md`.

## Aşama 6 — Toplu hata kurtarmada istek fan-out sınırı (26.11.2026)

- Başarısız bir API batch'ini ikiye bölerken sol ve sağ alt-batch'ler artık eşzamanlı başlatılmıyor. Kademeli hata durumunda isteklerin çarpanlı çoğalması ve bağlantı yükü azaltıldı.
- Sahte HTTP 503 yanıtlarıyla doğrulama, batch kurtarma sırasında aynı anda en fazla 1 istek gözlemledi. Ayrıntı: `ASAMA_6_RAPOR.md`.

## Aşama 7 — Çalışma alanına bağlı çeviri önbelleği (26.11.2026)

- Boru hattı artık veritabanındaki bütün geçmiş çevirileri belleğe almaz; yalnızca o oyun taramasındaki kaynak metinlerle eşleşen kayıtları yükler.
- Yeni/yenilenen kayıtlarda trim + invariant büyük harf normalize hash'i de tutuluyor; var olan DB şeması açılışta geriye dönük uyumlu biçimde genişletiliyor.
- Önbellek sınırlandırma ve normalize eşleşme testi 2/2 geçti. Ayrıntı: `ASAMA_7_RAPOR.md`.

## Aşama 8 — Fallout seçim görselleri (26.11.2026)

- Fallout 4 seçim vitrini, çalışma alanı amblemi ve dinamik Windows simgesi T-60 görselinden klasik Vault Boy'a çevrildi.
- Fallout 3/New Vegas poster ve spotlight alanları 50/50 iki kolona ayrıldı. Her iki görsel `Uniform` ile ölçekleniyor; ortada ayırıcı var ve taşma kırpılıyor.
- Release derlemesi başarılı; WPF UI audit 12 görünümü 1160×770 ve 980×660 ölçülerinde geçti. Ayrıntı: `ASAMA_8_RAPOR.md`.

## Aşama 9 — Dişli ayarları ve DeepL anahtarı (26.11.2026)

- Portal ve çalışma ekranındaki internet metinleri kaldırılıp Bethesda dişli butonları eklendi. Ayarlar penceresinde hibrit/Bing/Google/DeepL motor seçimi ve Free/Pro anahtar alanı bulunuyor.
- Anahtar Windows DPAPI CurrentUser ile şifreleniyor; ayar dosyası yalnızca şifreli Base64 içeriyor. Bağlantı testi Free `:fx` ve Pro endpointlerini ayırt ediyor, hata metinleri anahtarı göstermiyor.
- DPAPI round-trip/şifresiz diske yazılmama kontrolü ve 14 ekran görüntülü UI audit geçti; API testi Free/Pro uçlarını sahte HTTP ile 2/2 doğruladı. Ayrıntı: `ASAMA_9_RAPOR.md`.

## Aşama 10 — Oyun font araştırması ve Türkçe font seti (26.11.2026)

- Skyrim SE ve Fallout 76 gerçek kurulum arşivlerinden `fontconfig` çıkarıldı; FO4 için oyun arayüzü kaynak deposu, FO3/NV ve Oblivion için teknik modlama kaynakları karşılaştırıldı.
- Google Fonts OFL Roboto Condensed uygulamaya eklendi; Skyrim/Fallout menüleri mevcut Cinzel/Oswald/JetBrains/Ubuntu tasarım başlıklarıyla oyunlara göre ayarlandı. Türkçe karakter kapsamı doğrudan gömülü font dosyalarında doğrulandı.
- Share Tech Mono gerçek Fallout terminal fontu olsa da ğ, Ğ, İ, Ş glyph'leri eksik bulundu; Türkçe metin gösteren menülere konmadı. Skyrim logosu korunuyor. UI audit 14 render + glyph coverage geçti. Ayrıntı: `ASAMA_10_RAPOR.md`.

## Aşama 11 — HWND görev çubuğu simgesi doğrulaması (26.11.2026)

- UI audit gerçek Windows penceresinde `WM_GETICON` ile Bethesda → Fallout 4 → Bethesda geçişinde küçük/büyük HWND simgelerinin değişip geri geldiğini ve `Window.Icon` atamasını doğruluyor.
- Audit 14 render, font glyph, DPAPI ve yerel simge kontrolleriyle geçti. Windows Shell'in Alt+Tab/görev çubuğu önbelleği tüm sürümlerde otomatik gözlemlenemedi; raporda kapsam sınırı açıklandı. Ayrıntı: `ASAMA_11_RAPOR.md`.

## Aşama 12 — Fallout görsel vitrin düzeltmeleri (26.11.2026)

- Yalnızca Fallout ekranları düzenlendi. Fallout portalı 7,5 saniyede bir arka planı yumuşakça değiştiriyor; Steam Store'dan güncel ekran görüntülerini arka planda önbelleğe alıyor ve bağlantı hatasında gömülü slaytlara dönüyor.
- Fallout 4 için eski T-60 ve oyuncak Vault Boy görselleri kaldırıldı. Büyük vitrin, seçim kartı ve Windows simgesi klasik başparmak yukarı 2D Vault Boy rozetini gösteriyor; kart arka planı Vault 111 kapısı.
- UI audit slayt ilerlemesini ve Windows ikon geçişini doğruladı; Release build 0 uyarı/hata ve testler 25/25 geçti. Ayrıntı: `ASAMA_12_RAPOR.md`.

## Aşama 13 — Bing uzun metin yük sınırı (26.11.2026)

- Doğrulanan darboğaz: Bing tek metin çağrısı 960 karakteri aşınca 910 karakterlik tüm parçaları aynı anda başlatıyordu. Bu, ana boru hattının 8 işçi sınırını aşarak tek uzun kayıt başına çok sayıda eşzamanlı ağ isteği oluşturabiliyordu.
- Bing iç parçaları artık aynı anda en fazla 4 istekte yürütülüyor; sonuç sırası korunuyor ve iptal token'ı işçilere aktarılıyor.
- Harici servis kullanmayan 500 parçalık gecikme simülasyonu sınırı doğruladı. Test paketi 26/26 geçti (Debug).

## Aşama 14 — Çoklu motor denetimi ve resmî API yolları (26.11.2026)

- Motor envanteri: Google Clients5 ve AT/GTX web uçları, Bing web oturumu, MyMemory ve isteğe bağlı DeepL v2 mevcuttu. Google Cloud Translation Basic v2 ve Azure Translator 2026-06-06 resmî yolları, ayrı açık seçim ve DPAPI anahtarlarıyla eklendi; Türkçe hedef kodları `tr`.
- Doğrulanan arıza: tek motor seçiliyken tekil çeviri hata kurtarması seçilmemiş motorlara geçebiliyordu. Modlar artık tek sağlayıcıda kalıyor; ücretli DeepL/Google Cloud/Azure otomatik modda çağrılmıyor. Alternatif motor kutusu isteğe bağlı; Profesyonel/Ultra yalnızca kalite denetiminin şüpheli bulduğu kayıtları çapraz kontrol ediyor.
- İş yükü sınırları: merkezi 12 HTTP isteği; Bing 4, Google 4, DeepL 2, Google Cloud/Azure 2'şer, MyMemory 1. Hata devre kesicileri üstel bekleme ile sağlayıcıları geçici olarak devre dışı bırakıyor. Bing uzun metin 4 sınırı korundu.
- MyMemory anonim API günlük 5.000 karakterle sınırlandı; sayaç kullanıcı ayar dizininde tarihli dosyaya atomik yazılıyor ve yeniden açılışta korunuyor.
- Kalite profilleri eklendi: Hızlı 8, Dengeli (varsayılan) 6, Profesyonel 4, Ultra 3, Akıllı Otomatik 6 işçi. Ücretli test düğmeleri yalnızca kullanıcı basınca çağrı gönderir.
- Ücretli API anahtarları olmadığı için Google Cloud/Azure/DeepL gerçek çeviri testi yapılmadı. Simüle HTTP testleri 36/36 geçti; Release uygulama derlemesi 0 uyarı/0 hata. Genel ücretsiz API canlı denemesi TLS güvenlik paketi kimlik bilgisi hatası verdi; sağlayıcıların canlı sağlığı doğrulanmış sayılmıyor.
- Dağıtım EXE'si eski 2.4.0.0 yedeklenerek 2.5.0.0'a güncellendi; masaüstü kısayolu gerçek OneDrive Desktop EXE'sine düzeltildi. Repo `publish/AetherTranslatorTR.exe` kapanışta 2.4.0.0 çıktı ve dağıtımla hash'i uyuşmuyor.
- Git commit denemesi `.git/index.lock` yazma engelinde kaldı; ACL/izin zorlanmadı. Yerel patch yedeği oluşturulacak.

## Aşama 1 kapanış doğrulaması (26.11.2026)

- Mevcut motor değişiklikleri korunmuştur; bu kapanışta motor kaynaklarına dokunulmadı. Release simüle testleri 36/36 geçti. Son canlı API denemesi kullanıcı Escape ile durdurduğundan tekrarlanmadı.
- UiAuditRunner Release derlemesi 0 uyarı/0 hata. Kullanıcı masaüstü oturumunda 14 görünüm, Türkçe glyph ve DPAPI CurrentUser şifrele/kaydet/geri oku denetimi geçti; test anahtarları rapora yazılmadı. Eski iki 0xe0434352 olayı güncel olmayan runner ikilisine aitti.
- Kapanıştaki son runner rebuild denemesi `obj` altındaki WPF cache/FileList yazma izinlerinde engellendi; önceki başarılı build ve masaüstü audit sonucu korunuyor. Canlı API smoke kodu kaldırıldı ve çalıştırılmadı.
- TLS kök nedeni bu yürütme bağlamında Schannel kimlik bilgisi ediniminin başarısız olmasıdır; sunucu sertifika hatası kanıtı yoktur. Sertifika doğrulaması/bağlantı güvenliği değiştirilmedi.
- Ücretli sağlayıcıların canlı testi anahtar/abonelik olmadığından yapılmadı. Ücretsiz motorların kullanıcı içi bağlantı denemesi de Escape nedeniyle tamamlanmadı.
- Son doğrulanmış dağıtım EXE'si 2.5.0.0'dır. Kapanışta yalnızca UiAuditRunner tanılama kodu değişti; bu değişiklik uygulama EXE'sine aktarılmadı ve üretim uygulamasını etkilemez.
- Dağıtılan EXE 2.5.0.0 ve kısayol hedefi doğru; ancak repodaki `publish` ikilisi 2.4.0.0 olduğundan son kaynakla birebir eşleşme kanıtlanamadı. EXE üzerine yazılmadı. Son kaynak DLL'si 2.5.0.0 olarak derlendi. Kapanıştaki kaynak değişiklikleri yalnızca UiAuditRunner tanılama kodudur.
- Önceki patch yedeği korunuyor. Güncel kapanış yedeği `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Closure_20261126.patch`.
- Git add ve commit denemeleri `.git/index.lock` oluşturma izni reddedildiği için başarısız; ACL değiştirilmedi. Patch yedeği commit yerine korundu.
## Aşama 1 — Son motor optimizasyonu (26.11.2026)

- Kaynak taraması, cache araması, kalite kontrolü, ilk çeviri ve onarım süreleri ile çalışma kümesi ölçümü boru hattına eklendi. Geçerli cache ve sözlük çıktıları kalite kontrolünden geçtikten sonra aynı çalışmada tekrar denetlenmiyor; kalite normalleştirmesi tekrarlanmıyor.
- Doğrulanan darboğaz: 99.048 kaynakta SQLite cache yüklemesi çok sayıda büyük `IN/OR` sorgusuna bölünüyordu. Hash'ler geçici tabloya toplu yazılıp indeksli sorguyla okunuyor. Skyrim ölçüm dağılımında (97.809 cache, 1.239 yeni): cache tohumu 2,103 sn; soğuk cache arama 3,242 sn; cache kalite analizi 0,573 sn; 4 ms/batch simüle gecikmeli çeviri 0,066 sn; ilk audit 0,012 sn; ölçülen soğuk işlem toplamı 3,893 sn. Sıcak cache arama 3,277 sn; doğrulanmış sıcak audit 0,002 sn. Çalışma kümesi artışı 118,6 MB. Arşiv taraması ve gerçek ağ/API bu simülasyona dahil değildir.
- Çapraz motor onarımı chunk başına tek turla sınırlandı; final audit aynı satırları yeniden ağa göndermiyor. Hatalı/şüpheli satırlar çözülmedikçe `Error` kalıyor; tamamlandı durumu bütün satırların doğrulanmasını gerektiriyor. Türkçe terim kuralları sonuç sözcükleriyle indeksleniyor.
- Motor modu sahte HTTP testleri: tekli sağlayıcı yolları, Auto'da ücretli DeepL çağrısı olmaması, hibrit seçili DeepL'in tek çağrı yapması ve ortak istek sınırı doğrulandı. Canlı sağlayıcı testleri çalıştırılmadı; ücretli tüketim yok. Önceki Schannel/TLS hatası nedeniyle Google/Bing/MyMemory dahil gerçek erişilebilirlik doğrulanmış sayılmıyor. Google Cloud anahtarı Auto için gerekli değil. Bing kaynak kodunda 12 oturum yuvası ve en fazla 4 eşzamanlı istek var; “12 Bing” yalnızca eski log metni değil, yuva sayısını anlatıyor.
- Release testleri 39/39 geçti (önceki 36 test dahil); Release uygulama derlemesi 0 uyarı/0 hata. Uygulama 2.5.0.0 kaynaklarıyla tek dosya olarak yayımlandı ve kurulu EXE, staging hash'iyle eşleşti. Önceki EXE yedeği alındı; masaüstü kısayol hedefi doğrulandı. Çalışan PID 29040 bellekte önceki imajla açık kaldı; sonraki başlatmalar yeni diskteki EXE'yi kullanır.
- Canlı 99.048 satırlık gerçek arşiv zamanı ve canlı motor erişimi doğrulanmadı. Ayrıntılı simülasyon/test ve yayın özeti `HANDOFF.md` içindedir.

## Aşama 2 — Skyrim/Creations yama güvenliği (26.11.2026)

- 26 Kasım 20:33 direct-install manifesti okundu: 168 Data girdisi (164 STRINGS ailesi, 3 ESM/ESP, 1 fonts_en.swf); 18 mevcut dosyanın değiştirilmiş kopyası installer yedeğinde mevcut, 150 yeni overlay dosyası. Skyrim.esm, Update.esm, BSA, INI, ContentCatalog ve Save dosyası manifestte yok. Bu görevde oyunun Data/INI/Save/manifest dosyalarına yazılmadı.
- Üç Creation plugin’i `easierridersadventurepack.esm`, `echoesofthevale.esp`, `prospector's residence.esp` yama ile değişmiş; Plugins.txt’te yalnız Prospector etkin. Creation Catalog dosyaları tam ve orijinal yedek boyutlarıyla eşleşiyor; kurulu plugin boyutları sırasıyla +709, +1.385 ve +511 bayt. Yeniden indirme için doğrulanan bütünlük uyuşmazlığı bu plugin overwrite’larıdır. Crash için güncel exception/stack trace yok: Windows’taki tek Skyrim Application Hang olayı 23 Kasım’da, direct-install öncesi. 26 Kasım kısa Steam oturumu için WER olayı bulunamadı. Önceki “466 hata” raporu kaynak dosyalarda/uygulama raporlarında bulunamadı; nedeni ve etkisi bağımsızca belirlenemedi.
- Güvenlik düzeltmesi: ModWithAutoFallback artık direct install yapmaz; başarısız/var olan mod/ZIP hedefinde durur ve önceki çıktıyı korur. DirectInstall ESM/ESP/ESL yazımını tüm Bethesda oyunları için reddeder. Plugin rewrite doğrulaması TES4/master header’ını ve FormID’leri korur. Dosya uyumluluk raporu oynanış testi yapılmadığını açıkça söyler.
- Testler: 44 Release testi geçti; harici oyun denetimi varsayılan testte opt-in olarak atlandı. Salt okunur Skyrim kurulum denetimi 1/1 geçti: 168 manifest dosyası, Strings tabloları, üç plugin’in yapısı, master/header/FormID eşitliği ve Creation manifest bütünlüğü incelendi. Creation size farkları denetim çıktısında görünür kaldı. Release App derlemesi 0 uyarı/0 hata.
- Gerçek Save yükleme, yeni oyun, test Save oluşturma/yeniden yükleme ve yamasız/yamalı oyun karşılaştırması yapılmadı; mevcut yamayı geri almak için kullanıcı onayı gerekiyor. Önce yedekler alındı: `C:\Users\umutb\Documents\Codex\Skyrim_PatchedStateBackup_20261126` (168 dosya hash doğrulandı; INI/Save alınmadı). Fallout 4, kontrol edilen tek Steam kitaplığında kurulu görünmüyor.

## Skyrim crash safety — 26.11.2026 test update

- Onay sonrası 168 manifest yolu geri alındı ve SHA-256 ile doğrulandı: 18 özgün dosya yedekle eşleşti, 150 yeni overlay dosyası kaldırıldı. ContentCatalog ve Plugins listesi yedek hash’iyle aynı kaldı; Creation kataloğundaki 77 paket dosya boyutu eşleşti. Steam doğrulaması/indirmesi yapılmadı.
- Manifest dışı etkin `Data\Interface\Translate_ENGLISH.txt` Türkçe içerik taşıyordu ve ana menü çevirisinin sürmesine neden oluyordu. Aktif kopya kaldırıldı; iki hash’i doğrulanmış yedek korundu (`C:\Users\umutb\Documents\Codex\Skyrim_RestoreBackup_20261126\Data\Interface\Translate_ENGLISH.txt` ve `Data_Disabled_Mods\Interface`). Save/INI dosyalarına yazılmadı.
- İngilizce, yamasız ana menü açıldı. Mevcut Save listesini açma ve ayrı yeni oyun başlatma girişimlerinde Skyrim penceresi kapandı. Save/INI SHA-256’ları değişmedi. Windows Application Error 1000 yalnızca `SkyrimSELauncher.exe` / `ucrtbase.dll` / `0xc0000409` kaydı içeriyor; SkyrimSE oyun süreci için crash exception, stack trace veya WER raporu bulunamadı. Kapanışların kök nedeni kanıtlanmadı; başarısız işlemler tekrarlanmadı.
- Oyun içi Save yükleme, test kaydı oluşturma/yeniden yükleme ve yamalı karşılaştırma tamamlanamadı. Bu nedenle yeni lokalizasyon paketi hazırlanmadı/kurulmadı; 466 hata raporunun kaynağı da bulunamadı. Yeni patch kurulmayacak. Yama güvenlik/regresyon kodu ve 44/44 Release test sonucu korunuyor; bu test güncellemesinde kaynak kodu veya EXE değiştirilmedi.
## Skyrim crash root-cause read-only review — 27.11.2026

- Windows Application Error 1000 (26.11, 21:54) belongs to `SkyrimSELauncher.exe` (`ucrtbase.dll`, `0xc0000409`, fault offset `0x71208`). It is not a `SkyrimSE.exe` event. The only `SkyrimSE.exe` event found is Application Hang 1002 on 23.11, before patch rollback. No SkyrimSE WER report, crash log, or stack trace was found for the later Load/New closures; their exact termination cause remains unproven.
- Read-only current state: SkyrimSE 1.7.104.0, Steam build 24914197, English. Active `Plugins.txt` order is `easierridersadventurepack.esm` (inactive), `prospector's residence.esp` (active), `echoesofthevale.esp` (inactive). No separate loadorder.txt, SKSE loader, or `Data\SKSE\Plugins` directory. The active ESP is FormVersion 44 and declares Skyrim.esm + Update.esm, both present. All three inspected plugin headers list existing masters. This does not establish the mod author’s runtime-version support.
- Root `d3d11.dll` identifies as unsigned SCSKiller D3D12 proxy v1.4.9.0; `scskiller.log` records it loaded into SkyrimSE and has no game crash trace. This remains a third-party runtime hook and a possible compatibility variable, not a proven cause. No mods or DLLs were disabled.
- Prior direct-install manifest is clean: 18 original hashes match backups, 150 generated paths absent; active loose Turkish `Translate_ENGLISH.txt` is absent. Backup copies remain. All 77 Creation catalog package sizes match; full Steam depot integrity for base game files cannot be proven without Steam verification, which was not started.
- No INI, Save, game, mod, plugin, Creation, or source files were changed in this review. No controlled completely-modless test was performed. No repair is confirmed; any test requiring mod/DLL disablement or Steam verification needs user approval. Prior 44 passing tests and motor changes remain untouched.
## SCSKiller proxy isolation — 27.11.2026

- Local `d3d11.dll` metadata: SCSKiller, version 1.4.9.0, original filename `d3d12.dll`, unsigned. SCSKiller app log says v1.4.9, NVIDIA GeForce RTX 3050 Laptop GPU / driver 621.24; local `scskiller.cfg` has `frames_only=1`. Official SCSKiller docs describe D3D11 recorder support on NVIDIA and say this D3D11 proxy records frame times only. The release/docs do not specifically certify SkyrimSE 1.7.104.0, so compatibility is generic rather than game-specific.
- Verified proxy SHA-256 `DAA5BF47484D2676C457F3174D9B9AA002CCEF76D07D4EBB71BC96870A8D0D9A` backup at `C:\Users\umutb\Documents\Codex\Skyrim_SCSKiller_ProxyBackup_20261127\d3d11.dll`; temporarily renamed, launched through Steam, then restored to original name and verified. It was absent from the game process; loaded `d3d11.dll` resolved to Windows System32.
- Without proxy Skyrim reached the English main menu. Selecting New advanced to a loading screen, then SkyrimSE.exe exited without a matching Application Error/WER/crash log. This is inconclusive, not a fix. No Save list/load was attempted and no Save/INI hash changed during the proxy-off test. Proxy is restored and no game process remains.
- Only active `Plugins.txt` plugin is `Prospector's Residence.esp`, a Creation package; its Skyrim.esm/Update.esm masters exist. SKSE loader/plugins are absent; other listed plugins are inactive. No mods were disabled, and no separate Creation-free environment was made because that would alter protected Creation state. Existing files under `Data_Disabled_Mods` remain outside active `Data`.
- Steam verification was not started. Since the new-game load still exited and base depot hashes are unavailable, Steam file verification is the next useful integrity check, but it may rewrite/download files and requires the user's approval. No INI, Save, Creation, mod, source or EXE was changed. Prior 44 tests and translation-engine work remain intact.

## Localization rollback audit — 27.11.2026

- Root cause of Turkish confirmation text: active `Data\Strings\Skyrim_English.STRINGS` and English-named Skyrim/DLC string tables contain Turkish text. The rollback manifest calls `Skyrim_English.STRINGS` original, but its saved bytes are themselves Turkish, so manifest restoration cannot establish an English baseline. The 168-entry manifest also has no `Interface\Translate_ENGLISH.txt` record.
- `Skyrim - Interface.bsa` contains stock English `interface\translate_english.txt`, `fontconfig.txt`, and the original English Skyrim/DLC string tables. The checked non-CC mod BSAs (`echoesofthevale`, `MarketplaceTextures`, `prospector's residence`) had no matching localization overrides. This confirms loose active `Data\Strings` files override base archive tables. Vortex has no Skyrim staging directory or Skyrim deploy evidence in the inspected logs; its Skyrim download folder contains only an unrelated 529-byte `VortexMo2Mod.zip`. This does not prove there are no external/profile overrides.
- Fixed rollback reporting/safety: uninstall now restores only manifest-listed game files, preserves INI, MO2/Vortex files, and untracked overrides, and reports Turkish-suspect English-named tables or an untracked `Translate_ENGLISH.txt` instead of claiming English is verified. The batch uninstaller no longer restores INI or claims the game is fully English. Other existing unrelated working-tree edits were preserved.
- Regression test passed 1/1; Release app build passed with 0 warnings/0 errors in a temporary source copy because the repository `obj` ACL denied build writes. A full-suite attempt did not return a completion summary and is not counted as verified. The prior 44 passing tests remain as previously recorded. No installed game, Save, INI, Creation, mod, or EXE was changed.

## Skyrim İngilizceye dönüş ve yama güvenliği — 27.11.2026 (devam)

- 15 etkin `Data\Strings\*_English` tablosu ile aynı adlara sahip BSA kaynak kopyaları `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127` altında SHA-256 manifestiyle yedeklendi. Oyun `Data`, INI, Save, mod ve Creation dosyalarına bu aşamada yazılmadı. BSA içeriği İngilizce; tabloların 14/15’i yerel `OriginalEnglish` arşivindeki hash ile eşleşiyor, `Skyrim_English.STRINGS` eşleşmiyor. Creation plugin yedekleri de resmi içerik doğrulaması yerine kullanılamaz; Steam doğrulaması gerekiyor.
- Güvenlik düzeltmeleri: İngilizce STRINGS ve font dosyalarında doğrulanmış oyun arşivi kaynağı olmadan direct-install yedeği oluşturulmaz; kaynak/dil/hash ve kurulum öncesi mevcut dosya eşitliği kontrol edilir. Kaynak kontrolü bitmeden yedek klasörü oluşturulmaz. Restore, manifest ve dosya hashlerini tüm yazmalardan önce doğrular; manifest dışı yolları, sonradan değişmiş dosyaları, INI ve mod yöneticisi içeriğini korur. SWF font kaynağının binary dili desteklenir.
- İşlem/cache, oyun türü + kurulum yolu ile ayrıldı. Sözlük, kullanıcı terimleri, dış sözlük seçimi, çıktı yolu ve günlükler de çalışma alanına göre ayrılıyor; oyun değişimi çeviri sürerken kilitleniyor. Harici sözlükte başka oyuna özel dosyalar yüklenmiyor. Eksik/şüpheli kayıt varsa arayüz artık işlem bitişinde `%100` başarı göstermez; doğrulanan satır sayısını gösterir. 466 eksik kayıt regresyonu eklendi.
- Tam test: 52 geçti, 0 başarısız, 1 opt-in kurulum denetimi atlandı (toplam 53). App Release build geçici kaynak kopyasında 0 uyarı/0 hata.
- VALORANT tam ekran olduğu için kullanıcı Steam adımını “Daha sonra” erteledi; Steam doğrulaması henüz başlatılmadı. Oyun Data dosyaları, mevcut EXE, Save ve INI değişmedi. İngilizceye dönüş ve Skyrim yeni oyun/Save testleri bu yüzden tamamlanmış sayılmıyor; yama kurulmadı. 466 sayısının eski rapordaki gerçek kaynağı bulunamadı; uygulama davranışındaki yanlış `%100` etiketi düzeltildi.
## Steam doğrulaması ve İngilizce tablo geri yüklemesi — 27.11.2026

- Kullanıcı onayıyla Steam dosya doğrulaması tamamlandı: Skyrim kuyruğu 3.0 MB olarak bitti; Steam 2 bozuk dosyanın yeniden alınacağını bildirdi. Gözlenen onarım `ccBGSSSE037-Curios.bsa` ve `.esl` dosyalarıyla sınırlı. `ContentCatalog.txt` ve `Plugins.txt` önceki SHA-256 değerleriyle eşleşiyor.
- Doğrulanmış `Skyrim - Interface.bsa` kaynağından 15 İngilizce STRINGS/DLSTRINGS/ILSTRINGS tablosu geri yüklendi. Kaynak ve hedef hashleri 15/15 eşleşti; tablolar ayrıştırıldı ve Türkçe işaretleyici bulunmadı. Üretilmiş gevşek Türkçe tablolar 0, `Data\Interface` gevşek dosyaları 0.
- INI, Save, mod ve Creation dosyalarına restore işlemi yazmadı. Altı korunan kurulum dosyası ve `ContentCatalog`/`Plugins` anlık görüntüleri değişmedi. Oyun ve başlatıcı kapalı kaldı; oyun testi yapılmadı.
- Tamamen orijinal İngilizce durumu henüz doğrulanamadı: `easierridersadventurepack.esm`, `echoesofthevale.esp`, `prospector's residence.esp` için güvenilir orijinal hash/byte kaynağı yok. Kullanıcı dosyalarını korumak için değiştirilmediler. Test EXE'si güncellenmedi; mevcut motor düzeltmeleri ve önceki 52 başarılı test sonucu korundu.
- Kanıt/geri dönüş yedeği: `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127` (restore manifesti ve işlem sonucu JSON dahil). Çalışma ağacı patch yedeği korundu.

## Son Creation kimlik/hash ve manifest denetimi — 27.11.2026

- Son salt-okunur denetim: Aether kurulum manifestindeki 168 yolun tamamı karşılaştırıldı. 150 yeni overlay dosyası yok; 15 etkin İngilizce adlı tablo BSA İngilizce kaynağıyla hash olarak eşleşiyor; `Translate_ENGLISH.txt` ve `Data\Interface` loose dosyaları yok. 18 önceden var olan dosyadan 15 eski yama kopyası İngilizce BSA hedeflerinden farklı (beklenen), üç plugin kopyası kurulu pluginlerle eşleşiyor; bu üç kopya resmi İngilizce baseline/hash kanıtı değildir.
- Creation Catalog kimlik/sürüm ve toplam boyutları: Adventure Pack (`CSV2_ca71e5f1-9e18-425e-96f7-ba52268d2b20`, 1743036163.1.00, 2,952,307 B); Echoes of the Vale (`CSV2_8cd2c3c4-5464-4d1b-bdc2-77560a3dc296`, 1755048581.1.3, 6,370,806 B); Prospector's Residence (`CSV2_3870a19d-20ed-4c7f-9db4-d57b013aba7c`, 1635248136.1, 1,192,789 B). Kurulu dosyalar katalog toplam boyutlarını karşılıyor. Bethesda resmi hash yayımlamadığından bu boyut eşitliği kriptografik bütünlük doğrulaması değildir; bilinen SHA-256 değerleri sonuç JSON'unda kayıtlı.
- Resmî Bethesda kaynakları bunları Creation/Creator içeriği olarak tanımlıyor. Bethesda Support geri indirme için oyunda Creations > Options > “Download all owned Creation Club Creations” ve “Download All Creations in my Library” yolunu veriyor: https://help.bethesda.net/app/answers/detail/a_id/54457/. İşlem oyun açmayı ve ağdan Creation indirmeyi gerektireceği için yapılmadı; kullanıcıya önce bildirilecek.
- Steam doğrulaması tamamlandı, iki Curios dosyası onarıldı. Oyun/launcher kapalı. Save, INI, kullanıcı modları, Creation katalogları, ayarlar ve SCSKiller'a dokunulmadı. Üç plugin için İngilizce içerik ve güvenilir hash hâlâ doğrulanmadı; Translator'ın eski yedeği güvenilir orijinal kabul edilmiyor.

## Creation geri indirme denemesi — güvenli durdurma (27.11.2026)

- Kullanıcı onayıyla Skyrim yalnızca Creation indirme amacıyla açıldı. Seçili üç hedefe erişmeden oyun otomatik olarak hedef dışı Creation güncellemeleri kuyruğa aldı: The Contest ve Farming paketleri katalog boyutuna kadar indi; Necromantic Grimoire BSA güncellemesi yarım kaldı (paket toplamı beklenen 170,073,902 B yerine 159,608,115 B; 10,465,787 B eksik). Doğrulanmış eski kopya bulunmadığından bu kısmi BSA'ya dokunulmadı. Otomatik kuyruğu durdurmak için Skyrim ana menüdeyken kapatıldı; tekrar açılmadı.
- Adventure Pack, Echoes of the Vale ve Prospector's Residence hedef dosyalarının altı dosyası da ön indirme SHA-256 kopyalarıyla eşleşiyor; bu görevde bu üç içerik indirilemedi/restore edilmedi. ContentCatalog SHA önceki `DC6318EF...` değerinden `323B1880...` değerine değişti; Plugins.txt hash'i önceki değerle aynı kaldı.
- Başlatıcı video algılama aşamasında SkyrimPrefs.ini değişmişti. Mevcut değişmiş hâli yedeklendi; oyun kapalıyken oturum öncesi SHA-256 doğrulanmış INI birebir geri kondu (`040139DA...`). Skyrim.ini hash'i değişmedi. Save dosyası açılmadı/yazılmadı.
- Kaynak kodu değişmedi. `PatchInstaller.ValidateDirectInstallPayload` doğrudan ESM/ESP/ESL yazımını reddediyor; 52 başarılı test sonucu korundu, bu turda test tekrarı yapılmadı. EXE kurulmadı; SCSKiller'a dokunulmadı.
- Oyun kapalı ve işlem tamamlanmış sayılmıyor: resmî kaynak içindeki hedef Creation indirmeleri ve doğrulanmış İngilizce hash yedekleri eksik. Sonuç JSON'u, indirme öncesi altı hedef dosya yedeği ve değişen INI yedeği `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127` altında.

## Son güvenlik denetimi ve ayrı Release çıktısı — 27.11.2026

- Skyrim/launcher açılmadı; Creation indirme kuyruğu başlatılmadı. Necromantic Grimoire salt okunur ölçümü: `ccvsvsse003-necroarts.bsa` 159,383,504 B, `.esl` 224,611 B; Catalog paketi 170,073,902 B olduğundan BSA hâlâ 10,465,787 B eksik. Dosyalar değiştirilmedi.
- Resmî Bethesda Support bireysel Creation seçip Download etmeyi destekliyor (https://help.bethesda.net/app/answers/detail/a_id/36360/); Anniversary Edition seçili öğeler yönergesi ilk eşitlemede bütün içerikleri güncelledikten sonra yerel Creation verisini silip tek tek indirmeyi tarif ediyor (https://help.bethesda.net/app/answers/detail/a_id/54459/). Bu nedenle güvenli, hedefe özel indirme oyun içi işlem gerektiriyor; şu turda başlatılmadı. Bethesda'nın “Download All” seçeneği kullanılmayacak.
- Güvenlik kodu/testleri: doğrudan kurulum ESM/ESP/ESL'yi reddediyor; İngilizce STRINGS/arayüz yedeği güvenilir BSA kaynağı yoksa veya içerik hash'i uyuşmuyorsa başarısız oluyor. Restore hash'i doğrulanmış BSA İngilizce kaynağını kullanıyor ve INI'yi kapsam dışı tutuyor. Regresyonlar `EngineTests` içinde mevcut.
- İngilizceye API'siz dönüş mümkündür: doğrulanmış `Skyrim - Interface.bsa` kaynağından 15 ana/DLC tablo hash ile geri kondu; altı Creation dosyası restore manifestinde korunmuş. Üç hedef Creation için İngilizce/hash kaynağı hâlâ eksik; makine çevirisi yapılmadı.
- Oyun izolasyonu: workspace, cache, log, özel sözlük ve dış sözlük yolu oyun türü + kurulum yolu ile ayrılıyor; yedek ve game-state manifesti de aynı scope altında. İzolasyon regresyonu oyun/kurulum ayrımını doğruluyor.
- Release test: 52 başarılı, 1 opt-in live test atlandı, 0 başarısız. Ayrı çıktı: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_SecurityTestBuild_20261127\AetherTranslatorTR.exe`; FileVersion 2.5.0.0, SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`. Kurulu EXE değiştirilmedi.
- Açık: üç hedef Creation için resmi tekil indirme ve gerçek İngilizce/hash doğrulaması; tamamlanmamış Grimoire paketi; kontrollü oyun/Save testi. Oyun testi veya yeni yama yapılmadı.

## AŞAMA 2 — Oyun Sağlık, Onarım ve Save Güvenliği — 27.11.2026

### Uygulanan
- Çalışma ekranına Sağlık Merkezi eklendi: hızlı/derin tarama, crash kayıtları, plugin/Save analizi, hash envanteri, Save yedeği ve ayrı kurtarma kopyası, onarım planı ve mevcut güvenli yama kaldırma işlevi.
- Hızlı tarama kurulum exe/Data/base plugin varlığını ve BSA/BA2 imzalarını kontrol eder. Derin tarama plugin `MAST` referanslarını, standart plugins.txt içindeki etkin eklentileri, varsa SKSE/F4SE/FOSE/NVSE DLL sürüm metadatasını okur ve oyun+kurulum kapsamına özel hash envanteri karşılaştırır. Envanter yerel referanstır; resmi/temiz kaynak diye kullanılmaz.
- Crash teşhisi oyun exe adına göre Windows Application olayları (1000/1001/1002/1026), WER raporları ve yerel dump adlarını arar. Dump içeriği sembollerle ayrıştırılmaz.
- Save analizi yalnızca dosya metadata/hash/boş-dosya ve byte-identical kopya kontrolüdür. Yedekleme kaynak değişimini ve kopya hash'ini kontrol eder. Geri yükleme yalnızca yeni, ayrı klasöre yapılır; ana Save üzerine yazılmaz. Kullanıcı INI'leri taranmıyor/değiştirilmiyor.
- Oyun verileri, health raporları, integrity snapshot geçmişi ve Save yedekleri `GameType + kurulum yolu` ile ayrıdır. Yama başında kritik exe/Data/base plugin bulgusu varsa çeviri durur; sonrasında salt-okunur sağlık raporu alınır.
- Bethesda Fallout 76 için üçüncü taraf mod/add-on/program desteği olmadığını belirttiği için hem uygulama hem Core çeviri/kurulum yolunu Fallout 76 için kapatır. Yerel Save/karakter kurtarma yapılmaz.

### Oyun profilleri ve sınırlar
- Skyrim SE/AE, Skyrim LE/VR: BSA, ESM/ESP/ESL, `.ess`; Save iç yapısı, FormID uyumu ve Creation hash doğrulaması henüz desteklenmiyor.
- Fallout 3 ve New Vegas: BSA, ESM/ESP/ESL, `.fos`; Save iç yapısı ve oyun içi sağlamlık doğrulanmıyor.
- Fallout 4/VR: BA2, ESM/ESP/ESL, `.fos`; Creation ayrıntılı paket/hash doğrulaması henüz desteklenmiyor.
- Fallout 76: BA2 ve plugin başlıkları salt okunur taranabilir; karakter kayıtları Bethesda sunucularında, mod/çeviri kurulumu engelli.
- Arşiv denetimi yalnızca başlık imzası ve boyutu okur; resmi depoyla tam hash karşılaştırması yapmaz. Mod yöneticisinin etkin profili, load order semantiği, tüm master/FormID grafiği, extender sürüm uyumluluk matrisi ve native Save parser/kurtarma işlemi desteklenmiyor. Bunlar raporda varsayım olarak gösterilmez.
- Onarım planı resmi platform doğrulamasını tarif eder; uygulama Steam/Xbox/Epic doğrulamasını, oyun başlatmayı veya indirmeyi otomatik çağırmaz. Steam'in resmi akışı oyun özelliklerinden Installed Files > Verify Integrity'dir: https://help.steampowered.com/en/faqs/view/0C48-FCBD-DA71-93EB/.
- Bethesda kaynakları: Fallout 76 üçüncü taraf mod desteği yok: https://help.bethesda.net/app/answers/detail/a_id/44429/; Fallout 76 kayıtları sunucu tarafında, FO3/FNV'nin yerel Save konumları: https://help.bethesda.net/app/answers/detail/a_id/55036/; FO4 Creations ve load order: https://help.bethesda.net/app/answers/detail/a_id/33413/.

### Doğrulama ve devir
- Regresyonlar: arşiv imzası, eksik master, kayıt profilleri, boş/bozuk Save yedeği, ayrı klasöre hash-doğrulanmış kurtarma, yanlış oyun kapsamı, Fallout 76'nın ağ öncesi engeli, sağlık raporu izolasyonu.
- Release test: 65 başarılı, 1 opt-in kurulu Skyrim testi atlandı, 0 başarısız (66 toplam). Önceki 52 test de bu pakette geçti.
- Ayrı Release klasörü: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage2_HealthCenter_20261127`. App version 2.5.0.0. Kurulu EXE değiştirilmedi. Hiçbir oyun açılmadı; Creation indirme kuyruğu, Save, INI, mod ve SCSKiller'a dokunulmadı.
- Skyrim'in daha önce bildirilen Save yükleme kapanması bu aşamada tekrar araştırılmadı ve gerçek oyun testi yapılmadı; kök neden hâlâ doğrulanmamış.

- Final app assembly SHA-256: `3483CD07C422F53DAB89C79FCAB1328B8C15A6B42C88AC449BD7C4D06EAF6E00`; EXE dosyası v2.5.0.0 ve ayrı test klasöründe.

## AŞAMA 3 — Akıllı Otomasyon ve Profesyonel Arayüz — 27.11.2026

- Portal artık Skyrim, Fallout 4, Fallout 3, New Vegas ve Fallout 76 için beş ayrı kart kullanıyor. Fallout 4 mevcut 2D Vault Boy thumbs-up simgesini, F3/NV kendi mevcut hero/logo dosyalarını, Fallout 76 tek mevcut hero görselini kullanıyor. Yeni görsel indirilmedi/üretilmedi; Skyrim logosu korunuyor.
- Sağlık sekmesindeki “Oyunu Kurtar”, mevcut manifest/hash doğrulamalı Translator geri alma akışını kullanıyor. Platform onarımı/Steam doğrulaması kullanıcı tarafından başlatılır; oyun açılmaz. Çeviri başlatma öncesi hızlı sağlık kapısı ve sonrası dosya kontrolü sürüyor; kritik postflight bulgusu başarı durumunu engelliyor ve DirectInstall'da hash eşleşen Translator değişiklikleri geri alınmaya çalışılıyor.
- Güvenli varsayılan işlem bağımsız mod klasörü + ZIP üretimidir. MO2/Vortex profiline veya indirme/staging alanına otomatik kopyalama ve etkinleştirme kaldırıldı; kullanıcı ilgili yöneticinin kendi arayüzünden içe aktarır/etkinleştirir. Doğrudan kurulum yalnızca açıkça seçildiğinde kullanılabilir. Fallout 76 yama engeli korundu.
- Motor, kalite, fallback ve karakter profili seçimi oyun türü + kurulum yolu kapsamındaki `translation-profile.json` dosyasında saklanır; hızlı seçim ve ayarlar aynı kontrolleri eşzamanlar, çeviri sürerken kilitlenir. Karakter profili sağlayıcılara talimat olarak gönderilmiyor; UI bunu açıkça bildiriyor. Uygulama/çeviri dili şu an yalnızca Türkçe olduğundan dil seçimleri değiştirilebilir gösterilmedi.
- Ayarlara Windows renk seçicisi, arka plan/vurgu/metin rengi, yazı boyutu ve Windows sistem fontu seçimi eklendi. Varsayılan oyun temaları korunuyor. Sistem fontlarının Türkçe glifleri UI audit'te denetlendi; oyun font dosyaları değiştirilmedi. DeepL/Cloud/Azure API anahtarı depolaması mevcut DPAPI kodunu koruyor.
- Motor aşaması adlandırması “Türkçe Çeviri Kalite Kontrolü” oldu. Testlerde motor seçimi değişmeden kalıyor; kalite kontrol davranışı korunuyor.
- Resmî mod yönetimi kaynakları: [MO2 profil API'si](https://github.com/ModOrganizer2/modorganizer/blob/master/src/profile.h), [Vortex mod indirme/kurulum rehberi](https://nexus-mods.github.io/Vortex/users/gettingstarted/DownloadAMod/), [Bethesda Fallout 76 mod politikası](https://help.bethesda.net/app/answers/detail/a_id/44429/~/can-i-use-mods-add-ons-or-other-third-party-programs-with-fallout-76%3F). MO2 profil API'si etkin modlar ve profile ait plugin/load-order/INI yolları gösterdiğinden uygulama bu dosyalara yazmıyor.
- Doğrulama: 67 test başarılı, 1 kurulu oyun testi atlandı, 0 başarısız (68 toplam). Release derleme 0 uyarı/0 hata. WPF sıfır-taşma denetimi 19 ekranı iki çözünürlükte geçti. DPAPI round-trip bu sandbox kullanıcısında Windows kullanıcı profili yüklenmediği için atlandı; bu ortamda API anahtarı depolama doğrulanmış sayılmıyor.
- Ayrı framework-dependent test çıktısı: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage3_AutomationUI_20261127\AetherTranslatorTR.exe`; FileVersion `2.5.0.0`, EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`, App DLL SHA-256 `E842A0F26E08B2AE9D4DB23F5A6944A9479BC9D613F75BFEA284DBC393BDB0C2`. Kurulu EXE güncellenmedi. Hiçbir oyun veya launcher başlatılmadı; kullanıcı Save/INI/mod/Creation/SCSKiller dosyalarına ve oyun kurulumlarına dokunulmadı.
- Açık sınırlar: gerçek oyun çalıştırma/Save yükleme testi yok; bu nedenle runtime uyumluluğu iddia edilmiyor. Mod yöneticisine otomatik etkinleştirme yok. Türkçe dışında uygulama/çeviri hedefi yok. DPAPI gerçek kullanıcı profili testi bu sandbox'ta mümkün olmadı.

## AŞAMA 4 — Oblivion profilleri ve eksik işlevler (27.11.2026)

- Portal ve ayrı çalışma profilleri eklendi: Oblivion Classic (Steam 22330) ve Remastered (Steam 2623190). Kurulum verileri `GameType + gerçek kurulum yolu` ile ayrı tutulur. Önceden projede bulunan Oblivion logo, vitrin ve dört slayt kullanıldı; yeni görsel üretilmedi/indirilmedi. İki oyun için ayrı başlık teması ve dinamik Windows ikon tanımı eklendi.
- **Classic güvenlik durumu:** `Oblivion.exe`, `Data`, `.bsa`, `.esm/.esp` başlık/master referansları ve OBSE plugin klasörü salt okunur sağlık taramasına alınabilir. Tam aktif yükleme sırası, FormID grafiği, TES4 çevrilebilir alt-kayıt whitelist'i, BSA metin çıkarımı ve Oblivion'a özgü paket/kurulum testi henüz doğrulanmadı. Bu nedenle çeviri/patch dışa aktarma ve kurulum fail-closed durumdadır; Construction Set'e yazılmaz.
- **Remastered güvenlik durumu:** `OblivionRemastered.exe` üzerinden Data klasörü varsaymadan ayrı profil açılır; sağlık görünümü yalnızca sürüm bilgisini okur. `.pak` bütünlük taraması, Unreal `LocRes/LocMeta`, klasik içerik katmanı ve Save formatı ayrıştırılmaz. Bethesda resmî mod desteği olmadığını bildiriyor; Translator yama dışa aktarma, kurma, plugin ve Save kurtarma işlemlerini engeller. Resmî Steam dil listesinde Türkçe bulunmuyor.
- Kitap profili yalnızca `BOOK` kayıt gruplarında edebî bağlamı DeepL'in resmî `context` alanına iletir; paragraf/boşluk sayısı kalite kapısında korunur. Karakter tonu da DeepL'in context isteğini değiştirir. Google, Bing ve MyMemory isteklerine sahte context alanı eklenmez. Profil bazlı çeviri belleği ayrılır. Ayrı tür sınıflandırması (şiir, günlük, kronik vb.) henüz yoktur; uygulama kapsamı Türkçe'dir.
- Classic menü araştırması: Bethesda'nın PC el kitabı Construction Set ile oluşturulan ESP eklentilerini belgeliyor; [Construction Set teknik kaynağı](https://cs.uesp.net/wiki/TES_Files) TES4 `.esm/.esp` düzenini açıklıyor; [kitap biçimleme kaynağı](https://cs.uesp.net/wiki/Book_Formatting) `Kingthings_Regular`/font-face kullanımını listeliyor. Font bilgisi Bethesda'nın resmî teknik font matrisi değildir. Bu turda oyun fontu/INI/BSA değiştirilmedi; uygulama Oblivion teması Windows `Georgia` kullanır ve WPF Türkçe glif denetiminden geçti. Remastered font paketi Türkçe için doğrulanmadı.
- Kaynak araştırması: [Bethesda Remastered mod desteği](https://help.bethesda.net/app/answers/detail/a_id/69672/~/does-the-elder-scrolls-iv%3A-oblivion-remastered-support-mods%3F), [resmî diller](https://help.bethesda.net/app/answers/detail/a_id/69502/~/what-languages-does-the-elder-scrolls-iv%3A-oblivion-remastered-support%3F), [Steam Classic](https://store.steampowered.com/app/22330/) ve [Remastered](https://store.steampowered.com/app/2623190/), [Unreal localization formatı](https://dev.epicgames.com/documentation/unreal-engine/localization-overview-for-unreal-engine).
- Doğrulama: 73 başarılı, 1 kurulu Skyrim testi atlandı, 0 başarısız (74 toplam; Stage 3'ün 67 başarılı testi korunuyor). Release WPF uygulama derlemesi 0 uyarı/0 hata. WPF sıfır-taşma denetimi 23 ekranı geçti. DeepL context gönderimi sahte HTTP yanıtıyla doğrulandı; ücretli API çağrısı yapılmadı. DPAPI round-trip sandbox Windows profili yüklenmediği için atlandı.
- Ayrı Release test çıktısı: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage4_Oblivion_20261127`; sürüm `2.5.0.0`; EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; app DLL SHA-256 `49263FFE4C1A88D8E77074B26FF03870386B237AEEB0C593F267DE402BD8B10C`. Kurulu EXE'ye kopyalama yapılmadı.
- Oyun/launcher açılmadı; gerçek oyun testi yapılmadı. Kullanıcı Save, INI, mod, DLC/Creation ve SCSKiller dosyaları değiştirilmedi. Fallout 76 yama engeli korundu; sürüm algılama devam ediyor, çevrim içi oyun için çeviri önbelleği tüketilmiyor.
- Git çalışma ağacı Aşama 2/3'ten önceden kirliydi; mevcut değişiklikler korunup toplu commit atılmadı. `git diff --check` geçti; yalnızca dosya sonlandırma (LF/CRLF) uyarıları kaldı.

## AŞAMA 5 — İşlevsel tamamlama ve kalite denetimi (27.11.2026)

- Portal ve Fallout çalışma ekranlarındaki karakter/boss/tema açıklama etiketleri kaldırıldı. Mevcut Fallout 4 Vault Boy ikonu ve görselleri ile Skyrim içeriği korundu. Fallout 3 ve New Vegas ayrı kartlardır; Fallout 76 kartında tek mevcut hero görseli vardır. Yedi kart 1180×780 ve 980×660 görünümde denetlendi.
- Kitap modu tarih/kronik, din/mit, şiir, günlük/mektup ve büyü araştırması türlerini kaynak metin sinyalleriyle sezgisel sınıflandırır; türler ayrı isteklere ayrılır. Yalnızca DeepL/hibrit desteklenen `context` alanını kullanır. Paragraf ve etiket kalite kapıları sürer. Canlı/ücretli API çağrısı yapılmadı.
- Remastered sağlık denetimi, seçilen kurulumdaki bilinen Unreal Paks klasöründen `.pak` dosya sayısı ve toplam boyutunu salt okunur alır. Paket, LocRes/LocMeta veya metinleri ayrıştırmaz; yama dışa aktarma/kurulum kapalı. Bethesda Remastered modlarını resmî desteklemiyor: https://help.bethesda.net/app/answers/detail/a_id/69672/~/does-the-elder-scrolls-iv%3A-oblivion-remastered-support-mods%3F. Unreal dokümanı LocRes/LocMeta'yı derlenmiş runtime kaynakları olarak tanımlar: https://dev.epicgames.com/documentation/unreal-engine/localization-overview-for-unreal-engine.
- Oblivion Classic tam çeviri/paket desteği açılmadı. Mevcut codec Skyrim/Fallout whitelist ve 24-byte node walker kullanıyor; TES4'e özgü reader/writer, strings/encoding ve gerçek fixture round-trip doğrulaması yok. Bu nedenle plugin yazmak güvenli değil. BSA başlık kontrolü tam arşiv uyumluluğu kanıtlamaz. Construction Set'e yazılmadı. İncelenen kaynaklar: https://assets.ctfassets.net/rporu91m20dc/35hpuLKJ2wsgsaWgKmsqaW/1ba5c2c99d147348094c06d0c8649b79/manual_oblivion-goty_pc_en-us.pdf, https://cs.uesp.net/wiki/TES_Files.
- WPF denetimi 23 render ve 7 portal kartının 2 çözünürlük kontrolünde geçti. Renk/font/ölçek/varsayılan ayarlar, hızlı motor ve pencere ikonları doğrulandı; gerçek oyun font dosyaları değiştirilmedi. DPAPI CurrentUser round-trip sandbox kullanıcısının Windows profili yüklenmediğinden atlandı.
- Doğrulama: 79 başarılı, 1 kurulu Skyrim testi atlandı, 0 başarısız (80 toplam). Release çözüm derlemesi ve ayrı publish 0 uyarı/0 hata. İlk UI denetiminde New Vegas metninde iki taşma bulundu; metin kısaltıldı ve son denetim geçti. `git diff --check` geçti; mevcut LF/CRLF uyarıları kaldı.
- Ayrı test çıktısı: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage5_Quality_20261127`; FileVersion `2.5.0.0`; EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; App DLL SHA-256 `AB4E6EE92D63F99088939A3CB02506E3CA2D4F6FCCCC23720A57A79CABEB435A`. Kurulu EXE güncellenmedi.
- Sonradan iletilen ekran tasarım notu (bu aşamada uygulanmadı): Fallout 3/New Vegas kutusunda iki ayrı logo/oyun seçeneği kutuyu dikey ve yatay dengeli doldurmalı; Fallout 76 kutusunda aynı anda tek görsel görünmeli. HANDOFF'ta sonraki arayüz işi olarak kaydedildi.
- Oyun/launcher açılmadı; gerçek oyun/font/Save davranışı test edilmedi. Save, INI, mod, Creation, SCSKiller veya oyun kurulumlarına dokunulmadı.

### Aşama 5 doğrulama eki (27.11.2026)

- Önceki 79 test sonucuna iki yeni kesin yönlendirme regresyonu eklendi: BingOnly ve DeepLOnly hata durumlarında seçilmemiş sağlayıcılara geçilmedi. Ayrıca TES4 Oblivion için oyun türüne özel 20-byte main-record header ve TES4 MAST bağımlılıklarını salt okunur okuyucu eklendi; PluginScanner ve GameHealthService artık Oblivion profilinde bu header boyunu kullanıyor. Bu, tam TES4 record tree/text reader/writer değildir; plugin translation/export/install hâlâ kapalıdır. Synthetic header/master fixture testi geçti.
- Son tam paket: 82 başarılı, 1 kurulu oyun testi atlandı, 0 başarısız (83 toplam). Motor testleri sahte HTTP handler ile; Auto'nun DeepL'i çağırmadığı, DeepL-only/Hybrid yönlendirmesi, Google/Bing tekli davranışı, sınırlandırılmış hibrit iş yükü, API hata davranışı ve bağlantı testi doğrulandı. Gerçek internet uç noktalarının bu ortamdan kullanılabilirliği doğrulanmadı; gerçek DeepL anahtarı kullanılmadı, ücretli çağrı yapılmadı.
- Son ayrı publish: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage5_Quality_20261127`; FileVersion `2.5.0.0`; EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; App DLL SHA-256 `382CE33E9168ABF2DF1646F0ABA5851212BCE60CBA6D499D26BD82F5EF2AFFCE`. Publish Release 0 uyarı/0 hata. Kurulu uygulama değişmedi.
- DPAPI gerçek kullanıcı profili doğrulaması yapılamadı; sandbox CurrentUser profili yüklenmiyor. Bu nedenle gerçek kullanıcının DeepL anahtar saklama round-trip'i bu çalıştırmada yeniden doğrulanmış sayılmıyor. Önceki 23 render/7 kart WPF audit sonucu korunuyor; UI kodu bu ek doğrulamada değişmedi.

## Portal görsel ve yerleşim düzeltmesi (27.11.2026)

- Fallout 3/New Vegas sağ vitrini tek seçili oyun görselini kutu boyunca `UniformToFill` ile gösteriyor; altındaki iki düğme hover'da ilgili oyunun görselini/aktif çerçevesini değiştiriyor, tıklama çalışma alanını açıyor. WPF taşması ImageBrush yüzeyiyle giderildi.
- Fallout 76 portal vitrini, alt kartı ve ana başlığı tek mevcut görsel + sade oyun adıyla çalışıyor; çevrimiçi profilde yama kapalı durumu korunuyor. Yeni görsel üretilmedi/indirilmedi.
- WPF UiAuditRunner: 26 görünüm geçti; F3/NV hover kaynakları ve F76 tek görsel/başlık kontrolleri geçti. Release solution build 0 uyarı/0 hata.
- Ayrı çıktı: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalLayout_20261127\AetherTranslatorTR.exe` (v2.5.0.0), EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; App DLL SHA-256 `56983188F75F7EAE06A19CC4924E0FD2FE5D088A57C8637FCADC074214EFE453`. Kurulu EXE değiştirilmedi. DPAPI denetimi sandbox kullanıcı profili yüklenmediğinden atlandı.
- Oyun dosyalarına, Save/INI/mod/Creation dosyalarına ve SCSKiller'a dokunulmadı. Önceden var olan, bu görev dışı çalışma ağacı değişiklikleri korundu.

## Oyunlara özel çeviri özellikleri — 27.11.2026

- Dovahzul koruması artık yalnız Skyrim profiline uygulanır. Skyrim dışındaki oyunlarda Dovahzul benzeri sözcükler otomatik atlanmaz; tek sözcüklü, diyalog türündeki belirsiz eşleşmeler Skyrim'de de atlanmaz. `WOOP:FULL` korunması aile kimliğine bağlıdır.
- Edebî BOOK profili yalnız Skyrim ve iki Oblivion profiline açık; çekirdek işlem ve önbellek kapsamı da aynı kuralı uygular. Skyrim phrase-template motoru Oblivion'a ve Fallout'a sızmaz. Her Fallout oyunu ve Oblivion profili için ayrı yerleşik terim sözlüğü eklendi; sözlük aile değiştirilince eski ailenin terimleri temizlenir.
- Önbellek anahtarı oyun ailesi/çeviri dili/karakter/kitap profili kapsamı taşır. Oyuna özel motor ve kalite tercihleri kurulum kapsamındaki profil dosyasında kalır. Ortak teknik etiket koruması ve Türkçe karakter desteği korunur.
- F76 çalışma alanının sol üst çift boss görseli mevcut tek Fallout 76 logosuyla değişti; boss/tema adları F76 görünür başlıklarından ve sürüm notu metinlerinden çıkarıldı. Önceki F3/NV portal vitrini ve hover seçimi korunarak tekrar denetlendi.
- Regresyon paketi: **107 başarılı, 1 opt-in kurulu Skyrim testi atlandı, 0 başarısız** (108 toplam). Release derlemesi 0 hata/0 uyarı. WPF denetimi 26 render geçti; Skyrim, FO3, FNV, FO4, F76 ve iki Oblivion çalışma ekranı ayrı görüntülendi ve aileye özel seçenek görünürlüğü kontrol edildi. DPAPI CurrentUser testi sandbox profili yüklenmediği için atlandı.
- Test çıktısı: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_GameScoped_20261127\AetherTranslatorTR.exe` (v2.5.0.0), EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; app DLL SHA-256 `5A0259B897B27A12562980459CFB8475005461C3572051BD1D46153618C8FBB6`; Core DLL SHA-256 `C7AB227D1BB4C4B69758E3C64C82A887461F1FADB1CBF40D6F76D329B4914B02`. Ekran görüntüleri `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_GameScoped_UiAudit_20261127` altında. Kurulu EXE ve oyun dosyaları değiştirilmedi; hiçbir oyun başlatılmadı.

## Portal tasarım revizyonu — 27.11.2026

- Portal, altı geniş karta dönüştürüldü. Skyrim sürümleri tek kartta; Oblivion Classic/Remastered tek kartta iki bağımsız seçim olarak; Fallout 4 sürümleri tek kartta sunuluyor. Fallout 3 ve New Vegas ayrı kartlarda.
- Fallout 3 ve New Vegas her biri yalnızca kendi mevcut yerel görsellerinden oluşan üç slaytı sırayla gösteriyor; kart görselleri tek tek ve `UniformToFill` kullanıyor. Portalda çevrimiçi görsel eşitlemesi çağrılmıyor.
- Fallout 76 tek mevcut `fallout76_cover.jpg` ile sade ad/çevrimiçi yama kısıtı gösteriyor. Görsel indirilmedi veya üretilmedi.
- Release derlemesi: 0 uyarı, 0 hata. WPF UI denetimi: 18 render geçti; kartlar 1180×780 ve 980×660 boyutlarında, Oblivion sürüm seçimleri aynı kartta ve F3/NV slaytları ayrık doğrulandı. DPAPI CurrentUser round-trip sandbox profili yüklenmediği için atlandı.
- Görüntüler: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalRedesign_UiAudit_20261127`. Test EXE: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalRedesign_20261127\AetherTranslatorTR.exe`, FileVersion `2.5.0.0`, SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`. Kurulu EXE güncellenmedi.
- Oyun, launcher, Save, INI, mod, Creation ve SCSKiller dosyalarına dokunulmadı. Önceden kirli Git çalışma ağacındaki görev dışı değişiklikler korundu; bu turda commit oluşturulmadı.
## Portal görselleri, çeviri bağlamı ve mod paketi — 27.11.2026

- Portal kartları Skyrim, Oblivion, Fallout 4, Fallout 3, New Vegas ve Fallout 76 için mevcut yerel görsellerle anında açılır. Arka planda resmî Steam mağaza ekran görüntüleri yenilenir; uygulama başlangıcında ve altı saatlik aralıkta kontrol edilir, oyun başına en fazla 3 görsel ve 10 MiB/görsel kabul edilir. Kaynak/HTTPS ana makine ve JPEG imzası kontrol edilir; başarısız güncelleme mevcut görselleri silmez. Fallout 76 tek görselli slayt düzeninde kalır; çift boss görseli varsayılan listeden çıkarıldı. Gerçek ağ indirmesi bu geliştirme sırasında çalıştırılmadı.
- Çeviri istek bağlamına her oyun için “oyunun türüne uygun doğal Türkçe, terim/tutarlılık, etiket ve biçim koruma, anlam ekleme/atlama yok” talimatı eklendi. Önceden var olan oyun sözlükleri, oyun bazlı önbellek ve edebî kitap profilleri korundu. Sağlayıcıya bağlam yalnız DeepL’in desteklenen context alanından iletilir; Google/Bing/MyMemory’ye yapay context gönderilmez. Ücretli API çağrısı yapılmadı.
- Mod dışa aktarma artık bağımsız `ModAdı\Data\...` klasörü ve `Data/...` ZIP girdileri üretir; MO2/Vortex FOMOD meta verisi kökte kalır. Boş hedef yerel AetherTranslator dışa aktarma alanına gider; hedef oyun klasörünün içindeyse dışa aktarma reddedilir. Paket doğrulayıcı yeni Data kökünü inceler. DirectInstall açık seçim olarak değişmedi; bu görevde oyun dosyalarına yazılmadı.
- Mod yöneticisi yerleşimi için [MO2 kurulum rehberi](https://github.com/modorganizer2/modorganizer/wiki/troubleshooting), [Fallout 4 MO2 video rehberi](https://www.youtube.com/watch?v=Y-M-tvRr2oA) ve [New Vegas mod rehberi](https://www.youtube.com/watch?v=gA_vRiC3Gdw) kaynak olarak incelendi. Video sayfaları/başlık ve bölüm bilgileri erişildi; oynatımın baştan sona doğrulaması yapılmadı.
- Doğrulama: testler 107 başarılı, 1 kurulu oyun verisi isteyen test atlandı, 0 başarısız (108 toplam). WPF denetimi 18 render geçti; DPAPI CurrentUser doğrulaması sandbox profili yüklenmediği için atlandı. Release yayımlaması v2.5.0.0; derlemede 0 uyarı/0 hata.
- Ayrı test uygulaması: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_LiveArtwork_Update_20261127_final\AetherTranslatorTR.exe`; App DLL SHA-256 `9694F24AED88D9F1DD71BFEBC4D35C3C640BCBA18932A1CE1833D4E3FEDD9BB0`; Core DLL SHA-256 `A18379A0A8F880E435E9880AFB6F22686726277B2CBD156C7918F9A370D1F1B5`. EXE bootstrap hash `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17` (framework-dependent .NET host). Kurulu uygulama/oyun başlatılmadı; gerçek oyun, gerçek Steam görsel yenilemesi ve mod yöneticisi kurulumu bu turda denenmedi.
- WPF kanıtları: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_LiveArt_UiAudit_20261127_final`. Önceden kirli Git değişiklikleri korundu; bu görevde commit atılmadı.

## Uygulama içi teslim ve dağıtım klasörü temizliği — 27.11.2026

- Önceki ayrı `Documents\Codex\AetherTranslatorTR_*` test EXE'leri nedeniyle gerçek kullanımdaki `publish\AetherTranslatorTR.exe` eski kalmıştı. Güncel kaynak şimdi gerçek dağıtım klasörüne aktarıldı ve görünen sürüm 2.5.1 olarak güncellendi. Sürüm notlarına portal yenilemesi, oyun bazlı çeviri bağlamı ve Data köklü güvenli paketleme uygulama içinde eklendi.
- `publish` klasörü temizlendi: tek güncel self-contained EXE, sekiz güncel oyun sözlüğü ve mevcut `data\translation_cache.db` kaldı. Eski PDB dosyaları kaldırıldı. Önceki klasörün doğrulanmış yedeği: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PublishBackup_Pre_2.5.1_20261127.zip`.
- Güncel EXE SHA-256: `725945909A64832C97D4894CE5EFF56CEEFCD4579C44BAF95CB1C09908313998`; boyut 80,030,424 bayt. Önceki cache 12,288 bayt olarak korundu. `publish` içeriği kontrol edildi.
- Regresyonlar: 107 geçti, 1 kurulu Skyrim verisi gerektiren test atlandı; WPF UI denetimi 18 render geçti; Release publish 0 hata/uyarı.
- Documents\Codex içindeki eski AetherTranslatorTR test/ekran görüntüsü klasörlerini topluca silme isteği auto-review tarafından reddedildi: işlem önceki staging, güvenlik ve denetim çıktılarının çoğunu geri alınamaz biçimde silecekti ve her hedef için yedek yoktu. Bu klasörler korunuyor; silinecek klasörleri seçmek veya tümünü yedekleyip arşivlemek için kullanıcıdan net onay bekleniyor.
- Uygulama paketi WPF denetiminden geçti; sandbox içinde görünür uygulama penceresi/gerçek kullanıcı açılış testi doğrulanamadı. Oyunlar açılmadı ve oyun/Save/INI/mod/Creation dosyaları değiştirilmedi.

## Teknik bulgular için güvenli 2.5.2 test paketi — 27.11.2026

- Oblivion Classic profili için 20 bayt TES4 kayıt başlığı artık plugin tarayıcıdan codec'e ve paket oluşturucuya kadar taşınıyor. Sentetik Oblivion TES4/MAST dosyası kayıpsız round-trip ve yapısal doğrulama testinden geçti. Oblivion çeviri/paketleme desteği kapalı kalıyor; bu codec testi tam oyun desteği anlamına gelmez.
- Oyun varsayılanı CP1254 kodlama testi Oblivion Classic'i de kapsıyor. Crash log dosya ayırımı `CreateNew` ile eşzamanlı exception handler'larda çakışmayacak şekilde güvenli hale getirildi.
- Son doğrulama: 120 başarılı, 1 atlanan (kurulu Skyrim verisi gerektiren opt-in), 0 başarısız; Release derleme 0 uyarı/0 hata; WPF UI denetimi 18 render geçti. DPAPI CurrentUser testi sandbox profilinin yüklenmemesi nedeniyle atlandı.
- Ayrı test uygulaması: `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR\_test_2.5.2\AetherTranslatorTR.exe`, FileVersion 2.5.2.0. EXE SHA-256 `57B9E059D8B81DB4F4A774D6C67FA159041F62D86F11367FDB231E639442B8D0`. Bu klasör uygulama başlatılarak test edilmedi; oyun/Save/INI/mod/Creation ve mevcut EXE değiştirilmedi.
- Kurulu uygulama 2.5.1 olarak kalıyor. Onay verilmeden çalışan süreç kapatılmayacak ve masaüstü uygulaması üzerine yazılmayacak. Çalışma ağacındaki önceki kullanıcı değişiklikleri korundu; commit atılmadı.

## Masaüstü 2.5.2 self-contained teslimi — 27.11.2026

- Kullanıcı onayıyla tek dosyalı, win-x64 self-contained EXE masaüstüne aktarıldı; FileVersion 2.5.2.0, SHA-256 `23E5CFE5F5291CA37A7B9E5498D6BA7E3599301E915F1B02B524E6680535C71D`. Yanında 8 oyun sözlüğü var; masaüstü kökünde DLL/PDB yok.
- 2.5.1 EXE ve sözlükler hash manifestiyle yedeklendi: `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR\AetherTranslatorTR_backup_2.5.1_pre_2.5.2_20261127_201445`.
- Açılış gözle doğrulandı: portal penceresi `AetherTranslator TR v2.5.2 — Bethesda Türkçe Çeviri Stüdyosu`; süreç yanıt veriyor. `_test_2.5.2` DLL yığını ve tek dosyalı staging klasörü temizlendi; ModOutput ve raporlar korundu.

## Motor ve paketleme güvenliği — 27.11.2026 (kaynak)

- Skyrim LE, Fallout 3/NV CP1254 varsayılanları korunuyor; diğer profiller UTF-8 kullanıyor. Oblivion Classic de TES4 özel durumu nedeniyle CP1254 olarak kalıyor. Arayüz Translate dosyaları strict UTF-16 LE okuyup yazıyor.
- `SkippedBrokenTag` satırları paket çeviri haritasına girmez: Replace stratejisinde kaynak metin korunur; AddTurkishLanguage stratejisinde ilgili String ID/Interface key dışlanır; plugin rewrite haritası da bozuk satırı atlar. Rapor denetimde hata olarak kalır; tamamlandı/%100 onayı verilmez.
- MO2/Vortex klasör dışa aktarımında mod kökünde `Strings`, `Interface` ve pluginler bulunur; ZIP paketi standart `Data/...` yolunu korur. Çalışma alanı mevcut mod çıktısını ezmez. Var olan çeviri taraması mod kökündeki `Strings` klasörünü yeniden kullanabilir.
- Oblivion Classic codec 20-byte TES4 header bilgisini tarama, yazma ve uyumluluk doğrulamasına taşır; profilin tam çeviri desteği kapalı kalır. INFO kayıtlarında `VoiceAssetHint` plugin/FormID içerir; gerçek konuşmacı/asset yolu doğrulanmadığı için uydurulmaz.
- Release build: 0 uyarı, 0 hata. Bu dar kaynak güncellemesinde test paketi çalıştırılmadı. Masaüstündeki çalışan 2.5.2 EXE bu kod değişiklikleriyle yeniden yayımlanmadı.

## Performans ve çıktı güvenliği — 27.11.2026 (kaynak)

- Clients5 güvenli batch sınırı 5.000 karakter / 64 satıra çıkarıldı; pipeline aynı sınıra hizalandı. Bing için mevcut 900 karakter / 36 satır sınırı korunuyor. Varsayılan/Fast worker paralelliği 8, chunk sayısı 4.
- SQLite cache yazımı artık her 400 girdide senkron kuyruk sayımı yapmıyor: 1.000 geçerli çeviride seri, asenkron flush yapıyor ve hata halinde kuyruk girdilerini geri koyuyor. `LoadForSources` birebir tekrar eden kaynakların hash’ini yeniden hesaplamıyor; pipeline büyük/küçük harf ve dış boşluk farkı olan satırları, teknik etiket imzaları aynıysa, tek çeviri isteğinde birleştiriyor.
- Eksik API/onarım batch yanıtları artık indeks hatası/çökme üretmiyor; etkilenen kayıtlar kaynak metinle `Error` olarak kalıyor. GMST/SHRT/kısa FULL etiketlerinde aşırı uzun genişleme kalite hatası sayılıyor; başarısız/etiketi doğrulanmamış satırlar yeni pakete çeviri olarak yazılmıyor.
- Interface Translate yalnız UTF-16 LE BOM ile okunuyor; çevrilmiş literal tab/CR/LF tek satıra temizleniyor, `\\n` korunuyor, tag parity bozulursa kaynak değer kalıyor.
- MO2/Vortex klasör çıktısı artık seçilen çıktı köküne doğrudan `Strings/`, `Interface/` ve plugin dosyalarını yazar; ZIP aynı ModOutput kökünde kalır ve `Data/...` içerik yapısını korur. Dolu hedef güvenlik için reddedilir; önceki çıktı değişmeden kalır. Eski geçerli Strings kaynağı doğrudan kökten taranabilir.
- Kod sayfası varsayımları (LE/FO3/NV/Oblivion Classic CP1254; Skyrim SE/AE/VR ve Fallout 4 UTF-8) korundu. Fallout NOTE FULL/TNAM ve TERM ITXT metin kurallarıyla DATA binary dışlaması için regresyon testleri eklendi.
- Doğrulama: Release testleri 131 başarılı / 1 kurulu oyun testi atlandı / 0 başarısız; Release solution build 0 hata / 0 uyarı. Live test opt-in olduğundan API/gerçek oyun çağrısı yapılmadı. 15 dakika sınırı gerçek Skyrim/Creation iş yükünde ölçülmedi; bu süre garanti edilmez.
- Kurulu masaüstü 2.5.2 EXE, oyun dosyaları, Save ve INI değiştirilmedi; yeni EXE yayımlanmadı.

## Kaynak devir notu — paket ve değişken güvenliği (27.11.2026)

- Etiket bütünlüğü bozuk satırlar yalnızca rapora hata olarak kalır ve çeviri paketine yazılmaz. Kaynak İngilizce içerik korunur; yeni dil dosyasında ilgili String ID/Interface satırı atlanır.
- Manager mod klasörü kökü doğrudan `Strings/`, `Interface/` ve plugin dosyalarını içerir; ZIP `Data/...` yapısını korur. Mevcut çeviri yeniden kullanım yolu mod kökünden Strings dosyalarını bulur.
- `GameCompatibilityTester` seçili profilin oyun türünü TES4 verifier'a aktarır; Classic 20-byte başlık doğrulaması korunur. CP1254/UTF-8 varsayılanları ve UTF-16LE Interface codec'i mevcut.
- Release derleme 0 warning/error. Bu değişiklikten sonra testler çalıştırılmadı; mevcut masaüstü uygulaması hâlâ önceki 2.5.2 binary'si, yeni kaynak kodu kurulmadı.

## Menü teması ve motor güvenliği promptu — 27.11.2026

- Portal hover önizlemesi son seçili oyunun görsel/renk atmosferine çıkışta geri döner; portal seçim butonlarının vurgu renkleri Skyrim, Oblivion, Fallout 4, Fallout 3, New Vegas ve Fallout 76 profiline göre ayrıldı. Workspace dropdownları mevcut oyun temasını kullanmaya devam ediyor.
- Oblivion Classic/Remastered yükselen alev-köz animasyonları mevcut WPF Canvas efektleriyle korunuyor. Fallout 76 görünümünde karmaşık perk görseli yok; mevcut tek kapak/logoyla sade düzen korunuyor.
- Fallout note/terminal içerik eşlemesi, tek satır/teknik etiket koruması, bozuk tag satırlarının kaynak metinle korunup AddTurkish paketinden dışlanması, MO2 mod kökünde Strings/Interface ve Classic 20-byte TES4 doğrulaması korunuyor. VoiceAssetHint gerçek ses yolu doğrulanmadığı için yalnız plugin/FormID ipucu taşır.
- Release build başarıyla tamamlandı: 0 uyarı, 0 hata. Bu turda test/UI audit çalıştırılmadı. Açık masaüstü 2.5.2 EXE yeni kaynakla değiştirilmedi.

## v2.5.3 dağıtım kapanışı — 27.11.2026

- Release single-file yayımlama ve kurulum tamamlandı. Masaüstü uygulaması `2.5.3.0` olarak açıldı; `dictionaries/` içinde 8 sözlük mevcut, masaüstü klasöründe DLL/PDB ve yeni yedek/`.bak` dosyası yok.
- İlk açılışta yakalanan `ApplyVisualTheme` kurucu sıralama hatası düzeltildi; son Release derlemesi 0 hata/0 uyarı, testler 132 başarılı / 1 atlandı / 0 başarısız tamamlandı.
- 2.5.2 geri dönüş yedeği `Documents\Codex\AetherTranslatorTR_backup_2.5.2_pre_2.5.3_20261127_214440` altında. Kurulu EXE SHA-256: `1826842714D300AF0797038466021C60735532632D6B4F966F31F9527180C8C3`.
- Uygulama penceresi `AetherTranslator TR v2.5.3 — Bethesda Türkçe Çeviri Stüdyosu` olarak doğrulandı. Gerçek oyun/API çeviri testi ve 15 dakika iş yükü ölçümü yapılmadı; bu sonuçlar doğrulanmış sayılmaz.

## v2.5.4 oyun soundtrack güncellemesi — 27.11.2026

- Sentetik olarak üretilen kısa WAV temalar varsayılan listeden kaldırıldı. Skyrim (Dragonborn), Oblivion Classic/Remastered (Harvest Dawn), Fallout 4 (Main Theme), Fallout 3 (Main Title), New Vegas (Main Title) ve Fallout 76 (Main Theme) için resmî Spotify albüm bağlantıları eklendi.
- Telifli soundtrack dosyaları indirilmedi/pakete gömülmedi. Spotify düğmesi seçili oyunun resmi albümünü varsayılan tarayıcı/Spotify uygulamasında açar. Yerel MP3/WAV oynatma korunur; yerel parça yokken seek/ses kontrolleri etkisiz olduklarını gösterecek şekilde pasif kalır. Eski AppData müzik dosyaları silinmedi ve yeni varsayılan olarak okunmuyor.
- New Vegas ekran görüntüleri ilerideki UI referansı olarak kaydedildi; bu turda oyun arayüzü ve görseller değiştirilmedi.
- Release build başarılı: 0 hata, 0 uyarı. Test paketi bu müzik değişikliği için çalıştırılmadı. Desktop EXE 2.5.4.0 olarak güncellendi; 8 sözlük aynı hash'lerle korundu, DLL/PDB yok.
- Önceki sürüm yedeği `Documents\Codex\AetherTranslatorTR_backup_2.5.3_pre_2.5.4_20261127_220705` altında. Yeni EXE SHA-256: `AF2CB647CFCDC4B156EFCA44CA2F18E1CA5212B86CB7B033B08671C66B3B539C`.
- EXE süreci çalışıyor; UI automation penceresini listelemediği için görünür ekran doğrulaması yapılmadı. Gerçek Spotify playback doğrulanmadı.

## Kaynak doğruluğu ve paket güvenliği — 28.11.2026

- Release çözüm/Core derlemesi: 0 hata, 0 uyarı. Tam test: 160 geçti, 1 atlandı, 0 başarısız. Atlanan test kurulu Skyrim manifest koşuluna bağlı.
- Başarısız çeviri/kaynak taramasında paket ve doğrudan Data kurulumu engelleniyor. UTF-16 LE arayüz dosyası ayrıca doğrulanıyor; bozuk dosya reddediliyor.
- Skyrim için yalnızca sınırlı pilot kapsamı kanıtlı; bu tüm oyunun %100 çevrildiğini göstermez. Fallout 3/NV kayıt kuralları, Fallout 4 BA2 DX10, Oblivion Remastered Unreal arşivleri ve aktif MO2/Vortex overlay çözümü eksik.
- Fallout 3 örneği salt okunur listelendi; eski çeviri, font, doku, ses veya video içeriği kopyalanmadı.
- Kaynak kod değişiklikleri Documents\Codex kaynak checkout'unda; bu klasör dağıtım EXE + sözlükler klasörüdür. EXE bu turda henüz değiştirilmedi. Oyun/Save/INI/mod/Creation/SCSKiller dosyalarına ve ücretli API'ye dokunulmadı.

## Son dağıtım sonucu — 28.11.2026

- Tek dosyalı, self-contained win-x64 Release EXE 2.0.0.0 üretildi (~80,6 MB). Dağıtım klasörüne yalnızca EXE güncellendi; mevcut `dictionaries` korundu, PDB/DLL kopyalanmadı.
- Eski EXE Documents\Codex içindeki tarihli yedeğe alındı ve SHA-256 ile doğrulandı. Kurulu proje EXE'sinin hash'i publish çıktısıyla eşleşiyor.
- Güncellenen uygulama başlatıldı; v2.0 ana penceresi açıldı. Pencereyi normal kapatınca süreç tamamen sonlandı, arka plan süreci kalmadı.
- Bu yalnızca raporlama/dağıtım güvenliği güncellemesidir; oyunda %100 çeviri veya Skyrim runtime/save testi değildir. Oyun/Save/INI/mod/Creation/SCSKiller dosyalarına yazılmadı ve ücretli API çağrılmadı.

## Skyrim gerçek kapsam denetimi — 28.11.2026

- Uygulamanın ModOutput paketini ve Skyrim kurulumundaki daha önce sayılmış kaynak kapsamını salt okunur karşılaştırdım. Mevcut test ZIP'i iki Creation için 5 lokalizasyon tablosu ve 456 kayıt içeriyor; ana oyun, DLC/diğer Creation'lar ve Translate_English arayüz anahtarları pakette yok.
- Paket içindeki eski FOMOD metni “%100 Türkçe” iddiasını taşıyor. Kaynak kodundaki güncel üretici metni seçilen kapsamı doğru belirtiyor; diskteki ZIP eski. Bu nedenle ZIP tam yama sayılmamalı. Bu turda ZIP değiştirilmedi ve oyuna kurulmadı.
- Verilen Skyrim 2.6.1 örnek RAR'ının BSA'sı v105/332 öğe: 79'ar STRINGS, DLSTRINGS, ILSTRINGS tablosu, 15 SWF, 1 GFX ve 64 DDS dahil. Sadece yapısal sayım yapıldı; çeviri cümleleri/varlıkları kopyalanmadı.
- Eski Skyrim paketi ile Aether çıktısı arasındaki temel fark: referans paket BSA içinde geniş dil tabloları ve arayüz varlıkları taşıyor; Aether'ın mevcut çıktı kapsamı yalnızca iki Creation. Kod BSA v105 okuyabiliyor fakat BSA yazmıyor.
- 92.797 kayıtlık önceki kurulu kaynak sayımını 15 dakikada bitirmek için yaklaşık 103 kayıt/saniye gerekir; ölçülmüş tam iş yükü yok. %100 Türkçe ve 15 dakika şu an doğrulanmış hedef değil.
- Nexus sayfalarının erişim/izin durumu ve kullanıcı INI koruma kuralı için ayrıntılar HANDOFF ve LOCALIZATION_SUPPORT_LIMITS'e işlendi. Oyun, Save, INI, mod, Creation, SCSKiller ve API durumunda değişiklik yok.


## Takip düzeltmesi — 28.11.2026

- Yukarıdaki ilk incelemeden sonra eski ZIP'in yanlış FOMOD “%100” açıklaması, yalnızca paket içi fomod/info.xml değiştirilerek “iki Creation / 456 kayıtlık kısmi test paketi” olarak düzeltildi.
- Paket öncesi bire bir kopyası ve SHA-256 doğrulaması Belgeler\Codex\AetherTranslatorTR_backups altında tutuluyor. ZIP'in diğer 6 girdisinin açılmış içerik hash'leri değişmedi; toplam girdi sayısı 7.
- Paket oyuna kurulmadı. İçerik hâlâ kısmi; tam Skyrim Türkçe yaması değildir.


## İki Creation için anahtar karşılaştırması — 28.11.2026

- Kullanıcının verdiği eski BSA, AetherTranslator'ın gerçek v105 okuyucusuyla açıldı. Yalnızca ccasvsse001-almsivi ve ccafdsse001-dwesanctuary için tablo kimlikleri karşılaştırıldı; çeviri satırları gösterilmedi veya kopyalanmadı.
- Beş tabloda Aether çıktısındaki 456 kayıt kimliğinin tamamı eski örnekte de bulundu. 53 değer birebir aynı, 403 farklıydı. Eşleşen kimlikler yalnızca bu iki Creation'ın kayıt kapsamını doğrular; metin kalitesini, güncelliği veya tüm oyunu doğrulamaz.
- Olumlu teknik kanıt: gerçek bir Skyrim v105 BSA'sı okundu ve iki seçili Creation'ın tablo anahtar kümeleri karşılaştırıldı. Tam Skyrim paketi için kanıt değildir.

