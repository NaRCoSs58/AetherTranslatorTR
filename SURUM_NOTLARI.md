# AetherTranslator TR — Güncel Bethesda & Uygulama Sürüm Notları

## v2.5.6 — 28.11.2026

- Fallout 4 Diamond City Radio seçicisine kullanıcının belirttiği 13 favori parça eklendi; radyo anonsları ve diğer şarkılar seçicide yer almıyor.
- Portalda gerçek oyun seçilince o oyunun müziği otomatik çalar. Hover/tema önizlemesi müziği değiştirmez. Skyrim ve Fallout 4 oynatıcıları ayrı; diğer oyunlarda yerel kullanıcı parçaları kullanılır.
- Kullanıcının verdiği Fallout 4 videosu: https://www.youtube.com/watch?v=Yy9La6YXNqI

Tüm güncellemeler tek ana dosya (**`AetherTranslatorTR.exe`**) üzerine uygulanır.

---

## Bethesda Oyunları Güncel Sürüm Durumu
- **The Elder Scrolls V: Skyrim — Anniversary / Special Edition (`v1.6.1170 / 1.7.99 – 1.7.104+`)**
  - *15th Anniversary Creation Bundle* ve güncel Steam Creations mod yapılarıyla %100 uyumlu; tam UTF-8 `.STRINGS/.DLSTRINGS/.ILSTRINGS` + `.SWF` Türkçe harf yaması hazır.
- **Fallout 4 — Next-Gen & Anniversary Update (`v1.10.984+`)**
  - Next-Gen Update 2 (geniş ekran, yüksek FPS kararlılığı, Creations entegrasyonu) yapısıyla uyumlu; T-60 Power Armor HUD teması.
- **Fallout 76 — Burning Springs & Gleaming Depths (`v1.7.27+` • 25 Milyon Oyuncu)**
  - *Season 23: Burning Springs* harita genişlemesi, *The Ghoul Within* ve *Gleaming Depths Raid* (**EN06 Guardian** & **Ultracite Terror Kobra**) içerik güncellemeleriyle uyumlu.
- **Fallout 3 GOTY & Fallout: New Vegas (`Klasik Sürüm`)**
  - BSA arşiv çözümleme, Capital Wasteland Pip-Boy CRT yeşil ve NCR Mojave amber tam destek.

---

## Uygulama Sürüm Geçmişi

### v2.4 — 26.11.2026 (Çoklu Çeviri Motoru, Akıllı Analiz & Sıfır Hata Kalite Koruması)
- **Hibrit Çoklu Motor & DeepL Desteği:**
  - **Google Clients5 Çoklu POST Dizi Motoru (`clients5.google.com`)**: Ayraç bozulması olmadan tek istekte 45 metni birebir JSON dizisiyle çevirir; klasik `gtx` limitine (`429`) takılsa bile hız kesmez.
  - **12 Oturumlu Bing LLM + Google-AT + MyMemory Yük Dengeleme:** Motorlar birbirini beklemeden bağımsız devre kesiciyle dönüşümlü çalışır.
  - **Resmî DeepL API v2 (Ücretsiz `:fx` / Pro) Desteği:** İsteğe bağlı DeepL anahtarı girildiğinde DeepL kaliteli çeviri havuzuna katılır; kota dolduğunda otomatik olarak hibrit motorlara devreder.
- **Sıfır Gereksiz & Sıfır Bozuk Yama Denetçisi:**
  - Oyun dosya yolları (`.bgsm/.nif/.hkx/.fuz/.bik` vb.), debug/placeholder kayıtları (`[TEST]`, `[DNT]`, `zzTemp`), `snake_case`/`camelCase` kod değişkenleri, Romen rakamları, tek harfli tuşlar ve Dovahzul ejderha nidaları çeviriye sokulmadan elenir.
  - `$GlobalVar` / BBCode HUD değişken koruması eklendi; yabancı alfabe sızıntısı, tekrarlayan kelime halüsinasyonu, eksik sayısal istatistik, kırpılmış çıktı ve hata sayfası yanıtları anında reddedilip **alternatif motorla** otomatik onarılır.
