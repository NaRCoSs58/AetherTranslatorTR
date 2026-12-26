# Fallout 76 Türkçe hazırlığı

Hazırlık 25.12.2026'da yapıldı; oyun dosyalarına dokunulmadı. Deneme 26.12.2026 öğleden sonra.

## Oyunun kuralı

- Bethesda desteği: Fallout 76 modları, eklentileri ve üçüncü taraf programları **desteklemez**; kullanılırsa oyun düzgün çalışmayabilir. Hile, istismar ve hack hizmet koşullarının ihlalidir. ([Bethesda Destek 44429](https://help.bethesda.net/app/answers/detail/a_id/44429/))
- Salt metin değiştiren yamaya özel, yazılı bir izin yoktur. Oyuncular arayüz ve metin modlarının genelde sorun çıkarmadığını yazıyor, ama bu bir güvence değildir. 2018 sonunda üçüncü taraf araç nedeniyle hesap kapatmalar oldu. ([Game Informer](https://gameinformer.com/2018/12/26/bethesda-allegedly-asking-banned-fallout-76-mod-users-to-write-personal-essays))
- Sonuç: risk düşük görünüyor, **sıfır değil**. Kurulumdan önce kullanıcıya sorulur.

## Ölçülen durum (oyun yapısı 27263464)

| Tablo | Oyundaki satır | Topluluk yamasında karşılığı farklı olan |
|---|---|---|
| strings | 166.663 | 138.175 |
| dlstrings | 21.200 | 21.036 |
| ilstrings | 70.485 | 69.996 |

- Yama, oyunun şu anki bütün satır kimliklerini içeriyor. Geri kalan satırlar resmî metinle aynı; ad mı, çevrilmemiş mi oldukları ayrıca denetlenecek.
- Oyunun `Data\strings` klasöründe zaten iki tablo var; 933 satırı resmî metinden farklı (kurulu modların kendi yazıları). Bunlar korunmalı.

## Yapılacaklar

1. Oyun kapalıyken `Data\strings` yedeklenir.
2. Türkçe satırlar yalnız resmî metinle aynı duran satırlara yazılır; modların değiştirdiği 933 satır olduğu gibi kalır.
3. **Dokunulmayacaklar:** resmî `SeventySix - Localization.ba2`, öteki `.ba2` dosyaları, `Fallout76Custom.ini`, `Fallout76Prefs.ini`, kurulu modlar.
4. Oyunun kendi yazı tipinde `ı İ ş Ş ğ Ğ` var mı bakılır; yoksa kutucuk çıkmaması için ayrıca çözülür, harfler bozularak geçilmez.
5. Topluluk yaması depoya ya da indirme dosyasına konmaz.
6. Oyun açılır: ana menü, Pip-Boy, bir görev ve bir konuşma denetlenir. Sorun çıkarsa yedek geri yüklenir.
7. Oyun her güncellendiğinde yeni satırlar İngilizce eklenir (`OnlineTextTable`), "LOOKUP FAILED" çıkmaz.

## Kurallar (25.12.2026 akşamı eklendi)

- **Hedef:** oyunu bozmadan yüzde yüze yakın Türkçe. "LOOKUP FAILED", oyunun aradığı metin satırı dil dosyasında yoksa çıkar; bu yüzden kurulumdan önce ve her oyun güncellemesinde bütün satır kimlikleri resmî dosyayla karşılaştırılır, eksik satırla dosya yazılmaz.
- **Modların yazıları:** kurulu modların değiştirdiği satırlar korunur. Yalnız metin dosyası yazılır; oyun belleğine, sunucu denetimine ve hile türü modlara dokunulmaz, onlara dayanan yol kullanılmaz.
- **Yaratık adları:** özel ad ve çevrilince anlamı bozulan ad özgün kalır (Deathclaw, Mothman, Wendigo gibi). Yalnız anlamı açık olan genel bölüm çevrilir ("Glowing", "Diseased" gibi sıfatlar). Kararsız kalınan ad çevrilmez.
- **Yöntem:** Fallout 4'te kullanılan çeviri, terim ve harf denetimi aynen uygulanır; kaynak olarak kullanıcının verdiği yamalar esas alınır.
- **Uzaktaki konuşmaların altyazısı:** Skyrim'de `fMaxSubtitleDistance` ile yapıldı. Fallout 76'da aynı ayarın işleyip işlemediği araştırılacak; ayar dosyasına yazmak gerekirse önce kullanıcıya sorulur.
- **Creation Club:** Fallout 76, Fallout 3, New Vegas, klasik Oblivion ve Oblivion Remastered'da yoktur; raporlarda gösterilmez.

## Kurulan sistem (26.12.2026)

- **Kod:** `Core/Performance/OnlineTurkish.cs` (metinler ve bekçi), `Core/Formats/Ba2Writer.cs` (arayüz paketi), `App/MainWindow.OnlineTurkish.cs` (kurma, kaldırma, arka plan). Elle yazılan satırlar: `dictionaries/fallout76_tr.txt`.
- **Yazılan yer:** yalnız `Data\strings`. Tablo her seferinde oyunun güncel resmî tablosundan kurulur; satır kimlikleri birebir aynıdır. Resmî arşivler, `.ini` dosyaları ve modlar değişmez.
- **933 farklı satır mod yazısı değilmiş:** `HalfOffLegendaries` modunun `seventysix_en.strings` dosyası eski oyun sürümünden kalma. İçinde artık olmayan 6.051 satır var ve eski perk adlarıyla eski değerleri gösteriyor. Böyle eski dosyada (200'den çok fazla ya da eksik satır) resmî metin geçerlidir; güncel dosyada modun satırı korunur.
- **Güncelleme:** resmî arşivlerin boyu ve tarihi izlenir. Steam bitirince (`StateFlags` 4) ve oyun kapalıyken tablolar yenilenir. İngilizcesi değişen satırın eski Türkçesi kullanılmaz; yeni satır önce İngilizce gelir, arka planda çevrilir, kalkan satır çıkar. Quick Configuration İngilizce dosyayı geri koyarsa Türkçesi yeniden yazılır.
- **Onarılan yama kusurları:** çevrilmiş biçim etiketleri (`align='doğru'`), çevrilmiş oyun alanları (`<Değişken=…>`, `0f`), çevrilmiş tuş adları (`[Atla]`), "Sığnak" yazımı, Güveadam → Mothman, Kavurucu Canavar → Scorchbeast. Yüzde değeri İngilizcesiyle tutmayan (eski perk değeri gösteren) satır reddedilir.
- **Yazı tipi:** ana yazı tipi Roboto Condensed (Fallout 4 ile aynı) bütün Türkçe harfleri taşıyor. Terminal, el yazısı, daktilo gibi yan yazı tipleri eksik. Oyun `Interface` klasörünü açık dosyadan okumadığı için (`sResourceDataDirsFinal=STRINGS\, TERRAIN\`) harfler ve menü yazıları `AetherTR_Arayuz.ba2` paketindedir; Quick Configuration'a mod olarak eklenir, sonra kendiliğinden yenilenir.
- **Oyunda henüz denenmedi.** `ba2` paketinin yüklenmesi, menü yazıları ve terminal harfleri ilk açılışta denetlenecek.
