namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Ölçülen değerleri sade Türkçe bir duruma çevirir: oyunu şu an ne sınırlıyor, ne yapılabilir?</summary>
    public static class LoadAdvisor
    {
        public static IReadOnlyList<string> Explain(LoadSample s, HardwareInfo? hardware, FrameStats? frames, string? game)
        {
            var lines = new List<string>();
            double ram = 100.0 * s.MemoryUsed / Math.Max(1, s.MemoryTotal);
            long video = hardware?.MainGpu?.VideoMemory ?? 0;
            if (hardware?.OnBattery == true) lines.Add("Dizüstü pilde çalışıyor; ekran kartı ve işlemci tam güç alamaz. En akıcı oyun için fişe tak.");
            if (s.GpuTemperature >= 85) lines.Add($"Ekran kartı çok sıcak ({s.GpuTemperature:0} °C). Hava çıkışları kapalı olmasın; kart kendini yavaşlatır.");
            if (video > 0 && s.VideoMemoryUsed >= video * 0.93)
                lines.Add("Ekran belleği dolu. Takılmanın en olası nedeni bu: 4K doku modlarının 2K ya da 1K sürümünü kullan, gölge çözünürlüğünü 2048'in üstüne çıkarma.");
            if (ram >= 90) lines.Add("Bellek (RAM) neredeyse dolu. Tarayıcı sekmelerini ve kullanmadığın programları kapat.");
            if (game == null)
            {
                if (lines.Count == 0) lines.Add("Her şey yolunda. Bir oyun açınca onu neyin sınırladığı burada yazar.");
                return lines;
            }
            if (s.Gpu >= 92) lines.Add($"{game} ekran kartının tamamını kullanıyor. Daha akıcı olması için \"Oyun ayarı\" bölümünden bir alt ayarı seç.");
            else if (s.Cpu >= 85) lines.Add("İşlemci dolu. Arka planda çalışan ağır bir program olabilir.");
            else if (frames is { } f && hardware != null && f.Fps >= Math.Min(58, hardware.RefreshRate * 0.95)) lines.Add($"{game} akıcı çalışıyor.");
            else if (s.Gpu is < 70) lines.Add($"Ekran kartı boşta güç bırakıyor. {game} tek çekirdeğe yüklendiği için kalabalık yerlerde bunu işlemci hızı belirler; çok sayıda karakter ekleyen modlar en çok burada yük olur.");
            if (lines.Count == 0) lines.Add($"{game} normal çalışıyor.");
            return lines;
        }
    }
}
