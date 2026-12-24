// Kare olayı toplayıcı: Windows'un olay izleme kaydını (ETW) dinler, oyuna kod sokmaz.
// Hesap yapmaz; "hangi işlem, hangi anda kare gönderdi" bilgisini sıraya koyar, Rust tarafı okur.
// C++ standart kitaplığı ve istisna kullanılmaz; bellek sabittir.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <evntrace.h>
#include <evntcons.h>
#include <stddef.h>
#include <stdint.h>
#include <string.h>

struct KareOlayi { uint32_t islem; uint32_t bos; double an; };

namespace {
constexpr uint32_t kSira = 1u << 16; // 2'nin kuvveti; saniyede binlerce kare için saniyelerce yer
constexpr wchar_t kAd[] = L"AetherTranslatorTR-Kare";
constexpr GUID kDxgi = {0xCA11C036, 0x0102, 0x4A2D, {0xA6, 0xAD, 0xF0, 0x3C, 0xFE, 0xD5, 0xD3, 0xC9}};
constexpr GUID kD3d9 = {0x783ACA0A, 0x790E, 0x4D7F, {0x84, 0x51, 0xAA, 0x85, 0x05, 0x11, 0xC6, 0xB9}};

KareOlayi g_sira[kSira];
uint32_t g_bas = 0, g_son = 0; // g_kilit altında
SRWLOCK g_kilit = SRWLOCK_INIT;
double g_frekans = 0;
TRACEHANDLE g_oturum = 0, g_iz = INVALID_PROCESSTRACE_HANDLE;
HANDLE g_dinleyici = nullptr;

struct Ozellik { EVENT_TRACE_PROPERTIES p; wchar_t ad[64]; };

void Hazirla(Ozellik& o) {
    memset(&o, 0, sizeof o);
    o.p.Wnode.BufferSize = sizeof o;
    o.p.Wnode.ClientContext = 1; // zaman kaynağı: QueryPerformanceCounter
    o.p.Wnode.Flags = WNODE_FLAG_TRACED_GUID;
    o.p.BufferSize = 64;
    o.p.LogFileMode = EVENT_TRACE_REAL_TIME_MODE;
    o.p.FlushTimer = 1;
    o.p.LoggerNameOffset = offsetof(Ozellik, ad);
}

void Koy(uint32_t islem, double an) {
    AcquireSRWLockExclusive(&g_kilit);
    g_sira[g_son & (kSira - 1)] = {islem, 0, an};
    ++g_son;
    if (g_son - g_bas > kSira) g_bas = g_son - kSira; // okuyan geride kaldıysa en eskiler düşer
    ReleaseSRWLockExclusive(&g_kilit);
}

void WINAPI Olay(PEVENT_RECORD r) {
    const USHORT id = r->EventHeader.EventDescriptor.Id;
    const bool kare = IsEqualGUID(r->EventHeader.ProviderId, kDxgi) ? (id == 42 || id == 55)
                                                                    : (IsEqualGUID(r->EventHeader.ProviderId, kD3d9) && id == 1);
    if (kare) Koy(r->EventHeader.ProcessId, static_cast<double>(r->EventHeader.TimeStamp.QuadPart) / g_frekans);
}

DWORD WINAPI Dinle(LPVOID) {
    TRACEHANDLE iz = g_iz;
    return ProcessTrace(&iz, 1, nullptr, nullptr);
}

// Yalnız kare olayları istenir; oyuna ve diske yük binmez.
ULONG Ac(const GUID& saglayici, const USHORT* idler, USHORT sayi) {
    alignas(EVENT_FILTER_EVENT_ID) unsigned char bellek[sizeof(EVENT_FILTER_EVENT_ID) + 4 * sizeof(USHORT)] = {};
    auto* f = reinterpret_cast<EVENT_FILTER_EVENT_ID*>(bellek);
    f->FilterIn = TRUE;
    f->Count = sayi;
    memcpy(f->Events, idler, sayi * sizeof(USHORT));
    EVENT_FILTER_DESCRIPTOR d = {};
    d.Ptr = reinterpret_cast<ULONGLONG>(f);
    d.Size = FIELD_OFFSET(EVENT_FILTER_EVENT_ID, Events) + sayi * static_cast<ULONG>(sizeof(USHORT));
    d.Type = EVENT_FILTER_TYPE_EVENT_ID;
    ENABLE_TRACE_PARAMETERS p = {};
    p.Version = ENABLE_TRACE_PARAMETERS_VERSION_2;
    p.EnableFilterDesc = &d;
    p.FilterDescCount = 1;
    return EnableTraceEx2(g_oturum, &saglayici, EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_INFORMATION, 0, 0, 0, &p);
}

void Kapat() {
    Ozellik o;
    Hazirla(o);
    ControlTraceW(0, kAd, &o.p, EVENT_TRACE_CONTROL_STOP); // önceki açılıştan kalan oturum da kapanır
}
} // namespace

