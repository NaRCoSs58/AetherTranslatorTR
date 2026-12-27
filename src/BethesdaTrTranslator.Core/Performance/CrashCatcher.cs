using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Oyunun kötü bitişi. Kind: "çöktü" ya da "dondu". Module: hatanın olduğu dosya (biliniyorsa).</summary>
    public sealed record CrashRecord(DateTime When, string Kind, uint Code, string Module, List<string> Calls, double Minutes, List<string> NewMods);

    /// <summary>
    /// Oyunun çöktüğünü ya da donduğunu fark edip kaydeder. Bir önceki oturum kötü bittiyse sonraki açılışta Windows'un hata
    /// ayıklama arayüzüyle hatanın hangi dosyada olduğunu da yakalar. Oyuna hiçbir şey yazmaz; çevrim içi oyunda çalışmaz.
    /// </summary>
    public sealed class CrashCatcher
    {
        private const uint AccessViolation = 0xC0000005;
        private readonly GameType _game;
        private readonly string _install, _root;
        private readonly int _pid;
        private readonly DateTime _started;
        private readonly CancellationTokenSource _stop = new();
        private CrashRecord? _fault;

        public static bool Supports(GameType game) => game is GameType.SkyrimSE or GameType.Fallout4 or GameType.FalloutNV or GameType.Fallout3;
        public Task<CrashRecord?> Result { get; }

        private CrashCatcher(GameType game, string install, string appDataRoot, int pid)
        {
            (_game, _install, _root, _pid, _started) = (game, install, appDataRoot, pid, DateTime.Now);
            Result = Task.Run(WatchAsync);
        }

        public static CrashCatcher? Start(GameType game, string install, string appDataRoot, int pid) => Supports(game) ? new(game, install, appDataRoot, pid) : null;

        public void Stop() => _stop.Cancel();

        private static string Folder(GameType game, string appDataRoot) => Path.Combine(appDataRoot, "Cokmeler", game.ToString());

        public static CrashRecord? Latest(GameType game, string appDataRoot)
        {
            try
            {
                string dir = Folder(game, appDataRoot);
                string? file = Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*.json").Max() : null;
                return file == null ? null : JsonSerializer.Deserialize<CrashRecord>(File.ReadAllText(file));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
        }

        private static string GoodFile(GameType game, string appDataRoot) => Path.Combine(Folder(game, appDataRoot), "son_iyi.txt");

        /// <summary>Son sorunsuz oturumun bitişi (en az 5 dakika oynanmış ve kendisi kapanmış).</summary>
        public static DateTime? LastGood(GameType game, string appDataRoot) =>
            File.Exists(GoodFile(game, appDataRoot)) ? File.GetLastWriteTime(GoodFile(game, appDataRoot)) : null;

        private async Task<CrashRecord?> WatchAsync()
        {
            IntPtr process = OpenProcess(0x100400, false, _pid); // bekleme ve bilgi okuma
            if (process == IntPtr.Zero) return null;
            CrashRecord? found = null;
            try
            {
                bool armed = Latest(_game, _root) is { } last && last.When > (LastGood(_game, _root) ?? DateTime.MinValue);
                if (armed) new Thread(Debug) { IsBackground = true, Name = "Çökme yakalayıcı" }.Start();
                int hung = 0;
                while (!_stop.IsCancellationRequested)
                {
                    if (WaitForSingleObject(process, 0) == 0)
                    {
                        GetExitCodeProcess(process, out uint code);
                        double minutes = (DateTime.Now - _started).TotalMinutes;
                        if (code >= 0xC0000000)
                        {
                            await Task.Delay(300);
                            found = (_fault ?? New("çöktü", code)) with { Minutes = minutes };
                        }
                        else if (found == null && code == 0 && minutes >= 5)
                        {
                            Directory.CreateDirectory(Folder(_game, _root));
                            File.WriteAllText(GoodFile(_game, _root), DateTime.Now.ToString("s"));
                        }
                        break;
                    }
                    hung = Hung() ? hung + 1 : 0;
                    if (hung == 30 && found == null) found = New("dondu", 0) with { Minutes = (DateTime.Now - _started).TotalMinutes };
                    if (hung == 0 && found is { Kind: "dondu" }) found = null; // uzun yükleme bitti, oyun düzeldi
                    await Task.Delay(1000);
                }
                if (found != null)
                {
                    Directory.CreateDirectory(Folder(_game, _root));
                    File.WriteAllText(Path.Combine(Folder(_game, _root), $"{found.When:yyyyMMdd_HHmmss}.json"),
                        JsonSerializer.Serialize(found, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                }
                return found;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return found; }
            finally { CloseHandle(process); _stop.Cancel(); }
        }

        private CrashRecord New(string kind, uint code, string module = "", List<string>? calls = null) =>
            new(DateTime.Now, kind, code, module, calls ?? new(), 0, NewMods(_game, _install, LastGood(_game, _root)));

        /// <summary>Son sorunsuz oturumdan (bilinmiyorsa son 3 günden) sonra eklenen eklentiler ve script extender dosyaları.</summary>
        internal static List<string> NewMods(GameType game, string install, DateTime? since)
        {
            DateTime from = since ?? DateTime.Now.AddDays(-3);
            string data = Path.Combine(install, "Data");
            string se = game switch { GameType.SkyrimSE => "SKSE", GameType.Fallout4 => "F4SE", GameType.FalloutNV => "NVSE", _ => "FOSE" };
            IEnumerable<string> Files(string dir, params string[] ext) => !Directory.Exists(dir) ? Array.Empty<string>()
                : Directory.EnumerateFiles(dir).Where(f => ext.Contains(Path.GetExtension(f).ToLowerInvariant()));
            // Vortex dosyayı aynı içerikle yeniden bağlayınca yalnız oluşturma zamanı değişir; eklenen mod da böyle görünür.
            return Files(data, ".esp", ".esm", ".esl").Concat(Files(Path.Combine(data, se, "Plugins"), ".dll"))
                .Select(f => new FileInfo(f)).Where(f => f.CreationTime > from).OrderByDescending(f => f.CreationTime).Select(f => f.Name).ToList();
        }

        /// <summary>Kullanıcıya gösterilecek açıklama. Kesin olmayan şey kesinmiş gibi yazılmaz.</summary>
        public static ModProblem Explain(CrashRecord r)
        {
            string what = r.Kind == "dondu" ? "Oyun yanıt vermeyi kesti." : "Oyun kendiliğinden kapandı.";
            string after = r.Minutes < 1 ? "Açıldıktan hemen sonra oldu." : $"Açıldıktan {Math.Round(r.Minutes)} dakika sonra oldu.";
            bool dll = r.Module.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && !ModDoctor.IsSystemFile(r.Module);
            var calls = r.Calls.Where(c => !ModDoctor.IsSystemFile(c) && c.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
            string where = dll ? $"Hata {r.Module} dosyasında oluştu; önce bu dosyanın modunu kapatıp dene."
                : calls.Count > 0 ? $"Hata sırasında çalışan mod dosyaları: {string.Join(", ", calls)}. Kesin kanıt değildir."
                : r.Module.Length > 0 ? $"Hata oyunun kendi dosyasında ({r.Module}) oluştu; bozuk veriyi bir mod vermiş olabilir."
                : "Hatanın yeri henüz bilinmiyor; oyunu bir daha açtığında program yakalamayı dener.";
            string fresh = r.NewMods.Count > 0 ? $" Son sorunsuz oyundan sonra eklenenler: {string.Join(", ", r.NewMods.Take(6))}{(r.NewMods.Count > 6 ? $" ve {r.NewMods.Count - 6} dosya daha" : "")}." : "";
            return new(ProblemLevel.Warning, $"{(r.Kind == "dondu" ? "Son donma" : "Son çökme")}: {r.When:dd.MM.yyyy HH:mm}", $"{what} {after} {where}{fresh}");
        }

        private bool Hung()
        {
            bool hung = false;
            EnumWindows((w, _) =>
            {
                GetWindowThreadProcessId(w, out int owner);
                if (owner != _pid || !IsWindowVisible(w)) return true;
                hung = IsHungAppWindow(w);
                return !hung;
            }, IntPtr.Zero);
            return hung;
        }

        // ---- Hatanın yerini yakalama ----

        private void Debug()
        {
            // Oyun kendi korumasını açılışta denetler; ana menü gelene kadar beklenir.
            if (_stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(15)) || !DebugActiveProcess(_pid)) return;
            DebugSetProcessKillOnExit(false); // program kapanırsa oyun açık kalır
            IntPtr process = OpenProcess(0x410, false, _pid);
            var e = Marshal.AllocHGlobal(256);
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    if (!WaitForDebugEvent(e, 500)) continue;
                    int kind = Marshal.ReadInt32(e), pid = Marshal.ReadInt32(e, 4), thread = Marshal.ReadInt32(e, 8);
                    uint answer = 0x00010002; // DBG_CONTINUE
                    if (kind == 1)
                    {
                        uint code = (uint)Marshal.ReadInt32(e, 16);
                        bool first = Marshal.ReadInt32(e, 16 + 152) != 0;
                        bool pause = code is 0x80000003 or 0x4000001F; // bağlanınca Windows'un kendi durdurması (64 ve 32 bit)
                        if (!pause) answer = 0x80010001; // oyunun kendi hata yakalayıcısına bırakılır
                        // Erişim hatası bazen yakalanıp geçilir; son görülen saklanır, yalnız oyun kapanırsa yazılır.
                        if (code is AccessViolation or 0xC000001D or 0xC00000FD or 0xC0000374 or 0xC0000094 || !first && !pause)
                        {
                            var (module, calls) = Where(process, thread, (ulong)Marshal.ReadInt64(e, 32));
                            _fault = New("çöktü", code, module, calls);
                        }
                    }
                    else if (kind is 3 or 6 && Marshal.ReadIntPtr(e, 16) is var file && file != IntPtr.Zero) CloseHandle(file);
                    ContinueDebugEvent(pid, thread, answer);
                    if (kind == 5) return;
                }
                DebugActiveProcessStop(_pid);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OverflowException) { DebugActiveProcessStop(_pid); }
            finally { Marshal.FreeHGlobal(e); if (process != IntPtr.Zero) CloseHandle(process); }
        }

        /// <summary>Adresin dosyası ve iş parçacığının yığınında geçen dosyalar (yakından uzağa).</summary>
        private static (string Module, List<string> Calls) Where(IntPtr process, int thread, ulong address)
        {
            var modules = new List<(ulong From, ulong To, string Name)>();
            var handles = new IntPtr[2048];
            if (EnumProcessModulesEx(process, handles, handles.Length * IntPtr.Size, out int size, 3))
                foreach (IntPtr m in handles.Take(Math.Min(handles.Length, size / IntPtr.Size)))
                {
                    var name = new StringBuilder(260);
                    if (GetModuleBaseName(process, m, name, 260) > 0 && GetModuleInformation(process, m, out var info, Marshal.SizeOf<ModuleInfo>()))
                        modules.Add(((ulong)m, (ulong)m + info.Size, name.ToString()));
                }
            string Name(ulong a) => modules.FirstOrDefault(m => a >= m.From && a < m.To).Name ?? string.Empty;
            var calls = new List<string>();
            IntPtr t = OpenThread(0x48, false, thread), raw = Marshal.AllocHGlobal(1232 + 16);
            try
            {
                IntPtr context = (IntPtr)(((long)raw + 15) & ~15L); // CONTEXT 16 bayta hizalı olmalı
                Marshal.WriteInt32(context, 48, 0x10000B);
                var stack = new byte[0x4000];
                if (t != IntPtr.Zero && Environment.Is64BitProcess && GetThreadContext(t, context))
                    for (int want = stack.Length; want >= 0x400; want /= 2)
                    {
                        if (!ReadProcessMemory(process, (IntPtr)Marshal.ReadInt64(context, 152), stack, want, out _)) continue;
                        for (int i = 0; i + 8 <= want; i += 8)
                            if (Name(BitConverter.ToUInt64(stack, i)) is { Length: > 0 } n && !calls.Contains(n)) calls.Add(n);
                        break;
                    }
            }
            finally { Marshal.FreeHGlobal(raw); if (t != IntPtr.Zero) CloseHandle(t); }
            return (Name(address), calls);
        }

        [StructLayout(LayoutKind.Sequential)] private struct ModuleInfo { public IntPtr Base; public uint Size; public IntPtr Entry; }
        private delegate bool WindowSeen(IntPtr window, IntPtr data);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(int access, bool inherit, int thread);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint wait);
        [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("kernel32.dll")] private static extern bool DebugActiveProcess(int pid);
        [DllImport("kernel32.dll")] private static extern bool DebugActiveProcessStop(int pid);
        [DllImport("kernel32.dll")] private static extern bool DebugSetProcessKillOnExit(bool kill);
        [DllImport("kernel32.dll")] private static extern bool WaitForDebugEvent(IntPtr e, uint wait);
        [DllImport("kernel32.dll")] private static extern bool ContinueDebugEvent(int pid, int thread, uint status);
        [DllImport("kernel32.dll")] private static extern bool GetThreadContext(IntPtr thread, IntPtr context);
        [DllImport("kernel32.dll")] private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, nint size, out nint read);
        [DllImport("psapi.dll")] private static extern bool EnumProcessModulesEx(IntPtr process, IntPtr[] modules, int size, out int needed, int filter);
        [DllImport("psapi.dll", CharSet = CharSet.Unicode, EntryPoint = "GetModuleBaseNameW")] private static extern int GetModuleBaseName(IntPtr process, IntPtr module, StringBuilder name, int size);
        [DllImport("psapi.dll")] private static extern bool GetModuleInformation(IntPtr process, IntPtr module, out ModuleInfo info, int size);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowSeen seen, IntPtr data);
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr window);
    }
}
