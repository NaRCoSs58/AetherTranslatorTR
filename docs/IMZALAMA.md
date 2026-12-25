# Dijital imza

Program bugün **imzasızdır**; Windows ilk açılışta "bilinmeyen yayıncı" uyarısı gösterebilir. Yayın adımı hazır: sertifika tanımlanınca `tools/imza/imzala.ps1` dosyayı imzalar, tanımlı değilse atlar.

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
