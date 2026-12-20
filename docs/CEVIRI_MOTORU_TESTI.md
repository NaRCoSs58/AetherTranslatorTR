# Çeviri Motoru Testi (2026-12-20)

Test: `tests/EngineBenchmarkTests.cs` (`AETHER_ENGINE_BENCH=1`), 36 Bethesda satırı (diyalog, emir "Wait.", eşya, `[Activate]`, `%d`, `<mag>`, `<Alias=..>`, `<font>`, isimler), 12'lik partiler, pipeline'ın kendi Mask→motor→Restore yolu ve QC kapıları.

| Mod | Süre (ms) | Satır/sn | Hata/boş | Etiket paritesi | IsCacheSafe | Yankı | Türkçe harf |
|---|---|---|---|---|---|---|---|
| GoogleOnly (Clients5) | 3036 | 11.9 | 0/36 | 36/36 | 36/36 | 3/36 | 23/36 |
| BingOnly (web LLM havuzu) | 15719 | 2.3 | 0/36 | 36/36 | 36/36 | 6/36 | 21/36 |
| LingvaAndMyMemory | 330* | 109* | 0/36 | 36/36 | 36/36 | 3/36 | 23/36 |
| AutoMultiEngine (eski 50/50 dönüşüm) | 3812 | 9.4 | 0/36 | 36/36 | 36/36 | 5/36 | 22/36 |

\* Aynı süreçte önceki Google bağlantısı ısınmıştı; bu mod gerçekte Google Clients5'e gidiyor (aşağıya bakın). Yankılar çoğunlukla özel ad (Whiterun, Lydia, Pip-Boy) — doğru davranış.

Üslup: Bing emir kipini doğru veriyor ("Wait."→"Bekle.", "Steal"→"Çal"); Google mastar veriyor ("Beklemek.", "Hırsızlık yapmak") — bunları `ShortLineRepair` düzeltir. İkisi de etiket ve `%d`'yi bozmadı. `<font>` içine boşluk ekleniyor (kozmetik).

## Motor envanteri (Core/Translation/OnlineTranslationEngine.cs)
| Motor | Uç nokta | Kimlik | Parti | Eşzamanlılık / devre kesici |
|---|---|---|---|---|
| Google Clients5 | clients5.google.com/translate_a/t (çoklu `q` POST) | yok | ≤64 satır/5000 kr | gate 6; 429→pacing 250→3000 ms, cooldown 2→20 s |
| Google AT / GTX | translate.google(apis).com/translate_a/single | yok | satır-satır newline, GTX ayrıca `===999===` | gate 6; cooldown 5→120 s, ayrı ayrı |
| Bing web | bing.com/ttranslatev3 (sayfadan token) | yok | `<i>n</i>` HTML ≤970 kr | 12 oturum, gate 6, oturum başına 3→120 s |
| MyMemory | api.mymemory.translated.net | yok | ≤6 satır/420 kr | gate 1, günlük 5000 kr kotası, 5→120 s |
| DeepL / Google Cloud / Azure | resmi API | kullanıcı anahtarı | dizi | gate 2, anahtar yoksa atlanır |
| AiTranslationBridge | dosya ile dışa/içe aktarma | — | — | içe aktarmada parite+mojibake+IsEngineSafe+CacheSafe |
HTTP zaman aşımı 18–20 s. Etiketler motora gitmeden `TagProtector.Mask` ile korunur, dönüşte `OutputIntact` (parite + isim) kontrol edilir.

## Yapılan değişiklikler
- Yönlendirme: Otomatik modda Clients5 sağlıklı ve yavaşlatılmamışsa önce o (≈5x hızlı). Clients5 hata verince (devre açık) Bing'e geçer; yalnızca Google kısıtlanmışken yük Bing ile paylaşılır (`ShouldPreferBingFirst`).
- QC açıkları kapatıldı (TranslationPipeline):
  1. `FinalEnglishSweepAsync` — önbellekten ve SegmentedTranslator'dan gelen satır dosyaya `IsCacheSafe` (karışık dil / soru dönüşümü) kontrolü olmadan yazılıyordu → eklendi.
  2. `TurkishizeEpithetNamesAsync` — motor çıktısı yalnız mojibake ile kontrol edilip dosyaya gidiyordu → `IsCacheSafe` + `LooksUntranslatedEnglish` eklendi.
- Tüm `UpsertBatch` çağrıları zaten `CacheSafe` filtresinden geçiyor; ana parti yolu `OutputIntact` + kalite kararı uyguluyor.
- Kalan not: `AcceptLongBooks` (>300 kr) karışık dil kontrolü yapmıyor; uzun kitaplarda yanlış red riskine karşı bilerek bırakıldı.

## Kaldırma / isim
- "Lingva" motoru kodda yok; `LingvaAndMyMemory` modu Google + MyMemory demek. UI etiketi yanıltıcı (App tarafında düzeltilmeli). MyMemory yalnız son çare ve günlük 5000 kr ile sınırlı; kaldırılmadı (sağlamsa zararsız).

## Diğer ücretsiz motorlar (entegre edilmedi)
- Lingva/SimplyTranslate genel örnekleri: Google vekili, örnekler sık kapanıyor — güvenilmez.
- LibreTranslate genel sunucusu: artık API anahtarı istiyor; Türkçe kalitesi Google/Bing altında.
- Yandex web uç noktası: resmi değil, captcha'lı — kullanılmamalı.
- Argos Translate (yerel/çevrimdışı, OPUS en→tr): hesap gerektirmez ama kalite düşük ve Python bağımlılığı var; yalnız çevrimdışı yedek olarak düşünülebilir.
