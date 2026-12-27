//! Ekrana gerçekten ulaşan karelerin düzeni: hız, en yavaş anlar, donma ve aralıkların eşitliği.

/// C# tarafındaki `ScreenPacingNative` ile aynı yerleşim.
#[repr(C)]
#[derive(Clone, Copy, Default, Debug, PartialEq)]
pub struct EkranOzeti {
    pub saniye: f64,
    pub fps: f64,
    /// En yavaş %1 karenin ortalamasından.
    pub dusuk: f64,
    pub en_uzun_ms: f64,
    /// Dakikadaki donma: hem olağan karenin 2,5 katından hem 50 ms'den uzun.
    pub donma: f64,
    /// Komşu karelerin yüzde kaçı aynı süre ekranda kaldı.
    pub esit: f64,
    pub hz: f64,
}

const DONMA: f64 = 0.05;
/// Bundan uzun boşluk yükleme ya da duran menüdür, takılma değildir.
const YUKLEME: f64 = 1.0;

/// `anlar`: saniye; eksi değer, oyunun önde olmadığı aradır.
pub fn ozetle(anlar: &[f64], hz: f64) -> EkranOzeti {
    // Aynı ekran yenilemesinde gelen iki güncelleme (üstteki gösterge gibi) tek karedir.
    let alt = if hz > 0.0 { 0.5 / hz } else { 0.002 };
    let mut araliklar: Vec<Vec<f64>> = vec![Vec::new()];
    let mut son: Option<f64> = None;
    for &a in anlar {
        match son {
            _ if a < 0.0 => {
                son = None;
                araliklar.push(Vec::new());
            }
            Some(s) if a - s < alt => {}
            Some(s) if a - s > YUKLEME => {
                son = Some(a);
                araliklar.push(Vec::new());
            }
            Some(s) => {
                araliklar.last_mut().expect("en az bir dilim vardır").push(a - s);
                son = Some(a);
            }
            None => son = Some(a),
        }
    }
    let mut hepsi: Vec<f64> = araliklar.iter().flatten().copied().collect();
    if hepsi.len() < 30 {
        return EkranOzeti { hz, ..Default::default() };
    }
    hepsi.sort_by(f64::total_cmp);
    let n = hepsi.len();
    let toplam: f64 = hepsi.iter().sum();
    let orta = hepsi[n / 2];
    let yavas = &hepsi[n - (n / 100).max(1)..];
    let donma = hepsi.iter().filter(|&&s| s > DONMA && s > orta * 2.5).count();
    let adim = |s: f64| if hz > 0.0 { (s * hz).round() } else { (s * 500.0).round() };
    let (mut cift, mut ayni) = (0usize, 0usize);
    for dilim in &araliklar {
        for iki in dilim.windows(2) {
            cift += 1;
            ayni += usize::from(adim(iki[0]) == adim(iki[1]));
        }
    }
    EkranOzeti {
        saniye: toplam,
        fps: n as f64 / toplam,
        dusuk: yavas.len() as f64 / yavas.iter().sum::<f64>(),
        en_uzun_ms: hepsi[n - 1] * 1000.0,
        donma: donma as f64 / toplam * 60.0,
        esit: 100.0 * ayni as f64 / cift.max(1) as f64,
        hz,
    }
}

extern "C" {
    fn ekran_topla(islem: u32, saniye: f64, an: *mut f64, yer: u32, hz: *mut f64) -> i32;
    fn uyanik_basla() -> i32;
    fn uyanik_bitir();
}

static UYANIK: std::sync::Mutex<()> = std::sync::Mutex::new(());

/// Boşta uyuyan dahili ekran birimini uyanık tutar. 1 = açık, 0 = gerek yok, eksi = Windows hata kodu.
#[no_mangle]
pub extern "C" fn aether_uyanik_basla() -> i32 {
    let _k = UYANIK.lock().unwrap_or_else(|e| e.into_inner());
    // SAFETY: açma ve kapama bu kilit altında sırayla çağrılır.
    unsafe { uyanik_basla() }
}

