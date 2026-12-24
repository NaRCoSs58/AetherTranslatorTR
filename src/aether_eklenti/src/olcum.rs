//! C# <-> Rust <-> C++ geçidi: kare ölçümünü açar, olayları C++ sırasından alıp hesaba verir.

use crate::kare::Olcer;
use std::sync::Mutex;

#[repr(C)]
#[derive(Clone, Copy)]
struct KareOlayi {
    islem: u32,
    bos: u32,
    an: f64,
}

extern "C" {
    fn olcum_basla() -> u32;
    fn olcum_bitir();
    fn olcum_an() -> f64;
    fn olcum_ekle(islem: u32, an: f64);
    fn olcum_al(cikti: *mut KareOlayi, yer: u32) -> u32;
}

static OLCER: Mutex<Option<Olcer>> = Mutex::new(None);

fn kilit() -> std::sync::MutexGuard<'static, Option<Olcer>> {
    OLCER.lock().unwrap_or_else(|e| e.into_inner())
}

/// 0 = açıldı, diğerleri Windows hata kodu (5 = yönetici izni yok).
#[no_mangle]
pub extern "C" fn aether_olcum_basla() -> u32 {
    let mut o = kilit();
    *o = Some(Olcer::default());
    // SAFETY: C++ tarafı bağımsızdır; açma ve kapama bu kilit altında sırayla çağrılır.
    unsafe { olcum_basla() }
}

#[no_mangle]
pub extern "C" fn aether_olcum_bitir() {
    let mut o = kilit();
    // SAFETY: yukarıdaki gibi.
    unsafe { olcum_bitir() };
    *o = None;
}

/// Sınama kapısı: gerçek olayla aynı C++ sırasına yazar.
#[no_mangle]
pub extern "C" fn aether_olcum_ekle(islem: u32, an: f64) {
    // SAFETY: C++ sırası kendi kilidini kullanır.
    unsafe { olcum_ekle(islem, an) }
}

/// Satırın UTF-8 boyunu döndürür; `kapasite` yetmiyorsa çıktıya dokunmaz. `simdi` 0 ise o anki saat kullanılır. İç hata: -3.
///
/// # Safety
/// `cikti` en az `kapasite` bayt yazılabilir olmalıdır.
#[no_mangle]
pub unsafe extern "C" fn aether_olcum_oku(simdi: f64, cikti: *mut u8, kapasite: usize) -> isize {
    let sonuc = std::panic::catch_unwind(|| {
        let mut o = kilit();
        let olcer = o.get_or_insert_with(Olcer::default);
        let mut olaylar = [KareOlayi { islem: 0, bos: 0, an: 0.0 }; 512];
        loop {
            // SAFETY: dizi 512 öğeliktir ve yerleşimi C++ yapısıyla aynıdır (repr(C)).
            let n = unsafe { olcum_al(olaylar.as_mut_ptr(), 512) } as usize;
            olaylar[..n.min(512)].iter().for_each(|e| olcer.ekle(e.islem, e.an));
            if n < 512 {
                break;
            }
        }
        // SAFETY: yan etkisiz saat okuması.
        olcer.satir(if simdi > 0.0 { simdi } else { unsafe { olcum_an() } })
    });
    let Ok(satir) = sonuc else { return -3 };
    if satir.len() <= kapasite && !cikti.is_null() {
        // SAFETY: `cikti` en az `kapasite` bayttır, satır ondan uzun değildir ve ayrı bellektedir.
        unsafe { std::ptr::copy_nonoverlapping(satir.as_ptr(), cikti, satir.len()) };
    }
    isize::try_from(satir.len()).unwrap_or(-3)
}
