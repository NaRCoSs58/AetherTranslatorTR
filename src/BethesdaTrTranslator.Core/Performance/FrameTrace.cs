using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Son saniyelerin değerleri ve ölçüm başından beri biriken oturum değerleri (yükleme ekranları sayılmaz).</summary>
    public sealed record FrameStats(double Fps, double Low1, double FrameMs, double SessionFps = 0, double SessionLow1 = 0, int Stutters = 0, double Seconds = 0);

    /// <summary>
    /// Kare sayacı (PresentMon'un yöntemi): Windows'un kendi olay izleme kaydından (ETW) ekrana gönderilen kareler sayılır.
    /// Olayları C++, hesabı Rust yapar (src\aether_eklenti). Oyuna kod sokulmaz. Windows bu kaydı yalnız yöneticiye açtığı için
    /// ayrı ve küçük bir yardımcı işlem yükseltilmiş çalışır.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class FrameTrace
    {
        public const string Argument = "--kare-sayaci";

        /// <summary>Yardımcı işlemin gövdesi: saniyede iki kez ölçüm satırı yazar; ana program kapanınca biter.</summary>
        public static int RunHelper(string pipeName, int parent)
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
            pipe.Connect(10000);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
            try
            {
                uint error = Start();
                if (error != 0) { writer.WriteLine($"HATA {error}"); return 1; }
                while (true)
                {
                    Thread.Sleep(500);
                    try { using var p = Process.GetProcessById(parent); if (p.HasExited) return 0; } catch (ArgumentException) { return 0; }
                    writer.WriteLine(ReadLine());
                }
            }
            catch (IOException) { return 0; } // ana program boruyu kapattı
            finally { Stop(); }
        }

        internal static uint Start() => aether_olcum_basla();
        internal static void Stop() => aether_olcum_bitir();
        internal static void Add(int process, double seconds) => aether_olcum_ekle((uint)process, seconds);

        internal static unsafe string ReadLine(double now = 0)
        {
            var buffer = new byte[16 * 1024];
            while (true)
            {
                nint n;
                fixed (byte* p = buffer) n = aether_olcum_oku(now, p, (nuint)buffer.Length);
                if (n < 0) throw new IOException($"Ölçüm okunamadı (kod {n}).");
                if (n <= buffer.Length) return Encoding.UTF8.GetString(buffer, 0, (int)n);
                buffer = new byte[(int)n + 4096];
            }
        }

        public static Dictionary<int, FrameStats> Parse(string line)
        {
            var result = new Dictionary<int, FrameStats>();
            if (!line.StartsWith('K')) return result;
            foreach (string part in line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1))
            {
                var p = part.Split(':');
                var v = new double[8];
                if (p.Length != 8 || !p.Select((s, i) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])).All(ok => ok)) continue;
                result[(int)v[0]] = new FrameStats(v[1], v[2], v[3], v[4], v[5], (int)v[6], v[7]);
            }
            return result;
        }

        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern uint aether_olcum_basla();
        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern void aether_olcum_bitir();
        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern void aether_olcum_ekle(uint process, double seconds);
        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern unsafe nint aether_olcum_oku(double now, byte* output, nuint capacity);
    }
}
