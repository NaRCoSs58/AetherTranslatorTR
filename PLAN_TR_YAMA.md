# AetherTranslatorTR — Fizibilite ve Aşamalı Plan (13.12.2026)

Bu belge, proje kaynak kodu okunarak, testler çalıştırılarak ve bu bilgisayardaki kurulumlar kontrol edilerek yazıldı.

## 0. Ölçülen mevcut durum

| Kontrol | Sonuç |
|---|---|
| `dotnet test` (Windows, .NET SDK 6.0.428) | **146 geçti, 0 başarısız, 1 atlandı** (atlanan test gerçek Skyrim kurulumu istiyor) |
| `dotnet build` WPF uygulaması | **0 hata, 0 uyarı** |
| Kök `src` ile `AetherTranslatorTR_KaynakKod_Antigravity\src` | 49 dosya aynı, 3 dosya farklı (`App.xaml`, `MainWindow.xaml.cs`, `RecordSubrecordRules.cs`). Kök sürüm daha yeni (`RecordRulesCoverageTests.cs` yalnız kökte var). **Ana kaynak kök klasör.** |
| Skyrim SE kurulumu | Steam klasörü var ama **oyun kurulu değil** (Data içinde yalnız 1 CC `.bsa`, toplam 0,01 GB) |
| Fallout 76 kurulumu | Kurulu (96,5 GB) |
| Ghidra 12.2 + GhidraMCP | Kurulu; MCP bağlı, açık Ghidra oturumu yok |
| Python RE paketleri | `pefile`, `capstone`, `lief`, `pymem`, `lz4` var · `fontTools`, `Pillow` **yok** |
| xEdit (SSEEdit/FO4Edit/FNVEdit/TES4Edit), BSArch, JPEXS FFDec, Champollion, 7-Zip | **Yok** |
| xTranslator | `Desktop\_xTranslator` içinde var (yardımcı Python betikleriyle) |

## 1. Projede olanlar (kodda doğrulandı)

- `StringsFileCodec` — `.STRINGS/.DLSTRINGS/.ILSTRINGS` okuma/yazma
- `PluginRecordCodec` — ESM/ESP/ESL okuma, gömülü metin yazma; GRUP/kayıt boyutu, zlib sıkıştırma, `XXXX` uzun alt kayıt korunuyor
- `ArchiveReaders` — BSA v103/v104 (zlib), v105 (LZ4), BA2 `GNRL` okuma
- `InterfaceTextCodec` — `Translate_*.txt` (UTF-16 LE)
- `SwfTurkishFontPatcher` — Skyrim/FO4 `fonts_en.swf` içine `ğ Ğ ı İ ş Ş` ekleme
- `RecordSubrecordRules` — kayıt/alt kayıt beyaz listesi (WOOP:FULL, CREA:NAM1 tuzakları doğru)
- Çeviri hattı: Google/Bing/MyMemory/DeepL motorları, `TagProtector`, `TranslationQualityGuard`, `TranslationAuditor`, SQLite önbellek, sözlükler
- Kurulum: yedekleme, geri alma, MO2/Vortex klasör yapısı, sağlık taraması

## 2. Eksikler (önem sırasıyla)

