# AetherTranslator TR v2.0 — Açık Kaynak Kodu

Bethesda oyunları için geliştirilmiş çoklu motorlu Türkçe çeviri, etiket/değişken doğrulama, SWF Türkçe karakter yama ve mod paketleme aracı (.NET 6 / WPF).

## Gereksinimler
- Windows 10 / 11 (x64)
- .NET 6.0 SDK (`net6.0` ve `net6.0-windows`)
- WebView2 Runtime (oyun içi isteğe bağlı müzik oynatıcı bileşeni için)

## Derleme ve Test
```powershell
dotnet restore
dotnet build BethesdaTrTranslator.sln -c Release
dotnet test tests\BethesdaTrTranslator.Tests\BethesdaTrTranslator.Tests.csproj -c Release --no-build
```

## Tek Dosya (Self-Contained) EXE Yayınlama
```powershell
dotnet publish src\BethesdaTrTranslator.App\BethesdaTrTranslator.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o .\publish\single
```

## Proje Yapısı
- `src/BethesdaTrTranslator.Core/` — BSA/BA2/STRINGS/ESP-ESM çözümleyiciler, çeviri boru hattı, sözlük & kalite denetçisi, SWF Türkçe font yaması, yedekleme ve mod paketleme
- `src/BethesdaTrTranslator.App/` — WPF arayüzü, oyun temaları, ayar deposu ve müzik bileşeni
- `tests/BethesdaTrTranslator.Tests/` — xUnit birim ve güvenlik gerileme testleri
- `dictionaries/` — Oyunlara özel yerleşik Türkçe terim sözlükleri
- `tools/UiAuditRunner/` — Otomatik arayüz denetim aracı