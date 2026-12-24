//! Hangi eklenti açılır, yeni liste nasıl görünür. Dosyaya dokunmaz.

use std::collections::{HashMap, HashSet};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Bicim {
    /// Oblivion, Fallout 3, New Vegas: listede yazan açıktır, yazmayan kapalıdır.
    Duz,
    /// Skyrim SE, Fallout 4: başında `*` olan açıktır.
    Yildizli,
}

#[derive(Debug, Clone)]
pub struct Eklenti {
    pub ad: String,
    pub ana: bool,
    pub hafif: bool,
    pub bagli: Vec<String>,
    /// Oyunun kendiliğinden yüklediği resmî dosya; listeye yazılmaz.
    pub kendiliginden: bool,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Neden {
    /// Bağlı olduğu dosya yok ya da açılamıyor: açılırsa oyun çöker.
    EksikBag(String),
    /// Oyunun eklenti sınırı dolu.
    Sinir,
}

#[derive(Debug, Default)]
pub struct Sonuc {
    pub liste: String,
    pub acilan: Vec<String>,
    pub atlanan: Vec<(String, Neden)>,
}

/// 00–FD tam eklentilerin, FE hafif eklentilerin, FF kayıtlı oyunundur.
const TAM_SINIR: usize = 254;
const HAFIF_SINIR: usize = 4096;

fn anahtar(ad: &str) -> String {
    ad.to_lowercase()
}

/// Satırdaki eklenti: (küçük harfli ad, `*` var mı). Açıklama ve boş satırda `None`.
fn satir_oku(satir: &str) -> Option<(String, bool)> {
    let s = satir.trim();
    if s.is_empty() || s.starts_with('#') {
        return None;
    }
    match s.strip_prefix('*') {
        Some(ad) => Some((anahtar(ad.trim()), true)),
        None => Some((anahtar(s), false)),
    }
}

/// requires: `klasor` oyunun Data klasöründeki eklentilerdir.
/// ensures: açık olan hiçbir satır kapanmaz, silinmez ve yer değiştirmez;
///          ilk satır (Vortex başlığı) aynen kalır;
///          açılan her eklentinin bağlı olduğu dosyaların hepsi de açıktır;
///          açılacak bir şey yoksa `liste` girdinin aynısıdır.
pub fn planla(liste: &str, klasor: &[Eklenti], bicim: Bicim) -> Sonuc {
    let var: HashMap<String, &Eklenti> = klasor.iter().map(|e| (anahtar(&e.ad), e)).collect();
    let mut acik: HashSet<String> = liste
        .lines()
        .filter_map(satir_oku)
        .filter(|(ad, yildiz)| (*yildiz || bicim == Bicim::Duz) && var.contains_key(ad))
        .map(|(ad, _)| ad)
        .collect();
    acik.extend(klasor.iter().filter(|e| e.kendiliginden).map(|e| anahtar(&e.ad)));

    let mut sonuc = Sonuc::default();
    let mut aday: Vec<&Eklenti> = klasor.iter().filter(|e| !acik.contains(&anahtar(&e.ad))).collect();
    // Ana dosyalar önce: sınır dolarsa onlara bağlı olanlar değil, sondakiler dışarıda kalır.
    aday.sort_by_key(|e| !e.ana);

    let hafif = |ad: &String| var.get(ad).is_some_and(|e| e.hafif);
    let mut hafif_sayi = acik.iter().filter(|a| hafif(a)).count();
    let mut tam_sayi = acik.len() - hafif_sayi;
    // Bağlı olduğu her şey açık olan açılır; yenisi açıldıkça ona bağlı olanlar da açılabilir.
    loop {
        let mut degisti = false;
        aday.retain(|e| {
            if !e.bagli.iter().all(|b| acik.contains(&anahtar(b))) {
                return true;
            }
            degisti = true;
            let (sayi, sinir) = if e.hafif { (&mut hafif_sayi, HAFIF_SINIR) } else { (&mut tam_sayi, TAM_SINIR) };
            if *sayi >= sinir {
                sonuc.atlanan.push((e.ad.clone(), Neden::Sinir));
            } else {
                *sayi += 1;
                acik.insert(anahtar(&e.ad));
                sonuc.acilan.push(e.ad.clone());
            }
            false
        });
        if !degisti {
            break;
        }
    }
    for e in aday {
        let eksik = e.bagli.iter().find(|b| !acik.contains(&anahtar(b))).cloned().unwrap_or_default();
        sonuc.atlanan.push((e.ad.clone(), Neden::EksikBag(eksik)));
    }
    sonuc.liste = if sonuc.acilan.is_empty() { liste.to_owned() } else { yaz(liste, &sonuc.acilan, &var, bicim) };
    sonuc
}

/// requires: `acilan` içindeki her ad `var` içindedir.
/// ensures: eski satırlar aynı sırada kalır; listede olmayan ana dosya son ana dosyanın ardına, diğeri sona gelir.
fn yaz(liste: &str, acilan: &[String], var: &HashMap<String, &Eklenti>, bicim: Bicim) -> String {
    let son = if liste.contains("\r\n") || !liste.contains('\n') { "\r\n" } else { "\n" };
    let im = if bicim == Bicim::Yildizli { "*" } else { "" };
    let mut kalan: HashSet<String> = acilan.iter().map(|a| anahtar(a)).collect();
    let mut satirlar: Vec<String> = Vec::new();
    let mut ana_sonu = None;
    for s in liste.lines() {
        let mut yeni = s.to_owned();
        if let Some((ad, yildiz)) = satir_oku(s) {
            if !yildiz && kalan.remove(&ad) {
                yeni = format!("{im}{}", s.trim());
            }
            if var.get(&ad).is_some_and(|e| e.ana) {
                ana_sonu = Some(satirlar.len() + 1);
            }
        }
        satirlar.push(yeni);
    }
    let baslik_sonu = satirlar.iter().take_while(|s| s.trim_start().starts_with('#')).count();
    let mut yer = ana_sonu.unwrap_or(baslik_sonu);
    for ad in acilan.iter().filter(|a| kalan.contains(&anahtar(a))) {
        if var[&anahtar(ad)].ana {
            satirlar.insert(yer, format!("{im}{ad}"));
            yer += 1;
        } else {
            satirlar.push(format!("{im}{ad}"));
        }
    }
    satirlar.join(son) + son
}

#[cfg(test)]
mod testler {
    use super::*;