extern "C" {

void olcum_bitir() {
    if (g_iz != INVALID_PROCESSTRACE_HANDLE) CloseTrace(g_iz);
    Kapat();
    if (g_dinleyici) {
        WaitForSingleObject(g_dinleyici, 3000);
        CloseHandle(g_dinleyici);
    }
    g_dinleyici = nullptr;
    g_iz = INVALID_PROCESSTRACE_HANDLE;
    g_oturum = 0;
}

// 0 = açıldı; diğerleri Windows hata kodu (5 = yönetici izni yok).
uint32_t olcum_basla() {
    if (g_oturum) return ERROR_ALREADY_EXISTS;
    LARGE_INTEGER f;
    QueryPerformanceFrequency(&f);
    g_frekans = static_cast<double>(f.QuadPart);
    Kapat();
    Ozellik o;
    Hazirla(o);
    ULONG hata = StartTraceW(&g_oturum, kAd, &o.p);
    if (hata != ERROR_SUCCESS) { g_oturum = 0; return hata; }
    const USHORT dxgi[] = {42, 55}, d3d9[] = {1};
    const ULONG a = Ac(kDxgi, dxgi, 2), b = Ac(kD3d9, d3d9, 1);
    if (a != ERROR_SUCCESS && b != ERROR_SUCCESS) { olcum_bitir(); return a; }
    EVENT_TRACE_LOGFILEW kayit = {};
    kayit.LoggerName = const_cast<LPWSTR>(kAd);
    kayit.ProcessTraceMode = PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD | PROCESS_TRACE_MODE_RAW_TIMESTAMP;
    kayit.EventRecordCallback = Olay;
    g_iz = OpenTraceW(&kayit);
    if (g_iz == INVALID_PROCESSTRACE_HANDLE) { hata = GetLastError(); olcum_bitir(); return hata; }
    g_dinleyici = CreateThread(nullptr, 0, Dinle, nullptr, 0, nullptr);
    if (!g_dinleyici) { hata = GetLastError(); olcum_bitir(); return hata; }
    return ERROR_SUCCESS;
}

double olcum_an() {
    LARGE_INTEGER t, f;
    QueryPerformanceCounter(&t);
    QueryPerformanceFrequency(&f);
    return static_cast<double>(t.QuadPart) / static_cast<double>(f.QuadPart);
}

void olcum_ekle(uint32_t islem, double an) { Koy(islem, an); }

// En çok `yer` olayı eskiden yeniye verir ve sıradan çıkarır.
uint32_t olcum_al(KareOlayi* cikti, uint32_t yer) {
    AcquireSRWLockExclusive(&g_kilit);
    uint32_t n = g_son - g_bas;
    if (n > yer) n = yer;
    for (uint32_t i = 0; i < n; ++i) cikti[i] = g_sira[(g_bas + i) & (kSira - 1)];
    g_bas += n;
    ReleaseSRWLockExclusive(&g_kilit);
    return n;
}

} // extern "C"
