# Dijital imza

Program bugün **kendi sertifikamızla** imzalıdır (`CN=NaRCoSs58 (AetherTranslator TR)`). Bu imza dosyanın sonradan değişip değişmediğini gösterir. Windows bu sertifikaya güvenmez: ilk açılışta "bilinmeyen yayıncı" uyarısı yine çıkabilir. Sertifikayı güvenilenler listesine eklemeyin; gerekli değildir.

Güvenilen bir sertifika alınınca aynı betik (`tools/imza/imzala.ps1`) onunla imzalar. Şu an için karar: kendi imzamızla devam. SignPath başvurusu yapılmayacak; aşağıdaki bilgiler ileride gerekirse diye duruyor.

Programda çekirdek sürücüsü (`.sys`) yoktur. Microsoft'un sürücü imzası (attestation / WHQL) bu yüzden gerekmez; gereken, normal program imzasıdır.

| Seçenek | Ücret (25.12.2026) | Not |
|---|---|---|
| [SignPath Foundation](https://signpath.org/terms) | Ücretsiz | Açık kaynak projeler için, başvuruyla. Yayıncı adı "SignPath Foundation" görünür; kapalı kaynaklı parça olmamalı |
| [Certum Open Source, bulutta](https://shop.certum.eu/open-source-code-signing-on-simplysign.html) | 49 € | 1 yıllık; kimlik doğrulaması ister, yayıncı olarak kişinin adı görünür |
| [Azure Artifact Signing](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) | Aylık abonelik | Bireysel başvuru yalnız ABD ve Kanada'dan; Türkiye'den bireysel alınamaz |

İmza, "bilinmeyen yayıncı" yazısını kaldırır. SmartScreen uyarısı indirme sayısı arttıkça azalır; ilk günlerde yine çıkabilir.

## Sertifika gelince

- **Kart ya da bulut (Certum):** `AETHER_SIGN_THUMBPRINT` değişkenine sertifikanın parmak izi yazılır, `tools\imza\imzala.ps1 -File AetherTranslatorTR.exe` çalıştırılır.
- **.pfx dosyası:** GitHub gizli değişkenleri `AETHER_SIGN_PFX_BASE64` ve `AETHER_SIGN_PFX_PASSWORD`. Sertifika ve parola depoya yazılmaz.
- **SignPath:** kendi GitHub eylemi kullanılır; başvuru kabul edilince `release.yml` içine eklenir.

## İndirilen dosyayı doğrulama

Her sürümde zip dosyasının yanında `.sha256` dosyası vardır. PowerShell'de:

```powershell
Get-FileHash AetherTranslatorTR-v2.0.0-win-x64.zip
```

Çıkan değer `.sha256` içindekiyle aynıysa dosya bozulmamış ve değiştirilmemiştir.

## SignPath başvurusu (ücretsiz)

Başvuruyu depo sahibinin göndermesi gerekir. Başvuru kabul edilene kadar README'ye SignPath adı yazılmaz.

**Koşullara göre durum**

| Koşul | Durum |
|---|---|
| Açık kaynak lisans | Var (MIT) |
| Herkese açık depo, yayımlanmış sürüm, açıklama | Var |
| Dosyanın GitHub'da kaynaktan derlenmesi | `release.yml` hazır; bugünkü zip henüz geliştirici bilgisayarında derleniyor |
| İki adımlı doğrulama (GitHub) | Depo sahibi açmalı |
| Kapalı kaynaklı parça olmaması | Başvurudan önce görseller ve hazır dosyalar tek tek denetlenmeli |
| Tanınırlık | Depo yeni (19.12.2026); bu yüzden kabul garanti değil |

**Başvuru metni taslağı**

> AetherTranslator TR is a free, MIT-licensed Windows desktop application that creates Turkish localisation patches for Bethesda games and their mods. It is written in C#, Rust and C++. It works on the user's own game files, takes a backup before every change and can restore it. It contains no telemetry and no kernel driver. Releases are published on GitHub. We would like to sign the single-file executable produced by our GitHub Actions release workflow.