    fn e(ad: &str, bagli: &[&str]) -> Eklenti {
        let k = ad.to_lowercase();
        Eklenti {
            ad: ad.into(),
            ana: !k.ends_with(".esp"),
            hafif: k.ends_with(".esl"),
            bagli: bagli.iter().map(|&b| b.into()).collect(),
            kendiliginden: false,
        }
    }

    const BASLIK: &str = "# Automatically generated by Vortex\r\n";

    #[test]
    fn vegasta_kapali_dlc_ana_dosyalarin_ardina_eklenir() {
        let k = [e("FalloutNV.esm", &[]), e("DeadMoney.esm", &["FalloutNV.esm"]), e("A.esp", &["DeadMoney.esm"]), e("B.esp", &["FalloutNV.esm"])];
        let s = planla(&format!("{BASLIK}FalloutNV.esm\r\nB.esp\r\n"), &k, Bicim::Duz);
        assert_eq!(s.liste, format!("{BASLIK}FalloutNV.esm\r\nDeadMoney.esm\r\nB.esp\r\nA.esp\r\n"));
        assert_eq!(s.acilan, ["DeadMoney.esm", "A.esp"]);
    }

    #[test]
    fn yildizli_listede_satir_yerinde_acilir() {
        let k = [e("X.esl", &[]), e("Y.esp", &["x.ESL"]), e("Z.esp", &[])];
        let s = planla(&format!("{BASLIK}X.esl\r\n*Z.esp\r\nY.esp\r\n"), &k, Bicim::Yildizli);
        assert_eq!(s.liste, format!("{BASLIK}*X.esl\r\n*Z.esp\r\n*Y.esp\r\n"));
    }

    #[test]
    fn eksik_bagi_olan_acilmaz() {
        let k = [e("A.esp", &["Yok.esm"]), e("B.esp", &["A.esp"])];
        let s = planla(BASLIK, &k, Bicim::Yildizli);
        assert_eq!(s.liste, BASLIK);
        assert_eq!(s.atlanan, [("A.esp".into(), Neden::EksikBag("Yok.esm".into())), ("B.esp".into(), Neden::EksikBag("A.esp".into()))]);
    }

    #[test]
    fn listede_yazip_klasorde_olmayan_dosya_bag_sayilmaz() {
        let s = planla("Silinmis.esm\nA.esp\n", &[e("A.esp", &[]), e("B.esp", &["Silinmis.esm"])], Bicim::Duz);
        assert!(s.acilan.is_empty());
    }

    #[test]
    fn resmi_dosya_listeye_yazilmaz_ama_bag_sayilir() {
        let mut oyun = e("Skyrim.esm", &[]);
        oyun.kendiliginden = true;
        let s = planla(BASLIK, &[oyun, e("A.esp", &["Skyrim.esm"])], Bicim::Yildizli);
        assert_eq!(s.liste, format!("{BASLIK}*A.esp\r\n"));
    }

    #[test]
    fn sinir_asilmaz_ve_acik_olan_kapanmaz() {
        let k: Vec<_> = (0..300).map(|i| e(&format!("m{i}.esp"), &[])).collect();
        let once: String = (0..250).map(|i| format!("m{i}.esp\n")).collect();
        let s = planla(&once, &k, Bicim::Duz);
        assert!(s.liste.starts_with(&once));
        assert_eq!((s.acilan.len(), s.atlanan.len(), s.liste.lines().count()), (4, 46, 254));
        // İkinci çalışmada değişecek bir şey kalmaz.
        assert_eq!(planla(&s.liste, &k, Bicim::Duz).liste, s.liste);
    }
}