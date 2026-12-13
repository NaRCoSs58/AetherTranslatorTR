# Gamebryo `.fnt` / `.tex` bitmap font biçimi (Fallout 3 / New Vegas / Oblivion)

Araştırma tarihi: 13.12.2026. Durum etiketleri: **[KAYNAKTA]** bir üçüncü taraf kaynakta okundu · **[DOĞRULANMADI]** elde gerçek dosya yok, çıkarım · **[AÇIK]** bilinmiyor.

Kaynak: DC Font Generator'ın açık kaynak kodu ve `BinaryTemplates` şablonları (github.com/L0FKA/DC_Font_Generator; özgün proje sourceforge `dcfontgenerator`). Belge bu kaynağı **okuyarak** yazıldı; kod kopyalanmadı, uygulama bu şartnameden yazılacak. Kaynağın kendisi Fallout 3 / New Vegas için yazılmış; Oblivion için "uyumlu" diyor ama şablonu yok.

## 1. `.fnt` dosyası [KAYNAKTA] — Fallout 3 / New Vegas

Küçük endian, toplam **14.632 bayt** (= 296 + 256 × 56). DC Font Generator tam bu boyutu doğrulama ölçütü olarak kullanıyor.

| Ofset | Boyut | Alan | Not |
|---|---|---|---|
| 0 | 4 | `float lineHeight` | satır yüksekliği (piksel) |
| 4 | 4 | `int32 const0` | yazarken 1 |
| 8 | 4 | `int32 const1` | yazarken 1 |
| 12 | 284 (0x11C) | `char texName[284]` | `.tex` dosyasının adı, uzantısız, sıfır sonlu; DC aracı bunu `.fnt` ile aynı klasörde `<ad>.Tex` olarak arıyor |
| 296 | 256 × 56 | `Glyph[256]` | **dizin = ham bayt değeri** (kod sayfası ne olursa) |

Her `Glyph` (14 × `float`, 56 bayt):

| # | Alan | Anlam |
|---|---|---|
| 0 | `const0` | yazarken 0 |
| 1–2 | `x1, y1` | doku üzerinde sol üst köşe |
| 3–4 | `x2, y2` | sağ üst |
| 5–6 | `x3, y3` | sol alt |
| 7–8 | `x4, y4` | sağ alt |
| 9 | `charViewWidth` | glifin ekrandaki genişliği |
| 10 | `charViewHeight` | glifin ekrandaki yüksekliği |
| 11 | `leftSpace` | sol boşluk |
| 12 | `rightSpace` | sağ boşluk |
| 13 | `bottomAlign` | alt hizalama (satır tabanına göre kayma) |

- Koordinatlar **0..1 arası normalize**: `x = pikselX / texGenişlik`, `y = pikselY / texYükseklik`, **y aşağı doğru artar** (satır 0 = görüntünün üstü). DC aracı glifi `(x1,y1)`–`(x4,y4)` dikdörtgeninden kesiyor.
- Kullanılmayan karakter: yedi alan (view genişlik/yükseklik, boşluklar, hizalama) toplamı 0.

## 2. `.tex` dosyası [KAYNAKTA]

Küçük endian: `int32 genişlik`, `int32 yükseklik`, ardından `genişlik × yükseklik × 4` bayt, satır satır **yukarıdan aşağı**, piksel başına **R, G, B, A** sırasıyla (sıkıştırmasız). Başka başlık yok.

Not: DC aracının okuyucusu `FromArgb(R + G·256 + B·65536 + A·16777216)` ile R/B'yi değiş tokuş ediyor, yazıcısı etmiyor; yani araç içinde tutarsız. Yazı tipleri beyaz/gri + alfa olduğundan görünür fark yok. Biz dosya sırasını R,G,B,A olarak koruyacağız.

## 3. Kod sayfası ve Türkçe harfler

Glif dizini ham bayt olduğundan Türkçe metin CP1254 yazılınca (`GameProfile.GetStringsEncoding` zaten bunu yapıyor) şu baytlar kullanılır:

| Harf | CP1254 bayt | CP1252'de aynı baytta (vanilla fontta çizili) |
|---|---|---|
| Ğ | 0xD0 | Ð |
| İ | 0xDD | Ý |
| Ş | 0xDE | Þ |
| ğ | 0xF0 | ð |
| ı | 0xFD | ý |
| ş | 0xFE | þ |

`Ç ç Ö ö Ü ü` iki kod sayfasında aynı bayttır (C7/E7, D6/F6, DC/FC) ve vanilla fontta zaten vardır. Yani **yalnız 6 glif değiştirilecek**; İzlandaca harfler Türkçede gerekmez. Bu, bilinen topluluk yamasının yaptığı işle uyumlu (FNV Türkçe yamasında "karakter düzeltme" paketi). Oyunun metni gerçekten ham bayt olarak glif dizinine verdiği **[DOĞRULANMADI]**; gerçek oyunda ilk görsel testle doğrulanacak.

## 4. Oyuna yönlendirme

