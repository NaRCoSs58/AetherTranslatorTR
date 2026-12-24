//! TES4 kaydından yalnız gerekenler: ana dosya mı, hafif mi, hangi dosyalara bağlı.

const ANA: u32 = 0x1;
const HAFIF: u32 = 0x200;

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Baslik {
    pub ana: bool,
    pub hafif: bool,
    pub bagli: Vec<String>,
}

/// Oyunların listeleri ve kayıt adları tek baytlıktır; bayt değeri harf numarasıdır (Latin-1).
pub fn metin(bayt: &[u8]) -> String {
    bayt.iter().map(|&b| char::from(b)).collect()
}

fn u16_at(b: &[u8], i: usize) -> Option<usize> {
    Some(usize::from(u16::from_le_bytes(b.get(i..i + 2)?.try_into().ok()?)))
}

fn u32_at(b: &[u8], i: usize) -> Option<u32> {
    Some(u32::from_le_bytes(b.get(i..i + 4)?.try_into().ok()?))
}

/// requires: `veri` dosyanın başıdır; `kayit_basligi` Oblivion'da 20, sonraki oyunlarda 24'tür.
/// ensures: TES4 kaydı eksik ya da bozuksa `None`; hiçbir girdide panik olmaz.
pub fn oku(veri: &[u8], kayit_basligi: usize) -> Option<Baslik> {
    if veri.get(..4)? != b"TES4" {
        return None;
    }
    let boy = usize::try_from(u32_at(veri, 4)?).ok()?;
    let bayrak = u32_at(veri, 8)?;
    let govde = veri.get(kayit_basligi..kayit_basligi.checked_add(boy)?)?;
    let mut bagli = Vec::new();
    let mut i = 0;
    while i < govde.len() {
        let tur = govde.get(i..i + 4)?;
        let uzunluk = u16_at(govde, i + 4)?;
        let icerik = govde.get(i + 6..i + 6 + uzunluk)?;
        if tur == b"MAST" {
            let son = icerik.iter().position(|&b| b == 0).unwrap_or(icerik.len());
            bagli.push(metin(&icerik[..son]));
        }
        i += 6 + uzunluk;
    }
    Some(Baslik { ana: bayrak & ANA != 0, hafif: bayrak & HAFIF != 0, bagli })
}

#[cfg(test)]
mod testler {
    use super::*;

    pub fn ornek(baslik: usize, bayrak: u32, bagli: &[&str]) -> Vec<u8> {
        let mut govde = b"HEDR\x04\x00abcd".to_vec();
        for m in bagli {
            govde.extend(b"MAST");
            govde.extend(u16::try_from(m.len() + 1).unwrap().to_le_bytes());
            govde.extend(m.as_bytes());
            govde.push(0);
        }
        let mut v = b"TES4".to_vec();
        v.extend(u32::try_from(govde.len()).unwrap().to_le_bytes());
        v.extend(bayrak.to_le_bytes());
        v.resize(baslik, 0);
        v.extend(govde);
        v
    }

    #[test]
    fn baglar_ve_bayraklar_okunur() {
        for b in [20, 24] {
            let h = oku(&ornek(b, 0x201, &["A.esm", "B.esp"]), b).unwrap();
            assert!(h.ana && h.hafif);
            assert_eq!(h.bagli, ["A.esm", "B.esp"]);
        }
    }

    #[test]
    fn kesik_dosya_panik_yapmaz() {
        let tam = ornek(24, 1, &["A.esm"]);
        for n in 0..tam.len() {
            assert_eq!(oku(&tam[..n], 24), None);
        }
    }
}