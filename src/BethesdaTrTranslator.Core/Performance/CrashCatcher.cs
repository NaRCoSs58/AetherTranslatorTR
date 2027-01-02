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
        private readonly GameType _game;
        private readonly string _install, _root;
        private readonly int _pid;
        private readonly DateTime _started;
        private readonly CancellationTokenSource _stop = new();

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
                int hung = 0;
                while (!_stop.IsCancellationRequested)
                {
                    if (WaitForSingleObject(process, 0) == 0)
                    {
                        GetExitCodeProcess(process, out uint code);
                        double minutes = (DateTime.Now - _started).TotalMinutes;
                        if (code >= 0xC0000000)
                        {
                            await Task.Delay(2500); // Windows kaydını yazsın
                            found = (FromWindows(code) ?? New("çöktü", code)) with { Minutes = minutes };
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
                : "Hatanın yeri bilinmiyor.";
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

        // ---- Hatanın yeri ----

        /// <summary>
        /// Çöken dosyayı Windows'un kendi kaydından okur. Oyuna hata ayıklayıcı olarak BAĞLANILMAZ: bağlıyken video oynatıcısı
        /// (bink2w64) iş parçacığına ad verirken 0x406D1388 atar ve oyun kapanır; 27.12-02.01 arası Fallout 4 böyle çöküyordu.
        /// </summary>
        private CrashRecord? FromWindows(uint exitCode)
        {
            try
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("wevtutil.exe",
                    "qe Application /c:10 /rd:true /f:xml \"/q:*[System[Provider[@Name='Application Error'] and TimeCreated[timediff(@SystemTime) <= 60000]]]\"")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
                if (p == null) return null;
                string xml = p.StandardOutput.ReadToEnd();
                p.WaitForExit(5000);
                return ModuleOf(xml, _pid) is { } hit ? New("çöktü", hit.Code == 0 ? exitCode : hit.Code, hit.Module) : null;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { return null; }
        }

        /// <summary>"Application Error" kayıtlarından bu sürecin çöken dosyasını ve hata kodunu bulur.</summary>
        internal static (string Module, uint Code)? ModuleOf(string eventsXml, int pid)
        {
            foreach (System.Text.RegularExpressions.Match e in System.Text.RegularExpressions.Regex.Matches(eventsXml, "<Event .*?</Event>", System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                var d = System.Text.RegularExpressions.Regex.Matches(e.Value, "<Data[^>]*>([^<]*)</Data>").Select(m => m.Groups[1].Value.Trim()).ToList();
                if (d.Count < 9 || !Hex(d[8], out uint owner) || owner != (uint)pid) continue;
                Hex(d[6], out uint code);
                return (d[3], code);
            }
            return null;
            static bool Hex(string s, out uint v) => uint.TryParse(s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? s[2..] : s, System.Globalization.NumberStyles.HexNumber, null, out v);
        }

        private delegate bool WindowSeen(IntPtr window, IntPtr data);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint wait);
        [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowSeen seen, IntPtr data);
        [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr window);
    }
}
