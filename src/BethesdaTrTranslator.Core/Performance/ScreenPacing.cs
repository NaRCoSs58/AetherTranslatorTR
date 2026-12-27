using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Ekrana gerçekten ulaşan görüntünün düzeni. FreezesPerMinute: dakikadaki kısa donma; Even: eşit süre ekranda kalan komşu karelerin yüzdesi.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct ScreenStats(double Seconds, double Fps, double Low1, double LongestMs, double FreezesPerMinute, double Even, double RefreshRate)
    {
        /// <summary>Süreye göre ağırlıklı ortalama; en uzun an büyük olandır.</summary>
        public ScreenStats Add(ScreenStats o)
        {
            if (Seconds <= 0) return o;
            if (o.Seconds <= 0) return this;
            double all = Seconds + o.Seconds, a = Seconds / all, b = o.Seconds / all;
            return new ScreenStats(all, Fps * a + o.Fps * b, Low1 * a + o.Low1 * b, Math.Max(LongestMs, o.LongestMs), FreezesPerMinute * a + o.FreezesPerMinute * b, Even * a + o.Even * b, o.RefreshRate);
        }
    }

    /// <summary>
    /// Akıcılık testi: Windows'un masaüstü kopyalama arabiriminden, oyuncunun gerçekten gördüğü kareler sayılır. Yönetici izni istemez.
    /// Oyunun gönderdiği kareyi sayan FrameTrace, ekranda donup kalan görüntüyü göremez.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class ScreenPacing
    {
        /// <summary>Oyun öndeyken görülen kareler; ölçülemediyse null. Süre boyunca bekletir.</summary>
        public static ScreenStats? Measure(int processId, double seconds) => aether_ekran_olc((uint)processId, seconds, out var s) == 0 ? s : null;

        internal static ScreenStats Summarize(double[] times, double refreshRate)
        {
            aether_ekran_ozetle(times, (nuint)times.Length, refreshRate, out var s);
            return s;
        }

        /// <summary>
        /// Ekran harici karta bağlıyken boşta uyuyan dahili birimi uyanık tutar; onu uyandıran her arka plan programı görüntüyü 80-100 ms donduruyordu.
        /// Gerek yoksa false.
        /// </summary>
        public static bool KeepAwake() => aether_uyanik_basla() == 1;
        public static void Rest() => aether_uyanik_bitir();

        /// <summary>Ölçümün sade anlatımı; ekran kartı yükü bilinmiyorsa null.</summary>
        public static string Explain(ScreenStats s, double? gpu)
        {
            string numbers = $"Ekranda {s.Fps:0} FPS, en yavaş anlar {s.Low1:0}, dakikada {s.FreezesPerMinute:0} kısa donma (en uzunu {s.LongestMs:0} ms). ";
            if (s.FreezesPerMinute >= 4)
                return numbers + (gpu is < 80 ? "Ekran kartı zorlanmıyor; donma oyunun grafik ayarından gelmiyor, onu düşürmek çözmez." : gpu is >= 80 ? "Ekran kartı sınırda; bir alt grafik ayarı rahatlatır." : "");
            if (s.Even < 60 && s.Fps < s.RefreshRate * 0.9) return numbers + $"Donma yok; ama kareler {s.RefreshRate:0} Hz ekrana eşit bölünmüyor, dönüşlerde hafif titreme görülebilir.";
            return numbers + "Akıcı.";
        }

        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern int aether_ekran_olc(uint process, double seconds, out ScreenStats result);
        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern void aether_ekran_ozetle(double[] times, nuint count, double refreshRate, out ScreenStats result);
        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern int aether_uyanik_basla();
        [DllImport("aether_eklenti", ExactSpelling = true)] private static extern void aether_uyanik_bitir();
    }
}
