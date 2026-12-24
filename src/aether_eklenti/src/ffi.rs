//! C# tarafının çağırdığı tek kapı. `unsafe` yalnız buradadır.

use crate::baslik::{metin, oku};
use crate::plan::{planla, Bicim, Eklenti, Neden};
use std::collections::HashSet;
use std::fs::File;
use std::io::Read;
use std::path::Path;

/// TES4 kaydı birkaç yüz bayttır; bozuk boy değeri belleği doldurmasın.
const EN_COK_BASLIK: u64 = 4 << 20;

fn klasoru_oku(data: &Path, kayit_basligi: usize, resmi: &HashSet<String>) -> std::io::Result<Vec<Eklenti>> {
    let mut hepsi = Vec::new();
    for giris in std::fs::read_dir(data)? {
        let giris = giris?;
        // Latin-1 dışı harfli ad listeye yazılamaz.
        let Ok(ad) = giris.file_name().into_string() else { continue };
        let kucuk = ad.to_lowercase();
        let uygun = [".esm", ".esp", ".esl"].iter().any(|u| kucuk.ends_with(u)) && ad.chars().all(|c| u32::from(c) < 256);
        if !uygun {
            continue;
        }
        let mut dosya = File::open(giris.path())?;
        let mut veri = vec![0; 8];
        if dosya.read_exact(&mut veri).is_err() {
            continue;
        }
        let boy = u64::from(u32::from_le_bytes([veri[4], veri[5], veri[6], veri[7]])).min(EN_COK_BASLIK);
        dosya.take(boy + kayit_basligi as u64).read_to_end(&mut veri)?;
        let Some(b) = oku(&veri, kayit_basligi) else { continue };
        // Hafif eklenti yalnız Skyrim SE ve Fallout 4'tedir; eski oyunlarda aynı bayrak başka anlama gelebilir.
        hepsi.push(Eklenti {
            ana: b.ana || kucuk.ends_with(".esm") || kucuk.ends_with(".esl"),
            hafif: b.hafif || kucuk.ends_with(".esl"),
            bagli: b.bagli,
            kendiliginden: resmi.contains(&kucuk),
            ad,
        });
    }
    hepsi.sort_by_key(|e| e.ad.to_lowercase());
    Ok(hepsi)
}

/// Çıktı: `+ad` ve `-ad<TAB>neden` satırları, bir NUL, ardından yeni liste (Latin-1).
fn calistir(data: &str, liste: &[u8], resmi: &str, kip: u32) -> std::io::Result<Vec<u8>> {
    let bicim = if kip & 1 != 0 { Bicim::Yildizli } else { Bicim::Duz };
    let resmi: HashSet<String> = resmi.lines().map(|s| s.trim().to_lowercase()).filter(|s| !s.is_empty()).collect();
    let mut klasor = klasoru_oku(Path::new(data), if kip & 2 != 0 { 20 } else { 24 }, &resmi)?;
    if bicim == Bicim::Duz {
        klasor.iter_mut().for_each(|e| e.hafif = false);
    }
    let s = planla(&metin(liste), &klasor, bicim);
    let mut cikti = String::new();
    for ad in &s.acilan {
        cikti.push_str(&format!("+{ad}\n"));
    }
    for (ad, neden) in &s.atlanan {
        let neden = match neden {
            Neden::EksikBag(b) => b.as_str(),
            Neden::Sinir => "",
        };
        cikti.push_str(&format!("-{ad}\t{neden}\n"));
    }
    cikti.push('\0');
    cikti.push_str(&s.liste);
    // `metin` yalnız 0–255 arası harf üretir; adlar da `klasoru_oku` içinde süzülür.
    Ok(cikti.chars().map(|c| u8::try_from(u32::from(c)).unwrap_or(b'?')).collect())
}

/// requires: `p`, `n` baytlık okunabilir belleği gösterir ya da `n` sıfırdır; bellek çağrı boyunca değişmez.
unsafe fn dilim<'a>(p: *const u8, n: usize) -> &'a [u8] {
    if n == 0 || p.is_null() {
        &[]
    } else {
        // SAFETY: çağıranın `requires` koşulu.
        unsafe { std::slice::from_raw_parts(p, n) }
    }
}

/// Gerekli çıktı boyunu döndürür; `kapasite` yetmiyorsa çıktıya dokunmaz. Hata: -1 okuma, -2 bozuk metin, -3 iç hata.
///
/// # Safety
/// `data`, `liste`, `resmi` verilen boylarda okunabilir; `cikti` en az `kapasite` bayt yazılabilir olmalı
/// ve girdilerle çakışmamalıdır.
#[no_mangle]
pub unsafe extern "C" fn aether_eklenti_planla(
    data: *const u8, data_n: usize,
    liste: *const u8, liste_n: usize,
    resmi: *const u8, resmi_n: usize,
    kip: u32,
    cikti: *mut u8, kapasite: usize,
) -> isize {
    // SAFETY: işlevin Safety bölümündeki koşullar.
    let (data, liste, resmi) = unsafe { (dilim(data, data_n), dilim(liste, liste_n), dilim(resmi, resmi_n)) };
    let sonuc = std::panic::catch_unwind(|| {
        let (Ok(data), Ok(resmi)) = (std::str::from_utf8(data), std::str::from_utf8(resmi)) else { return Err(-2) };
        calistir(data, liste, resmi, kip).map_err(|_| -1)
    });
    match sonuc {
        Ok(Ok(b)) => {
            if b.len() <= kapasite && !cikti.is_null() {
                // SAFETY: `cikti` en az `kapasite` bayttır, `b` ondan uzun değildir ve ayrı bellektedir.
                unsafe { std::ptr::copy_nonoverlapping(b.as_ptr(), cikti, b.len()) };
            }
            isize::try_from(b.len()).unwrap_or(-3)
        }
        Ok(Err(kod)) => kod,
        Err(_) => -3,
    }
}