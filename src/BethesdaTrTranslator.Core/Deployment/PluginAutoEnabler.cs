using System.Runtime.InteropServices;
using System.Text;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class PluginEnableReport
    {
        public List<string> Enabled { get; } = new();
        /// <summary>Oyuncunun kapattığı, bu yüzden kapalı bırakılanlar.</summary>
        public List<string> KeptOff { get; } = new();
        /// <summary>Açılamayanlar: eksik dosyanın adı; boşsa oyunun eklenti sınırı dolu.</summary>
        public List<(string Plugin, string Missing)> Skipped { get; } = new();
    }

    /// <summary>
    /// Data klasöründe olup kapalı duran eklentileri (ESM/ESP/ESL) oyunun plugins.txt listesinde açar. Vortex bu dosyayı
    /// izler ve kendi listesine alır; Vortex kapalıysa açılışta okur. Karar ve liste düzeni Rust kitaplığındadır (src\aether_eklenti).
    /// </summary>
    public static class PluginAutoEnabler
    {
        [DllImport("aether_eklenti", ExactSpelling = true)]
        private static extern unsafe nint aether_eklenti_planla(byte* data, nuint dataLength, byte* list, nuint listLength,
            byte* official, nuint officialLength, uint mode, byte* output, nuint capacity);

        private const uint Starred = 1, OblivionHeader = 2;

        private static (string Folder, uint Mode, string[] Official)? Rule(GameType game) => game switch
        {
            GameType.FalloutNV => ("FalloutNV", 0, new[] { "FalloutNV.esm" }),
            GameType.Fallout3 => ("Fallout3", 0, new[] { "Fallout3.esm" }),
            GameType.OblivionClassic => ("Oblivion", OblivionHeader, new[] { "Oblivion.esm" }),
            GameType.SkyrimSE => ("Skyrim Special Edition", Starred, new[] { "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" }),
            GameType.Fallout4 => ("Fallout4", Starred, new[] { "Fallout4.esm", "DLCRobot.esm", "DLCworkshop01.esm", "DLCCoast.esm", "DLCworkshop02.esm", "DLCworkshop03.esm", "DLCNukaWorld.esm", "DLCUltraHighResolution.esm" }),
            _ => null
        };

        public static PluginEnableReport Run(GameProfile profile, string installPath, string appDataRoot, bool write = true, string? localAppDataOverride = null)
        {
            var report = new PluginEnableReport();
            if (Rule(profile.GameType) is not { } rule || localAppDataOverride == null && ModAutoTranslator.IsGameRunning(profile)) return report; // deneme klasöründe gerçek oyuna bakılmaz
            string data = Path.Combine(installPath, "Data");
            string list = Path.Combine(localAppDataOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), rule.Folder, "plugins.txt");
            if (!Directory.Exists(data) || !File.Exists(list)) return report;
            byte[] before = File.ReadAllBytes(list);
            if (before.Length == 0) return report; // mod yöneticisi tam o anda yazıyor

            // Creation Club dosyalarını oyun .ccc listesinden kendisi yükler.
            var official = rule.Official.ToList();
            if ((rule.Mode & Starred) != 0)
                foreach (string ccc in Directory.GetFiles(installPath, "*.ccc")) official.AddRange(File.ReadAllLines(ccc));

            // Oyuncunun bilerek kapattığı eklenti ve ona bağlı olanlar yeniden açılmaz.
            string stateFile = StatePath(appDataRoot, rule.Folder);
            var on = Enabled(before, (rule.Mode & Starred) != 0);
            var off = KeptOff(stateFile, on, data);
            if (write)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(stateFile)!);
                File.WriteAllLines(stateFile, on.Select(n => "+" + n).Concat(off.Select(n => "-" + n)));
            }
            report.KeptOff.AddRange(off);
            if (off.Count > 0)
            {
                foreach (string file in Directory.EnumerateFiles(data).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".esp" or ".esm" or ".esl"))
                    if (!on.Contains(Path.GetFileName(file)) && Masters(file, rule.Folder == "Oblivion" ? 20 : 24).Any(off.Contains)) official.Add(Path.GetFileName(file));
                official.AddRange(off);
            }

            byte[] answer = Plan(data, before, string.Join('\n', official), rule.Mode);
            int cut = Array.IndexOf(answer, (byte)0);
            foreach (string line in Encoding.Latin1.GetString(answer, 0, cut).Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line[0] == '+') { report.Enabled.Add(line[1..]); continue; }
                string[] p = line[1..].Split('\t');
                report.Skipped.Add((p[0], p[1]));
            }
            if (!write || report.Enabled.Count == 0) return report;

            string backup = Path.Combine(appDataRoot, "ModBackups", "eklenti_listesi", rule.Folder, $"plugins_{DateTime.Now:yyyyMMdd}.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
            if (!File.Exists(backup)) File.WriteAllBytes(backup, before);
            string temp = list + ".aether_yeni";
            try
            {
                File.WriteAllBytes(temp, answer[(cut + 1)..]);
                // Bu arada mod yöneticisi listeyi değiştirdiyse onunki kalır; sonraki denetimde yeniden bakılır.
                if (!File.ReadAllBytes(list).AsSpan().SequenceEqual(before)) { report.Enabled.Clear(); return report; }
                File.Move(temp, list, overwrite: true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return report;
        }

        public static string StatePath(string appDataRoot, string folder) => Path.Combine(appDataRoot, "ModLedger", "eklenti_durumu", folder + ".txt");

        private static HashSet<string> Enabled(byte[] list, bool starred) => Encoding.Latin1.GetString(list).Split('\n').Select(l => l.Trim())
            .Where(l => l.Length > 0 && l[0] != '#' && (!starred || l[0] == '*')).Select(l => starred ? l[1..] : l).ToHashSet(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Son denetimde açık olup şimdi kapalı duran eklentiyi oyuncu kapatmıştır. Çok sayıda eklenti birden kapandıysa bu mod yöneticisinin
        /// işidir ve seçim sayılmaz. Yeniden açılan eklenti listeden çıkar.
        /// </summary>
        internal static HashSet<string> KeptOff(string stateFile, HashSet<string> on, string data)
        {
            var lines = File.Exists(stateFile) ? File.ReadAllLines(stateFile) : Array.Empty<string>();
            var off = lines.Where(l => l.StartsWith('-')).Select(l => l[1..]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var closed = lines.Where(l => l.StartsWith('+')).Select(l => l[1..]).Where(n => !on.Contains(n) && File.Exists(Path.Combine(data, n))).ToList();
            if (closed.Count <= 5) off.UnionWith(closed);
            off.ExceptWith(on);
            return off;
        }

        internal static List<string> Masters(string file, int header)
        {
            var list = new List<string>();
            try
            {
                using var s = File.OpenRead(file);
                byte[] h = new byte[header];
                if (s.Read(h) < header || Encoding.ASCII.GetString(h, 0, 4) != "TES4") return list;
                byte[] b = new byte[Math.Clamp(BitConverter.ToInt32(h, 4), 0, 1 << 20)];
                int n = s.Read(b);
                for (int at = 0; at + 6 <= n;)
                {
                    int size = BitConverter.ToUInt16(b, at + 4);
                    if (Encoding.ASCII.GetString(b, at, 4) == "MAST" && at + 6 + size <= n) list.Add(Encoding.Latin1.GetString(b, at + 6, size).TrimEnd('\0'));
                    at += 6 + size;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return list;
        }

        private static unsafe byte[] Plan(string data, byte[] list, string official, uint mode)
        {
            byte[] d = Encoding.UTF8.GetBytes(data), o = Encoding.UTF8.GetBytes(official);
            byte[] output = new byte[list.Length + 64 * 1024];
            while (true)
            {
                nint n;
                fixed (byte* pd = d, pl = list, po = o, pout = output)
                    n = aether_eklenti_planla(pd, (nuint)d.Length, pl, (nuint)list.Length, po, (nuint)o.Length, mode, pout, (nuint)output.Length);
                if (n < 0) throw new IOException($"Eklenti listesi hazırlanamadı (kod {n}).");
                if (n <= output.Length) return output[..(int)n];
                output = new byte[(int)n + 64 * 1024];
            }
        }
    }
}