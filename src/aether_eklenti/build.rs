//! `cpp/olcum.cpp` dosyasını Visual C++ ile derleyip kitaplığın içine bağlar. Dışarıdan paket indirilmez.

use std::path::{Path, PathBuf};
use std::process::Command;

fn vcvars() -> PathBuf {
    let kok = std::env::var("ProgramFiles(x86)").unwrap_or_else(|_| r"C:\Program Files (x86)".into());
    let arac = Path::new(&kok).join(r"Microsoft Visual Studio\Installer\vswhere.exe");
    let cikti = Command::new(arac)
        .args(["-latest", "-products", "*", "-requires", "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath", "-utf8"])
        .output()
        .expect("vswhere bulunamadı; Visual Studio C++ araçları gerekir");
    let yol = String::from_utf8_lossy(&cikti.stdout).trim().to_string();
    assert!(!yol.is_empty(), "Visual Studio C++ araçları (VC.Tools.x86.x64) kurulu değil");
    Path::new(&yol).join(r"VC\Auxiliary\Build\vcvars64.bat")
}

fn main() {
    println!("cargo:rerun-if-changed=cpp/olcum.cpp");
    println!("cargo:rerun-if-changed=cpp/ekran.cpp");
    println!("cargo:rerun-if-changed=build.rs");
    let cikis = PathBuf::from(std::env::var("OUT_DIR").unwrap());
    let kaynak = Path::new(&std::env::var("CARGO_MANIFEST_DIR").unwrap()).join("cpp");
    let betik = cikis.join("derle.bat");
    std::fs::write(
        &betik,
        format!(
            "@chcp 65001 >nul\r\n@call \"{0}\" >nul || exit /b 1\r\n@cl /nologo /utf-8 /c /O2 /MT /GR- /std:c++17 /permissive- /W4 /WX \"{1}\\olcum.cpp\" \"{1}\\ekran.cpp\" || exit /b 1\r\n@lib /nologo /OUT:olcum.lib olcum.obj ekran.obj || exit /b 1\r\n",
            vcvars().display(),
            kaynak.display()
        ),
    )
    .unwrap();
    let sonuc = Command::new("cmd").arg("/C").arg(r".\derle.bat").current_dir(&cikis).output().unwrap();
    assert!(sonuc.status.success(), "C++ derlenemedi:\n{}{}", String::from_utf8_lossy(&sonuc.stdout), String::from_utf8_lossy(&sonuc.stderr));
    println!("cargo:rustc-link-search=native={}", cikis.display());
    println!("cargo:rustc-link-lib=static=olcum");
    for ad in ["advapi32", "user32", "d3d11", "dxgi"] {
        println!("cargo:rustc-link-lib={ad}");
    }
}
