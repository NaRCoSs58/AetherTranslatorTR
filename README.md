<div align="center">

<h1><picture><source media="(prefers-color-scheme: dark)" srcset="docs/logo-koyu.svg"><img src="docs/logo-acik.svg" width="620" alt="Arvelion Translator"></picture></h1>

**Bethesda oyunları ve modları için Türkçe yama stüdyosu**

[![Sürüm](https://img.shields.io/github/v/release/NaRCoSs58/ArvelionTranslator?label=s%C3%BCr%C3%BCm&color=c5a059)](../../releases/latest)
[![CI](https://github.com/NaRCoSs58/ArvelionTranslator/actions/workflows/ci.yml/badge.svg)](../../actions/workflows/ci.yml)
![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-2b6cb0)
![.NET](https://img.shields.io/badge/.NET-6-512bd4)
[![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-3c8064)](LICENSE)

[**İndir**](../../releases/latest) · [Özellikler](#özellikler) · [Kurulum](#kurulum) · [Güncelleme günlüğü](GUNLUK.md) · [Yedek ve geri alma](#yedek-ve-geri-alma) · [Lisans](#lisans-ve-haklar)

![Oyun seçme ekranı](docs/screenshots/01_portal.png)

</div>

Arvelion Translator, bilgisayarında kurulu Bethesda oyunlarını bulur; menüleri, diyalogları, görevleri, eşyaları, kitapları ve istersen kurduğun modları Türkçeye çevirip oyuna kurar. Türkçe harfleri (ğ, ı, ş, İ…) oyunun kendi yazı tipine ekler ve bir dosyaya dokunmadan önce yedeğini alır.

> *English:* a Windows desktop app that detects installed Bethesda games, machine-translates game and mod text into Turkish with glossary and quality checks, patches the game fonts with Turkish glyphs, and installs everything with backups.

## Desteklenen oyunlar

| Oyun | Oyun çevirisi | Mod çevirisi | Türkçe yazı tipi |
|---|:---:|:---:|:---:|
| Skyrim SE / AE / LE / VR | ✅ | ✅ | ✅ |
| Fallout 4 (Standart, GOTY, Next-Gen, VR) | ✅ | ✅ | ✅ |
| Fallout 3 (GOTY) | ✅ | ✅ | ✅ |
| Fallout: New Vegas (Ultimate) | ✅ | ✅ | ✅ |
| Oblivion (2006) | ✅ | ✅ | ✅ |
| Oblivion Remastered | yalnızca tanıma ve sağlık | – | – |
| Fallout 76 | yalnızca tanıma ve sağlık | – | – |

Mod çevirisi en çok Skyrim ve Fallout 4 ile denenmiştir.

## Ekran görüntüleri

| Skyrim | Fallout 4 |
|:---:|:---:|
| ![Skyrim](docs/screenshots/02_skyrim.png) | ![Fallout 4](docs/screenshots/03_fallout4.png) |
| **Fallout: New Vegas** | **Oblivion** |
| ![New Vegas](docs/screenshots/04_new_vegas.png) | ![Oblivion](docs/screenshots/05_oblivion.png) |

### Game Optimizer

| Oyunu seç, tek tuşla ayarla | Tarama sırasında |
|:---:|:---:|
| ![Game Optimizer](docs/screenshots/06_game_optimizer.png) | ![Tarama](docs/screenshots/07_tarama.png) |
| **Canlı izleme** | **Elle ayar ve ekran kartı listesi** |
| ![Canlı izleme](docs/screenshots/08_canli_izleme.png) | ![Ekran kartı listesi](docs/screenshots/09_ekran_karti_listesi.png) |
| **Önce / sonra (örnek veri)** | **İngilizce kalanları bulma** |
| ![Önce / sonra](docs/screenshots/10_once_sonra.png) | ![İngilizce kalanlar](docs/screenshots/11_ingilizce_kalanlar.png) |
| **Ayarlar** | |
| ![Ayarlar](docs/screenshots/13_ayarlar.png) | |

### Kardan adam

Kış temasında üst şeritte gezer. Seni tanımaya çalışır: tahminde bulunur, sen Evet ya da Hayır dersin. Tahminler için bilgisayarındaki son oyun kaydını yalnız okur, hiçbir yere göndermez.

## Özellikler

**Çeviri**
- Strings / DLStrings / ILStrings tabloları, eklenti (ESP / ESM / ESL) metinleri, arayüz dosyaları ve eski oyunların EXE içindeki menü yazıları.
- DeepL (kendi anahtarınla), Bing ve Google birlikte kullanılır; kotası dolan ya da yavaşlayan motor atlanır.
- Oyuna özel sözlükler, bağlama göre anlam düzeltmesi ve farklı anlatım profilleri.
- Çeviri → denetim → onarım: bozuk etiket, yabancı alfabe, İngilizce kalmış satır ve görünmez karakterler yakalanıp düzeltilir.
- Yapay Zeka Köprüsü: metinleri dosyaya çıkarıp istediğin yapay zekâya çevirtir ya da kontrol ettirir, sonucu denetleyerek geri alır.

**Modlar**
- Vortex ve Mod Organizer 2 ile kurulu modları tarar; türüne göre çevirir ya da dokunmaz.
- Mod yöneticisi ya da Steam dosyaları İngilizceye döndürürse program açıkken Türkçesini kendiliğinden geri koyar.
- Mod adları, diyaloglar, MCM ve oyun içi mod menüleri ile güvenli betik metinleri.
- Mod Kütüphanesi: Türkçe ad ve kısa özetle resimli liste; eksik gereksinimler kartta görünür, eksik sesler kendiliğinden tamamlanır.
- Kapalı eklentiler: oyunda ya da Vortex'te devre dışı kalan ESM, ESP ve ESL dosyaları otomatik etkinleştirilir (Ayarlar'dan kapatılabilir).
- Skyrim SE/AE'de sessiz kalan mod konuşmalarını önce oyunun özgün kayıtlarıyla tamamlar; kaydı olmayanları, Ayarlar'dan kurulursa yapay sesle İngilizce seslendirir.
- İsteğe bağlı küçük Skyrim hikâyesi: hancılar "Fener Bekçisi"ni anlatır (Ayarlar'dan kurulur ve kaldırılır).

**Görünüm ve oyun**
- Oyunun kendi yazı tipine Türkçe harf ekler; menü yazılarını kutulara sığacak biçimde seçer.
- Her oyuna özel tema, canlı arka plan ve müzik; gökkuşağı çerçeveli oyun kutuları, yılbaşı ve Cadılar Bayramı süsleri ve kışın başlığı ile şakaları oyuna göre değişen, son kaydını yalnız okuyup konuşan kardan adam.
- Program dili: Türkçe, English, Русский. İlk açılışta Windows dilini izler; ana ekrandaki **Dil / Language** düğmesinden değiştirilir.
- Yedi bölümlü Ayarlar ekranı; pencere kapandığı boyutta yeniden açılır.
- Oyun Sağlığı: eksik dosya, uyumsuz SKSE/F4SE eklentisi ve kayıt dosyası denetimi.
- İlerleme yüzdesi, kalan süre ve Windows bildirimi.
- Game Optimizer: tek tuşla donanımı ve oyunları tarar; her oyunun kendi sistem gereksinimine ve ekran kartına göre Performans, Dengeli ya da Kaliteli ayarı yapar, istenirse geri alır; satır satır elle ayar; işlemci, ekran kartı, bellek ve FPS izlemesi; oyun açıkken geçici destek; önce / sonra karşılaştırması ve ölçüme göre en iyi ayar.
- İngilizce kalanları bulma: oyunun ve modların bütün metinlerini okur, Türkçe olmayan satırları ana oyun, DLC, Creation Club ve mod olarak ayrı yüzdelerle listeler; doğrusu bilinenleri yedek alıp düzeltir.
- Oyunu doğru yerden başlatma: Mod Organizer 2, Vortex, script yükleyicisi ya da normal; script modu olan oyun eklentisiz açılmaz. Address Library ya da script yükleyicisi oyunun sürümüne uymuyorsa oyun açılmadan önce uyarır.
- Mod çakışmasında kapalı kalmış ana dosyaları tek tıkla açma ve geri alma (Skyrim SE, Fallout 4).
- Mod çakışması taraması ve güvenli noktalar: eklenti listesi, oyun ayarları ve son kayıtlar oyun kapandıkça yedeklenir.
- Fallout 76'da eskiyen metin dosyasının eksik satırlarını (LOOKUP FAILED) oyunun kendi metniyle tamamlar; oyun çevrilmez, modlara ve ayarlara dokunulmaz.
- **Çevrim içi oyunlar (Fallout 76):** oyun dosyalarını değiştirmek oyunun kurallarına aykırı sayılabilir. Bu özelliği kullanmak kullanıcının kendi kararıdır; hesapla ilgili sonuçlardan kullanıcı sorumludur, geliştirici sorumluluk kabul etmez.

## Kurulum

1. [Son sürüm](../../releases/latest) sayfasından `AetherTranslatorTR-v2.0.0-win-x64.zip` (sonraki sürümlerde `ArvelionTranslator-...zip`) dosyasını indir ve bir klasöre çıkar. `AetherTranslatorTR.exe` ile `dictionaries` klasörü yan yana kalmalı.
2. Uygulamayı aç, oyununu seç ve **Oyunu Çevir**'e bas. Modlar için **Modları Çevir**'i kullan.
3. Kendi DeepL anahtarın varsa Ayarlar'a girebilirsin; zorunlu değildir.

Gereksinimler: Windows 10 (1607 ve sonrası) ya da Windows 11, 64 bit; internet bağlantısı. .NET kurman gerekmez. EXE projenin kendi sertifikasıyla imzalıdır; Windows bu sertifikayı tanımadığı için SmartScreen "bilinmeyen yayıncı" uyarısı gösterebilir. İndirdiğin dosyayı [SHA-256 özetiyle](docs/IMZALAMA.md#indirilen-dosyayı-doğrulama) doğrulayabilirsin.

## Yedek ve geri alma

- Değiştirilen her oyun ve mod dosyasının yedeği önceden alınır.
- **Oyunu Kurtar** ve **Modları Kurtar** eski dosyaları geri koyar; oyun klasörüne ayrıca bir kaldırma betiği (`Aether_Yama_Kaldir.bat`) yazılır.
- FormID, EditorID, betik adı, dosya yolu ve etiketler çevrilmez.

## Gizlilik

- Çevrilecek metinler, seçtiğin çeviri servisine (DeepL, Microsoft Bing, Google) gönderilir.
- Oyun ve mod görselleri Steam ve Nexus Mods'tan indirilip bilgisayarında saklanır.
- API anahtarların Windows'un kendi korumasıyla (DPAPI) şifrelenir ve yalnızca ait olduğu servise iletilir.
- Uygulama kullanım verisi toplamaz. Oyun kayıtların yalnız bilgisayarında okunur, değiştirilmez ve gönderilmez.

## Bilinen sınırlar

- Metinler makine çevirisidir; denetimlere rağmen hatalı cümleler kalabilir. Hata görürsen [bildir](../../issues).
- Ücretsiz çeviri servisleri hız sınırı uygular; büyük mod listeleri uzun sürebilir.
- Oyun güncellemesi, SKSE/F4SE eklentilerini uyumsuz hâle getirebilir. Bu durum yamadan bağımsızdır.

## Eksikler (tamamlanacak)

- Skyrim ve Fallout 4'te kalan çevrilmemiş satırlar
- Modların tamamının Türkçeleştirilmesi
- Fallout 76 desteği (deneme aşamasında)
- New Vegas ve Oblivion'da kalan satırlar
- Konsol metinleri ve bozuk karakterler (kare işaretleri)
- Mod Kütüphanesi ve mod çakışma kontrolü
- Mod Organizer 2 desteği
- Birden fazla konuşmanın altyazısını aynı anda gösterme
- Game Optimizer ve performans
- Arayüz iyileştirmeleri
- Fallout 3 çevirisinin tamamlanması
- Nexus Mods tek tık kurulumunun denenmesi
- Rusça çeviri hedefi (şimdilik yalnız modların menü yazıları)
- Marka ve dükkân adlarının tamamının özgün İngilizce kalması (Mass Fusion, Vault-Tec, Red Rocket gibi)
- Eski çevirilerde kalan ad biçimlerinin düzeltilmesi
- Fallout 3, New Vegas ve Oblivion'da gri/boş harita düzeltmesinin oyunda doğrulanması (önceki çeviriler yeni sürümle bir kez yeniden kurulmalı)
- Vortex açıkken yazılan mod çevirilerinin Deploy sonrasında denenmesi
- Yalnız büyük harfli başlıklarda noktalı İ (BILIM, FILMI)
- Mod sağlık kontrolü: eksik ve eski modlar, sürüm notları

## Kaynaktan derleme

Windows 10/11 x64, .NET 6 SDK, Rust (`rustup`, MSVC), Visual Studio C++ derleme araçları ve WebView2 Runtime gerekir.

```powershell
dotnet build BethesdaTrTranslator.sln -c Release
dotnet test tests\BethesdaTrTranslator.Tests -c Release
dotnet publish src\BethesdaTrTranslator.App\BethesdaTrTranslator.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

| Klasör | İçerik |
|---|---|
| `src/BethesdaTrTranslator.Core` | Dosya biçimleri, çeviri hattı, kalite denetimi, yazı tipi ve kurulum |
| `src/BethesdaTrTranslator.App` | WPF arayüzü |
| `src/aether_eklenti` | Eklenti listesi ve kare ölçümü kitaplığı (Rust + C++) |
| `tests` | xUnit testleri |
| `tools` | Arayüz denetleyicisi (ekran görüntülerini de üretir) |
| `dictionaries` | Oyun sözlükleri |
| `docs` | Teknik notlar ve ekran görüntüleri |

## Lisans ve haklar

Kaynak kod © 2026 NaRCoSs58, [MIT Lisansı](LICENSE) ile yayımlanır. MIT lisansı yalnızca bu projenin kendi kodunu kapsar; kullanılan kütüphane, yazı tipi ve görsellerin hakları [ÜÇÜNCÜ TARAF BİLDİRİMLERİ](THIRD_PARTY_NOTICES.md) dosyasındadır.

Bu, bağımsız bir hayran projesidir. Bethesda Softworks, ZeniMax Media, Microsoft, Valve veya Nexus Mods ile bağlantılı değildir ve onlar tarafından onaylanmamıştır. The Elder Scrolls, Skyrim, Oblivion ve Fallout adları ile ilgili logolar sahiplerinin ticari markalarıdır. Uygulama oyunların kendisini içermez; kullanmak için oyunun yasal bir kopyası gerekir.
