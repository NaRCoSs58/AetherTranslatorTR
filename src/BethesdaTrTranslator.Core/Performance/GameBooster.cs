using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Oyun açıkken geçici destek. Değiştirmeden önce eski değer diske yazılır; program kapansa ya da bilgisayar yeniden başlasa da
    /// sonraki açılışta geri konur. Hiçbir program kapatılmaz, oyunun içine kod sokulmaz.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class GameBooster
    {
        private static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        private static readonly string[] Background = { "chrome", "msedge", "firefox", "opera", "brave", "steamwebhelper", "EpicWebHelper", "OneDrive", "Vortex" };

        private sealed class State
        {
            public Guid? PowerPlan { get; set; }
            public List<Lowered> Processes { get; set; } = new();
        }
        private sealed record Lowered(int Id, long Start, ProcessPriorityClass Priority);
        private sealed record RegistryValue(string Key, string Name, string Kind, string? Value);

        private readonly string _state, _windows;
        public GameBooster(string appDataRoot)
        {
            string root = Path.Combine(appDataRoot, "Performans");
            _state = Path.Combine(root, "destek.json");
            _windows = Path.Combine(root, "windows.json");
        }

        public bool IsActive => File.Exists(_state);

        /// <summary>Oyun açılınca. Fallout 76'nın işlemine dokunulmaz; yalnız güç planı ve arka plan programları ayarlanır.</summary>
        public List<string> Start(GameType game, int processId)
        {
            var done = new List<string>();
            if (IsActive) return done;
            var state = new State();
            if (GetSystemPowerStatus(out var power) && power.AcLine != 0 && PowerGetActiveScheme(IntPtr.Zero, out IntPtr p) == 0)
            {
                Guid active = Marshal.PtrToStructure<Guid>(p);
                LocalFree(p);
                if (active != HighPerformance && HasPlan(HighPerformance)) state.PowerPlan = active;
            }
            var targets = new List<(Process Process, ProcessPriorityClass To)>();
            if (game != GameType.Fallout76) try { targets.Add((Process.GetProcessById(processId), ProcessPriorityClass.AboveNormal)); } catch (ArgumentException) { }
            targets.AddRange(Background.SelectMany(Process.GetProcessesByName).Select(b => (b, ProcessPriorityClass.BelowNormal)));
            var ready = new List<(Process Process, ProcessPriorityClass To)>();
            foreach (var t in targets)
                try
                {
                    if (t.Process.PriorityClass != ProcessPriorityClass.Normal) continue; // birinin bilerek ayarladığı öncelik kalır
                    state.Processes.Add(new Lowered(t.Process.Id, t.Process.StartTime.Ticks, ProcessPriorityClass.Normal));
                    ready.Add(t);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            Save(_state, state);
            if (state.PowerPlan != null) { Guid high = HighPerformance; if (PowerSetActiveScheme(IntPtr.Zero, ref high) == 0) done.Add("güç planı yüksek performans"); }
            int lowered = 0;
            foreach (var (process, to) in ready)
                try
                {
                    process.PriorityClass = to;
                    if (to == ProcessPriorityClass.AboveNormal) done.Add("oyunun önceliği yükseltildi"); else lowered++;
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            if (lowered > 0) done.Add($"{lowered} arka plan işlemi geri plana alındı");
            return done;
        }

        /// <summary>Oyun kapanınca ya da programın sonraki açılışında.</summary>
        public void Stop()
        {
            if (Load<State>(_state) is { } state)
            {
                if (state.PowerPlan is { } plan && PowerGetActiveScheme(IntPtr.Zero, out IntPtr p) == 0)
                {
                    Guid active = Marshal.PtrToStructure<Guid>(p);
                    LocalFree(p);
                    if (active == HighPerformance) _ = PowerSetActiveScheme(IntPtr.Zero, ref plan); // kullanıcı başka plan seçtiyse onunki kalır
                }
                foreach (var l in state.Processes)
                    try
                    {
                        using var process = Process.GetProcessById(l.Id);
                        if (process.StartTime.Ticks == l.Start) process.PriorityClass = l.Priority;
                    }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
            if (File.Exists(_state)) File.Delete(_state);
        }

        public bool WindowsApplied => File.Exists(_windows);

        /// <summary>Windows'un kullanıcıya ait oyun ayarları: Oyun Modu açık, arka plan kaydı kapalı, oyunlar güçlü kartta.</summary>
        public List<string> ApplyWindows(IEnumerable<string> gameExecutables, bool twoGpus)
        {
            var done = new List<string>();
            var wanted = new List<(string Key, string Name, object Value, string Text)>
            {
                (@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, "Oyun Modu açıldı"),
                (@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", 0, "arka planda sürekli kayıt kapatıldı"),
            };
            if (twoGpus)
                wanted.AddRange(gameExecutables.Select(e => (@"Software\Microsoft\DirectX\UserGpuPreferences", e, (object)"GpuPreference=2;", $"{Path.GetFileName(e)} güçlü ekran kartına alındı")));
            var old = Load<List<RegistryValue>>(_windows) ?? new();
            foreach (var w in wanted)
            {
                using var key = Registry.CurrentUser.CreateSubKey(w.Key);
                object? now = key.GetValue(w.Name);
                if (Equals(now?.ToString(), w.Value.ToString())) continue;
                if (!old.Any(o => o.Key == w.Key && o.Name == w.Name)) old.Add(new RegistryValue(w.Key, w.Name, now is int ? "sayı" : "yazı", now?.ToString()));
                Save(_windows, old);
                key.SetValue(w.Name, w.Value, w.Value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
                done.Add(w.Text);
            }
            return done;
        }

        public int RestoreWindows()
        {
            var old = Load<List<RegistryValue>>(_windows) ?? new();
            foreach (var o in old)
            {
                using var key = Registry.CurrentUser.CreateSubKey(o.Key);
                if (o.Value == null) key.DeleteValue(o.Name, false);
                else if (o.Kind == "sayı") key.SetValue(o.Name, int.Parse(o.Value), RegistryValueKind.DWord);
                else key.SetValue(o.Name, o.Value, RegistryValueKind.String);
            }
            if (File.Exists(_windows)) File.Delete(_windows);
            return old.Count;
        }

        private static bool HasPlan(Guid plan)
        {
            for (uint i = 0; ; i++)
            {
                uint size = 16;
                var b = new byte[16];
                if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, b, ref size) != 0) return false;
                if (new Guid(b) == plan) return true;
            }
        }

        private static void Save<T>(string file, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(value));
        }

        private static T? Load<T>(string file) where T : class
        {
            try { return File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllText(file)) : null; }
            catch (JsonException) { return null; }
        }

        [StructLayout(LayoutKind.Sequential)] private struct PowerStatus { public byte AcLine, Battery, Percent, Saver; public int Life, Full; }
        [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
        [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr p);
        [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] private static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr group, uint access, uint index, byte[] buffer, ref uint size);
    }
}
