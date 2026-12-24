using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace BethesdaTrTranslator.Core.Performance
{
    public sealed record FrameStats(double Fps, double Low1, double FrameMs);

    /// <summary>Son karelerin zamanından ortalama ve en yavaş %1'lik dilimin hızını hesaplar.</summary>
    public sealed class FrameCounter
    {
        private readonly Queue<double> _times = new();
        public void Add(double seconds)
        {
            _times.Enqueue(seconds);
            while (_times.Count > 1 && seconds - _times.Peek() > 10) _times.Dequeue();
        }

        public FrameStats? Read(double now)
        {
            var t = _times.ToArray();
            if (t.Length < 5 || now - t[^1] > 2) return null;
            var recent = t.Where(x => t[^1] - x <= 1).ToArray();
            double fps = recent.Length > 1 ? (recent.Length - 1) / (recent[^1] - recent[0]) : 0;
            var gaps = t.Skip(1).Zip(t, (b, a) => b - a).OrderByDescending(g => g).ToArray();
            double low = 1 / gaps.Take(Math.Max(1, gaps.Length / 100)).Average();
            return new FrameStats(fps, Math.Min(low, fps), fps > 0 ? 1000 / fps : 0);
        }
    }

    /// <summary>
    /// Kare sayacı (PresentMon'un yöntemi): Windows'un kendi olay izleme kaydından (ETW) ekrana gönderilen kareler sayılır.
    /// Oyuna kod sokulmaz. Windows bu kaydı yalnız yöneticiye açtığı için ayrı ve küçük bir yardımcı işlem yükseltilmiş çalışır.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class FrameTrace
    {
        public const string Argument = "--kare-sayaci";
        private const string Session = "AetherTranslatorTR-Kare";
        private static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), D3d9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");

        /// <summary>Yardımcı işlemin gövdesi: saniyede iki kez "işlem fps düşük ms" satırları yazar; ana program kapanınca biter.</summary>
        public static int RunHelper(string pipeName, int parent)
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
            pipe.Connect(10000);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
            var counters = new Dictionary<int, FrameCounter>();
            double frequency = Stopwatch.Frequency;
            StopSession();
            IntPtr properties = Properties();
            ulong session = 0, trace = 0;
            EventCallback callback = record =>
            {
                int id = (ushort)Marshal.ReadInt16(record, 40);
                Guid provider = Marshal.PtrToStructure<Guid>(record + 24);
                if (!(provider == Dxgi ? id is 42 or 55 : provider == D3d9 && id == 1)) return;
                int process = Marshal.ReadInt32(record, 12);
                lock (counters)
                {
                    if (!counters.TryGetValue(process, out var c)) counters[process] = c = new FrameCounter();
                    c.Add(Marshal.ReadInt64(record, 16) / frequency);
                }
            };
            try
            {
                uint error = StartTrace(out session, Session, properties);
                if (error != 0) { writer.WriteLine($"HATA {error}"); return 1; }
                foreach (var (provider, ids) in new[] { (Dxgi, new ushort[] { 42, 55 }), (D3d9, new ushort[] { 1 }) }) Enable(session, provider, ids);
                IntPtr log = Marshal.AllocHGlobal(448), name = Marshal.StringToHGlobalUni(Session);
                Marshal.Copy(new byte[448], 0, log, 448);
                Marshal.WriteIntPtr(log, 8, name);
                Marshal.WriteInt32(log, 28, 0x100 | 0x1000 | 0x10000000); // gerçek zamanlı, ham zaman, yeni kayıt biçimi
                Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(callback));
                trace = OpenTrace(log);
                if (trace == ulong.MaxValue) { writer.WriteLine($"HATA {Marshal.GetLastWin32Error()}"); return 1; }
                var handles = new[] { trace };
                var pump = new Thread(() => ProcessTrace(handles, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true };
                pump.Start();
                while (true)
                {
                    Thread.Sleep(500);
                    try { using var p = Process.GetProcessById(parent); if (p.HasExited) return 0; } catch (ArgumentException) { return 0; }
                    double now = Stopwatch.GetTimestamp() / frequency;
                    var line = new StringBuilder("K");
                    lock (counters)
                        foreach (var (process, c) in counters.ToArray())
                        {
                            if (c.Read(now) is { } s) line.Append(FormattableString.Invariant($" {process}:{s.Fps:0.0}:{s.Low1:0.0}:{s.FrameMs:0.00}"));
                        }
                    writer.WriteLine(line.ToString());
                }
            }
            catch (IOException) { return 0; } // ana program boruyu kapattı
            finally
            {
                if (trace != 0 && trace != ulong.MaxValue) _ = CloseTrace(trace);
                StopSession();
                Marshal.FreeHGlobal(properties);
                GC.KeepAlive(callback);
            }
        }

        public static Dictionary<int, FrameStats> Parse(string line)
        {
            var result = new Dictionary<int, FrameStats>();
            if (!line.StartsWith('K')) return result;
            foreach (string part in line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1))
            {
                var p = part.Split(':');
                var c = System.Globalization.CultureInfo.InvariantCulture;
                if (p.Length == 4 && int.TryParse(p[0], out int id) && double.TryParse(p[1], System.Globalization.NumberStyles.Float, c, out double fps) &&
                    double.TryParse(p[2], System.Globalization.NumberStyles.Float, c, out double low) && double.TryParse(p[3], System.Globalization.NumberStyles.Float, c, out double ms))
                    result[id] = new FrameStats(fps, low, ms);
            }
            return result;
        }

        private static IntPtr Properties()
        {
            const int size = 120 + 512;
            IntPtr p = Marshal.AllocHGlobal(size);
            Marshal.Copy(new byte[size], 0, p, size);
            Marshal.WriteInt32(p, 0, size);
            Marshal.WriteInt32(p, 40, 1); // zaman kaynağı: QPC
            Marshal.WriteInt32(p, 44, 0x20000);
            Marshal.WriteInt32(p, 48, 64);
            Marshal.WriteInt32(p, 64, 0x100); // gerçek zamanlı
            Marshal.WriteInt32(p, 68, 1);
            Marshal.WriteInt32(p, 116, 120);
            return p;
        }

        private static void StopSession()
        {
            IntPtr p = Properties();
            try { _ = ControlTrace(0, Session, p, 1); } finally { Marshal.FreeHGlobal(p); }
        }

        // Yalnız kare olayları istenir; oyuna ve diske yük binmez.
        private static void Enable(ulong session, Guid provider, ushort[] ids)
        {
            IntPtr events = Marshal.AllocHGlobal(4 + ids.Length * 2), filter = Marshal.AllocHGlobal(16), parameters = Marshal.AllocHGlobal(48);
            try
            {
                Marshal.WriteByte(events, 0, 1); Marshal.WriteByte(events, 1, 0); Marshal.WriteInt16(events, 2, (short)ids.Length);
                for (int i = 0; i < ids.Length; i++) Marshal.WriteInt16(events, 4 + i * 2, (short)ids[i]);
                Marshal.WriteInt64(filter, 0, events.ToInt64()); Marshal.WriteInt32(filter, 8, 4 + ids.Length * 2); Marshal.WriteInt32(filter, 12, unchecked((int)0x80000200));
                Marshal.Copy(new byte[48], 0, parameters, 48);
                Marshal.WriteInt32(parameters, 0, 2); Marshal.WriteIntPtr(parameters, 32, filter); Marshal.WriteInt32(parameters, 40, 1);
                _ = EnableTraceEx2(session, ref provider, 1, 4, 0, 0, 0, parameters);
            }
            finally { Marshal.FreeHGlobal(events); Marshal.FreeHGlobal(filter); Marshal.FreeHGlobal(parameters); }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate void EventCallback(IntPtr record);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")] private static extern uint StartTrace(out ulong session, string name, IntPtr properties);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")] private static extern uint ControlTrace(ulong session, string name, IntPtr properties, uint code);
        [DllImport("advapi32.dll")] private static extern uint EnableTraceEx2(ulong session, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr parameters);
        [DllImport("advapi32.dll", SetLastError = true, EntryPoint = "OpenTraceW")] private static extern ulong OpenTrace(IntPtr log);
        [DllImport("advapi32.dll")] private static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);
        [DllImport("advapi32.dll")] private static extern uint CloseTrace(ulong trace);
    }
}

