# AetherTranslator TR

**Bethesda oyunları için Türkçe yama ve mod çeviri stüdyosu** (.NET 6 / WPF, Windows).

Oyunun metinlerini (menüler, diyaloglar, eşyalar, kitaplar) ve kurduğun modların metinlerini Türkçeye çevirir. Türkçe karakterleri (ğ, ı, ş, İ…) kutucuk çıkmadan gösterir ve değişiklik yapmadan önce yedek alır.

![Oyun seçim ekranı](docs/screenshots/01_portal.png)

## Desteklenen oyunlar

| Oyun | Not |
|---|---|
| Skyrim (SE / AE / LE / VR) | Oyun + Creation Club + mod çevirisi |
| Fallout 4 (Standard / GOTY / Next-Gen / VR) | Oyun + Creation Club + mod çevirisi |
| Fallout 3, Fallout: New Vegas | Oyun çevirisi, font yaması |
| Oblivion (Classic / Remastered) | Oyun çevirisi |
| Fallout 76 | Oyun çevirisi (BA2) |

Her oyunun mod çevirisi aynı sistemi kullanır, ancak şu an en çok Skyrim ve Fallout 4 ile denenmiştir.

## Özellikler

- **Oyun çevirisi:** Strings / ILStrings / DLStrings tabloları, eklenti (ESP/ESM/ESL) içi metinler, arayüz çevirileri.
- **Mod çevirisi:** Vortex / MO2 ile kurulu modları tarar, mod adı ve kategorisine göre karar verir, orijinal dosyaları yedekleyip yerinde çevirir. MCM menü metinleri ve güvenli betik (.pex) metinleri dahil.
- **Otomatik motor seçimi:** DeepL (kendi API anahtarın varsa), Bing ve Google birlikte kullanılır; kotası dolan veya hız sınırına takılan motor atlanır.
- **Çeviri → kontrol → onarım:** Önce çeviri yapılır, sonra bozuk satırlar (yabancı alfabe, bozuk etiket, çevrilmemiş İngilizce) başka motorla onarılır. Sonunda kapsam raporu üretilir.
- **Güvenlik kuralları:** FormID, EditorID, betik adı, anahtar kelime, dosya yolu ve etiketler çevrilmez. Yazılmadan önce yedek alınır; "Modları Kurtar" ve "Oyunu Kurtar" ile geri dönülür.
- **Türkçe font yaması:** SWF / bitmap font üzerinde Türkçe karakter desteği.
- **Mod Kütüphanesi:** Kurulu modları, Nexus resimleri ve "Çevrilecek / Türkçe çevirisi yapıldı" etiketleriyle listeler.
- **Parça parça çeviri:** İş, işlemci sayısına göre parçalara bölünür; Windows bildirimleriyle ilerleme gösterilir.

## İndirme

En son sürümü [**Releases**](../../releases) sayfasından indir:

| İndirme | Açıklama |
|---|---|
| **`AetherTranslatorTR.exe`** | Tek dosya Windows uygulaması. İndir ve çalıştır, kurulum gerekmez. |
| **Source code (zip)** | Tüm proje kaynak kodu, ZIP arşivi. |
| **Source code (tar.gz)** | Tüm proje kaynak kodu, tar.gz arşivi. |

> `.exe` ve kaynak kod indirmeleri her sürüm etiketinde (ör. `v2.5.6`) otomatik oluşturulur.

## Kurulum (kullanıcı)

1. Yukarıdaki [Releases](../../releases) sayfasından `AetherTranslatorTR.exe` dosyasını indir.
2. Çalıştır, oyununu seç, **Oyunu Çevir** ya da **Modları Çevir**'e bas.
3. İstersen Ayarlar'dan kendi DeepL API anahtarını gir. Anahtar Windows DPAPI ile korunur, depoya veya dışarıya gönderilmez.

## Derleme (geliştirici)

Gereksinimler: Windows 10/11 x64, .NET 6 SDK, WebView2 Runtime.

```powershell
dotnet restore
dotnet build BethesdaTrTranslator.sln -c Release
dotnet test tests\BethesdaTrTranslator.Tests\BethesdaTrTranslator.Tests.csproj -c Release --no-build
```

Tek dosya EXE:

```powershell
dotnet publish src\BethesdaTrTranslator.App\BethesdaTrTranslator.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=true -p:DebugType=None -p:DebugSymbols=false -o .\publish\single
```

## Proje yapısı

- `src/BethesdaTrTranslator.Core/` — dosya biçimi çözümleyiciler (BSA/BA2/STRINGS/ESP), çeviri boru hattı, sözlük ve kalite denetimi, font yaması, yedekleme, mod yerinde yazıcı.
- `src/BethesdaTrTranslator.App/` — WPF arayüzü, oyun temaları, Mod Kütüphanesi, ayarlar.
- `tests/BethesdaTrTranslator.Tests/` — xUnit testleri.
- `dictionaries/` — oyun sözlükleri.
- `docs/` — ekran görüntüleri. Diğer notlar: `SURUM_NOTLARI.md`, `PLAN_TR_YAMA.md`.

## Bilinen sınırlar

- Ücretsiz çeviri motorları hız sınırı koyabilir; büyük mod listeleri yavaşlayabilir.
- Fallout 76 için mod çevirisi henüz yok.
- Çeviriler makine çevirisidir; kalite kontrolü olsa da oyunda gözden geçirilmelidir.

## Lisans

MIT — bkz. [LICENSE](LICENSE).