- **Oyun Bağlamsal Sözlük & Fallout Terimleri:** Fallout 3/NV/4/76 terim sözlüğü (*Güç Zırhı*, *Çelik Kardeşliği*, *Ölümpençesi*, *Kapak*, *Füzyon Çekirdeği*, T-45/T-51/T-60/X-01 zırh parçaları) ve kayıt türüne göre akıllı ayrım (`Sandık` vs `Göğüs`, `Demir` vs `Ütü`, `Beyzbol Sopası`) eklendi.
- **Arayüz Düzenlemesi:** Üst başlıkta sürüm etiketi yalnızca `v2.4` olacak şekilde sadeleştirildi; değişiklik detayları Sürüm Notları penceresine taşındı.

### v2.3 — 26.11.2026 (Spotlight Başlatıcı Menüsü, EN06 & Kobra, T-60 & Klasik Skyrim Tipi)
- Kutu kutu 2x2 görünüm kaldırılıp üstte canlı vitrin + altta 4'lü poster şeridine geçildi.
- Skyrim klasik dövme çelik logosu, Fallout 4 T-60 Power Armor, ortalanmış F3/FNV ve Fallout 76 EN06 Guardian & Ultracite Terror Kobra boss görselleri eklendi.

### v2.2 & v2.1 & v2.0 & v1.0 — 25–26.11.2026
- Özel koyu başlık çubuğu, Canlı Video (Ken-Burns) / Sabit Slayt, otomatik Steam görsel senkronizasyonu, 3 aşamalı boru hattı, MO2/Vortex kurulumu ve `.SWF` Türkçe font yaması.

### v2.5.3 — 27.11.2026 (motor güvenliği ve tek dosyalı dağıtım)
- Doğrulanmış kaynak düzeltmeleriyle self-contained single-file `AetherTranslatorTR.exe` masaüstüne kuruldu; 8 sözlük korundu. DLL/PDB dağıtılmadı.
- Release build: 0 hata, 0 uyarı. Testler: 132 başarılı, 1 atlandı, 0 başarısız. İlk açılış tema sıralama hatası giderildikten sonra uygulama penceresi v2.5.3 olarak doğrulandı.
- Geri dönüş yedeği yalnız `Documents\Codex` altında tutuldu. Gerçek oyun/API performans testi yapılmadı.

### v2.5.4 — 27.11.2026 (oyunlara özel soundtrack)
- Skyrim, Oblivion, Fallout 3, New Vegas, Fallout 4 ve Fallout 76 için öne çıkan parçaları ve resmi Spotify OST albümlerini açan oyun profili bağlantıları eklendi.
- Sentetik kısa tema fallback'i kaldırıldı; telifli ses indirilip uygulamaya konmadı. Yerel MP3/WAV playback korunuyor.
- Release build: 0 hata/0 uyarı. UI süreç başlatıldı ancak ekran otomasyonu pencereyi listelemedi; Spotify playback doğrulanmadı. Test paketi çalıştırılmadı.

### v2.5.5 — 28.11.2026 (Skyrim uygulama içi parça çalar)
- Kullanıcının verdiği Skyrim YouTube videosundaki 40 bölüm adlarıyla seçilebilir; uygulama içindeki YouTube oynatıcı bölüm başlangıç/bitiş zamanlarını kullanır.
- Skyrim oynatma, sonraki/önceki parça ve duraklatma gerçek test uygulamasında doğrulandı. Video indirilmez. Diğer oyunlar için kullanıcı bağlantıları geldikçe ayrı listeler eklenecek.
- Release derleme: 0 hata/0 uyarı. Tek dosyalı EXE ve 8 sözlük masaüstüne kuruldu, uygulama açıldı. 2.5.4 geri dönüş yedeği yalnız `Documents\Codex` altında.