### KRİTİK
1. **FO3 / New Vegas / Oblivion Classic Türkçe karakter fontu yok.** Bu oyunlar `fonts_en.swf` değil bitmap font (`.fnt` + `.tex`) kullanıyor. Kodda `.fnt` işleyen hiçbir şey yok. Metin CP1254 ile yazılıyor, ama orijinal fontlarda bu bayt yuvalarında `þ ð ý Ý Þ Ð` glifleri var. Sonuç: oyunda `ş ğ ı İ Ş Ğ` yerine yanlış harfler görünür. → `.fnt/.tex` üreticisi + `Fallout.ini [Fonts] sFontFile_N` yönlendirmesi gerekli.
2. **Karakter adı koruması kural tabanlı değil.** İstek: karakter adları çevrilmesin. `NPC_:FULL` hem özel adları (`Balgruuf`) hem genel unvanları (`Bandit`, `Whiterun Guard`) içeriyor. Şu an yalnız denetleyicide sezgisel özel ad toleransı var. → `NPC_` `ACBS` "Unique" bayrağı + sözlük + büyük harf sezgisiyle "ad mı, unvan mı" ayrımı yapılmalı. Unique NPC adı korunur, genel unvan çevrilir.
3. **Kapsam raporu yok** (`EKSIKLER.md` #4). "%100" iddiası ancak kaynak türüne göre sayımla kanıtlanır: çıkarılan / çevrilen / korunan ad / filtrelenen / motor hatası.

### YÜKSEK ("%100 metin" için gerekli)
4. **Papyrus `.pex` metinleri** (Skyrim, FO4): `Debug.Notification`, `MessageBox` metinleri. Biçim belgeli (UESP Compiled Script File Format). Okuyucu/yazıcı yazılacak.
5. **SWF içindeki sabit metinler** (FO4 Pip-Boy holotape oyunları, bazı menü etiketleri). `fonts_en.swf` dışındaki SWF'lerde `DefineEditText`/`DefineText`.
6. **MCM / mod arayüz metinleri** (`Interface\Translations\*_ENGLISH.txt`, MCM Helper `.json`).
7. **Oyuna özel kayıt eksikleri** — xEdit kayıt tanımlarıyla tek tek karşılaştırılmalı. Şüpheli olanlar:
   - New Vegas: `CHAL`, `RCPE`, `RCCT`, `CCRD`, `CDCK`, `CSNO`, `CHIP`, `CMNY`, `IMOD`, `REPU`
   - Fallout 4: `KYWD`, `FLST`, `CLFM`, `INNR` ayrıntıları
   - Oblivion: kayıt kuralları `IsFullTranslationSupported = false` olarak kapalı
8. **Oblivion Classic betik mesajları** (`SCPT` içindeki `Message "..."`). Derlenmiş `SCDA` baytkodunda uzunluk önekli dizgeler var; değiştirmek tersine mühendislik ister. En riskli kalem.
9. **Gamebryo menü XML'leri** (FO3/NV `Menus\*.xml`, Oblivion `menus\*.xml` + `strings.xml`).

### ORTA
10. **Oblivion Remastered**: `.locres` okuyucu/yazıcı + `_P.pak` paketleme yok (profil salt okunur). Rusça/Tayca topluluk yamaları bu yolla %100 metin yapmış.
11. Arşiv **yazma** yok (yalnız gevşek dosya çıktısı). Skyrim/FO4 için sorun değil; dağıtımı kolaylaştırmak için BSA/BA2 paketleme isteğe bağlı.
12. Gayriresmî çeviri uç noktaları (Google clients5, Bing) kopabilir. Uzun vadede DeepL/LLM + sözlük + önbellek ana yol olmalı.

## 3. "%100 Türkçe" ne demek? Dürüst sınırlar

| Katman | Çevrilebilir mi | Not |
|---|---|---|
| Eşya, NPC unvanı, konum, görev, diyalog altyazısı, kitap, menü | **Evet** | Projenin ana işi |
| Betik mesajları (`.pex`, Oblivion `SCPT`) | **Evet**, ek geliştirme gerekir | Aşama 3 |
| SWF içi sabit yazılar | **Evet**, ek geliştirme gerekir | Aşama 3 |
| Doku üzerindeki yazılar (tabela, poster, yükleme görseli) | Kısmen | Görsel düzenleme işi, kapsam dışı önerilir |
| EXE içine gömülü motor metinleri | Nadiren gerekir | Çoğu `GMST` kaydında; kalanlar Ghidra ile tespit |
| **Seslendirme** | **Hayır** | Ses İngilizce kalır, altyazı Türkçe olur |
| Karakter adları | Bilerek çevrilmez | İsteğe uygun |

## 4. Oyun bazında fizibilite kararı

| Oyun | Karar | Gerekçe |
|---|---|---|
| Skyrim SE/AE/VR | **OLUR** — en hazır | Altyapı tam; eksik: `.pex`, MCM, kapsam raporu, oyun içi font testi |
| Skyrim LE | **OLUR** | Aynı yapı, CP1252/1254 font eşlemesi doğrulanmalı |
| Fallout 4 / VR | **OLUR** | Skyrim ile aynı yapı; FO4 kayıt eksikleri + SWF sabit metinleri |
| Fallout 3 / New Vegas | **OLUR**, font işi şart | Bitmap font üreticisi olmadan Türkçe karakter bozuk görünür |
| Oblivion Classic | **OLUR**, en çok emek | Kayıt kuralları + bitmap font + derlenmiş betik mesajları |
| Oblivion Remastered | **OLUR** (resmî destek yok) | `.locres` + `~mods\*_P.pak`; Rusça/Tayca örnekleri var |
| Fallout 76 | **TEKNİK OLARAK OLUR, ÖNERİLMEZ** | Bethesda ToS dosya değiştirmeyi yasaklıyor, "modified game files" kontrolü ve kalıcı ban vakaları var. Hesap riski kullanıcıda |

## 5. Tersine mühendislik araç seti (kurulacaklar)

| Araç | Ne için | Kaynak |
|---|---|---|
| xEdit (SSEEdit, FO4Edit, FNVEdit, FO3Edit, TES4Edit) | Kayıt tanımı referansı, çıktı eklentisini doğrulama | github.com/TES5Edit/TES5Edit |
| BSArch (veya BAE) | BSA/BA2 açma/paketleme, çapraz doğrulama | Nexus |
| JPEXS FFDec | `fonts_en.swf` ve diğer SWF'lerde glif/metin doğrulama | github.com/jindrapetrik/jpexs-decompiler |
| Champollion | `.pex` → Papyrus kaynak (okuyucu doğrulaması) | github.com/Orvid/Champollion |
| Cobb's Oblivion Font Editor | FO3/NV/Oblivion `.fnt/.tex` inceleme | Nexus |
| `fontTools` + `Pillow` (pip) | Bitmap font atlası üretimi | PyPI |
| retoc / repak / UnrealLocres | Oblivion Remastered `.pak/.utoc/.locres` | GitHub |
| 7-Zip | Arşiv açma | 7-zip.org |
| Ghidra 12.2 + GhidraMCP | EXE'deki sabit metinler, Oblivion betik baytkodu | **Kurulu** |

Kurallar: her indirme kendi boş klasörüne (`C:\Tools\RE\<araç>`), yalnız resmî kaynaktan, SHA256 kaydıyla.

## 6. Aşamalı plan

**Aşama 0 — Temel ve ölçüm (1 oturum)**
- [YAPILDI] Kök klasör tek kaynak; Antigravity kopyası `.gitignore` ile depo dışı. `git init` + ilk commit.
- [YAPILDI] RE araç seti `C:\Tools\RE` altında kuruldu ve çalıştırılarak doğrulandı: xEdit 4.1.5f (+BSArch 0.9c, xDump), JPEXS 26.6.0, Champollion 1.3.2, 7-Zip 26.04, fontTools 4.69.1, Pillow 13.0.0. Ayrıntı: `C:\Tools\RE\README.md`, özetler: `SHA256SUMS.txt`.
- [AÇIK] Skyrim SE'yi Steam'den kur (ölçüm için şart).
- [AÇIK] Cobb's Oblivion Font Editor (Nexus, elle).

**Aşama 1 — Kapsam raporu + ad koruması (Skyrim SE)**
- [YAPILDI] Kaynak türüne ve kayıt türüne göre sayım raporu (JSON, günlükte özet). Arayüzde tablo: [AÇIK].
- [YAPILDI] `NPC_` Unique bayrağına dayalı ad koruma kuralı + testleri (FO3/NV/Oblivion için tek kullanım kuralı).
- [YAPILDI] Korunan adların diyalog/kitap içinde de korunması ve sözlükteki karakter adı girdilerinin düzeltilmesi (EKSIKLER 4c).
- [YAPILDI — ağsız kısım] Gerçek Skyrim SE üzerinde ilk ölçüm (99.941 metin, 80 eklenti); 4 hata bulunup düzeltildi. Sonuçlar: `EKSIKLER.md` "Gerçek Skyrim SE ölçümü".
- [AÇIK] Ağ üzerinden gerçek çeviri koşusu (motor kalitesi, süre, kota), oyun içi görsel doğrulama.

**Aşama 2 — Skyrim SE %100 metin**
- [YAPILDI] `.pex` okuyucu/yazıcı + oyuncuya görünen metin analizi (Champollion ile çapraz doğrulandı, 7.312 gerçek dosyada bayt bayt gidiş-dönüş).
- [YAPILDI] `.pex` desteği tarama/çeviri/kurulum/doğrulama/kapsam raporu hattına bağlandı.
- [YAPILDI] MCM / mod `Interface\Translations\*_ENGLISH.txt` desteği.
- [AÇIK] Birleştirilmiş betik cümleleri, FO4 MCM `config.json`, oyun içi Türkçe karakter testi.
- MCM / `Interface\Translations` desteği.
- Oyun içi görsel doğrulama: font, menü, kitap, diyalog. Ekran görüntüsüyle.

**Aşama 3 — Fallout 4**
- FO4 kayıt eksikleri (FO4Edit tanımlarıyla karşılaştırma).
- SWF sabit metin çıkarıcı.

**Aşama 4 — Fallout 3 / New Vegas**
- [YAPILDI — araştırma] `.fnt/.tex` biçim şartnamesi: `docs/FNT_TEX_FORMAT.md` (FO3/NV biçimi bir açık kaynak araçtan okundu; Oblivion doğrulanmadı; gerçek dosya yok).
- [YAPILDI — sentetik] `BitmapFontCodec` + `BitmapFontTurkishPatcher` (6 slot: 0xD0 0xDD 0xDE 0xF0 0xFD 0xFE; mevcut glifleri birleştirir; sığmazsa/eksikse girdiyi değiştirmeden başarısız olur). Gerçek `.fnt` ile denenmedi.
- [AÇIK] FO3/NV/Oblivion arşivlerinden font okuma, mod çıktısına `Textures\Fonts` / `Fonts` altına yazma, uyumluluk testi, kurulum hattına bağlama; `Menus\*.xml`; NV/FO3 kayıt eksikleri.
- `Fallout.ini [Fonts]` yönlendirmesi, NV kayıt eksikleri, `Menus\*.xml`.

**Aşama 5 — Oblivion Classic**
- Oblivion kayıt kuralları (20 bayt `TES4` başlığı), bitmap font, `menus\*.xml`.
- `SCPT/SCDA` mesaj dizgeleri: Ghidra + örnek betiklerle baytkod çözümü.

**Aşama 6 — Oblivion Remastered**
- `.locres` okuyucu/yazıcı, `_P.pak` paketleme, `~mods` kurulumu. UE fontunda Türkçe glif testi.

**Aşama 7 — Fallout 76 (karar kullanıcıda)**
- Varsayılan: kapalı kalır (mevcut test bunu koruyor).

## 7. Kaynaklar

- UESP — String Table File Format: https://en.uesp.net/wiki/Skyrim_Mod:String_Table_File_Format
- UESP — Compiled Script (.pex) File Format: https://en.uesp.net/wiki/Skyrim_Mod:Compiled_Script_File_Format
- UESP — File Format Conventions (lstring): https://en.uesp.net/wiki/Skyrim_Mod:File_Format_Conventions
- xTranslator kaynak kodu: https://github.com/MGuffin/xTranslator · Nexus: https://www.nexusmods.com/skyrimspecialedition/mods/134
- FNV Türkçe yama (font düzeltmeli): https://www.moddb.com/mods/fallout-new-vegas-trke-yama/downloads/fallout-new-vegas-tr-yama
- FNV `.fnt/.tex` glif ekleme yöntemi: https://www.moddb.com/mods/vanilla-ui-plus/forum/thread/pt-br-fonts
- Vanilla UI Plus Türkçe font yaması: https://www.nexusmods.com/newvegas/mods/100050
- UE çeviri modu (.locres + pak): https://github.com/Dmgvol/UE_Modding/blob/main/IntermediateModding/TranslationMod.md
- Oblivion Remastered mod wiki (IoStore, `_P`, `~mods`): https://obrmodding.wiki/
- OBR özel dil dosyaları (MagicLoader): https://www.nexusmods.com/oblivionremastered/articles/297
- Fallout 76 dosya değiştirme / ban vakaları: https://hothardware.com/news/bethesda-bans-modders · https://steamcommunity.com/app/1151340/discussions/0/4206994256762493372/
