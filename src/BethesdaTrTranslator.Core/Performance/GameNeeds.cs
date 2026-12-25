using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Oyunun Steam sayfasındaki en düşük ve önerilen sistemi (25.12.2026) ile üç ayarın istediği ekran belleği.
    /// Yayıncının yazmadığı önerilen sistem boş kalır. BalancedGb / QualityGb programın kendi eşiğidir.
    /// </summary>
    public sealed record GameNeeds(string Minimum, string? Recommended, double BalancedGb, double QualityGb, bool Light)
    {
        private static readonly GameNeeds Old = new("", null, 0, 2, true);

        public static GameNeeds? For(GameType game) => game switch
        {
            GameType.OblivionClassic => Old with { Minimum = "128 MB ekran belleği, 512 MB RAM" },
            GameType.Fallout3 => Old with { Minimum = "256 MB ekran belleği, 2 GB RAM", Recommended = "512 MB ekran belleği, 2 GB RAM" },
            GameType.FalloutNV => Old with { Minimum = "GeForce 6 serisi / ATI 1300 XT, 2 GB RAM" },
            GameType.SkyrimLE => new("512 MB ekran belleği, 2 GB RAM", "1 GB ekran belleği, 4 GB RAM", 1, 4, true),
            GameType.SkyrimSE => new("NVIDIA GTX 470 1 GB / AMD HD 7870 2 GB, 8 GB RAM", "NVIDIA GTX 780 3 GB / AMD R9 290 4 GB, 8 GB RAM", 4, 8, false),
            GameType.Fallout4 => new("NVIDIA GTX 550 Ti 2 GB / AMD HD 7870 2 GB, 8 GB RAM", "NVIDIA GTX 780 3 GB / AMD R9 290X 4 GB, 8 GB RAM", 4, 8, false),
            GameType.Fallout76 => new("NVIDIA GTX 780 3 GB / AMD R9 285 2 GB, 8 GB RAM", "NVIDIA GTX 970 4 GB / AMD R9 290X 4 GB, 8 GB RAM", 4, 8, false),
            GameType.OblivionRemastered => new("GTX 1070 Ti / RX 5700 (8 GB), 16 GB RAM", "RTX 2080 / RX 6800 XT, 32 GB RAM", 8, 10, false),
            _ => null
        };

        /// <summary>Ekran kartı, işlemci ve belleğin bu oyundaki karşılığı.</summary>
        public GraphicsPreset Fit(HardwareInfo hardware)
        {
            var card = hardware.MainGpu;
            if (!Light) return hardware.Tier >= 2 ? GraphicsPreset.Quality : hardware.Tier == 1 ? GraphicsPreset.Balanced : GraphicsPreset.Smooth;
            if (card == null || hardware.Cores < 2 || hardware.Memory < 3L << 30) return GraphicsPreset.Smooth;
            // Eski oyunda yonganın gücü değil bellek belirler; işlemci içi ekran birimi de 2008'in kartlarından güçlüdür.
            if (card.IsIntegrated) return BalancedGb == 0 ? GraphicsPreset.Balanced : GraphicsPreset.Smooth;
            double gb = card.VideoMemory / (double)(1L << 30) + 0.5; // kartlar belleğini biraz eksik bildirir
            if (hardware.Is4K) gb /= 2;
            return gb >= QualityGb ? GraphicsPreset.Quality : gb >= BalancedGb ? GraphicsPreset.Balanced : GraphicsPreset.Smooth;
        }

        public string Text => $"Oyunun istediği: en az {Minimum}" + (Recommended == null ? "." : $"; önerilen {Recommended}.");
    }
}