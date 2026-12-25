using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace BethesdaTrTranslator.Core.Performance
{
    public sealed record GpuInfo(string Name, uint VendorId, long VideoMemory, long Luid, string DriverVersion)
    {
        /// <summary>Sürücünün çıkış tarihi; okunamazsa boş.</summary>
        public DateTime? DriverDate { get; init; }
        public string Vendor => VendorId switch { 0x10DE => "NVIDIA", 0x1002 or 0x1022 => "AMD", 0x8086 => "Intel", _ => "Diğer" };
        /// <summary>Paylaşımlı belleği kullanan işlemci içi ekran birimi.</summary>
        public bool IsIntegrated => VideoMemory < 1L << 30 || VendorId == 0x8086 && !Name.Contains("Arc", StringComparison.OrdinalIgnoreCase);
    }

    public sealed record MemoryModule(long Size, int SpeedMhz);

    /// <summary>0 = giriş, 1 = orta, 2 = iyi, 3 = üst. Yeni oyunlar bu basamağı, eski oyunlar GameNeeds içindeki kendi eşiğini kullanır.</summary>
    public sealed class HardwareInfo
    {
        public string Processor { get; init; } = string.Empty;
        public int Cores { get; init; }
        public int Threads { get; init; }
        public int BaseMhz { get; init; }
        public long Memory { get; init; }
        public IReadOnlyList<MemoryModule> Modules { get; init; } = Array.Empty<MemoryModule>();
        public IReadOnlyList<GpuInfo> Gpus { get; init; } = Array.Empty<GpuInfo>();
        public int ScreenWidth { get; init; }
        public int ScreenHeight { get; init; }
        public int RefreshRate { get; init; }
        public string Windows { get; init; } = string.Empty;

        /// <summary>Oyunların kullanması gereken kart: ayrık ve belleği en büyük olan.</summary>
        public GpuInfo? MainGpu => Gpus.OrderBy(g => g.IsIntegrated).ThenByDescending(g => g.VideoMemory).FirstOrDefault();
        public bool HasTwoGpus => Gpus.Any(g => g.IsIntegrated) && Gpus.Any(g => !g.IsIntegrated);

        public bool Is4K => ScreenWidth * (long)ScreenHeight > 3000L * 1600;
        public int GpuLevel => GpuTier(MainGpu) is > 0 and var gpu && Is4K ? gpu - 1 : GpuTier(MainGpu); // 4K ekran kartı bir basamak yorar
        public int CpuLevel => Cores >= 6 ? 3 : Cores >= 4 ? 2 : 1;
        public int MemoryLevel => Memory >= 15L << 30 ? 3 : Memory >= 7L << 30 ? 1 : 0;
        public int Tier => Math.Min(GpuLevel, Math.Min(CpuLevel, MemoryLevel));

        /// <summary>Kartın GraphicsTuner.CardList içindeki sırası.</summary>
        public static int LevelOf(GpuInfo? gpu) => GpuTier(gpu);

        internal static int GpuTier(GpuInfo? g)
        {
            if (g == null || g.IsIntegrated) return 0;
            double gb = g.VideoMemory / (double)(1L << 30);
            int tier = gb >= 9.5 ? 3 : gb >= 7.5 ? 2 : gb >= 3.5 ? 1 : 0;
            var m = Regex.Match(g.Name, @"(RTX|GTX|RX)\s*(\d{3,4})", RegexOptions.IgnoreCase);
            if (!m.Success) return tier;
            int n = int.Parse(m.Groups[2].Value);
            bool rtx = m.Groups[1].Value.Equals("RTX", StringComparison.OrdinalIgnoreCase), rx = m.Groups[1].Value.Equals("RX", StringComparison.OrdinalIgnoreCase);
            // Belleği çok ama yongası eski ya da belleği az ama yongası güçlü kartlar düzeltilir.
            if (rtx && n % 100 >= 70 && tier < 2) tier = 2;
            if (rtx && n >= 3000 && tier == 0) tier = 1;
            if (!rtx && !rx && n < 1000 && tier > 1) tier = 1;
            if (rx && n is >= 400 and < 600 && tier > 1) tier = 1;
            return tier;
        }

        [SupportedOSPlatform("windows")]
        public static HardwareInfo Detect()
        {
            using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            using var win = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            GlobalMemoryStatusEx(ref memory);
            var mode = new DevMode { dmSize = (ushort)Marshal.SizeOf<DevMode>() };
            EnumDisplaySettings(null, -1, ref mode);
            int build = Environment.OSVersion.Version.Build;
            return new HardwareInfo
            {
                Processor = Regex.Replace((cpu?.GetValue("ProcessorNameString") as string ?? string.Empty).Trim(), @"\s+", " "),
                BaseMhz = cpu?.GetValue("~MHz") as int? ?? 0,
                Cores = PhysicalCores(),
                Threads = Environment.ProcessorCount,
                Memory = (long)memory.TotalPhysical,
                Modules = ReadModules(),
                Gpus = ReadGpus(),
                ScreenWidth = (int)mode.dmPelsWidth, ScreenHeight = (int)mode.dmPelsHeight, RefreshRate = (int)mode.dmDisplayFrequency,
                Windows = $"Windows {(build >= 22000 ? 11 : 10)} {win?.GetValue("DisplayVersion")} ({build})"
            };
        }

        private static int PhysicalCores()
        {
            uint size = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref size);
            IntPtr p = Marshal.AllocHGlobal((int)size);
            try
            {
                if (!GetLogicalProcessorInformationEx(0, p, ref size)) return Environment.ProcessorCount;
                int cores = 0;
                for (int at = 0; at < size; cores++) at += Marshal.ReadInt32(p, at + 4);
                return cores;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        /// <summary>SMBIOS tablosundaki bellek yongaları (tür 17).</summary>
        private static List<MemoryModule> ReadModules()
        {
            var list = new List<MemoryModule>();
            uint size = GetSystemFirmwareTable(0x52534D42, 0, null, 0);
            if (size < 8) return list;
            var b = new byte[size];
            GetSystemFirmwareTable(0x52534D42, 0, b, size);
            for (int at = 8; at + 4 < b.Length;)
            {
                int type = b[at], length = b[at + 1];
                if (length < 4 || type == 127) break;
                if (type == 17 && length >= 0x17 && at + length <= b.Length)
                {
                    int raw = BitConverter.ToUInt16(b, at + 0x0C);
                    long bytes = raw == 0x7FFF && length >= 0x20 ? (long)(BitConverter.ToUInt32(b, at + 0x1C) & 0x7FFFFFFF) << 20
                        : (raw & 0x8000) != 0 ? (long)(raw & 0x7FFF) << 10 : raw == 0xFFFF ? 0 : (long)raw << 20;
                    int speed = length >= 0x22 ? BitConverter.ToUInt16(b, at + 0x20) : BitConverter.ToUInt16(b, at + 0x15);
                    if (bytes > 0) list.Add(new MemoryModule(bytes, speed));
                }
                at += length;
                while (at + 1 < b.Length && (b[at] != 0 || b[at + 1] != 0)) at++;
                at += 2;
            }
            return list;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumAdapters1(IntPtr self, uint index, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetDesc1(IntPtr self, out AdapterDesc desc);

        [SupportedOSPlatform("windows")]
        private static List<GpuInfo> ReadGpus()
        {
            var list = new List<GpuInfo>();
            Guid id = new("770aae78-f26f-4dba-a829-253c83d1b387");
            if (CreateDXGIFactory1(ref id, out IntPtr factory) < 0) return list;
            try
            {
                var next = Method<EnumAdapters1>(factory, 12);
                for (uint i = 0; next(factory, i, out IntPtr adapter) >= 0; i++)
                {
                    if (Method<GetDesc1>(adapter, 10)(adapter, out var d) >= 0 && (d.Flags & 2) == 0 && list.All(g => g.Luid != d.Luid)) // 2 = yazılım aygıtı
                        list.Add(new GpuInfo(d.Description.Trim(), d.VendorId, (long)(ulong)d.DedicatedVideoMemory, d.Luid, DriverOf(d.Description.Trim(), out var date)) { DriverDate = date });
                    Marshal.Release(adapter);
                }
            }
            finally { Marshal.Release(factory); }
            return list;
        }

        private static T Method<T>(IntPtr com, int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(com), slot * IntPtr.Size));

        [SupportedOSPlatform("windows")]
        private static string DriverOf(string name, out DateTime? date)
        {
            date = null;
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            foreach (string sub in root?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                if (!Regex.IsMatch(sub, @"^\d{4}$")) continue;
                try
                {
                    using var k = root!.OpenSubKey(sub);
                    if (!string.Equals(k?.GetValue("DriverDesc") as string, name, StringComparison.OrdinalIgnoreCase)) continue;
                    string version = k!.GetValue("DriverVersion") as string ?? string.Empty;
                    if (DateTime.TryParseExact(k.GetValue("DriverDate") as string, "M-d-yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)) date = d;
                    string digits = version.Replace(".", "");
                    // 32.0.16.2147 → 621.47: NVIDIA'nın kendi sürüm yazımı.
                    return name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) && digits.Length >= 5 ? $"{digits[^5..^2]}.{digits[^2..]}" : version;
                }
                catch (System.Security.SecurityException) { }
            }
            return string.Empty;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public long Luid; // yapı 8'e hizalıdır, LUID ile aynı yerleşim
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, Extended;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DevMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public uint dmFields;
            public int x, y;
            public uint orientation, fixedOutput;
            public short color, duplex, yRes, ttOption, collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency, a, b, c, d, e, f, g, h;
        }

        [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);
        [DllImport("kernel32.dll")] internal static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetLogicalProcessorInformationEx(int relation, IntPtr buffer, ref uint size);
        [DllImport("kernel32.dll")] private static extern uint GetSystemFirmwareTable(uint provider, uint id, byte[]? buffer, uint size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettings(string? device, int mode, ref DevMode result);
    }
}
