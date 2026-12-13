# AetherTranslator TR — Proje bağlamı

## Hedef

Bethesda oyunlarının metinlerini Türkçeye güvenli, akıcı ve bağlama uygun biçimde çeviren; oyun dosyalarını bozmadan mod çıktısı üreten uygulamayı geliştirmek. Öncelik çeviri motoru, içerik analizi, performans ve kararlılıktır. Görsel değişiklikler sonraki aşamadır.

## Çalışma ilkeleri

- Küçük, bağımsız ve doğrulanabilir aşamalar uygula; ilgili dosyaları incele ve mevcut mimariyi koru.
- Her aşamada ilgili testleri çalıştır; finalde gerekli bütün testleri çalıştır. Başarı iddialarını ölçüm ve çıktıyla doğrula.
- Kaynak kodunu doğrudan düzenle; sohbet ekranına tamamını dökme. Gereksiz araç, bağımlılık, ajan ve tekrar okumadan kaçın.
- Oyun dosyalarının bütünlüğünü, çeviri kalitesini ve güvenli geri alma imkânını token tasarrufuna feda etme.
- Her aşama sonunda PROGRESS.md, HANDOFF.md ve kısa aşama raporunu güncelle; güvenli kontrol noktaları oluştur.

## Kullanıcının ürün istekleri

- Skyrim, Fallout 3/New Vegas/4/76 ve ileride eski/yeni Oblivion desteği.
- Oyun ve kayıt türüne göre bağlamsal çeviri; Skyrim ve ileride Oblivion kitaplarında tür, anlatı ve kategoriye göre üslup.
- Ayarlarda isteğe bağlı DeepL API anahtarı, çeviri ve tema ayarları. Oyun seçilince uygulama simgesinin seçilen oyuna uyarlanması.
- Sürüm etiketi sade kalmalı; değişiklikler sürüm notlarına yazılmalı. Fallout 4 görselinde Vault Boy tercihi var. Menü ve yazı tipleri daha sonra ele alınacak.

## 26.11.2026 gözlemleri

- Bu klasörde `AetherTranslatorTR.exe` (FileVersion 2.4.0.0, 10.400.409 bayt), `SURUM_NOTLARI.md`, iki JSON sözlük ve `ModOutput/Skyrim_Test_Mod_TR` örneği bulunuyor.
- Sözlükler JSON olarak okunabiliyor: Skyrim 492, Fallout 226 giriş. Sayılar içerik kalitesini kanıtlamaz.
- Dağıtım klasöründe kaynak kodu ve Git deposu yok. Gerçek kaynak kökü Antigravity çalışma alanında bulundu: `C:\Users\umutb\.gemini\antigravity\scratch\BethesdaTrTranslator`. Çözüm `BethesdaTrTranslator.sln`; uygulama, çekirdek ve test `.csproj` dosyaları `src` ve `tests` altında. `BethesdaTR_Studio` ayrı bir Python projesidir.
- Ekli konuşma dökümü v2.4 için Google/DeepL/Bing/MyMemory motorları, analiz ve 20/20 test iddia ediyor. Kod ve test çıktıları mevcut pakette olmadığından bu iddialar doğrulanmış kabul edilmez.

## Sıradaki teknik sıra

1. Bulunan kaynakta çeviri motoru ve testleri incele; mevcut davranış için yeniden üretilebilir temel ölçüm al. Kaynak klasörünü ve yayımlanmış `.exe` dosyasını koru.
2. Çeviri hattında yer tutucu, etiket, sayısal veri ve kayıt bağlamı korunmasını örneklerle doğrula; saptanan kusurları küçük düzeltmelerle gider.
3. Motorların hız sınırı, hata, kota, zaman aşımı, önbellek ve iptal davranışını doğrula; gerekiyorsa iyileştir.
4. Çıktı dosyalarının biçim ve geri yükleme bütünlüğünü doğrula. Ardından kitap üslubu ve görsel isteklerine geç.