#[no_mangle]
pub extern "C" fn aether_uyanik_bitir() {
    let _k = UYANIK.lock().unwrap_or_else(|e| e.into_inner());
    // SAFETY: yukarıdaki gibi.
    unsafe { uyanik_bitir() }
}

/// 0 = ölçüldü, 1 = yeterli kare görülmedi, eksi = Windows hata kodu. Süre boyunca bekletir.
///
/// # Safety
/// `cikti` yazılabilir bir `EkranOzeti` göstermelidir.
#[no_mangle]
pub unsafe extern "C" fn aether_ekran_olc(islem: u32, saniye: f64, cikti: *mut EkranOzeti) -> i32 {
    if cikti.is_null() || !(0.0..=300.0).contains(&saniye) {
        return -3;
    }
    let mut anlar = vec![0.0; (saniye * 400.0) as usize + 64];
    let mut hz = 0.0;
    // SAFETY: dizi `len` öğeliktir; C++ en çok o kadar yazar.
    let n = unsafe { ekran_topla(islem, saniye, anlar.as_mut_ptr(), anlar.len() as u32, &mut hz) };
    if n < 0 {
        return n;
    }
    let ozet = ozetle(&anlar[..n as usize], hz);
    // SAFETY: çağıran geçerli bir adres verir (yukarıdaki koşul).
    unsafe { *cikti = ozet };
    i32::from(ozet.fps <= 0.0)
}

/// Sınama kapısı: hazır anlardan özet çıkarır.
///
/// # Safety
/// `anlar` en az `adet` öğe okunabilir, `cikti` yazılabilir olmalıdır.
#[no_mangle]
pub unsafe extern "C" fn aether_ekran_ozetle(anlar: *const f64, adet: usize, hz: f64, cikti: *mut EkranOzeti) {
    if anlar.is_null() || cikti.is_null() {
        return;
    }
    // SAFETY: çağıranın verdiği dizi `adet` öğeliktir.
    unsafe { *cikti = ozetle(std::slice::from_raw_parts(anlar, adet), hz) };
}

#[cfg(test)]
mod testler {
    use super::*;

    fn dizi(adimlar: &[f64], kac: usize, hz: f64) -> Vec<f64> {
        let mut a = 1.0;
        std::iter::once(a).chain(adimlar.iter().cycle().take(kac).map(|x| { a += x / hz; a })).collect()
    }

    #[test]
    fn esit_kareler_tam_puan_alir() {
        let o = ozetle(&dizi(&[1.0], 600, 60.0), 60.0);
        assert!((o.fps - 60.0).abs() < 0.1 && o.donma == 0.0 && o.esit > 99.9, "{o:?}");
    }

    #[test]
    fn altmis_kare_144_ekranda_esit_dagilmaz() {
        let o = ozetle(&dizi(&[2.0, 3.0, 2.0, 3.0, 2.0], 600, 144.0), 144.0);
        assert!((o.fps - 60.0).abs() < 0.5 && o.donma == 0.0 && o.esit < 40.0, "{o:?}");
    }

    #[test]
    fn duzenli_donma_sayilir_ara_ve_yukleme_sayilmaz() {
        let mut a = dizi(&[2.0, 3.0, 2.0, 3.0, 12.0], 500, 144.0);
        let o = ozetle(&a, 144.0);
        assert!((o.donma - 100.0 / o.saniye * 60.0).abs() < 0.01 && o.dusuk < 13.0, "{o:?}");
        a.push(-1.0);
        a.push(900.0);
        a.push(905.0);
        assert_eq!(ozetle(&a, 144.0), o);
    }

    #[test]
    fn az_kare_uydurulmaz() {
        assert_eq!(ozetle(&[1.0, 1.1], 60.0), EkranOzeti { hz: 60.0, ..Default::default() });
    }
}
