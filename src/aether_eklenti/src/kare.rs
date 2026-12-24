//! Kare zamanlarından akıcılık hesabı. Olayları C++ (`cpp/olcum.cpp`) toplar, burada yalnız güvenli hesap vardır.

use std::collections::{HashMap, VecDeque};

/// Bundan uzun boşluk takılma değil; yükleme ekranı ya da duraklatmadır.
const ARA: f64 = 1.0;
/// Kare süresi kutuları: 0,1 ms adım, son kutu 1 saniye.
const KUTU: usize = 10_001;

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct Durum {
    pub fps: f64,
    pub dusuk: f64,
    pub sure_ms: f64,
    pub oturum_fps: f64,
    pub oturum_dusuk: f64,
    pub takilma: u64,
    pub saniye: f64,
}

pub struct Sayac {
    son: VecDeque<f64>,
    kutular: Vec<u32>,
    kare: u64,
    toplam: f64,
    takilma: u64,
    ortalama: f64,
}

impl Default for Sayac {
    fn default() -> Self {
        Self { son: VecDeque::new(), kutular: vec![0; KUTU], kare: 0, toplam: 0.0, takilma: 0, ortalama: 0.0 }
    }
}

impl Sayac {
    /// requires: `an` saniyedir. ensures: geri giden zaman yok sayılır; `kare` yalnız 0 < fark < ARA iken artar.
    pub fn ekle(&mut self, an: f64) {
        if let Some(&once) = self.son.back() {
            let fark = an - once;
            if fark.is_nan() || fark <= 0.0 {
                return;
            }
            if fark < ARA {
                let kutu = ((fark * 10_000.0).round() as usize).min(KUTU - 1);
                self.kutular[kutu] += 1;
                self.kare += 1;
                self.toplam += fark;
                // Takılma: göze görünür uzunlukta (25 ms) ve yakın ortalamanın 2,5 katını aşan kare.
                if self.kare > 30 && fark > 0.025 && fark > self.ortalama * 2.5 {
                    self.takilma += 1;
                }
                self.ortalama = if self.ortalama == 0.0 { fark } else { self.ortalama * 0.95 + fark * 0.05 };
            }
        }
        self.son.push_back(an);
        while self.son.len() > 1 && an - self.son[0] > 10.0 {
            self.son.pop_front();
        }
    }

    pub fn son_kare(&self) -> f64 {
        self.son.back().copied().unwrap_or(0.0)
    }

    /// En yavaş %1'in ortalama hızı (bütün oturum).
    fn oturum_dusuk(&self) -> f64 {
        let hedef = (self.kare / 100).max(1);
        let (mut kalan, mut sure) = (hedef, 0.0);
        for (i, &n) in self.kutular.iter().enumerate().rev() {
            let al = u64::from(n).min(kalan);
            sure += al as f64 * i as f64 / 10_000.0;
            kalan -= al;
            if kalan == 0 {
                break;
            }
        }
        if sure > 0.0 { hedef as f64 / sure } else { 0.0 }
    }

    /// ensures: son 2 saniyede kare yoksa ya da 5 kareden azsa None.
    pub fn oku(&self, simdi: f64) -> Option<Durum> {
        if self.son.len() < 5 || self.toplam <= 0.0 || simdi - self.son_kare() > 2.0 {
            return None;
        }
        let sonuncu = self.son_kare();
        let yakin: Vec<f64> = self.son.iter().copied().filter(|t| sonuncu - t <= 1.0).collect();
        let fps = if yakin.len() > 1 { (yakin.len() - 1) as f64 / (sonuncu - yakin[0]) } else { 0.0 };
        let mut farklar: Vec<f64> = self.son.iter().zip(self.son.iter().skip(1)).map(|(a, b)| b - a).collect();
        farklar.sort_by(|a, b| b.total_cmp(a));
        let n = (farklar.len() / 100).max(1);
        let dusuk = n as f64 / farklar[..n].iter().sum::<f64>();
        let oturum_fps = self.kare as f64 / self.toplam;
        Some(Durum {
            fps,
            dusuk: if fps > 0.0 { dusuk.min(fps) } else { dusuk },
            sure_ms: if fps > 0.0 { 1000.0 / fps } else { 0.0 },
            oturum_fps,
            oturum_dusuk: self.oturum_dusuk().min(oturum_fps),
            takilma: self.takilma,
            saniye: self.toplam,
        })
    }
}

#[derive(Default)]
pub struct Olcer {
    islemler: HashMap<u32, Sayac>,
}

impl Olcer {
    pub fn ekle(&mut self, islem: u32, an: f64) {
        self.islemler.entry(islem).or_default().ekle(an);
    }

    /// `K işlem:fps:düşük:ms:oturumFps:oturumDüşük:takılma:saniye ...`; bir dakikadır susan işlem unutulur.
    pub fn satir(&mut self, simdi: f64) -> String {
        self.islemler.retain(|_, s| simdi - s.son_kare() < 60.0);
        let mut hepsi: Vec<_> = self.islemler.iter().filter_map(|(i, s)| s.oku(simdi).map(|d| (*i, d))).collect();
        hepsi.sort_by_key(|(i, _)| *i);
        let mut cikti = String::from("K");
        for (i, d) in hepsi {
            cikti.push_str(&format!(
                " {i}:{:.1}:{:.1}:{:.2}:{:.1}:{:.1}:{}:{:.0}",
                d.fps, d.dusuk, d.sure_ms, d.oturum_fps, d.oturum_dusuk, d.takilma, d.saniye
            ));
        }
        cikti
    }
}

#[cfg(test)]
mod testler {
    use super::*;

    fn yakin(a: f64, b: f64) -> bool {
        (a - b).abs() < b * 0.02
    }

    #[test]
    fn duzgun_altmis_kare_takilmaz() {
        let mut s = Sayac::default();
        (0..=1200).for_each(|i| s.ekle(f64::from(i) / 60.0));
        let d = s.oku(20.0).unwrap();
        assert!(yakin(d.fps, 60.0) && yakin(d.oturum_fps, 60.0) && yakin(d.oturum_dusuk, 60.0), "{d:?}");
        assert_eq!(d.takilma, 0);
    }

    #[test]
    fn uzun_kareler_takilma_sayilir_yukleme_sayilmaz() {
        let (mut s, mut an) = (Sayac::default(), 0.0);
        for i in 0..1000 {
            an += if i % 100 == 99 { 0.1 } else { 1.0 / 60.0 };
            s.ekle(an);
        }
        let once = s.oku(an).unwrap();
        assert_eq!(once.takilma, 10);
        assert!(yakin(once.oturum_dusuk, 10.0) || once.oturum_dusuk < 12.0, "{once:?}");
        an += 30.0; // yükleme ekranı
        (0..10).for_each(|i| s.ekle(an + f64::from(i) / 60.0));
        let sonra = s.oku(an + 0.2).unwrap();
        assert_eq!(sonra.takilma, 10);
        assert!(sonra.saniye < once.saniye + 1.0);
    }

    #[test]
    fn geri_giden_zaman_ve_susan_islem() {
        let mut o = Olcer::default();
        (0..100).for_each(|i| o.ekle(7, f64::from(i) / 50.0));
        o.ekle(7, 0.5);
        o.ekle(7, f64::NAN);
        assert!(o.satir(2.0).starts_with("K 7:50.0:"));
        assert_eq!(o.satir(10.0), "K");
        o.satir(100.0);
        assert!(o.islemler.is_empty());
    }
}
