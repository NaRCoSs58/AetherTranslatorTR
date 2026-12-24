using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Bir andaki kullanım değerleri. Kartın sürücüsü vermiyorsa değer null olur, uydurulmaz.</summary>
    public sealed record LoadSample(double Cpu, double? CpuMhz, long MemoryUsed, long MemoryTotal, double? Gpu, double? GpuGame, long? VideoMemoryUsed,
        double? GpuTemperature, double? GpuMhz, double? GpuPower, int? FanRpm);

    /// <summary>
    /// Yönetici izni ve sürücü kurulumu gerektirmeyen canlı izleme. Ekran kartı değerleri, Görev Yöneticisi'nin de kullandığı
    /// Windows sayaçlarından (PDH ve D3DKMT) okunur; NVIDIA, AMD ve Intel'de aynıdır.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class LoadMonitor : IDisposable
    {
        private readonly HardwareInfo _hardware;
        private readonly IntPtr _query, _engine, _memory, _clock;
        private readonly string _luid;
        private uint _adapter;
        private ulong _idle, _total;

        public LoadMonitor(HardwareInfo hardware)
        {
            _hardware = hardware;
            long luid = hardware.MainGpu?.Luid ?? 0;
            _luid = $"luid_0x{(uint)(luid >> 32):x8}_0x{(uint)luid:x8}";
            if (PdhOpenQuery(null, IntPtr.Zero, out _query) == 0)
            {
                _ = PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _engine);
                _ = PdhAddEnglishCounter(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out _memory);
                _ = PdhAddEnglishCounter(_query, @"\Processor Information(_Total)\% Processor Performance", IntPtr.Zero, out _clock);
                _ = PdhCollectQueryData(_query);
            }
            if (hardware.MainGpu != null)
            {
                var open = new OpenAdapter { Luid = luid };
                if (D3DKMTOpenAdapterFromLuid(ref open) == 0) _adapter = open.Adapter;
            }
            CpuLoad();
        }

        /// <param name="gameProcess">Oyunun işlem numarası; yoksa 0.</param>
        public LoadSample Read(int gameProcess = 0)
        {
            var memory = new HardwareInfo.MemoryStatus { Length = (uint)Marshal.SizeOf<HardwareInfo.MemoryStatus>() };
            HardwareInfo.GlobalMemoryStatusEx(ref memory);
            double? gpu = null, game = null, clock = null;
            long? video = null;
            if (_query != IntPtr.Zero && PdhCollectQueryData(_query) == 0)
            {
                var engines = Values(_engine).Where(v => v.Name.Contains(_luid, StringComparison.OrdinalIgnoreCase)).ToList();
                if (engines.Count > 0)
                {
                    // Her motor (3B, kopya, video) ayrı dolar; kartın yükü en dolu motordur.
                    gpu = Math.Min(100, engines.GroupBy(v => Regex.Match(v.Name, @"_eng_(\d+)").Value).Max(g => g.Sum(v => v.Value)));
                    if (gameProcess > 0) game = Math.Min(100, engines.Where(v => v.Name.StartsWith($"pid_{gameProcess}_", StringComparison.Ordinal)).Select(v => v.Value).DefaultIfEmpty().Max());
                }
                var used = Values(_memory).Where(v => v.Name.Contains(_luid, StringComparison.OrdinalIgnoreCase)).ToList();
                if (used.Count > 0) video = (long)used.Sum(v => v.Value);
                if (Values(_clock).FirstOrDefault() is { Name: not null } c && c.Value > 0) clock = _hardware.BaseMhz * c.Value / 100;
            }
            double? temperature = null, power = null, mhz = null;
            int? fan = null;
            if (Query(62, new AdapterPerf()) is { } a)
            {
                if (a.Temperature is > 0 and < 1500) temperature = a.Temperature / 10.0;
                if (a.Power is > 0 and <= 2000) power = a.Power / 10.0;
                if (a.Fan is > 0 and < 20000) fan = (int)a.Fan;
            }
            if (Query(61, new NodePerf()) is { Frequency: > 0 } n) mhz = n.Frequency / 1e6;
            return new LoadSample(CpuLoad(), clock, (long)(memory.TotalPhysical - memory.AvailablePhysical), (long)memory.TotalPhysical, gpu, game, video, temperature, mhz, power, fan);
        }

        private double CpuLoad()
        {
            GetSystemTimes(out ulong idle, out ulong kernel, out ulong user); // çekirdek süresi boş süreyi de içerir
            ulong total = kernel + user, dt = total - _total, di = idle - _idle;
            _total = total; _idle = idle;
            return dt == 0 ? 0 : Math.Clamp(100.0 * (dt - Math.Min(di, dt)) / dt, 0, 100);
        }

        private T? Query<T>(int type, T data) where T : struct
        {
            if (_adapter == 0) return null;
            int size = Marshal.SizeOf<T>();
            IntPtr p = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(data, p, false);
                var q = new QueryAdapter { Adapter = _adapter, Type = type, Data = p, Size = (uint)size };
                return D3DKMTQueryAdapterInfo(ref q) == 0 ? Marshal.PtrToStructure<T>(p) : null;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        private static List<(string Name, double Value)> Values(IntPtr counter)
        {
            var list = new List<(string, double)>();
            uint size = 0;
            if (counter == IntPtr.Zero || PdhGetFormattedCounterArray(counter, 0x200 | 0x8000, ref size, out _, IntPtr.Zero) != 0x800007D2) return list;
            IntPtr p = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(counter, 0x200 | 0x8000, ref size, out uint count, p) != 0) return list;
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = p + i * 24; // ad (8), durum (4+4), değer (8)
                    if ((uint)Marshal.ReadInt32(item, 8) > 1) continue;
                    list.Add((Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? string.Empty, BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16))));
                }
            }
            finally { Marshal.FreeHGlobal(p); }
            return list;
        }

        public void Dispose()
        {
            if (_query != IntPtr.Zero) _ = PdhCloseQuery(_query);
            if (_adapter != 0) { _ = D3DKMTCloseAdapter(ref _adapter); _adapter = 0; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)] private struct OpenAdapter { public long Luid; public uint Adapter; }
        [StructLayout(LayoutKind.Sequential)] private struct QueryAdapter { public uint Adapter; public int Type; public IntPtr Data; public uint Size; }
        [StructLayout(LayoutKind.Sequential)]
        private struct AdapterPerf
        {
            public uint Index;
            public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOc, MemoryBandwidth, PcieBandwidth;
            public uint Fan, Power, Temperature;
            public byte PowerOverride;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct NodePerf
        {
            public uint Node, Index;
            public ulong Frequency, MaxFrequency, MaxFrequencyOc;
            public uint Voltage, VoltageMax, VoltageMaxOc;
            public ulong Latency;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")] private static extern uint PdhOpenQuery(string? source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")] private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")] private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr items);
        [DllImport("gdi32.dll")] private static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapter data);
        [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(ref uint adapter);
        [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapter data);
        [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    }
}
