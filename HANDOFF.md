# Devir notu

## Güncel — v2.0 açılış müzikleri ve alt oynatıcı/panel düzeni (28.11.2026)

- Seçilen oyuna göre sabit açılış müziği seçilir. `SetMusicMode` her seçimde o profilin `StartupTrackIndex` değerini sıfırlar ve diğer WebView oyuncularını duraklatır; karıştırma sonraki parçalarda etkilidir. Skyrim: kullanıcının Dragonborn bağlantısı; Oblivion: Reign of the Septims; Fallout 3: Main Title; Fallout 4: Inon Zur ana tema; Fallout 76: Burning Springs ana menü teması. Bethesda’nın önceki resmî Inon Zur Original Main Theme videosu ile Country Roads seçkide korunur.
- `MainWindow.xaml` alt durum alanı ve logu oyun temasına bağlı `WorkspaceFrameCard` çerçevesinde. Log sabit 118 px; kaydırma çubukları gizli. Tek geniş çerçeveli oynatıcıda parça adı, ilerleme/süre, shuffle, taşıma, ses ve MP3 ekleme bulunur. Müzik stüdyosu opak arka planla görünür; alttaki denetimler üst üste binmez.
- Kapatma kökü `HideToTrayOnClose` seçeneğiydi: X pencereyi gizleyip tek-instance mutex'ini süreçte bırakıyordu. Tepsiye gizleme ve bu ayar kaldırıldı; X şimdi çeviri işlerini iptal edip müziği durdurduktan sonra uygulamayı tamamen kapatır. Eski ayar dosyasındaki alan yok sayılır.
- Release build: 0 hata / 0 uyarı. Test: 138 başarılı, 1 atlandı, 139 toplam. Ayrı paket `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_StartupThemes_Frame_20261128`; 1 self-contained EXE + 8 sözlük; SHA-256 `89AEC83546AB0084CEA3FE18254DCC95A8350DB39C7FCD222E2290ACD4020766`. Masaüstündeki EXE ve 8 sözlüğün hash'i paketle eşleşiyor; DLL/PDB yok. Önceki masaüstü EXE+sözlük yedeği `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_desktop_backup_before_close_fix_20261128` içinde hash doğrulandı. Windows'ta gerçek aç/kapat testi iki kez geçti; mutex uyarısı görülmedi ve sonrasında süreç kalmadı. Masaüstü uygulaması son testten sonra kapalı bırakıldı.
- Bethesda’nın [Burning Springs çıkış notları](https://fallout.bethesda.net/en-US/news/fallout-76-burning-springs-release-notes) yeni menü müziğinin bu güncellemeyle geldiğini belirtiyor; [20 Ekim 2026 notlarında](https://fallout.bethesda.net/en-EU/news/fallout-76-update-notes-october-20) yeni tema değişimi yok. Açılış parçası [Burning Springs menü teması kaydına](https://www.youtube.com/watch?v=3eZZUHrUbGg) geçirildi. Sonraki sezon temaları otomatik algılanmaz; gerçek oyun ses çıkışı ayrıca denenmedi.
- Bu aşamanın kaynakları: Bethesda’nın [Burning Springs çıkış notları](https://fallout.bethesda.net/en-US/news/fallout-76-burning-springs-release-notes), [20 Ekim 2026 güncelleme notları](https://fallout.bethesda.net/en-EU/news/fallout-76-update-notes-october-20), [Burning Springs menü teması kaydı](https://www.youtube.com/watch?v=3eZZUHrUbGg), [Fallout 76 Original Main Theme](https://www.youtube.com/watch?v=i_7po_3Whl0) ve [Fallout 4 / Inon Zur Main Theme](https://www.youtube.com/watch?v=xn8fQMRsaqU); [Spotify Now Playing](https://support.spotify.com/sm-en/article/now-playing/) ve [Windows medya oynatıcı yönergeleri](https://learn.microsoft.com/windows/apps/design/controls/media-playback).

## Güncel — v2.0 Oblivion, hata kurtarma ve masaüstü yayın (28.11.2026)

- Oblivion Classic test kapsamı artık sentetik gerçekçi BSA v104 + zlib/CP1254 Strings ve 20-byte TES4 plugin kayıt fixture'larını içeriyor. DIAL/INFO/BOOK/WEAP/ARMO örnekleri ile binarinin korunması test edildi. Tam çeviri desteği güvenlik kapısında kapalı kaldı; kayıt kurallarının tüm Oblivion kapsamı kanıtlanmadı.
- `TranslationPipeline` batch HTTP/timeout/eksik yanıt durumunda en çok bir 1,2 sn gecikmeli tekil istek dener; hatalı tek satırlar diğer batch'leri durdurmaz. Sonuçta INFO diyalog hataları sayılır. `BtnRetryMissing` görünür olduğunda yeniden tarama ve önbellek kullanımıyla tamamlanmamış satırların tekrar işlenmesi başlatılır.
- Online müzik eşlemesi altı grubu kapsar; Oblivion Remastered, mevcut Oblivion soundtrack oynatıcısını kullanır. Gerçek ses çıkışı dinleme testi yapılmadı.
- Son Release build: 0 hata / 0 uyarı. Testler: 137 başarılı, 1 atlandı, 138 toplam. Test tekrarları her aşamada başarılı.
- v2.0 tek EXE + 8 sözlük masaüstüne kopyalandı ve hash eşleşti (`4E066952AABF6EE6CB6B5DA19C1E2E500152A2FC027EF2B1A39F03C7BC5FC29B`). Yayın klasörü: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_Oblivion_Retry_Music_20261128`; önceki EXE/sözlük yedeği: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_backup_v2.0_before_Oblivion_Retry_Music_20261128`. Yeni masaüstü uygulaması PID 4464 ile açıldı, yanıt veriyor ve v2.0 başlığını gösteriyor.
- Çalışma ağacı bu iş başlamadan da çok sayıda değişiklik içeriyordu; geniş commit veya temizleme yapılmadı. Yalnızca bu aşamanın fixture, kurtarma, UI düğmesi ve Oblivion müzik eşlemesi değişiklikleri eklendi.

## Güncel — v2.0 Fallout 76 ve MP3 oynatıcı (28.11.2026)

- `GameYoutubePlaylists.Fallout76` 10 kullanıcı seçkisi parçasını parça başına ayrı video kimliğiyle oynatır; Country Roads ilk olarak kullanıcının verdiği videodan çalar. İndirme yapılmadı.
- `GameProfileCombo_SelectionChanged` müzik profilini de eşitler. `SetMusicMode` önce eski WebView2 oynatıcılarının duraklatılmasını bekler ve hızlı profil değişikliklerinde eski isteklerin sonradan müzik başlatmasını önler.
- MP3 kitaplığı kök yolu ve yerel dosya/çevrimiçi seçki seçimi ayarlarda saklanır. İçeri aktarılan dosyalar seçili oyun adına özel alt klasöre kopyalanır. Aynı parça listesi ayarlarda, büyük müzik panelinde ve alt çubuk üstündeki mini açılır oynatıcıda seçilebilir. Oyun ikonları player paneline bağlandı.
- Release build 0 hata/uyarı; self-contained single-file publish başarılı. Testler ve canlı ses doğrulaması çalıştırılmadı. Uygulama v2.0 başlığıyla başlatıldı ve süreç yanıt verdi.
- Desktop EXE hash `59123A6A70E43BD8A370B3CD2DD42BAA9E8D34F8B003FFEC27F58B5ADDD97EAD`; 8 sözlük, PDB yok. Önceki dosyalar: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_backup_v2.0_before_FO76_MP3_Player_20261128`.
- Dikkat: Canlı medya akışı/duraklatma ölçülmedi. UI oynatım testi sonraki doğrulamada yapılabilir.

## Güncel — v2.0 Oblivion soundtrack ve kart yerleşimi (28.11.2026)

- `GameYoutubePlaylists.OblivionClassic` kullanıcı bağlantısından 7 seçilmiş parçayı verilen zaman sınırlarıyla içeriyor; yalnız Classic profiline bağlandı. `MainWindow` için Oblivion Classic WebView2 oynatıcısı eklendi.
- Altı portal kartı ortak 300 px yüksekliğe sabitlendi. Kapanış akışı beş çevrimiçi oynatıcının `StopAsync()` çağrılarını bekliyor ve WebView2'yi durduruyor. Masaüstü uygulaması zarifçe kapatılıp yeniden başlatıldı; son süreç v2.0 başlığıyla yanıt veriyor.
- Release build 0 hata/uyarı; self-contained single-file publish başarılı. Testler ve çevrimiçi ses çıkışı doğrulanmadı.
- Masaüstü EXE SHA-256 `3A361DC3CA74B795BFE280FA77238C24C54EE55E2DC0CAFA16556859086B8751`; 8 sözlük, PDB yok. Önceki EXE ve sözlük yedeği: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_backup_v2.0_before_OblivionMusic_20261128`.
- Gerçek müzik çalarken pencereyi kapatıp sesin kesildiği ayrıca dinleyerek doğrulanmadı; uygulama kapanış ve tekrar açılış duman kontrolü geçti.

## Güncel — v2.0 Fallout: New Vegas soundtrack (28.11.2026)

- `GameYoutubePlaylists.FalloutNV` kullanıcının verdiği video ve 12 zaman kodlu parçayı içeriyor. Parça sonları resmi Steam soundtrack süreleriyle ayarlı. `MainWindow` içinde FalloutNV'ye ayrı WebView2 profili bağlandı; yalnız New Vegas seçiliyken oynuyor ve oyun seçimi otomatik başlatıyor.
- Release build 0 hata/0 uyarı; birim testleri ve gerçek playback denenmedi. Paket `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_FalloutNVMusic_20261128`; v2.0.0 metadata, 8 sözlük, PDB yok.
- Masaüstü update hash `B4157CCB30153F2CBFA62AD82FCD8892C723EE51E88237FEF37F5AEBC2C8A8F5`, stage ile aynı. Yedek `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_backup_v2.0_before_FalloutNVMusic_20261128`. Uygulama v2.0 başlığıyla başlatıldı, yanıt veriyor.
- Sonraki doğrulama: New Vegas çalışma alanında oynatıcıyı açıp `Main Title` ile track picker/sonraki/önceki akışını sesli dene. URL'nin YouTube erişilebilirliği ve gerçek ses çıkışı henüz doğrulanmadı.

## Güncel — v2.0 Fallout 3 müzik kodu (28.11.2026)

- `SkyrimYoutubeChapters.cs` Fallout 3 için 9 seçilmiş vokal parçayı ayrı video kimlikleriyle tanımlar; `MainWindow.xaml(.cs)` ayrı Fallout 3 WebView2 oynatıcısı, seçimle otomatik başlatma, volume-down (%10), parça geçişi ve hareketli barları içerir. Uygulama metinlerinde sağlayıcı adı kaldırıldı; gömülü oynatıcı markalaması bilerek gizlenmedi.
- `dotnet build BethesdaTrTranslator.sln -c Release --no-restore`: 0 hata/0 uyarı. Testler çalıştırılmadı. Fallout 3 gerçek ses/arayüz denemesi yapılmadı.
- Tek dosyalı self-contained yayım: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_Fallout3MusicFresh_20261128` (8 sözlük, PDB yok), sürüm metadata 2.0.0.0 / 2.0.
- Publish ve masaüstü hash'i aynı: `52E7C724D531E8A38813F39F0F84EC291BC5DFA1A759A9A63E02DDCED2BA785A`. Publish öncesi yedek de aynı byte içeriğinde; yedek `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_backup_v2.0_before_FO3music_20261128`. Masaüstünde 8 sözlük var. Uygulama başladı ve yanıt verdi, FileVersion/ProductVersion 2.0.0.0 / 2.0. CUA WPF penceresini göremediği için parça seçimi, ses çıkışı ve animasyon görsel olarak doğrulanmadı; gerçek oynatma denemesi sonraki iş.
- Kaynak Git ağacı önceden kirli ve `SkyrimYoutubeChapters.cs` untracked; geniş commit oluşturma.

## v2.5.6 — Fallout 4 favori radyo parçaları (28.11.2026)

- Fallout 4 için kullanıcının sağladığı YouTube derlemesinden 13 Diamond City Radio favorisi adla seçilebilir; bölümler sonraki şarkı başlığında kesilir. Zaman damgaları aynı parça sırasındaki başka bir zaman damgalı derlemeden alındı; birebir ses sınırları ayrıca doğrulanmalı.
- Skyrim ve Fallout 4 ayrı genel YouTube oynatıcı örnekleri ve WebView2 profil klasörleri kullanır. Yalnız gerçek portal oyun seçimi otomatik başlatır; hover ve görsel denetim bunu başlatmaz. Diğer oyunlar için kullanıcı bağlantısı bekleniyor; yerel kullanıcı parçaları seçili oyunda otomatik çalar.
- v2.5.6 Release single-file publish geçti (0 hata/uyarı). Test paketi `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_2.5.6_Fallout4MusicTest`, SHA-256 `11CADA7BCEEB2F7CB1EA953ED05CA35DA00AFC2C21BDDC1F85877D0A3FB8045A`; 8 sözlük, PDB yok. Masaüstü EXE ve sözlükler güncellendi; eski v2.5.5 yedeği `Documents\Codex` altında ve hash'i doğrulandı.
- Eski süreç kapatılıp yeni EXE başlatıldı. Windows süreci mevcut, fakat CUA pencere envanteri ana pencereyi göstermedi; Fallout 4 parça seçimi ve ses çıkışı gerçek arayüzde doğrulanmış değil. Unit test çalıştırılmadı. Zaman kodları aynı sıralı derlemeden eşleştirilmiş yaklaşık sınırlar.
- Kaynak Git ağacı önceden kirli; kapsam dışı dosyaları commit etme.

## Güncel müzik teslimi — v2.5.5 (28.11.2026)

- Skyrim için kullanıcı videosu `nRe3xFeyhVY` WebView2/YouTube IFrame API ile uygulama içine gömüldü; 40 bölüm adla seçiliyor. Testte “Unbroken Road” 5:02 başlangıcına doğru atladı ve oynatıcı oynatma durumunu bildirdi.
- Tek dosyalı test yayını ve 8 sözlük `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_2.5.5_SkyrimMusicTest` altında. Release derlemesi 0 uyarı/0 hata. Test paketi birim testleri çalıştırılmadı.
- Masaüstü uygulaması 2.5.5'e güncellendi ve açılış süreci doğrulandı. Önceki 2.5.4 EXE/sözlük yedeği yalnız `Documents\Codex` altında. Yeni masaüstü EXE SHA-256: `70CCEE5B0A2380D2345EC7302890520300C9C85A13CE087704E508E24D3A59A1`; 8 sözlük mevcut, PDB yok.
- Kullanıcı diğer oyunlar için bağlantıları sonra gönderecek; yalnız Skyrim kaynağı tanımlı. Video/audio indirme yapılmadı.
- Ayrıntı: `PROGRESS.md` içindeki “v2.5.5 Skyrim YouTube parça çaları” bölümü. Önceden birikmiş kaynak değişiklikleri kirli olduğundan geniş Git commit'i oluşturma.

## Güncel durum — Aşama 5 (27.11.2026)

- Aşama 5 sonuçları `PROGRESS.md` son bölümünde. Oblivion Classic health taraması TES4 20-byte header ve MAST bağımlılıklarını salt okunur okuyabiliyor; tam record/text reader-writer ve plugin translation/export/install hâlâ kapalı. Remastered paket ayrıştırma/yama resmî mod desteği olmadığı için kapalı.
- Kitap sınıflandırması heuristik; tür bilgisi yalnızca DeepL/hibrit destekli context isteğine aktarılıyor. Google/Bing/MyMemory'e sahte context gönderilmiyor.
- Son testler: 82 geçti, 1 kurulu Skyrim testi atlandı, 0 hata. WPF 23 render ve 7 kartın iki çözünürlükte görünmesi geçti. Release/publish 0 hata/0 uyarı. DPAPI sandbox kullanıcı profili yüklenmediği için atlandı. Motor sağlayıcı uç noktaları yalnızca simüle HTTP ile test edildi; canlı endpoint erişimi/ücretli DeepL çağrısı yapılmadı.
- Test çıktısı ayrı klasörde: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage5_Quality_20261127` (2.5.0.0; güncel App DLL SHA-256 `382CE33E9168ABF2DF1646F0ABA5851212BCE60CBA6D499D26BD82F5EF2AFFCE`). Kurulu uygulama değiştirilmedi; oyun açılmadı; Save/INI/mod/Creation/SCSKiller'a dokunulmadı.
- Kullanıcı arayüz notu: Fallout 3/New Vegas seçim kutusu iki ayrı logo/oyun seçeneğini kutu içinde dengeli doldurmalı; Fallout 76 aynı anda tek görsel göstermeli. Bu istek bu aşamada uygulanmadı.
- Kaynak Git ağacı önceki aşamalardan beri kirliydi; Aşama 5 için broad commit oluşturulmadı. `git diff --check` geçti (yalnız CRLF dönüşüm uyarıları). Mevcut değişiklikleri koru; test klasörünü kurulu EXE ile karıştırma.

- Dağıtım/oyun verisi: `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR`; geliştirme kaynağı ve Git deposu: `C:\Users\umutb\.gemini\antigravity\scratch\BethesdaTrTranslator`.
- Öncelik: çeviri motoru, analiz, hız ve kararlılık; görsel istekler sonra.
- Dağıtım klasörü paket/oyun verisidir. Kaynak kökü `C:\Users\umutb\.gemini\antigravity\scratch\BethesdaTrTranslator`; çözüm `BethesdaTrTranslator.sln`, uygulama `src\BethesdaTrTranslator.App`, çekirdek `src\BethesdaTrTranslator.Core`, testler `tests\BethesdaTrTranslator.Tests`. Kaynakta yerel Git deposu var. `.exe` üzerinde kaynak kodu varmış gibi değişiklik yapma.
- Ekli konuşma dökümü önceki geliştirme iddialarının kaydıdır; bağımsız doğrulama değildir. Güncel istekler PROJECT_CONTEXT.md içinde.
- Dağıtım klasöründeki `.exe` dosyasını final doğrulamasından önce değiştirme. Kaynakta küçük, testli commit'lerle ilerle.
- Aşama 0 raporu: `ASAMA_0_RAPOR.md`.
- Aşama 1 temel kontrolleri geçti: JSON sözlüklerin yapısı ve örnek ZIP bütünlüğü. Derleme/motor testleri kaynak olmadan yapılamadı. `ASAMA_1_RAPOR.md` kaydına bak.
- Aşama 2: Antigravity geçmişindeki yol üzerinden kaynak bulundu. Geçici kopya `C:\Users\umutb\AppData\Local\Temp\AetherBuildCheck_20261126_170919` içinde Release uygulama derlemesi 0 uyarı/0 hata. Test projesi 17/20 geçti; `GameArchives` yazma erişimi ve canlı internet denetimi ortam sınırlaması. Ayrıntı `ASAMA_2_RAPOR.md`.
- **Güncel kaynak yedeği:** `C:\Users\umutb\.gemini\antigravity\scratch\BethesdaTrTranslator_backup_20261126_1715`. Gerçek kaynak kökünde yerel Git deposu; ilk commit `f0319a9`. Uzak depo/push yok.
- **Aşama 3:** `TranslationPipeline.RunDualSystemChunkedAsync` artık `Parallel.ForEachAsync` ile en çok `MaxConcurrency` işçi açıyor. Ayrıntı `ASAMA_3_RAPOR.md`.
- **Aşama 4:** Test arşivleri `TranslationOptions.SystemArchiveRoot` ile yalıtıldı; canlı doğrulama `Category=Live` ve `AETHER_RUN_LIVE_TESTS=1` koşuluna alındı. Tam paket 21/21 geçti. Ayrı canlı koşuda Skyrim SE tespit edildi, internet kontrolü ve 320 satır/uyumluluk doğrulaması başarılı. Ayrıntı `ASAMA_4_RAPOR.md`.
- **Aşama 5:** Çeviri ve çapraz onarım görevleri sınırlı işçi havuzuna alındı; işçi üst sınırı 8. Hedefli test 2/2 geçti. Ayrıntı `ASAMA_5_RAPOR.md`.
- **Aşama 6:** Servis hatasında batch'i ikiye bölme adımları sıralı çalışıyor; sahte 503 testinde eşzamanlı istek tepesi 1. Ayrıntı `ASAMA_6_RAPOR.md`.
- **Aşama 7:** SQLite önbellek yükü mevcut taramadaki metinlerle sınırlandı; yeni kayıtlar normalize hash ile eşleşiyor ve eski şema migrate ediliyor. Hedefli test 2/2 geçti. Ayrıntı `ASAMA_7_RAPOR.md`.
- **Aşama 8:** Fallout 4 seçim görselleri ve simgesi Vault Boy'a çevrildi; F3/NV görsel alanı yarı yarıya bölünüp kırpmadan ölçekleniyor. UI audit 12 render geçti. Ayrıntı `ASAMA_8_RAPOR.md`.
- **Aşama 9:** Portal/çalışma ekranı dişlisi ayar penceresini açıyor; motor tercihi ve DeepL Free/Pro anahtarı DPAPI CurrentUser ile korunuyor, bağlantı testi var. UI audit 14 render + DPAPI round-trip; sahte API testleri 2/2. Ayrıntı `ASAMA_9_RAPOR.md`.
- **Aşama 10:** Skyrim/Fallout font config'leri araştırıldı, Roboto Condensed ve mevcut oyun odaklı aileler uygulandı; beş fontta Türkçe glyph testleri geçti. Share Tech Mono eksik Türkçe glyph nedeniyle Türkçe menülerde kullanılmıyor. Skyrim logo dosyasına dokunulmadı. Ayrıntı `ASAMA_10_RAPOR.md`.
- **Aşama 11:** `WM_GETICON` HWND denetimi Bethesda → Fallout 4 → Bethesda küçük/büyük simge değişimini Windows'ta doğruluyor. Explorer/Alt+Tab Shell önbelleği otomatik doğrulanmış sayılmıyor. `ASAMA_11_RAPOR.md`.
- **Aşama 12:** Fallout portal slaytları, Steam ekran görüntüsü önbelleği ve Fallout 4 başparmak yukarı Vault Boy ikonu düzeltildi. UI audit slayt ilerlemesini doğruluyor. `ASAMA_12_RAPOR.md`.
- **Güncel kapsam:** Çoklu çeviri motoru kararlılığı ve sağlayıcı yönlendirmesi (Aşama 14); görsel, Oblivion ve kitap çeviri işleri bu görev kapsamında değildir.

## Güncel teknik devir — çeviri motoru stabilitesi (26.11.2026)

- Aşama 13'te doğrulanan Bing iç fan-out darboğazı düzeltildi: uzun metindeki 910 karakterlik alt parçalar artık en fazla 4 paralel istekte çalışıyor; sonuç sırası korunuyor.
- Ücretli/canlı API kullanılmadan 500 işlik simüle ağ gecikmesi testi eklendi. Test komutu: `dotnet test tests\BethesdaTrTranslator.Tests\BethesdaTrTranslator.Tests.csproj --no-restore`; bu aşamada 26/26 geçti.
- Bu commit yalnızca çeviri motoru ve ilgili test/docs değişikliklerini içerir. Diğer oyun özellikleri ve görsel/UI alanlarına girilmedi.

## Güncel teknik devir — çoklu motor (26.11.2026)

- Aşama 14: `OnlineTranslationEngine` için resmî Google Cloud v2 ve Azure Translator `2026-06-06` API yolları eklendi. Tek motor seçimi strict; alternatif motor kullanımı ayrı ayar. Ücretli servisler Auto modda kapalı.
- İstek sınırları global 12; Google 4, Bing 4, DeepL 2, Google Cloud 2, Azure 2, MyMemory 1. Hata devre kesicileri üstel beklemeli. MyMemory 5.000 anonim karakter/gün kotası yerel dosyada korunuyor.
- API anahtarları DeepL/Google Cloud/Azure için DPAPI CurrentUser ile saklanıyor; Azure bölgesi anahtar olmayan ayar metnidir. Uygulama ayarlarında bağlantı test düğmeleri kullanıcı eylemiyle istek gönderir.
- Release offline/simüle test paketi 36/36, App Release build 0/0. Ücretsiz canlı API denemesi TLS kimlik bilgisi hatasıyla başarısız olduğundan sağlayıcı canlı bağlantısı doğrulanmış değil.
- Dağıtım EXE'si yedeklenip 2.5.0.0'a güncellendi; masaüstü kısayolu doğrulanıp gerçek OneDrive hedefiyle düzeltildi. Aşama 14 ayrıntısı `ASAMA_14_RAPOR.md`.
- Önceki patch yedeği korunuyor: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Backup_20261126\working-tree.patch`.

## Aşama 1 kapanış kontrolü (26.11.2026)

- Kaynak HEAD hâlâ `31fdab1`; önceki aşama kaynak değişiklikleri ve 36/36 testi korundu.
- UiAuditRunner, kullanıcı masaüstünde DPAPI CurrentUser round-trip ve 14 görünüm/glyph denetimini başarıyla tamamladı. API anahtarı değerleri raporlanmadı. Önceden kaydedilmiş iki 0xe0434352 olayı eski runner kodundaki sabit ResourceAssembly ayarı ve mevcut olmayan Oblivion ikon kaynağı istisnalarıydı; güncel runner bunları içermiyor.
- Kapanış runner rebuild denemesi WPF obj cache/FileList dosyalarına yazma izni olmadığı için başarısız; önceki başarılı build ve masaüstü audit logu korunuyor. Çalıştırılmayan canlı smoke kodu kaynaklardan kaldırıldı.
- Runner'a crash stack trace ve DPAPI denetim sonucu dosyaya yazımı eklendi. Anahtarsız Auto canlı smoke denemesi çalıştırılmadan kaldırıldı; Escape sonrası canlı deneme yinelenmedi.
- TLS hatası yürütme bağlamında Schannel kimlik bilgisi oluşturma sorunu olarak kaldı. Sertifika doğrulaması ve bağlantı güvenliği değiştirilmedi.
- Google Cloud ve Azure için abonelik anahtarı (Azure bölgesi dahil); DeepL Free/Pro için API anahtarı gerekir. Ücretli bağlantı testleri yapılmadı. Google/Bing/MyMemory için bu kapanışta gerçek motor yanıtı doğrulanmadı.
- Dağıtım EXE'si 2.5.0.0; OneDrive Desktop kısayolu doğru. Repo `publish` EXE'si 2.4.0.0 ve hash farklı olduğundan son kaynakla birebir eşleşme kanıtlanamadı. Üretim EXE'si üzerine yazılmadı; kapanıştaki kaynak farkı yalnız UiAuditRunner tanılamasıdır.
- Ek patch yedeği `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Closure_20261126.patch`. Git commit izinlerle denenir; ACL değişikliği yapılmaz.
- Git add ve commit `.git/index.lock` izin reddiyle başarısız; commit oluşmadı. Güncel patch yedeği korunuyor, ACL/izin değişikliği yapılmadı.
- Kullanıcı uygulamada Ayarlar > motor seçimi bölümünden ücretsiz Google/Bing/Auto motorunu seçip düşük miktarlı bir arşiv veya kısa deneme metniyle çeviri başlatabilir. DeepL/Cloud/Azure için önce kendi anahtarını ekleyip ilgili “Bağlantıyı Test Et” düğmesine basması gerekir; bu istek sağlayıcı kullanım kotasını tüketebilir.
## Aşama 1 — Son motor optimizasyonu (26.11.2026)

- `TranslationCacheDb.LoadForSources` büyük taramalarda hash'leri 400'lü `IN/OR` sorgularına bölmek yerine SQLite temp hash tablosu ve indeksli arama kullanır. İlgili cache testleri geçti.
- `TurkishGlossary.ApplyPostTranslationConsistency` kaynak/result üstünde tüm terim regex'lerini taramak yerine çeviri çıktısındaki terimlerden aday toplar. `TranslationQualityGuard` öncesi yinelenen normalizasyon kaldırıldı. Onarım yalnızca chunk'ta bir kez denenir. Başarısız onarım `Error` kalır, doğrulanmamış kayıtlar tamamlandı sayılmaz.
- 99.048 metinlik (97.809 cache, 1.239 yeni) offline simülasyon: SQLite seed 2,103 sn; soğuk cache lookup 3,242 sn; analiz + cache kalite 0,573 sn; 4 ms/batch kontrollü sahte ağ ile 1.239 satır ilk çeviri 0,066 sn; ilk audit 0,012 sn; soğuk iş toplamı 3,893 sn. Cache'e yazımdan sonraki sıcak lookup 3,277 sn; kalite doğrulamalı sıcak audit 0,002 sn. Test süresince WorkingSet farkı +118,6 MB. Bu süreler arşiv çıkarma, gerçek motor gecikmesi, rate limit ve dağıtımı içermez; gerçek arşiv için ETA değildir.
- 39/39 Release testi geçti; önceki 36 test korunmuştur. Simüle provider-handler testleri Google, Bing, MyMemory, DeepL, Cloud ve Azure yolları, tekli/hybrid/Auto davranışı, rate-limit ve ücretli Auto çağrısı yasağını doğrular. Gerçek sağlayıcı durumu doğrulanmadı: TLS kimlik bilgisi problemi önceki koşuda görüldü ve tekrarlanmadı. Hiçbir API anahtarı incelenmedi/loglanmadı; ücretli çağrı yapılmadı. Google Cloud anahtarı olmadan Auto modu çalışır; resmi Cloud/Azure/DeepL testleri test handler'larıyladır.
- Bing pool gerçek kodda 12 `BingSessionSlot` içeriyor, `BingChunkConcurrencyLimit=4`; 12 eşzamanlı istek yapılmaz. 12 ifadesi gerçek havuz kapasitesini belirtir.
- App Release build: 0 uyarı/0 hata. Dağıtım kaynağı 2.5.0.0, framework-dependent single-file çıktı `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage1_FrameworkStaging_20261126\AetherTranslatorTR.exe`. Bu EXE doğrulanarak `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR\AetherTranslatorTR.exe` konumuna aktarıldı. SHA-256 staging ve kurulu dosyada eşleşiyor: `6ACA79BA1A7362D34B028E58A1EFBD7DE0751202E736C5B0511FD0823671F263`. Önceki EXE yedeği: `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR\AetherTranslatorTR.exe.bak_2.5.0.0_stage1_20261126`. Masaüstü `AetherTranslatorTR.lnk` aynı EXE yolunu gösteriyor. PID 29040 eski imajla açık kaldı; yeni imaj sonraki başlatmada yüklenir.
- Repo `publish` klasöründeki eski 2.4.0.0 EXE, bu yayın sırasında değiştirilmedi. Canlı Skyrim arşiv zamanı, canlı API erişilebilirliği ve gerçek kullanıcı çeviri kalitesi bu aşamada ölçülmedi.
- Git `index.lock` için izin reddi sürdü; ACL zorlanmadı ve commit oluşturulmadı. Tam diff yedeği: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage1_FinalOpt_20261126.patch`; önceden var olan `ASAMA_14_RAPOR.md` ayrıca `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_ASAMA_14_RAPOR_20261126.md` konumuna kopyalandı.

## Skyrim / yama güvenliği — 26.11.2026

- Güncel crash stack trace yok. Windows Application Hang 1002 kaydı 23.11.2026 tarihli ve 26.11 direct-install yamasından önce. Steam logunda 26.11’de oyun oturumları var ancak ilgili zaman aralığında Skyrim Application Error/WER girdisi yok. `scskiller.log` runtime/overlay modüllerini kaydetmiş; crash exception içermez.
- 466 hata raporu proje/uygulamanın mevcut rapor klasörlerinde bulunamadı; 466 sayısının kaynağı/oyun etkisi doğrulanamadı.
- Kurulu yama direct-install manifesti: `C:\Program Files (x86)\Steam\steamapps\common\Skyrim Special Edition\BethesdaTrTranslator_Backups\20261126_203323\backup_manifest.json`. 168 kayıt: 164 Strings tablosu, 3 plugin, 1 loose font SWF. 18 orijinal dosyanın hepsi yedekli; 150 dosya yeni. BSA, Skyrim.esm/Update.esm, INI veya ContentCatalog bu manifestte yok. Aktif mod listesinde `prospector's residence.esp` açık; `easierridersadventurepack.esm` ve `echoesofthevale.esp` kapalı.
- Creation Catalog ile özgün yedek boyutları eşleşiyor; kurulu değiştirilmiş plugin’ler katalogdan sapıyor: Prospector +511, Echoes of the Vale +1.385, Adventure Pack +709 bayt. Bu doğrudan yama bütünlük hatası, Creation indirmesini tetikleyebilecek somut neden. Kesin gameplay crash sebebi, yamalı/yamasız gerçek oyun karşılaştırılmadan kanıtlanmış değildir.
- ModWithAutoFallback artık hata durumunda oyuna yazmaz. DirectInstall plugin uzantısı `.esm/.esp/.esl` dosyalarını değiştirmez; sınır Skyrim/Fallout dahil geneldir. Eski kullanıcı mod/ZIP hedeflerini silmek/üzerine yazmak yerine durur. `PluginRecordCodec` yeniden yazımında TES4/master başlığı byte-byte, FormID/record kimlikleri testle korunur. `GameCompatibilityTester` yalnızca statik dosya yapısını doğrular; artık oyunun çalışmaya hazır olduğunu iddia etmez.
- Release suite: 44 geçti, opt-in kurulum denetimi varsayılan koşuda 1 atlandı; opt-in salt-okunur Skyrim denetimi 1/1 geçti. App Release build 0/0. Fallout 4 bu makinede kontrol edilen Steam kitaplığında bulunamadı. Gerçek Save/yeni oyun yükleme testi yok.
- Mevcut yamalı Data state’i 168 dosya SHA-256 ile kopyalandı; Plugins.txt/ContentCatalog/Steam manifesti/scskiller.log da kopyalandı. Yedek `C:\Users\umutb\Documents\Codex\Skyrim_PatchedStateBackup_20261126`; Save ve INI kopyalanmadı. Bu görevin hiçbir adımı kurulu oyuna yazmadı; app EXE yayımlanmadı.
- Yamasız/yamalı karşılaştırma için mevcut patch kaldırma ve yeniden kurma gerekecek. Kullanıcı onayı olmadan restore/uninstall veya oyun başlatma testi yapma.

## Handoff — Skyrim unpatched runtime test (26.11.2026)

- Restore manifest validated: 168/168 paths, 18 original hashes match, 150 generated paths absent. Steam ContentCatalog and Plugins hashes match the pre-restore snapshot; 77 Creation package sizes match. No Steam verify/download.
- The manifest had omitted a loose Turkish `Data\Interface\Translate_ENGLISH.txt`. Its exact bytes are preserved in two verified copies; active loose override was removed. The game now shows the English unpatched main menu. No Save/INI hashes changed during launch/tests.
- Opening the existing-save list and starting a separate new game each closed the Skyrim window. No SkyrimSE.exe Application Error/WER crash record or stack trace was available. The only event is Application Error 1000 for SkyrimSELauncher.exe, `ucrtbase.dll`, `0xc0000409`; link to the game-process closure is unproven. Do not claim the gameplay crash fixed. Do not repeat these same failing tests.
- No existing save was loaded; no separate test save was created/reloaded. No localization package was prepared or installed. The original 466-error report remains unavailable. Do not install a new patch. Preserve the existing 44 passing tests and motor work; current source/EXE were not changed in this runtime test.
- Pre-existing working-tree edits remain uncommitted at HEAD 31fdab1; `.git/index.lock` permission issue and patch backups remain as previously recorded.
## Crash diagnosis update — 27.11.2026 (read only)

- `ucrtbase.dll` / `0xc0000409` maps to `SkyrimSELauncher.exe` (Application Error 1000, 26 Nov), not `SkyrimSE.exe`. SkyrimSE’s only matching event is an earlier 23 Nov Application Hang 1002. No WER report, crash log, or stack trace was available for the later Load/New window closures; exact game-process exit cause remains unknown.
- Installed version: SkyrimSE 1.7.104.0, Steam build 24914197. Plugin order in `Plugins.txt`: `easierridersadventurepack.esm` inactive, `prospector's residence.esp` active, `echoesofthevale.esp` inactive. `loadorder.txt`, SKSE loader, and `Data\SKSE\Plugins` are absent. Active ESP FormVersion 44 requires Skyrim.esm and Update.esm; both exist. All three examined plugin masters exist; runtime compatibility is not proven.
- `d3d11.dll` is an unsigned SCSKiller D3D12 proxy v1.4.9.0 and its log confirms loading in SkyrimSE, without a crash trace. Potential compatibility variable only; left untouched.
- Rollback remains verified (18 originals matched, 150 generated files absent); Turkish loose interface override absent; 77 Creation catalog size totals match. Steam verify was not run, so base game depot integrity is not fully certified.
- This pass made no file/game/mod changes and did not run a completely-modless test. No repair is confirmed; request approval before disabling a mod/DLL or running Steam verification. Keep 44 passing tests and engine work as-is.
## SCSKiller isolation and runtime test — 27.11.2026

- SCSKiller v1.4.9 is the local proxy source (file metadata `1.4.9.0`, original filename `d3d12.dll`; app log: RTX 3050 Laptop GPU, driver 621.24). Official docs support D3D11 recording on NVIDIA and specify the D3D11 proxy records frame times only. SkyrimSE 1.7.104.0 is not named as game-specifically certified. Local config is `frames_only=1`; no SCSKiller game-crash trace.
- Backup verified and retained at `C:\Users\umutb\Documents\Codex\Skyrim_SCSKiller_ProxyBackup_20261127\d3d11.dll` (SHA-256 `DAA5BF47484D2676C457F3174D9B9AA002CCEF76D07D4EBB71BC96870A8D0D9A`). Proxy was temporarily renamed; process loaded Windows System32 `d3d11.dll`. Proxy was restored under its original filename and hash; no game remains open.
- With proxy off, Skyrim reached the English main menu; New entered a loading screen and SkyrimSE.exe then exited. No matching Windows crash event/WER/stack trace. Save list was not opened. Save and INI hashes were unchanged across the controlled test. Cause remains unknown.
- Only active plugin is the Creation `Prospector's Residence.esp`; masters exist. SKSE and SKSE plugins absent. Other user mod files remain outside active Data. No Creation was disabled and no separate Creation-free test profile was made.
- Steam verify/download was not started. Because the new-game load still exited and no trusted depot hash baseline exists, recommend Steam verification as next integrity test; ask user before starting. Do not install a Turkish patch. 44 passing tests and engine improvements unchanged.

## Localization removal follow-up — 27.11.2026

- Turkish confirmation text is in loose active `Data\Strings\*_English.*STRINGS` tables, including `Skyrim_English.STRINGS`. The rollback manifest marked this table as originally present, but the saved “original” bytes are already Turkish. Stock English tables and `Interface\Translate_ENGLISH.txt` are still present inside `Skyrim - Interface.bsa`; loose files take precedence. The loose interface override had no manifest entry and its active copy had already been preserved/removed in the earlier approved test.
- Scanned BSA entry names: no localization/interface overrides in the examined non-CC mod archives. Vortex Roaming has no Skyrim staging directory, and inspected log lines do not establish Skyrim deployment. `downloads\skyrimspecialedition` contains only unrelated `VortexMo2Mod.zip` (529 bytes). Other Vortex profiles/external locations are outside this verification.
- Uninstaller fix: restore only manifest-listed game files; do not wildcard-delete `_Turkish` tables, rewrite INI, delete MO2 folders, or delete Vortex downloads. Report untracked `Translate_ENGLISH.txt` and Turkish-suspect English-named string tables; UI and batch file no longer claim full English restoration without verification. Unknown/user files stay in place.
- Added `UninstallReportsUntrackedTurkishOverridesAndPreservesIniAndModManagerFiles`: 1/1 passed. Release app build passed (0 warnings/errors). Both ran from a temp copy because repository `obj` writes were denied by Windows ACL; no ACLs were forced. A full-suite attempt did not return a completion summary and is not counted as verified; the prior 44 passing tests remain as previously recorded. No game/mod/Save/INI/Creation/EXE was changed. Current source changes remain uncommitted with earlier working-tree edits.
- The current restored backup is not a verified English baseline. Do not claim the crash comparison is valid or install a new patch until the source of localized tables is resolved through an authorized integrity restoration and a fully-English check.

## Devam bekliyor — Skyrim İngilizceye dönüş / oyun testi (27.11.2026)

- Kullanıcı Steam doğrulamasına “Başlat” dedi; VALORANT tam ekran iken UI etkileşimi engellendi. Kullanıcı kapatmayı “Daha sonra” erteledi. Bu nedenle Steam doğrulaması başlamadı; yeniden denemeden önce kullanıcı hazır olmalı.
- Harici yedek: `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127\restore_manifest.json`; 15 etkin İngilizce adlı STRINGS dosyası ve BSA içindeki karşılıkları hash ile kaydedildi. Kopya bütünlüğü doğrulanabilir; Steam tarafından resmi dosya doğrulaması henüz yok. BSA kaynaklarından birinin hash’i mevcut app yedeğiyle uyuşmuyor. Üç Creation plugin’i için eski app yedeği resmi kaynak kabul edilmemeli. Şu ana dek Data’ya hiçbir yazma yapılmadı.
- Kaynak kodunda güvenli direct-install/restore, çalışma alanı izolasyonu ve 466 eksik kayıt varken `%100` göstermeme düzeltmeleri eklendi. Regresyonlar dahil test sonucu 52 geçti / 1 opt-in atlandı; App Release build 0/0. Çıktılar yalnızca `%TEMP%\AetherTranslatorRegression_523205536e1941a2a5c679dfdaaf0a70` altındaki geçici kopyada üretildi.
- Sonraki adım, kullanıcı Steam’i ve oyun testini yapmaya hazır olduğunu belirttiğinde: önce Steam Verify tamamlanmasını gözle; doğrulama tamamlandıktan sonra oyun/BSA/Creations kaynaklarını yeniden hashle. Onaylı harici yedek manifestini doğrula, sadece Translator’a ait 15 loose STRINGS dosyasını yedek konumuna taşı; Creation/INI/Save/mod dosyalarına dokunma. İngilizce menü ve içerik durumunu doğrula. Ardından yamasız yeni oyun ve salt-okunur mevcut Save yükleme testini yap; ayrı test Save’i yalnız kullanıcı koşulları karşılandığında oluştur. Test başarısızsa patch kurma. Yeni Türkçe paketi kurmadan önce tekrar onay iste.
- Dağıtım EXE’si güncellenmedi. Skyrim Data/Save/INI ve Creation içerikleri bu turda değiştirilmedi. Görsel, SCSKiller, arayüz tasarımı, motor optimizasyonu tekrarı ve Oblivion kapsam dışı.
- Git index/commit izni reddedildi (.git/index.lock); ACL değiştirilmedi. Çalışma ağacı patch yedeği: C:\Users\umutb\Documents\Codex\AetherTranslatorTR_SkyrimSecurity_20261127\working-tree.patch. Yeni GameDataIsolation.cs ve önceden var olan rapor ayrıca Untracked altına kopyalandı.

## Devir — Steam onarımı / kontrollü Skyrim testi (27.11.2026)

- Steam doğrulaması tamamlandı; iki dosya yeniden alındı (`ccBGSSSE037-Curios.bsa/.esl`). Skyrim oyunu başlatılmadı.
- BSA'dan doğrulanmış İngilizce kaynakla 15 etkin loose string tablosu geri yüklendi ve SHA-256 ile doğrulandı. `Data\Interface` boş; üretilmiş Türkçe tablolar kalmadı. İşlem Save/INI/mod/Creation dosyalarına dokunmadı.
- Tamamen İngilizce oyun henüz kanıtlanmış değil. Güvenilir orijinal kaynağı olmayan üç plugin korundu: `easierridersadventurepack.esm`, `echoesofthevale.esp`, `prospector's residence.esp`. İngilizce durum ve crash karşılaştırması bu nedenle geçerli sayılmaz.
- Kontrol listesi: Skyrim ve launcher kapalı; SCSKiller'a dokunulmadı. 52 başarılı test önceki doğrulama olarak korunuyor; bu turda kaynak kodu değişmediği için testler yeniden çalıştırılmadı. EXE değiştirilmedi. Steam/restore kanıtı: `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127\steam_verified_english_restore_result.json`.
- Bekleyen aşama: önce üç plugin için güvenilir resmi İngilizce kaynak ve bütünlük kanıtı bulunmalı; kullanıcı dosyaları üzerine yazılmamalı. Kullanıcının onayı olmadan kontrollü oyun testi başlatılmayacak. Kullanıcı test onayı verene kadar dur.

## Devir — Creation resmi geri yükleme kapısı (27.11.2026)

- Final read-only audit: installer manifest 168/168 incelendi; 150 generated overlay yok, 15 İngilizce BSA tablosu hash ile doğru, aktif `Translate_ENGLISH.txt`/Interface loose override yok. Üç Creation plugin'i mevcut kurulumla Aether yedeğinde byte-identical, ancak bu kopya güvenilir orijinal değil. Boyut kataloğa uyuyor fakat Bethesda checksum yok; içerik İngilizce diye doğrulanamaz.
- Kimlikler: Adventure Pack / `CSV2_ca71e5f1-9e18-425e-96f7-ba52268d2b20`; Echoes of the Vale / `CSV2_8cd2c3c4-5464-4d1b-bdc2-77560a3dc296`; Prospector's Residence / `CSV2_3870a19d-20ed-4c7f-9db4-d57b013aba7c`. Kurulu paket toplam byte'ları yerel Creation Catalog ile eşleşiyor. Resmî sayfalar: Bethesda'nın [EasierRider bundle duyurusu](https://elderscrolls.bethesda.net/en-US/news/skyrim-15-anniversary-creation-bundle), [Echoes of the Vale creator interview](https://bethesda.net/en-US/news/verified-creator-interview-easierrider), [Prospector's Residence sayfası](https://creations.bethesda.net/en/skyrim/details/72ac053d-e981-42b5-8622-942a2e7ff418/Prospector_s_Residence/details).
- Güvenli kaynak yöntemi Bethesda Support'a göre oyunda Creations > Options > “Download all owned Creation Club Creations” ve “Download All Creations in my Library”. Ağdan indirme/oyun açma gerektiriyor. Bu adım yapılmadı; önce kullanıcı onayı alınmalı. Skyrim açılmadı; kontrol testi yok.
- Save/INI/mod/Creations manifestleri/kullanıcı ayarları ve SCSKiller değiştirilmedi. Yeni EXE kurulmadı; 52 başarılı test ve motor/oyun çalışma alanı düzeltmeleri korundu. Tam İngilizce durumu doğrulanmış sayılmıyor. Son restore/manifest karşılaştırma raporu `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127\steam_verified_english_restore_result.json` içinde.

## Devir — hedef Creation indirmesi engellendi (27.11.2026)

- Kullanıcı izniyle tek Skyrim oturumunda Creation menüsüne erişmeye çalışıldı. Launcher/oyun açılışı hedef dışı otomatik Creations kuyruğunu başlattı; hedef üç içeriğin seçimine ulaşılamadı. The Contest ve Farming paketleri katalog boyutunda tamamlandı. Necromantic Grimoire BSA eksik (10,465,787 B). Eski güvenilir dosya kopyası yok; üzerine yazma/geri yükleme denenmedi. Otomatik indirmeyi durdurmak için Skyrim ana menüdeyken kapatıldı. SkyrimSE ve launcher kapalı.
- Hedef Adventure Pack, Echoes of the Vale ve Prospector's Residence dosyaları ön işlem hash'leriyle aynı; bu turda resmi içerik alınmadı. ContentCatalog değişti, Plugins.txt aynı. Beklenmeyen Creations kaldırılmadı; kullanıcı dosyalarını silmemek için olduğu gibi bırakıldı.
- SkyrimPrefs.ini oyun tarafından değiştirilmişti; değişen sürüm güvenli yedeklendi, önceden hash'lenmiş kullanıcı sürümü birebir geri yüklendi. Skyrim.ini aynı; Save'lere dokunulmadı.
- Direct install source guard ESM/ESP/ESL dosyalarını reddediyor. Kaynak, 52 test ve motor düzeltmeleri korunuyor; yeni EXE yok, test tekrarı yok, SCSKiller'a dokunulmadı.
- Hedef Creation'ları resmi yoldan indirmek için uygulamanın otomatik sıraya aldığı diğer içerikleri bastıran güvenli bir yol gerekir; bu turda oyunu tekrar açma. Kontrollü oyun testi yapılmadı. Kanıt: `C:\Users\umutb\Documents\Codex\Skyrim_EnglishRestoreBackup_20261127\steam_verified_english_restore_result.json`, `CreationRecovery\pre_download_manifest.json`, `UserConfigBeforeDownload\PostLaunchChanged\SkyrimPrefs.ini`.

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

## AŞAMA 3 — Teslim / Devam Notu (27.11.2026)

- Kaynak güncellemeleri: beş oyun için ayrı portal kartı ve hover vitrini; FO4 Vault Boy; F3/NV tekil mevcut artwork/logo; F76 tek mevcut hero. Asset üretimi/indirmesi yok. DynamicIconFactory/WPF/WM_SETICON akışı değişmeden UI audit'te kaldı.
- Sağlık sekmesi “Oyunu Kurtar” manifest/hash tabanlı kaldırıcıyı çağırır. Platform doğrulaması kullanıcıya tarif edilir, otomatik başlatılmaz. Otomatik sağlık kapısı ve postflight sonucu başarıyı sınırlar. Kritik bulguda DirectInstall için güvenli uninstall denenir.
- Varsayılan ve otomatik paketleme oyun klasöründen bağımsız ZIP/mod klasörü üretir. PatchInstaller artık MO2 mod klasörüne veya Vortex Downloads'a kopyalamaz/etkinleştirmez. Yönetici arayüzünde kullanıcı kendi profiline import/deploy/enable yapar. Doğrudan kurulum seçeneği açık opt-in olarak durur. Fallout 76'yı patch'leme yasağı korunur.
- `WorkspaceTranslationPreferencesStore` engine/quality/fallback/character profile verisini `GameType + kurulum yolu` ile yalıtır. Hızlı motor ve ayar kontrolleri eşleşir, çeviri esnasında kilitlenir. Karakter profili şu anda sağlayıcı isteğini değiştirmeyen ve UI'da bu sınırı açıklanan kaydedilmiş tercihtir. Uygulama dili ve hedef dil yalnızca Türkçe olarak destekleniyor.
- Renk seçici (Windows ColorDialog), tema renkleri, font seçimi (Segoe UI/Arial/Georgia/Consolas) ve ölçek ayarı eklendi; Windows sistem fontlarında Türkçe glyph testi geçti. Tema fontları varsayılanda oyun profiline göre kalır. Oyun font dosyaları değişmedi.
- QA terminolojisi kullanıcıya “Türkçe Çeviri Kalite Kontrolü” der; 67 passed / 1 opt-in skip / 0 fail. `dotnet build` Release 0 warning/error. UI audit 19 render geçişi. Sıfır taşma ve Türkçe glifleri doğrulandı.
- DPAPI testini bu CodexSandboxOffline hesabında çalıştırmak CurrentUser profil yüklenmediği için mümkün olmadı. DPAPI algoritması/koruması değiştirilmedi; gerçek kullanıcı hesabında anahtar saklama round-trip'i bu aşamada doğrulanmış değildir. Gerçek oyun veya Save testi yapılmadı.
- Test EXE: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_Stage3_AutomationUI_20261127\AetherTranslatorTR.exe`, v2.5.0.0. EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; DLL SHA-256 `E842A0F26E08B2AE9D4DB23F5A6944A9479BC9D613F75BFEA284DBC393BDB0C2`. Installed EXE left untouched.
- Git ağacı başlangıçtan beri Aşama 2 ve daha eski değişikliklerle kirli/unstaged idi. Hepsi korundu; Stage 3 adına geniş kapsamlı commit yapılmadı. Commit/patch işlemiyle önceki kullanıcı değişikliklerini yanlışlıkla birleştirmeyin. Aşama 4 yok; yeni kullanıcı talimatını bekleyin.
- Araştırma: MO2 profile API, Vortex kullanıcı rehberi ve Bethesda FO76 politikası bağlantıları `PROGRESS.md` içinde. SCSKiller, oyun/launcher, Save/INI/mod/Creation dosyaları, API ve kullanıcı kurulumu değiştirilmedi.

## Portal yerleşim işi — 27.11.2026

- İstenen portal işi tamamlandı: sağ Fallout 3/New Vegas vitrini dolu tek görsel gösteriyor; alt iki seçenek hover ile görseli değiştiriyor. Fallout 76 tek mevcut hero görseline ve sade başlığa sahip; alt kartı da tek kaynak kullanıyor.
- Doğrulama: Release derlemesi 0 uyarı/0 hata; WPF denetimi 26 render geçti. DPAPI gerçek kullanıcı denetimi sandbox profil kısıtı nedeniyle atlandı.
- Test EXE: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalLayout_20261127\AetherTranslatorTR.exe`, v2.5.0.0. EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; App DLL SHA-256 `56983188F75F7EAE06A19CC4924E0FD2FE5D088A57C8637FCADC074214EFE453`. Kurulu EXE ve oyun dosyaları değiştirilmedi.
- Görsel kanıtlar: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalLayout_UiAudit_20261127`. Yeni görsel indirilmedi/üretilmedi. Değişiklik bu portal kapsamıyla sınırlı tutuldu; mevcut diğer unstaged değişikliklere dokunulmadı.

## Oyun kapsamı ve Fallout 76 logo düzeltmesi — 27.11.2026

- Dovahzul atlama yalnız Skyrim; edebî BOOK profili Skyrim/Oblivion Classic/Remastered; Fallout diyalogları, terminaller, notlar, günlükler ve okunabilir metinler Dovahzul filtresinden geçmez. Core pipeline ve UI görünürlüğü aile kimliğiyle sınırlandırılmıştır.
- Her Fallout profiline ayrı ek sözlük; Oblivion Classic ve Remastered'a ayrı sözlük kaynakları eklendi. Oyun değişiminde yüklü sözlük temizlenip yeni aileye göre yüklenir. Önbellek kapsamı artık aile/dil/anlatım/kitap profili içerir. Skyrim phrase-template kuralları Oblivion/Fallout için çağrılmaz; ortak teknik etiket koruması korunur.
- F76 çalışma ekranındaki çift boss görseli kaldırıldı; tek mevcut `fallout76_logo.png` kullanılıyor. Visible header'da boss/tema etiketleri yok. Önceki F3/NV hover galerisi de UI audit'e dahil.
- Test: 107 passed, 1 opt-in skip, 0 fail; Release 0/0; WPF UI audit 26 render geçti ve 7 oyun workspace'inin seçenekleri denetlendi. Audit ekran görüntüleri: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_GameScoped_UiAudit_20261127`. DPAPI profili yüklenmediğinden atlandı.
- Test uygulaması: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_GameScoped_20261127\AetherTranslatorTR.exe`, v2.5.0.0; EXE SHA-256 `E78FA34198D7394D264B4C9F4A6AD051E72B2ABC78812D2442FE6A8F87B61A17`; app DLL SHA-256 `5A0259B897B27A12562980459CFB8475005461C3572051BD1D46153618C8FBB6`; Core DLL SHA-256 `C7AB227D1BB4C4B69758E3C64C82A887461F1FADB1CBF40D6F76D329B4914B02`. Kurulu uygulama, oyunlar ve kullanıcı Save/INI/mod/Creation dosyaları değiştirilmedi.

## Son görev — Portal tasarım revizyonu (27.11.2026)

Portal artık altı dengeli karta sahip. Skyrim ve Oblivion sürümleri kendi tek kartlarının içinde seçiliyor; Fallout 4 tek kartta; Fallout 3 ve New Vegas kendi üç görselli yerel slayt kartlarında; Fallout 76 tek mevcut kapakla. Hiçbir görsel üretilmedi/indirilmedi. Release 0/0; WPF UI audit 18 render geçti (1180×780 ve 980×660). Test paketi `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalRedesign_20261127\AetherTranslatorTR.exe`, v2.5.0.0. Ekran görüntüleri `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PortalRedesign_UiAudit_20261127`. Kurulu EXE ve oyun dosyaları değişmedi. DPAPI CurrentUser doğrulaması sandbox profil kısıtı nedeniyle atlandı. Mevcut kirli çalışma ağacı korundu; yeni commit yok. Kullanıcı yeni görev verene kadar burada dur.
## 27.11.2026 — Son kullanıcı isteği

Güncel portal kartları yerel resimle anında açılır; Steam mağaza ekran görüntüleri arka planda başlangıçta ve 6 saatte bir yenilenir. Skyrim, Fallout 4, Fallout 3, New Vegas, Oblivion profilleri ve tek görselli Fallout 76 dizisi kapsamdadır. Oyun başına en fazla üç JPEG, doğrulama ve güvenli önbellek kullanılır.

Çeviri bağlamına tür/oyun terimi, akıcı Türkçe ve anlam/etiket koruma talimatları eklendi. Oyun sözlükleri ve cache yalıtımı korundu. Sağlayıcı context desteği yalnız DeepL alanından kullanılmaya devam eder. Yeni mod dışa aktarımı `ModAdı\\Data\\...` / ZIP `Data/...` yapısındadır; boş hedef oyun dışındaki AetherTranslator klasörüdür ve oyun ağacının içindeki hedef fail-closed reddedilir.

Doğrulama: 107 test geçti, 1 kurulu Skyrim test verisi nedeniyle atlandı; WPF audit 18 render geçti; Release 0 uyarı / 0 hata; v2.5.0.0 test çıktısı `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_LiveArtwork_Update_20261127_final`. Gerçek Steam indirmesi, gerçek oyun/mod kurulumu ve DPAPI gerçek kullanıcı testi yapılmadı. Kurulu EXE ve oyun/kullanıcı dosyaları değiştirilmedi. Eski kirli değişiklikler korundu; commit yok.

## Son kullanıcı teslimi — 27.11.2026

Eski `publish\AetherTranslatorTR.exe` artık güncel v2.5.1 self-contained uygulamadır; başlık ve sürüm notları uygulama içinde güncellendi. `publish` içinde yalnız EXE, sekiz sözlük ve korunmuş kullanıcı çeviri önbelleği kaldı; eski PDB'ler temizlendi. EXE SHA-256: `725945909A64832C97D4894CE5EFF56CEEFCD4579C44BAF95CB1C09908313998`. Geri dönüş arşivi `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_PublishBackup_Pre_2.5.1_20261127.zip`.

Kontrol: 107 test geçti, 1 kurulu oyun verisi testi atlandı; WPF audit 18 render geçti; Release publish 0 hata/uyarı. Gerçek uygulama penceresi bu sandbox oturumunda doğrulanamadı. Oyun dosyalarına dokunulmadı.

`Documents\Codex` altındaki tarihli test uygulaması ve UI audit klasörlerini topluca silme isteği otomatik güvenlik incelemesinden geçmedi; eski raporlar, güvenlik çıktıları ve staging paketleri korunuyor. Silme kapsamı seçilince veya tüm hedeflerin yedeği onaylanınca temizliği tamamla.

## 27.11.2026 — 2.5.2 test teslimi

- Oblivion Classic 20-byte TES4 başlık boyu PluginScanner ve PatchInstaller çağrı zincirine aktarıldı; sentetik TES4/MAST round-trip doğrulandı. Profilin tam çeviri desteği kapalı tutuluyor.
- Oblivion Classic varsayılan CP1254 kodlama regresyonuna eklendi. CrashLogWriter eşzamanlı hata kayıtlarında `FileMode.CreateNew` ile çakışmayı önlüyor.
- Son paket: 120 passed / 1 skipped / 0 failed; Release build 0 warning/error; WPF UI audit 18 render passed. DPAPI CurrentUser kontrolü Windows sandbox profili bulunmadığından skipped.
- Ayrı test çıktısı: `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR\_test_2.5.2`; FileVersion 2.5.2.0; EXE SHA-256 `57B9E059D8B81DB4F4A774D6C67FA159041F62D86F11367FDB231E639442B8D0`. Test EXE'si açılmadı; mevcut kurulu EXE 2.5.1 ve dokunulmadı. Kullanıcı onayı gelmeden süreç kapatma/kurulu EXE güncellemesi yapma.
- Gerçek oyun, Save ve kullanıcı DPAPI testi yapılmadı. Git çalışma ağacındaki mevcut değişiklikler korundu ve commit oluşturulmadı.

## Son dağıtım — 2.5.2 self-contained (27.11.2026)

- Kullanıcı onayıyla masaüstündeki eski 2.5.1 tek EXE güncellendi; `AetherTranslatorTR.exe` sürümü 2.5.2.0. Self-contained single-file SHA-256 `23E5CFE5F5291CA37A7B9E5498D6BA7E3599301E915F1B02B524E6680535C71D`.
- Önceki EXE + 8 sözlüklerin geri dönüş kopyası ve hash manifesti: `C:\Users\umutb\OneDrive\Desktop\_xTranslator\AetherTranslatorTR\AetherTranslatorTR_backup_2.5.1_pre_2.5.2_20261127_201445`.
- Uygulama başlatıldı; v2.5.2 portal penceresi görünür ve yanıt veriyor. Kök dizinde DLL/PDB yığını yok; 8 sözlük ayrı `dictionaries` klasöründe. Önceki `_test_2.5.2` ve geçici single-file stage klasörleri temizlendi.

## Kaynak devir notu — paket ve değişken güvenliği (27.11.2026)

- Etiket bütünlüğü bozuk satırlar yalnızca rapora hata olarak kalır ve çeviri paketine yazılmaz. Kaynak İngilizce içerik korunur; yeni dil dosyasında ilgili String ID/Interface satırı atlanır.
- Manager mod klasörü kökü doğrudan `Strings/`, `Interface/` ve plugin dosyalarını içerir; ZIP `Data/...` yapısını korur. Mevcut çeviri yeniden kullanım yolu mod kökünden Strings dosyalarını bulur.
- `GameCompatibilityTester` seçili profilin oyun türünü TES4 verifier'a aktarır; Classic 20-byte başlık doğrulaması korunur. CP1254/UTF-8 varsayılanları ve UTF-16LE Interface codec'i mevcut.
- Release derleme 0 warning/error. Bu değişiklikten sonra testler çalıştırılmadı; mevcut masaüstü uygulaması hâlâ önceki 2.5.2 binary'si, yeni kaynak kodu kurulmadı.

## Menü ve motor güvenliği — 27.11.2026

- Hover önizlemesi imleç çıkınca son seçili portal oyun temasını geri yükler; portal sürüm/seçim butonları her oyunun vurgu rengine göre stillenir. Çalışma ekranı select/dropdown kaynakları oyun profilinin temasını kullanır.
- Oblivion’un mevcut yükselen alev-köz Canvas animasyonları, Fallout not/terminal kayıt eşlemesi, tag bozulduğunda kaynak metni koruma ve MO2 mod kökünde Strings/Interface yapısı yerinde.
- Oblivion Classic 20-byte TES4 header verify profille yönlendirilir; VoiceAssetHint doğrulanmış plugin/FormID taşır, uydurma fiziksel ses yolu üretmez. FO76'da perk kartı görseli kullanılmıyor.
- Release build: 0 warning/error. Bu turda test/UI audit yok; kurulu masaüstü 2.5.2 ikilisi güncellenmedi.

## Son motor/paketleme doğrulaması — 27.11.2026

- Clients5 + pipeline: 5.000 karakter/64 metin üst sınırı; Bing sınırı değişmeden 900/36. Default/Fast paralellik 8, chunk 4. SQLite geçerli cache kayıtları 1.000 girdilik seri asenkron WAL flush ile yazılır; başarısız flush kuyruğu korur. Kaynak eşlemesi büyük/küçük harf ve dış boşluk farkı olan duplicate satırları tag imzası aynıysa tek batch isteğine indirir.
- Cache kaynak sorgusu tekrar eden birebir source hash’lerini yeniden hesaplamaz. Eksik batch yanıtı kaynak metni bırakıp `Error` işaretler, paketleme indeks istisnasına düşmez. Kalite denetimi GMST/SHRT/kısa FULL aşırı genişlemelerini reddeder.
- Interface Translate katı UTF-16 LE BOM, satır başına tek değer, literal tab/CR/LF temizliği, `\\n` koruması ve parity bozuksa özgün değer fallback’i kullanır. Etiketi geçmeyen veya kalite-valid olmayan satırlar pakette çevrilmiş olarak gösterilmez.
- Mod export hedefi doğrudan `OutputDirectory`/varsayılan `<AppBase>\ModOutput`; alt mod adı klasörü açılmaz. ZIP de hedef kökte, içinde `Data/...`. Dolu hedefe yeniden yazma reddedilir; mevcut çevirileri korumak için eski içeriği `Documents\Codex` gibi harici bir yere arşivleyip hedefi boşaltmak veya başka boş hedef seçmek gerekir. EXE/backup dosyası masaüstüne yazılmadı.
- Regression suite: 131 passed, 1 skipped (kurulu Skyrim salt-okunur testi), 0 failed. `dotnet build BethesdaTrTranslator.sln -c Release`: 0 warning, 0 error. Canlı API ve gerçek oyun testi yapılmadı; 15 dakika / 0 crash / kare-kutu sonucu gerçek oyunlarda doğrulanmış değildir.
- Desktop app açık bırakıldı; kurulu 2.5.2 EXE, oyun klasörleri, Creation, Save ve INI dosyaları değiştirilmedi. Bu kaynaklar için ayrı onay bekleniyor.

## v2.5.3 teslim durumu — 27.11.2026

- Masaüstü `AetherTranslatorTR.exe` güncellendi ve açılış penceresi 2.5.3 olarak doğrulandı. Single-file self-contained EXE + 8 sözlük; `.dll`/`.pdb` dağıtılmadı.
- Son doğrulama: Release build 0 hata/0 uyarı; testler 132 passed, 1 skipped (kurulu oyun testi), 0 failed.
- İlk açılışta bulunan `ApplyVisualTheme` kurucu sıralama sorunu düzeltildi ve yeni binary yeniden yayımlandı. 2.5.2 yedeği `Documents\Codex\AetherTranslatorTR_backup_2.5.2_pre_2.5.3_20261127_214440` altında tutuluyor.
- Masaüstü EXE SHA-256: `1826842714D300AF0797038466021C60735532632D6B4F966F31F9527180C8C3`. Masaüstü klasörüne yedek klasörü veya `.bak` EXE eklenmedi.
- Oyun dosyaları, Save/INI, modlar ve Creation içerikleri değiştirilmedi. Gerçek oyun/API çeviri testi ve 15 dakika süre ölçümü yapılmadı.

## v2.5.4 soundtrack değişikliği — 27.11.2026

- Oyunlara özel resmi Spotify albüm bağlantıları eklendi: Skyrim/Dragonborn, Oblivion (iki profil aynı OST)/Harvest Dawn, Fallout 4/Main Theme, Fallout 3/Main Title, Fallout: New Vegas/Main Title, Fallout 76/Main Theme. Kullanıcı bağlantıyı tıklayınca resmi soundtrack Spotify veya varsayılan tarayıcıda açılır.
- Üretilen sentetik ambient WAV fallback kaldırıldı. AppData'daki eski dosyalar silinmedi; artık otomatik playlist'e alınmıyor. Yerel MP3/WAV import ve playback duruyor. Yerel parça yokken uygulama içi seek/volume pasif; resmi yayın uygulama dışı oynatılır.
- New Vegas referans ekran görüntüleri alındı; bu değişiklikte görsel/oyun UI dosyalarına dokunulmadı. Oyun dosyaları da değiştirilmedi.
- Release build: 0 warning/error. Bu görev için testler çalıştırılmadı. 2.5.4.0 single-file masaüstüne yayımlandı; 8 sözlük, DLL/PDB yok. Eski 2.5.3 yedeği Documents\Codex altında.
- Process başlatıldı ancak CUA görünür pencere listesine düşmedi; gerçek ekran/Spotify playback doğrulaması bekliyor. Backup: `AetherTranslatorTR_backup_2.5.3_pre_2.5.4_20261127_220705`.

## v2.0 mini oynatıcı ve kapatma davranışı — 28.11.2026

- Mini oynatıcıdaki ikinci şarkı başlığı kaldırıldı; başlık yalnızca ana müzik çubuğunda gösteriliyor. Rastgele çalma, önceki/sonraki parça, süre göstergesi ve sürüklenebilir ilerleme çubuğu eklendi. Yerel parçalar ile çevrim içi parça oynatımı için süre/atlama bağlantıları güncellendi.
- Ayarlara iki kapanış davranışı eklendi: uygulamayı tamamen kapat veya bildirim alanına gizle. Gizleme modunda tepsi menüsü pencereyi göster/gizle ve tamamen çıkış seçenekleri sunuyor; tam kapatmada uygulama süreci sonlandırılıyor.
- Release build başarılı: 0 hata, 0 uyarı. Bu görevde `dotnet test` çalıştırılmadı. Self-contained tek EXE (FileVersion 2.0.0.0) ve 8 sözlük `Documents\Codex\AetherTranslatorTR_v2.0_MiniPlayer_Tray_20261128` içinde hazır; PDB ve yan DLL yok.
- Eski masaüstü EXE ve 8 sözlüğün yedeği `Documents\Codex\AetherTranslatorTR_backup_v2.0_before_MiniPlayer_Tray_20261128` altında; EXE SHA-256 yedeği kaynakla eşleşti. Masaüstünde o an 93.221 Skyrim satırının aktif çevirisi görüldüğünden çalışan süreci ve masaüstü EXE'sini değiştirmedim. Yeni paket masaüstüne henüz kurulmadı; aktif işlem bittikten sonra güvenle uygulanmalı.
- Çalışma ağacı önceden çok sayıda düzenleme içeriyor; geniş değişiklikleri yanlışlıkla kapsayan commit oluşturulmadı. Son commit: `31fdab1`.

## v2.0 portal canlı çeviri göstergesi — 28.11.2026

- Çalışma ekranından portala dönüş artık sürmekte olan işi durdurmuyor. Portalın önceki boş alt satırı, en az bir iş aktifken görünür olan oyun adı/aşama/ilerleme kartlarına ayrıldı; iş kalmayınca alan tamamen gizleniyor.
- Eşzamanlı iş sınırı üç ayrı oyun kurulumu. Her iş oyun kimliği, sözlük anlık görüntüsü, çalışma alanı önbelleği, iptal kaynağı ve oyun başına etkinlik günlüğü kullanıyor. Aynı kurulum ikinci kez başlatılamıyor. Sağlayıcı ortak istek sınırları korunuyor.
- Tam kapatma seçeneği bütün aktif işleri iptal edip kapanışı bekliyor; isteğe bağlı tepsiye gizleme açıkça seçilirse işler sürüyor. Kullanıcı talep ettiği kapanış davranışını netleştirdi: uygulama kapatıldığında arka planda süreç kalmamalı.
- `dotnet build BethesdaTrTranslator.sln -c Release`: başarılı, 0 uyarı / 0 hata. Bu turda `dotnet test` çalıştırılmadı.
- Self-contained v2.0 tek EXE + 8 sözlük `Documents\Codex\AetherTranslatorTR_v2.0_ActiveTranslations_20261128` altında hazır; DLL/PDB yok. Masaüstünde çalışan eski süreç bulundu ve önceki görüntüde Skyrim çevirisi sürüyordu; işi kesmemek için masaüstü EXE'si değiştirilmedi. Yeni portal göstergesi canlı uygulamada henüz görsel olarak doğrulanmadı.
- Çalışma ağacı önceki görevlerden geniş ve kaydedilmemiş değişiklikler içeriyor; toplu veya yanlış kapsamlı commit oluşturulmadı. Son commit `31fdab1`.
 
## Devam notu — mini oynatıcı / yama durumu

- Son kaynak değişikliği: MainWindow.xaml ve MainWindow.xaml.cs; müzik motoru/çalma kaynakları ve oyun dosyaları değiştirilmedi.
- Release build geçti (0/0). Testler çalıştırılmadı. Büyük, önceden mevcut çalışma ağacı değişiklikleri nedeniyle commit oluşturulmadı.
- Sonraki doğrulama: masaüstündeki AetherTranslatorTR kapalıyken Documents test paketini açıp tek kartlı plak görünümünü doğrula; sonra seçilen oyunda ön kontrolü çalıştır. Skyrim/Fallout 3/NV/4 profillerinde paket üretimi destekli olsa bile bu, tamamlanmış/oyunda doğrulanmış yama demek değildir. Fallout 76 ve iki Oblivion profili tam yama üretimini kapalı tutar.
- Masaüstündeki kurulu EXE bu değişiklikle güncellenmedi.
- Ayrı test paketi hazır: C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_MusicReadiness_20261128 (v2.0.0.0, tek EXE + 8 sözlük, PDB/DLL yok; SHA-256 7D00AFD69C688AA348E0B32C599D311BD441D6AF0F92E067D7AE296E4EC40858). Masaüstüne aktarılmadı.
- UI runtime doğrulaması bekliyor; oturumda AetherTranslatorTR zaten küçültülmüş/açık bulundu, kapatılmadı.

## Son müzik ayarı değişikliği — 28.11.2026

- Skyrim playlistesinin ilk parçası kullanıcı bağlantısındaki Dragonborn gitar cover'ı; Skyrim seçilince ilk açılan YouTube parçası. Portalda otomatik oynatma yok; yerel MP3 seçeneği aynen korunuyor.
- Ayarlar'daki karıştırma kutusu mevcut karıştırma durumuna bağlı ve kalıcı kayıtla senkron.
- Güncel test paketi: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_StartupMusic_20261128`; v2.0.0.0, single-file EXE + 8 dictionaries, no PDB/DLL, SHA-256 FCDA3220231582421250FDABB074F69CA6720E4F4F7C1FB335376C1A1CD71702. Release App + Core build 0/0.
- Uygulama masaüstünde açık bulundu; desktop EXE değiştirilmedi. Görsel runtime check ve test suite bekliyor.

## Sonraki devir — kompakt oynatıcı düzeltmesi — 28.11.2026

- `MainWindow.xaml`: alt çalar 388 px genişlikte, durum/version satırıyla yatay yerleşimde. Plak 36 px. Oyun teması kaynaklarını kullanan yarı saydam küçük kontrol stili eklendi; log alanı değiştirilmedi.
- `MainWindow.xaml.cs`: sürükleme sırasında geçici seek konumu her iki sayaca anında yazılıyor; poll konumu ezmiyor. Seek sonrası oynatıcıdan yeniden konum okunuyor.
- Release solution build ve self-contained single-file publish: 0 hata/0 uyarı; bu turda test yok. Test paketi: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_v2.0_MiniPlayerCompact_20261128` (tek EXE + 8 sözlük, PDB/DLL/XML yok), EXE SHA-256 `D0E1CE14101D5F2F769ADF084E31F8B65EE83BC1DC6434706E5A6D40BA280F1D`.
- Masaüstündeki Skyrim çevirisi son gözlemde %74,9 sürüyordu; mevcut süreç/kurulu EXE korunmalı. Çeviri bittikten ve kullanıcı hazır olduktan sonra paketi kurup gerçek ekranda boyut ve seek davranışını doğrula.
- Çeviri kalite sonucu %100 garantisi değil; denetim ve gerçek oyun testi sonuçları üzerinden hazır/değil bildirimi verilmeli.

## Son devir — v2.0 oyun temalı kontroller

- Desktop v2.0.0.0 güncellendi ve açılarak Skyrim çalışma ekranında doğrulandı. Oyuna göre yuvarlatılmış düğmeler, anahtar biçimli checkbox'lar ve temalı kısayol rozetleri görünür; müzik kartı 388 px / yaklaşık üçte bir genişlikte.
- Güvenlik yedeği: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_desktop_backup_before_menu_controls_20261128`. EXE + 8 sözlük hash'leri doğrulandı. Dağıtım tek EXE + sözlükler; DLL/PDB yok.
- Build: Release, 0 uyarı/0 hata. Testler çalıştırılmadı. Seek'in sürükleyerek anlık güncellenmesi UI'da kesin doğrulanmadı; ek test gerekir.
- Skyrim çeviri sonucu: 388 eksik/şüpheli satır. %100 tamamlandı denemez; gerçek oyun testi yapılmadı. Sonraki iş: seek etkileşimini doğrula ve bu eksik satırların nedenlerini incele, kullanıcı kapsamı içinde kal.

## Son devir — v2.0 seek düzeltmesi

- Seek ValueChanged olaylarından `IsMouseCaptureWithin` önkoşulu kaldırıldı; programatik slider senkronu `_syncingMusicSliders` ile korunuyor.
- Release build: 0/0 uyarı/hata; tests: 138 passed, 1 skipped, 0 failed.
- Masaüstü uygulaması v2.0 olarak yedeklendi, güncellendi ve açıldı. 8 sözlük dahil dağıtım hash'leri eşleşti. Backup: `C:\Users\umutb\Documents\Codex\AetherTranslatorTR_desktop_backup_before_seekfix_20261128`. Desktop EXE SHA-256 `7F0AC9C84EA3797F896E607B4F34B9674E5B068090F1755F1A281ACEE209DD8B`.
- UIA üzerinden slider 45 saniyeye alındığında `0:45` sayaç ve thumb konumu doğrulandı; gerçek mouse-drag testi CUA oturumu sıfırlandığı için doğrulanmadı.
- Skyrim çeviri denemesinde 388 şüpheli/eksik satır var; tam çeviri iddiası yapılamaz.
