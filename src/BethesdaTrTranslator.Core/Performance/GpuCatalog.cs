using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>Kartın tanınan hâli. Power: 1 = giriş … 6 = en üst (1080p oyun gücü).</summary>
    public sealed record GpuModel(string Name, int Year, int Power, bool Laptop, bool Known)
    {
        public string PowerName => Power switch { <= 1 => "Giriş", 2 => "Orta altı", 3 => "Orta", 4 => "Orta üstü", 5 => "Üst", _ => "En üst" };
        public int Age => Math.Max(0, DateTime.Now.Year - Year);
    }

    /// <summary>
    /// Ekran kartını adından tanır: marka, nesil, model, dizüstü sürümü. Güç basamakları bu programa aittir; yayımlanmış oyun
    /// ölçümlerinden (Tom's Hardware, Technical City, Notebookcheck) kabaca gruplanmıştır, kaynakların sayıları kopyalanmamıştır.
    /// Listede olmayan yeni bir model, nesli ve sınıf numarasıyla (RTX 5060 → 50 nesli, 60 sınıfı) değerlendirilir.
    /// </summary>
    public static class GpuCatalog
    {
        // Nesil: (ilk yıl, sınıf numarası → güç). Sınıf, numaranın son iki basamağıdır; aradaki sınıf bir alttakini alır.
        private static readonly Dictionary<string, (int Year, (int Class, int Power)[] Steps)> Series = new()
        {
            ["RTX50"] = (2025, new[] { (50, 4), (60, 4), (70, 6) }),
            ["RTX40"] = (2022, new[] { (50, 3), (60, 4), (70, 5), (80, 6) }),
            ["RTX30"] = (2020, new[] { (50, 3), (60, 4), (70, 5), (80, 6) }),
            ["RTX20"] = (2018, new[] { (50, 2), (60, 3), (70, 4), (80, 4) }),
            ["GTX16"] = (2019, new[] { (30, 1), (50, 2), (60, 3) }),
            ["GTX10"] = (2016, new[] { (10, 1), (50, 1), (60, 2), (70, 3), (80, 3) }),
            ["GTX9"] = (2014, new[] { (50, 1), (70, 2), (80, 2) }),
            ["GTX7"] = (2013, new[] { (50, 1), (80, 1) }),
            ["RX90"] = (2025, new[] { (50, 4), (60, 5), (70, 6) }),
            ["RX70"] = (2022, new[] { (60, 4), (70, 5), (80, 5), (90, 6) }),
            ["RX60"] = (2020, new[] { (40, 1), (50, 2), (60, 3), (70, 4), (80, 5), (90, 6) }),
            ["RX50"] = (2019, new[] { (50, 2), (60, 3), (70, 4) }),
            ["RX5"] = (2017, new[] { (50, 1), (70, 2) }),
            ["RX4"] = (2016, new[] { (60, 1), (70, 2) }),
            ["ARCA"] = (2022, new[] { (30, 1), (50, 1), (70, 2) }),
            ["ARCB"] = (2024, new[] { (50, 4), (70, 4) }),
        };

        // Genel kuralın yanıldığı modeller.
        private static readonly (string Pattern, int Year, int Power)[] Exact =
        {
            (@"RTX 3050 .*Laptop", 2021, 2), (@"RTX 2050", 2021, 2), (@"RTX 4050 .*Laptop", 2023, 3), (@"GTX 1050 Ti", 2016, 2), (@"GTX 1080 Ti", 2017, 4),
            (@"RTX 3060 Ti", 2020, 4), (@"RTX 4060 Ti", 2023, 5), (@"RTX 5060 Ti", 2025, 5), (@"RTX 4070 Ti", 2023, 6), (@"RTX 5070(?! Ti)", 2025, 6), (@"RX 6500 XT", 2022, 2),
            (@"RX 6600 XT|RX 6650 XT", 2021, 4), (@"RX 5500", 2019, 2), (@"RX 7600", 2023, 4), (@"Radeon VII|RX Vega 64", 2018, 4), (@"RX Vega 56", 2017, 3),
            (@"R9 (290|390|Fury)", 2014, 2), (@"\bMX ?\d{3}", 2019, 1), (@"Arc A7[57]0", 2022, 3),
        };

        public static GpuModel? Identify(GpuInfo? gpu)
        {
            if (gpu == null) return null;
            string name = Regex.Replace(gpu.Name, @"\((R|TM)\)|NVIDIA|GeForce|AMD|Radeon(?! VII)|Intel|Graphics|GPU", " ", RegexOptions.IgnoreCase);
            name = Regex.Replace(name, @"\s+", " ").Trim();
            bool laptop = Regex.IsMatch(gpu.Name, @"Laptop|Mobile|Max-Q|\b(RX )?\d{4}(M|S)\b|\bMX ?\d{3}", RegexOptions.IgnoreCase);
            if (gpu.IsIntegrated) return new GpuModel(name.Length == 0 ? gpu.Name : name, DateTime.Now.Year, 1, laptop, false);
            foreach (var (pattern, year, power) in Exact)
                if (Regex.IsMatch(gpu.Name, pattern, RegexOptions.IgnoreCase)) return new GpuModel(name, year, power, laptop, true);

            var m = Regex.Match(gpu.Name, @"\b(?<kind>RTX|GTX|RX)\s*(?<no>\d{3,4})|\bArc\s*(?:\(TM\)\s*)?(?<arc>[AB])(?<no>\d{3})", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string no = m.Groups["no"].Value, key = m.Groups["arc"].Success ? "ARC" + m.Groups["arc"].Value.ToUpperInvariant() : m.Groups["kind"].Value.ToUpperInvariant() + no[..^2];
                // AMD'nin dört haneli modellerinde sınıf ortadaki rakamdır: RX 7800 → 70 nesli, 80 sınıfı.
                int cls = int.Parse(no[^2..]);
                if (key.StartsWith("RX") && no.Length == 4) { key = "RX" + (no[0] == '9' ? "90" : no[0] + "0"); cls = no[0] == '9' ? cls : (no[1] - '0') * 10; }
                if (m.Groups["arc"].Success) cls = (no[0] - '0') * 10;
                if (Series.TryGetValue(key, out var series))
                {
                    int power = series.Steps.Where(s => s.Class <= cls).Select(s => s.Power).DefaultIfEmpty(1).Last();
                    // Dizüstü sürümü aynı adı taşısa da daha az güçle çalışır.
                    if (laptop && series.Year >= 2018) power = Math.Max(1, power - 1);
                    return new GpuModel(name, series.Year, power, laptop, true);
                }
            }
            double gb = gpu.VideoMemory / (double)(1L << 30);
            return new GpuModel(name, DateTime.Now.Year, gb >= 11 ? 5 : gb >= 7.5 ? 4 : gb >= 5.5 ? 3 : gb >= 3.5 ? 2 : 1, laptop, false);
        }
    }

    /// <summary>Bir ayarın neyi yorduğu; bir satır birden çoğunu yorabilir.</summary>
    [Flags]
    public enum GraphicsCost { None = 0, Gpu = 1, Memory = 2, Cpu = 4, Heavy = 8 }

    /// <summary>Kartın gücü, belleği ve işlemcinin bu oyunda kaldırdığı basamak (0 düşük, 1 orta, 2 yüksek).</summary>
    public sealed record GraphicsBudget(int Gpu, int Memory, int Cpu, int Heavy = 2)
    {
        public static GraphicsBudget For(HardwareInfo hardware, bool light)
        {
            var card = hardware.MainGpu;
            double gb = (card?.VideoMemory ?? 0) / (double)(1L << 30) + 0.5, pixels = hardware.ScreenWidth * (double)hardware.ScreenHeight / (1920 * 1080);
            // 1440p ekran bir, 4K iki basamak yorar.
            int power = (GpuCatalog.Identify(card)?.Power ?? 1) - (pixels > 3 ? 2 : pixels > 1.5 ? 1 : 0);
            if (pixels > 3) gb *= 0.75;
            // Aynı adlı dizüstü kart üreticinin verdiği güce göre çalışır: 35 W ile 95 W arasında bir basamak fark vardır.
            if (hardware.IsLaptop && hardware.GpuWatts is > 0 and < 60) power--;
            int gpu = light ? power >= 2 ? 2 : 1 : power >= 4 ? 2 : power >= 2 ? 1 : 0;
            int memory = light ? gb >= 2 ? 2 : 1 : gb >= 8 ? 2 : gb >= 4 ? 1 : 0;
            int cpu = hardware.GameCores >= 6 ? 2 : hardware.GameCores >= 4 ? 1 : 0;
            int heavy = light || power >= 5 ? 2 : power >= 3 ? 1 : 0;
            // Pilde kart da işlemci de fişteki gücünün küçük bir bölümünü alır; bellek ise aynıdır.
            if (hardware.OnBattery) (gpu, heavy, cpu) = light ? (1, 1, 1) : (0, 0, 0);
            return new GraphicsBudget(gpu, memory, light ? Math.Max(1, cpu) : cpu, heavy);
        }

        public int Limit(GraphicsCost cost)
        {
            int limit = 2;
            if (cost.HasFlag(GraphicsCost.Gpu)) limit = Math.Min(limit, Gpu);
            if (cost.HasFlag(GraphicsCost.Memory)) limit = Math.Min(limit, Memory);
            if (cost.HasFlag(GraphicsCost.Cpu)) limit = Math.Min(limit, Cpu);
            if (cost.HasFlag(GraphicsCost.Heavy)) limit = Math.Min(limit, Heavy);
            return limit;
        }
    }
}