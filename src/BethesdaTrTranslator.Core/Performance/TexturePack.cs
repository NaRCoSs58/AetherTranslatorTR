using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Fallout 4'ün "High Resolution Texture Pack" eki (yaklaşık 58 GB) 8 GB ekran belleği ister; daha azında oyun sürekli takılır.
    /// Arşivler silinmez, yalnız adları değişir. Ekin .esm dosyası boştur ve yerinde kalır; böylece kayıtlar uyarı vermez.
    /// </summary>
    public static class TexturePack
    {
        private const string Off = ".aether_kapali";
        public const double NeededGb = 7.5;

        private static string[] Find(GameType game, string install, string ending)
        {
            string data = Path.Combine(install, "Data");
            return game == GameType.Fallout4 && Directory.Exists(data)
                ? Directory.GetFiles(data, "DLCUltraHighResolution - Textures*").Where(f => f.EndsWith(ending, StringComparison.OrdinalIgnoreCase)).ToArray() : Array.Empty<string>();
        }

        public static bool IsOn(GameType game, string install) => Find(game, install, ".ba2").Length > 0;
        public static bool IsOff(GameType game, string install) => Find(game, install, ".ba2" + Off).Length > 0;
        public static bool Fits(HardwareInfo hardware) => (hardware.MainGpu?.VideoMemory ?? 0) >= NeededGb * (1L << 30);

        /// <summary>Bu ekran belleğiyle yapılması gereken: false = kapat, true = yeniden aç, boş = değişiklik yok.</summary>
        public static bool? Plan(GameType game, string install, HardwareInfo hardware) =>
            !Fits(hardware) ? (IsOn(game, install) ? false : null) : IsOff(game, install) ? true : null;

        /// <summary>Oyun kapalıyken çağrılır. Bir dosya bile taşınamazsa hepsi eski hâline döner.</summary>
        public static bool Set(GameType game, string install, bool on)
        {
            var moves = on ? Find(game, install, ".ba2" + Off).Select(f => (From: f, To: f[..^Off.Length])).Where(m => !File.Exists(m.To)).ToList()
                : Find(game, install, ".ba2").Select(f => (From: f, To: f + Off)).ToList();
            var done = new List<(string From, string To)>();
            try
            {
                foreach (var m in moves) { File.Move(m.From, m.To, overwrite: !on); done.Add(m); }
            }
            catch
            {
                foreach (var (from, to) in done) File.Move(to, from);
                throw;
            }
            return done.Count > 0;
        }
    }
}