- FO3/NV `Fallout.ini` `[Fonts]` bölümü: `SFontFile_1` … `SFontFile_9` (varsayılan 1: `Textures\Fonts\Glow_Monofonto_Large.fnt`). Yamalı fontlar aynı adla gevşek dosya olarak ya da `.ini` ile yeni adlara yönlendirilerek yüklenir. `.ini`'ye dokunmak yerine aynı adla gevşek `Textures\Fonts\*.fnt/.tex` yazmak tercih edilecek.
- JIP LN NVSE ek yazı tipi yuvaları (`xfonts` listesi) NV'ye özgü ve yalnız ek yuvalar içindir; bizim işimizde gerekmez.
- Dosyaların BSA içindeki yeri (Fallout 3/NV: hangi arşiv?) **[AÇIK]**. `GameCatalog` içindeki `FontArchiveName = "Fallout - Misc.bsa"` ve Oblivion için `"Oblivion - Misc.bsa"` doğrulanmadı (UESP Oblivion fontlarının `Oblivion - Misc.bsa` içinde olduğunu söylüyor).

## 5. Oblivion [DOĞRULANMADI]

- Yazı tipleri `Data\Fonts\*.fnt` + `*.tex`, `Oblivion - Misc.bsa` içinde (UESP).
- Oblivion Font Editor (DavidJCobb) 256 karakterli tek baytlık biçim olduğunu söylüyor; başlıktaki bir alan "TEX sayısı" olarak adlandırılmış (muhtemelen yukarıdaki `const0/const1`'den biri). Sol boşluk alanının sağdakine tercih edildiği belirtilmiş.
- DC Font Generator "Oblivion, FO3, FNV fontları üretir" diyor. Düzen büyük olasılıkla aynı; bir Oblivion `.fnt` ile boyut (14.632) ve başlık kontrol edilmeden varsayılmayacak.

## 6. Uygulama durumu (13.12.2026)

**Yazıldı, yalnız sentetik fontlarla test edildi:** `Core/Fonts/BitmapFontCodec.cs` (`BitmapFont`, `BitmapGlyph`, `BitmapTexture`, `BitmapImage`) ve `Core/Fonts/BitmapFontTurkishPatcher.cs` (6 glif; hata durumunda girdi baytlarını değiştirmeden döndürür). Testler: `BitmapFontTests`. **Henüz kurulum hattına bağlı değil** (FO3/NV/Oblivion arşivlerinden font okuma, mod çıktısına yazma, uyumluluk testi yok) ve **gerçek bir `.fnt/.tex` ile denenmedi**.

Gerçek veride en çok risk taşıyan varsayımlar: (1) `Ç/C`, `Â/A`, `i` glif ilişkileri (sedilya = Ç'nin C'den uzun satırları, aksan = Â'nın üst satırları, `i` = nokta + boşluk + gövde); (2) `bottomAlign`/`charViewHeight` alanlarının satır başına doğrusal değişmesi; (3) glif hücreleri arasında 1 piksellik boşluk; (4) dokuda yeni glifler için serbest alan. Biri tutmazsa yama başarısız olur ve girdi dokunulmadan döner; kullanıcıya hata gösterilir.

Planın özeti (uygulananlar işaretli):

1. `BitmapFontCodec` (okuma/yazma, `.fnt` 14.632 bayt ve `.tex` RGBA doğrulaması, gidiş-dönüş bayt eşitliği testi).
2. `BitmapFontTurkishPatcher`: yukarıdaki 6 slot için glif üretimi. Mevcut glifleri kompozisyonla kullan: `Ş/ş` = `S/s` + `Ç/ç`'nin sedilyası; `İ` = `I` + nokta; `ı` = `i`'nin noktasız gövdesi; `Ğ/ğ` = `G/g` + üst yay (`ˆ` glifinin ters çevrilmiş hâli ya da yeniden çizim). Yerleştirme: önce vanilla `Ð Ý Þ ð ý þ` hücrelerinin yeri; sığmazsa dokunun boş bölgesi (dokuyu büyütmeden).
3. Doğrulama: yama sonrası 6 slotun UV'si, boyutu ve piksel doluluğu; `ç Ç ö Ö ü Ü` değişmemiş; geri kalan 250 glif bayt bayt aynı.
4. Kurulum: `Textures\Fonts\*.fnt/.tex` (FO3/NV) ve `Fonts\*.fnt/.tex` (Oblivion) olarak mod çıktısına gevşek dosya; orijinal arşiv dosyası değiştirilmez.

## 7. Gerçek veri gereksinimi

Elde gerçek bir FO3/NV/Oblivion `.fnt`/`.tex` **yok** (üçü de kurulu değil; FO76 farklı biçim, SWF kullanıyor). Gerçek dosyalar gelince ilk iş: boyut = 14.632, `texName`, `lineHeight`, 6 slotun mevcut glifleri ve doku boyutu/boş alan ölçümü. Bunlar olmadan üretici yalnızca sentetik dosyalarla test edilebilir.
