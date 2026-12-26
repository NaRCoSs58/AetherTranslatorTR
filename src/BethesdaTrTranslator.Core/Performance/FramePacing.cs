using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Oyun başına en çok kare sayısı. Okunan 0 = sınır yok, null = okunamadı.</summary>
    public interface IFrameLimiter
    {
        uint? Read(string executable);
        /// <summary>0 sınırı kaldırır.</summary>
        bool Write(string executable, uint limit);
    }

    /// <summary>
    /// Kare hızını sabitler. Fallout 4, 144 Hz ekranda dikey eşitlemeyi üçe böler ve oyunu 48 kareye kilitler; bir kare gecikince 36'ya
    /// düşer. Sürücünün kare sınırı 60'a (pilde 40'a) alınır, ardından oyunun kendi bölmesi kapatılır. Sınır yazılamazsa bölme de
    /// kapatılmaz: bu motorda 60'ın üstü fiziği bozar.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class FramePacing
    {
        private sealed record Saved(uint Limit, Dictionary<string, string> Intervals);
        private static readonly object Gate = new();

        private static string? Executable(GameType game) => game switch
        {
            GameType.SkyrimSE => "skyrimse.exe", GameType.SkyrimLE => "tesv.exe", GameType.Fallout4 => "fallout4.exe",
            GameType.Fallout3 => "fallout3.exe", GameType.FalloutNV => "falloutnv.exe", GameType.OblivionClassic => "oblivion.exe", _ => null
        };

        public static uint Target(HardwareInfo hardware) => hardware.OnBattery ? 40u : 60u;

        /// <summary>Oyunun kendi bölmesiyle bu ekranda inebileceği kare sayısı; ekran 60 Hz ise sorun yoktur.</summary>
        public static bool SplitsRefresh(GameType game, HardwareInfo hardware) => game == GameType.Fallout4 && hardware.RefreshRate > 62;

        public static bool IsActive(GameType game, string appDataRoot) => File.Exists(StateFile(game, appDataRoot));

        /// <summary>Oyun kapalıyken çağrılır; bir şey değiştiyse true.</summary>
        public static bool Apply(GameType game, HardwareInfo hardware, string appDataRoot, string? documents = null, IFrameLimiter? limiter = null)
        {
            if (Executable(game) is not { } exe || GraphicsTuner.FileFor(game, documents) is not { } prefs || !File.Exists(prefs)) return false;
            if (limiter == null && hardware.MainGpu?.Vendor != "NVIDIA") return false;
            limiter ??= new NvidiaFrameLimiter();
            lock (Gate)
            {
                if (limiter.Read(exe) is not { } now) return false;
                uint target = Target(hardware);
                bool changed = false;
                var state = Load(game, appDataRoot);
                if (state == null) Save(game, appDataRoot, state = new Saved(now, new()));
                if (now != target)
                {
                    if (!limiter.Write(exe, target) || limiter.Read(exe) != target) { Undo(game, appDataRoot, state, documents, null); return false; }
                    changed = true;
                }
                if (!SplitsRefresh(game, hardware)) return changed;
                foreach (string file in IniFiles(prefs))
                {
                    var ini = IniText.Load(file);
                    if (ini.Get("Display", "iPresentInterval") is not { } value || value == "0") continue;
                    if (state.Intervals.TryAdd(Path.GetFileName(file), value)) Save(game, appDataRoot, state);
                    ini.Set("Display", "iPresentInterval", "0");
                    ini.Save(file);
                    changed = true;
                }
                return changed;
            }
        }

        public static bool Restore(GameType game, string appDataRoot, string? documents = null, IFrameLimiter? limiter = null)
        {
            lock (Gate)
            {
                if (Executable(game) == null || Load(game, appDataRoot) is not { } state) return false;
                Undo(game, appDataRoot, state, documents, limiter ?? new NvidiaFrameLimiter());
                return true;
            }
        }

        // Önce oyunun kendi eşitlemesi geri gelir, sınır en son kalkar.
        private static void Undo(GameType game, string root, Saved state, string? documents, IFrameLimiter? limiter)
        {
            if (GraphicsTuner.FileFor(game, documents) is { } prefs)
                foreach (string file in IniFiles(prefs))
                    if (state.Intervals.TryGetValue(Path.GetFileName(file), out var value))
                    {
                        var ini = IniText.Load(file);
                        ini.Set("Display", "iPresentInterval", value);
                        ini.Save(file);
                    }
            limiter?.Write(Executable(game)!, state.Limit);
            File.Delete(StateFile(game, root));
        }

        // Aynı satır hem ana dosyada hem ayar dosyasında bulunabilir.
        private static IEnumerable<string> IniFiles(string prefs) => new[] { prefs, prefs.Replace("Prefs.ini", ".ini", StringComparison.OrdinalIgnoreCase) }.Distinct().Where(File.Exists);

        private static string StateFile(GameType game, string root) => Path.Combine(root, "Performans", game.ToString(), "kare.json");
        private static Saved? Load(GameType game, string root)
        {
            try { return IsActive(game, root) ? JsonSerializer.Deserialize<Saved>(File.ReadAllText(StateFile(game, root))) : null; }
            catch (JsonException) { return null; }
        }
        private static void Save(GameType game, string root, Saved state)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StateFile(game, root))!);
            File.WriteAllText(StateFile(game, root), JsonSerializer.Serialize(state));
        }
    }

    /// <summary>NVIDIA sürücüsündeki oyun profilinin "En yüksek kare hızı" satırı; NVIDIA App'te görülen ayarın aynısı.</summary>
    [SupportedOSPlatform("windows")]
    internal sealed class NvidiaFrameLimiter : IFrameLimiter
    {
        private const uint FrameLimit = 0x10835002;
        private const int SettingSize = 12320, ApplicationSize = 20492, Missing = -160;

        public uint? Read(string executable)
        {
            uint? result = null;
            Open(executable, (session, profile) => { int r = Get(session, profile, out uint v); result = r == 0 ? v : r == Missing ? 0 : null; return r == 0 || r == Missing; });
            return result;
        }

        public bool Write(string executable, uint limit) => Open(executable, (session, profile) =>
        {
            int r;
            if (limit == 0) r = Method<Delete>(0xE4A26362)(session, profile, FrameLimit) is var d && d == Missing ? 0 : d;
            else r = WithBuffer(SettingSize, 1, p =>
            {
                Marshal.WriteInt32(p, 4100, unchecked((int)FrameLimit)); // ayar numarası; tür (4104) 0 = sayı
                Marshal.WriteInt32(p, 8220, (int)limit);
                return Method<Set>(0x577DD202)(session, profile, p);
            });
            return r == 0 && Method<Session>(0xFCBC7E14)(session) == 0;
        });

        private static int Get(IntPtr session, IntPtr profile, out uint value)
        {
            uint read = 0;
            int r = WithBuffer(SettingSize, 1, p =>
            {
                uint x = 0;
                int code = Method<GetSetting>(0x73BF8338)(session, profile, FrameLimit, p, ref x);
                if (code == 0) read = (uint)Marshal.ReadInt32(p, 8220);
                return code;
            });
            value = read;
            return r;
        }

        private static bool Open(string executable, Func<IntPtr, IntPtr, bool> work)
        {
            try
            {
                if (Method<Start>(0x0150E828)() != 0 || Method<Create>(0x0694D52E)(out IntPtr session) != 0) return false;
                try
                {
                    if (Method<Session>(0x375DBD6B)(session) != 0) return false;
                    IntPtr profile = IntPtr.Zero;
                    int found = WithBuffer(ApplicationSize, 4, app => WithBuffer(4096, 0, name =>
                    {
                        Marshal.Copy(executable.ToCharArray(), 0, name, executable.Length);
                        return Method<Find>(0xEEE566B2)(session, name, out profile, app);
                    }));
                    return found == 0 && work(session, profile);
                }
                finally { Method<Session>(0xDAD9CFF8)(session); }
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) { return false; }
        }

        private static int WithBuffer(int size, int version, Func<IntPtr, int> work)
        {
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.Copy(new byte[size], 0, p, size);
                if (version > 0) Marshal.WriteInt32(p, size | version << 16);
                return work(p);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        private static T Method<T>(uint id) where T : Delegate =>
            QueryInterface(id) is var p && p != IntPtr.Zero ? Marshal.GetDelegateForFunctionPointer<T>(p) : throw new EntryPointNotFoundException();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Start();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Create(out IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Session(IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Find(IntPtr session, IntPtr name, out IntPtr profile, IntPtr application);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int GetSetting(IntPtr session, IntPtr profile, uint id, IntPtr setting, ref uint reserved);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Set(IntPtr session, IntPtr profile, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Delete(IntPtr session, IntPtr profile, uint id);
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr QueryInterface(uint id);
    }
}
