// Ekran ölçümü: Windows'un masaüstü kopyalama arabiriminden, görüntünün ekranda gerçekten değiştiği anları toplar.
// Oyunun gönderdiği kareyi değil, oyuncunun gördüğü kareyi verir; yönetici izni istemez, oyuna dokunmaz.
// Hesap yapmaz, Rust tarafı yapar. C++ standart kitaplığı ve istisna kullanılmaz.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <stdint.h>

namespace {
template <class T> struct Tutucu {
    T* p = nullptr;
    ~Tutucu() { Birak(); }
    void Birak() { if (p) p->Release(); p = nullptr; }
};

bool Onde(uint32_t islem) {
    DWORD sahip = 0;
    GetWindowThreadProcessId(GetForegroundWindow(), &sahip);
    return sahip == islem;
}

HRESULT Bagla(HMONITOR ekran, Tutucu<IDXGIOutputDuplication>& kopya, Tutucu<ID3D11Device>& aygit) {
    Tutucu<IDXGIFactory1> fabrika;
    HRESULT h = CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(&fabrika.p));
    if (FAILED(h)) return h;
    for (UINT i = 0;; ++i) {
        Tutucu<IDXGIAdapter1> kart;
        if (fabrika.p->EnumAdapters1(i, &kart.p) != S_OK) return DXGI_ERROR_NOT_FOUND;
        for (UINT j = 0;; ++j) {
            Tutucu<IDXGIOutput> cikis;
            if (kart.p->EnumOutputs(j, &cikis.p) != S_OK) break;
            DXGI_OUTPUT_DESC d;
            if (cikis.p->GetDesc(&d) != S_OK || d.Monitor != ekran) continue;
            Tutucu<IDXGIOutput1> cikis1;
            h = cikis.p->QueryInterface(__uuidof(IDXGIOutput1), reinterpret_cast<void**>(&cikis1.p));
            if (SUCCEEDED(h)) h = D3D11CreateDevice(kart.p, D3D_DRIVER_TYPE_UNKNOWN, nullptr, 0, nullptr, 0, D3D11_SDK_VERSION, &aygit.p, nullptr, nullptr);
            if (SUCCEEDED(h)) h = cikis1.p->DuplicateOutput(aygit.p, &kopya.p);
            return h;
        }
    }
}
} // namespace

// Görüntünün değiştiği anları (saniye) `an` dizisine yazar; oyun önde değilken araya bir kez -1 konur.
// Dönen değer öğe sayısıdır; eksi değer Windows hata kodudur.
extern "C" int32_t ekran_topla(uint32_t islem, double saniye, double* an, uint32_t yer, double* hz) {
    MONITORINFOEXW bilgi;
    ZeroMemory(&bilgi, sizeof bilgi);
    bilgi.cbSize = sizeof bilgi;
    HMONITOR ekran = MonitorFromWindow(GetForegroundWindow(), MONITOR_DEFAULTTOPRIMARY);
    DEVMODEW kip;
    ZeroMemory(&kip, sizeof kip);
    kip.dmSize = sizeof kip;
    *hz = GetMonitorInfoW(ekran, &bilgi) && EnumDisplaySettingsW(bilgi.szDevice, ENUM_CURRENT_SETTINGS, &kip) ? kip.dmDisplayFrequency : 0;
    Tutucu<ID3D11Device> aygit;
    Tutucu<IDXGIOutputDuplication> kopya;
    HRESULT h = Bagla(ekran, kopya, aygit);
    if (FAILED(h)) return h;
    LARGE_INTEGER f, bas, t;
    QueryPerformanceFrequency(&f);
    QueryPerformanceCounter(&bas);
    const double frekans = static_cast<double>(f.QuadPart);
    uint32_t n = 0;
    bool ara = true;
    while (n < yer) {
        QueryPerformanceCounter(&t);
        if (static_cast<double>(t.QuadPart - bas.QuadPart) / frekans > saniye) break;
        DXGI_OUTDUPL_FRAME_INFO kare;
        Tutucu<IDXGIResource> resim;
        h = kopya.p->AcquireNextFrame(100, &kare, &resim.p);
        if (h != S_OK && h != DXGI_ERROR_WAIT_TIMEOUT) return n > 0 ? static_cast<int32_t>(n) : h; // çözünürlük değişti ya da ekran kilitlendi
        if (!Onde(islem)) {
            if (!ara) an[n++] = -1;
            ara = true;
        } else if (h == S_OK && kare.LastPresentTime.QuadPart != 0) {
            an[n++] = static_cast<double>(kare.LastPresentTime.QuadPart) / frekans;
            ara = false;
        }
        if (h == S_OK) { resim.Birak(); kopya.p->ReleaseFrame(); }
    }
    return static_cast<int32_t>(n);
}

