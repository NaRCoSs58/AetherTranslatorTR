# AetherTranslator TR

**Bethesda oyunları için Türkçe yama ve mod çeviri stüdyosu** (.NET 6 / WPF, Windows).

Oyunun metinlerini (menüler, diyaloglar, eşyalar, kitaplar) ve kurduğun modların metinlerini Türkçeye çevirir. Türkçe karakterleri (ğ, ı, ş, İ…) kutucuk çıkmadan gösterir ve değişiklik yapmadan önce yedek alır.

![Oyun seçim ekranı](docs/screenshots/01_portal.png)

## Desteklenen oyunlar

| Oyun | Not |
|---|---|
| Skyrim (SE / AE / LE / VR) | Oyun + Creation Club + mod çevirisi |
| Fallout 4 (Standard / GOTY / Next-Gen / VR) | Oyun + Creation Club + mod çevirisi |
| Fallout 3, Fallout: New Vegas | Oyun + DLC çevirisi, ana menü / envanter / ayar yazıları, yedekli otomatik kurulum, jenerik/yasal metin (Credits.txt) |
| Oblivion Classic | Oyun çevirisi, ana menü ve ayar yazıları, Türkçe harfli yazı tipleri |
| Oblivion Remastered, Fallout 76 | Yalnızca tanıma ve oyun sağlığı; çeviri kapalı |

Her oyunun mod çevirisi aynı sistemi kullanır, ancak şu an en çok Skyrim ve Fallout 4 ile denenmiştir.

## Özellikler

- **Oyun çevirisi:** Strings / ILStrings / DLStrings tabloları, eklenti (ESP/ESM/ESL) içi metinler, arayüz çevirileri.
- **Mod çevirisi:** Vortex / MO2 ile kurulu modları tarar, mod adı ve kategorisine göre karar verir, orijinal dosyaları yedekleyip yerinde çevirir. MCM menü metinleri ve güvenli betik (.pex) metinleri dahil.
- **Otomatik motor seçimi:** DeepL (kendi API anahtarın varsa), Bing ve Google birlikte kullanılır; kotası dolan veya hız sınırına takılan motor atlanır.
- **Çeviri → kontrol → onarım:** Önce çeviri yapılır, sonra bozuk satırlar (yabancı alfabe, bozuk etiket, çevrilmemiş İngilizce) başka motorla onarılır. Sonunda kapsam raporu üretilir.
- **Güvenlik kuralları:** FormID, EditorID, betik adı, anahtar kelime, dosya yolu ve etiketler çevrilmez. Yazılmadan önce yedek alınır; "Modları Kurtar" ve "Oyunu Kurtar" ile geri dönülür.
- **Türkçe font yaması:** SWF / bitmap font üzerinde Türkçe karakter desteği.
- **Mod Kütüphanesi:** Kurulu modları, Nexus resimleri ve "Çevrilecek / Türkçe çevirisi yapıldı" etiketleriyle listeler.
- **Eksik modlar:** Kurulu modların istediği ama bulunmayan dosyaları listeler; kapalı modu açar, inmiş arşivi Vortex'e verir ya da Nexus sayfasını açar.
- **Eksik sesler (Skyrim SE/AE):** Modlardaki sessiz konuşmaları bulur; aynı cümlenin oyunda orijinal kaydı varsa karakterin kendi sesiyle tamamlar.
- **Oyun içi mod menüleri:** MCM Helper, Fallout 4 MCM ve SKSE Menu Framework yazıları da çevrilir.
- **Yapay Zeka Köprüsü:** Çevrilecek metinleri dosyaya çıkarıp herhangi bir yapay zekaya (Claude, ChatGPT, Gemini…) çevirtir veya motorun çevirilerini yapay zekaya kontrol ettirir; sonuç doğrulanıp önbelleğe alınır.
- **Parça parça çeviri:** İş, işlemci sayısına göre parçalara bölünür; Windows bildirimleriyle ilerleme gösterilir.

## v2.0 güncellemeleri

- **Fallout 3 / New Vegas / Oblivion:** Çeviri her zaman orijinal İngilizce dosyalardan yapılır, eklentiler yedeklenip oyuna kurulur (tarih/yükleme sırası korunur), geri alma betiği yazılır. Kurulamazsa açıkça "oyun hâlâ İngilizce" denir.
- **Dürüst kalite kontrolü:** Motorun çevirmeden İngilizce döndürdüğü satırlar kabul edilmez, yeniden çevrilir.
- **Kısa satır taraması:** ≤2 kelimelik düğme/etiket hataları (mastar, marka adları) çeviri başında otomatik düzeltilir.
- **Oyun ve modlar birlikte:** "Oyunu Çevir" isteğe bağlı olarak ardından modları da çevirir.
- **Arayüz:** Sol menüde resimli oyun kartları (Steam oyun süresine göre sıralı), çeviri sürerken oyunlar arası geçiş, ilerleme yüzdesi + geçen/kalan süre.
- **Bildirim:** Windows bildirimi (oyun simgesi) + oyuna özel kısa bitiş sesi; müzik başka uygulama ses çalarken kendiliğinden başlamaz.
- **Mod Kütüphanesi:** Resimler indirilip önbelleğe alınır, gelmeyenler yeniden denenir, aynı resim iki kartta gösterilmez.
- **Sağlık taraması:** F4SE/SKSE günlüğünden oyun sürümüyle uyumsuz/yüklenmeyen eklentileri listeler.

## Kurulum (kullanıcı)

1. [Releases](../../releases/latest) sayfasından `AetherTranslatorTR-vX.Y.Z-win-x64.zip` dosyasını indir, bir klasöre çıkar (EXE + `dictionaries` klasörü birlikte kalmalı).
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
