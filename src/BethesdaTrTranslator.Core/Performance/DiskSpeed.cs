using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Diskin gerçek yazma ve okuma hızı (MB/sn). Windows'un önbelleği atlanır; ölçülen dosya hemen silinir.</summary>
    public sealed record DiskSpeed(int Write, int Read)
    {
        private const int Block = 4 << 20;

        public static DiskSpeed? Measure(string folder, int megabytes = 192)
        {
            string file = Path.Combine(folder, "olcum_" + Guid.NewGuid().ToString("N") + ".tmp");
            var memory = GC.AllocateArray<byte>(Block + 4096, pinned: true);
            int offset = (int)(4096 - Marshal.UnsafeAddrOfPinnedArrayElement(memory, 0).ToInt64() % 4096) % 4096;
            new Random(1).NextBytes(memory); // sıkıştıran disk denetleyicisi sonucu şişirmesin
            const FileOptions direct = (FileOptions)0x20000000; // FILE_FLAG_NO_BUFFERING
            int blocks = Math.Max(1, megabytes * (1 << 20) / Block);
            try
            {
                Directory.CreateDirectory(folder);
                if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace < 4L * megabytes << 20) return null;
                var clock = Stopwatch.StartNew();
                using (var s = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 0, direct | FileOptions.WriteThrough))
                    for (int i = 0; i < blocks; i++) s.Write(memory, offset, Block);
                double write = clock.Elapsed.TotalSeconds;
                clock.Restart();
                using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 0, direct | FileOptions.SequentialScan))
                    while (s.Read(memory, offset, Block) > 0) { }
                double total = blocks * (double)Block / (1 << 20);
                return new DiskSpeed((int)(total / write), (int)(total / clock.Elapsed.TotalSeconds));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
            finally { try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
        }

        /// <summary>Bilgisayar başına bir kez ölçülür, otuz gün saklanır. Pilde ölçülmez: disk kısık çalışır ve pil harcanır.</summary>
        public static DiskSpeed? Remembered(string root, bool onBattery)
        {
            string file = Path.Combine(root, "Performans", "disk.json");
            try
            {
                if (File.Exists(file) && (onBattery || (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalDays < 30))
                    return JsonSerializer.Deserialize<DiskSpeed>(File.ReadAllText(file));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            if (onBattery || Measure(Path.GetDirectoryName(file)!) is not { } speed) return null;
            try { File.WriteAllText(file, JsonSerializer.Serialize(speed)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return speed;
        }
    }
}