// ---- Dahili ekran birimini uyanık tutma ----
// Ekran harici karta bağlıyken boşta kalan dahili birim uyur; arka plandaki bir program onu her uyandırdığında görüntü 80-100 ms donar.
// Boş kalmaması için saniyede altmış kez 64x64'lük bir doku temizlenir. Oyuna dokunulmaz.
namespace {
HANDLE g_dur = nullptr, g_uyanik = nullptr;

bool EkraniSuren(const wchar_t* ad) {
    DISPLAY_DEVICEW d;
    ZeroMemory(&d, sizeof d);
    d.cb = sizeof d;
    for (DWORD i = 0; EnumDisplayDevicesW(nullptr, i, &d, 0); ++i)
        if ((d.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) && lstrcmpiW(d.DeviceString, ad) == 0) return true;
    return false;
}

DWORD WINAPI Uyandir(void* p) {
    Tutucu<ID3D11Device> aygit;
    aygit.p = static_cast<ID3D11Device*>(p);
    Tutucu<ID3D11DeviceContext> baglam;
    aygit.p->GetImmediateContext(&baglam.p);
    D3D11_TEXTURE2D_DESC t = {64, 64, 1, 1, DXGI_FORMAT_R8G8B8A8_UNORM, {1, 0}, D3D11_USAGE_DEFAULT, D3D11_BIND_RENDER_TARGET, 0, 0};
    Tutucu<ID3D11Texture2D> doku;
    Tutucu<ID3D11RenderTargetView> hedef;
    if (FAILED(aygit.p->CreateTexture2D(&t, nullptr, &doku.p)) || FAILED(aygit.p->CreateRenderTargetView(doku.p, nullptr, &hedef.p))) return 1;
    float renk[4] = {0, 0, 0, 1};
    while (WaitForSingleObject(g_dur, 8) == WAIT_TIMEOUT) {
        renk[0] = renk[0] > 0.9f ? 0.0f : renk[0] + 0.01f;
        baglam.p->ClearRenderTargetView(hedef.p, renk);
        baglam.p->Flush();
        if (aygit.p->GetDeviceRemovedReason() != S_OK) return 1; // sürücü yenilendi
    }
    return 0;
}
} // namespace

extern "C" void uyanik_bitir() {
    if (g_uyanik) {
        SetEvent(g_dur);
        WaitForSingleObject(g_uyanik, 3000);
        CloseHandle(g_uyanik);
    }
    if (g_dur) CloseHandle(g_dur);
    g_uyanik = g_dur = nullptr;
}

// 1 = açık, 0 = gerek yok (dahili birim yok ya da ekranı zaten o sürüyor), eksi = Windows hata kodu.
extern "C" int32_t uyanik_basla() {
    if (g_uyanik && WaitForSingleObject(g_uyanik, 0) == WAIT_TIMEOUT) return 1;
    uyanik_bitir();
    Tutucu<IDXGIFactory1> fabrika;
    HRESULT h = CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(&fabrika.p));
    if (FAILED(h)) return h;
    for (UINT i = 0;; ++i) {
        Tutucu<IDXGIAdapter1> kart;
        if (fabrika.p->EnumAdapters1(i, &kart.p) != S_OK) return 0;
        DXGI_ADAPTER_DESC1 d;
        if (kart.p->GetDesc1(&d) != S_OK || (d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) || d.DedicatedVideoMemory >= (1ull << 30) || EkraniSuren(d.Description)) continue;
        ID3D11Device* aygit = nullptr;
        h = D3D11CreateDevice(kart.p, D3D_DRIVER_TYPE_UNKNOWN, nullptr, 0, nullptr, 0, D3D11_SDK_VERSION, &aygit, nullptr, nullptr);
        if (FAILED(h)) return h;
        g_dur = CreateEventW(nullptr, TRUE, FALSE, nullptr);
        g_uyanik = g_dur ? CreateThread(nullptr, 0, Uyandir, aygit, 0, nullptr) : nullptr;
        if (g_uyanik) return 1;
        aygit->Release();
        return E_FAIL;
    }
}
