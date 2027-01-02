using System.Buffers.Binary;
using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Performance
{
    public enum ProblemLevel { Information, Warning, Critical }
    public sealed record ModProblem(ProblemLevel Level, string Title, string Detail)
    {
        public string LevelText => Level switch { ProblemLevel.Critical => "Önemli", ProblemLevel.Warning => "Uyarı", _ => "Bilgi" };
    }

    /// <summary>
    /// Açık eklentileri salt okunur inceler: eksik ya da yanlış sıradaki ana dosyalar, eklenti sınırı ve aynı kaydı değiştiren modlar.
    /// </summary>
    public static class ConflictScanner
    {
        private sealed class Plugin
        {
            public string Name = string.Empty;
            public bool Master, Light;
            public List<string> Masters = new();
            public Dictionary<(string Owner, uint Id), (string Type, ulong Hash)> Records = new();
        }

        // Çakışması oyunda görülen kayıtlar; ayrıntı ve hesap kayıtları rapora girmez.
        private static readonly Dictionary<string, string> Types = new()
        {
            ["NPC_"] = "karakter", ["QUST"] = "görev", ["LVLI"] = "ganimet listesi", ["LVLN"] = "karakter listesi", ["WEAP"] = "silah", ["ARMO"] = "zırh",
            ["PERK"] = "yetenek", ["SPEL"] = "büyü", ["MGEF"] = "büyü etkisi", ["RACE"] = "ırk", ["CELL"] = "mekân", ["INFO"] = "konuşma satırı",
            ["CONT"] = "sandık", ["ALCH"] = "iksir / yiyecek", ["AMMO"] = "cephane", ["GMST"] = "oyun ayarı", ["COBJ"] = "üretim tarifi", ["FACT"] = "topluluk", ["PACK"] = "davranış",
        };

        private static readonly HashSet<string> Official = new(StringComparer.OrdinalIgnoreCase)
        {
            "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm", "Fallout4.esm", "DLCRobot.esm", "DLCworkshop01.esm", "DLCCoast.esm",
            "DLCworkshop02.esm", "DLCworkshop03.esm", "DLCNukaWorld.esm", "DLCUltraHighResolution.esm", "FalloutNV.esm", "Fallout3.esm", "Oblivion.esm", "Anchorage.esm", "ThePitt.esm", "BrokenSteel.esm", "PointLookout.esm", "Zeta.esm",
            "DeadMoney.esm", "HonestHearts.esm", "OldWorldBlues.esm", "LonesomeRoad.esm", "GunRunnersArsenal.esm", "CaravanPack.esm", "ClassicPack.esm", "MercenaryPack.esm", "TribalPack.esm",
            "Knights.esp", "DLCShiveringIsles.esp", "DLCBattlehornCastle.esp", "DLCFrostcrag.esp", "DLCHorseArmor.esp", "DLCMehrunesRazor.esp", "DLCOrrery.esp", "DLCSpellTomes.esp",
            "DLCThievesDen.esp", "DLCVileLair.esp"
        };

        public static bool Supports(GameType game) => ListFolder(game) != null;

        private static string? ListFolder(GameType game) => game switch
        {
            GameType.SkyrimSE => "Skyrim Special Edition", GameType.SkyrimLE => "Skyrim", GameType.Fallout4 => "Fallout4",
            GameType.FalloutNV => "FalloutNV", GameType.Fallout3 => "Fallout3", GameType.OblivionClassic => "Oblivion", _ => null
        };

        internal static bool IsOfficial(string name) => Official.Contains(name);

        /// <summary>plugins.txt içinde yıldızsız duran, yani kurulu ama kapalı eklentiler (Skyrim SE, Fallout 4).</summary>
        internal static HashSet<string> SwitchedOff(GameType game, string? localAppData = null)
        {
            var off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (game is not (GameType.SkyrimSE or GameType.Fallout4)) return off;
            string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ListFolder(game)!, "plugins.txt");
            if (File.Exists(list)) off.UnionWith(File.ReadAllLines(list, Encoding.Latin1).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] is not ('#' or '*')));
            return off;
        }

        /// <summary>Oyunun yüklediği eklentiler, yükleme sırasıyla.</summary>
        internal static List<string> ActivePlugins(GameType game, string installPath, string? localAppData = null)
        {
            if (ListFolder(game) is not { } folder) return new();
            string data = Path.Combine(installPath, "Data");
            string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), folder, "plugins.txt");
            if (!File.Exists(list) || !Directory.Exists(data)) return new();
            bool starred = game is GameType.SkyrimSE or GameType.Fallout4;
            var names = File.ReadAllLines(list, Encoding.Latin1).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#').ToList();
            if (starred) names = names.Where(n => n[0] == '*').Select(n => n[1..]).ToList();
            else names = names.OrderBy(n => File.GetLastWriteTimeUtc(Path.Combine(data, n))).ToList(); // eski motorlar sırayı dosya tarihinden okur
            var always = starred ? Directory.GetFiles(installPath, "*.ccc").SelectMany(File.ReadAllLines).Select(l => l.Trim()) : Enumerable.Empty<string>();
            return Official.Where(o => File.Exists(Path.Combine(data, o))).Concat(always).Concat(names).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<ModProblem> Scan(GameType game, string installPath, string? localAppData = null, CancellationToken ct = default)
        {
            var problems = new List<ModProblem>();
            string data = Path.Combine(installPath, "Data");
            var names = ActivePlugins(game, installPath, localAppData);
            if (names.Count == 0) return problems;

            int header = game == GameType.OblivionClassic ? 20 : 24;
            var plugins = new List<Plugin>();
            foreach (string name in names)
            {
                ct.ThrowIfCancellationRequested();
                string file = Path.Combine(data, name);
                if (!File.Exists(file)) continue; // Creation Club listesindeki kurulu olmayanlar
                try { plugins.Add(Read(file, header, !Official.Contains(name))); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { problems.Add(new(ProblemLevel.Critical, $"{name} okunamadı", ex.Message)); }
            }
            plugins = plugins.OrderBy(p => !p.Master).ToList(); // ana dosyalar her zaman önce yüklenir
            var order = plugins.Select((p, i) => (p.Name, i)).ToDictionary(p => p.Name, p => p.i, StringComparer.OrdinalIgnoreCase);

            foreach (var p in plugins)
                foreach (string m in p.Masters)
                {
                    if (!order.TryGetValue(m, out int at))
                        problems.Add(new(ProblemLevel.Critical, $"{p.Name}: {m} yok ya da kapalı", "Oyun açılırken çöker. Eksik modu kur ya da bu eklentiyi kapat."));
                    else if (at > order[p.Name])
                        problems.Add(new(ProblemLevel.Critical, $"{p.Name}, {m} dosyasından önce yükleniyor", "Sıralama yanlış. \"LOOT ile sırala\" düzeltir."));
                }
            int full = plugins.Count(p => !p.Light);
            if (full > 254) problems.Add(new(ProblemLevel.Critical, $"{full} tam eklenti açık", "Oyunun sınırı 254; fazlası yüklenmez."));
            else if (full > 230) problems.Add(new(ProblemLevel.Warning, $"{full} tam eklenti açık", "Sınır 254; yeni mod eklerken dikkat."));

            var pairs = new Dictionary<(string Winner, string Loser), Dictionary<string, int>>();
            var last = new Dictionary<(string, uint), (Plugin Plugin, ulong Hash)>();
            foreach (var p in plugins)
                foreach (var (key, record) in p.Records)
                {
                    if (last.TryGetValue(key, out var before) && before.Hash != record.Hash && !p.Masters.Contains(before.Plugin.Name, StringComparer.OrdinalIgnoreCase)
                        && !key.Owner.Equals(before.Plugin.Name, StringComparison.OrdinalIgnoreCase)) // ana dosyasını bilen eklenti yama sayılır
                    {
                        if (!pairs.TryGetValue((p.Name, before.Plugin.Name), out var count)) pairs[(p.Name, before.Plugin.Name)] = count = new();
                        count[record.Type] = count.GetValueOrDefault(record.Type) + 1;
                    }
                    last[key] = (p, record.Hash);
                }
            foreach (var (pair, count) in pairs.OrderByDescending(p => p.Value.Values.Sum()).Take(60))
                problems.Add(new(count.Values.Sum() >= 20 || count.ContainsKey("QUST") ? ProblemLevel.Warning : ProblemLevel.Information, $"{pair.Winner}  ↔  {pair.Loser}",
                    $"{count.Values.Sum()} ortak kayıt ({string.Join(", ", count.OrderByDescending(c => c.Value).Take(4).Select(c => $"{c.Value} {Types[c.Key]}"))}). Oyunda geçerli olan: {pair.Winner}."));
            return problems.OrderByDescending(p => p.Level).ToList();
        }

        /// <summary>
        /// Açık eklentilerin kapalı duran ana dosyalarını açar; hiçbir eklentiyi kapatmaz. Önce güvenli nokta alınır, sonra listeden doğrulanır.
        /// Yalnız yıldızlı liste kullanan oyunlar (Skyrim SE, Fallout 4). Dönen yedek, eski plugins.txt dosyasıdır.
        /// </summary>
        public static (List<string> Enabled, string? Backup) EnableMasters(GameType game, string installPath, string appDataRoot, string? documents = null, string? localAppData = null)
        {
            var enabled = new List<string>();
            if (game is not (GameType.SkyrimSE or GameType.Fallout4)) return (enabled, null);
            string data = Path.Combine(installPath, "Data");
            string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ListFolder(game)!, "plugins.txt");
            var active = ActivePlugins(game, installPath, localAppData);
            if (active.Count == 0) return (enabled, null);
            var on = active.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var lines = File.ReadAllLines(list, Encoding.Latin1).ToList();
            var todo = new Queue<string>(active);
            while (todo.TryDequeue(out string? name))
                foreach (string master in Deployment.PluginAutoEnabler.Masters(Path.Combine(data, name), 24))
                {
                    if (!File.Exists(Path.Combine(data, master)) || !on.Add(master)) continue;
                    int at = lines.FindIndex(l => l.Trim().Equals(master, StringComparison.OrdinalIgnoreCase));
                    if (at >= 0) lines[at] = "*" + master;
                    else
                    {
                        at = lines.FindIndex(l => l.Trim().Equals("*" + name, StringComparison.OrdinalIgnoreCase));
                        lines.Insert(at < 0 ? lines.Count : at, "*" + master);
                    }
                    enabled.Add(master);
                    todo.Enqueue(master);
                }
            if (enabled.Count == 0) return (enabled, null);
            string backup = Path.Combine(SafePoint.Create(game, appDataRoot, documents, localAppData), "liste_plugins.txt");
            File.WriteAllLines(list, lines, Encoding.Latin1);
            if (!enabled.All(ActivePlugins(game, installPath, localAppData).Contains))
            {
                File.Copy(backup, list, true);
                throw new IOException("Eklenti listesi doğrulanamadı; eski liste geri kondu.");
            }
            return (enabled, backup);
        }

        public static void UndoEnableMasters(GameType game, string backup, string? localAppData = null) => File.Copy(backup,
            Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ListFolder(game)!, "plugins.txt"), true);

        private static Plugin Read(string file, int header, bool records)
        {
            byte[] b = File.ReadAllBytes(file);
            if (b.Length < header || Encoding.ASCII.GetString(b, 0, 4) is not "TES4") throw new InvalidDataException("Eklenti başlığı bozuk.");
            uint flags = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(8));
            string extension = Path.GetExtension(file).ToLowerInvariant();
            var p = new Plugin { Name = Path.GetFileName(file), Light = header == 24 && (flags & 0x200) != 0 || extension == ".esl", Master = (flags & 1) != 0 || extension is ".esm" or ".esl" };
            int end = Math.Min(b.Length, header + BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(4)));
            for (int at = header; at + 6 <= end;)
            {
                int n = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at + 4));
                if (Encoding.ASCII.GetString(b, at, 4) == "MAST" && at + 6 + n <= end) p.Masters.Add(Encoding.Latin1.GetString(b, at + 6, n).TrimEnd('\0'));
                at += 6 + n;
            }
            if (!records) return p;
            for (int at = end; at + header <= b.Length;)
            {
                string type = Encoding.ASCII.GetString(b, at, 4);
                int size = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(at + 4));
                if (type == "GRUP") { at += header; continue; }
                if (size < 0 || at + header + (long)size > b.Length) break;
                if (Types.ContainsKey(type))
                {
                    uint id = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at + 12));
                    int index = (int)(id >> 24);
                    ulong hash = 14695981039346656037;
                    foreach (byte x in b.AsSpan(at + header, size)) hash = (hash ^ x) * 1099511628211;
                    if (index < p.Masters.Count) p.Records[(p.Masters[index].ToLowerInvariant(), id & 0xFFFFFF)] = (type, hash); // yalnız başkasının kaydını değiştirenler
                }
                at += header + size;
            }
            return p;
        }
    }

    /// <summary>
    /// "Güvenli nokta": eklenti listesi, oyun ayar dosyaları ve son kayıtlar tek seferde yedeklenir. Mod denemesi ters giderse geri dönülür.
    /// </summary>
    public static class SafePoint
    {
        private const int Keep = 10;
        private static readonly Dictionary<GameType, string> Local = new()
        {
            [GameType.SkyrimSE] = "Skyrim Special Edition", [GameType.SkyrimLE] = "Skyrim", [GameType.Fallout4] = "Fallout4",
            [GameType.FalloutNV] = "FalloutNV", [GameType.Fallout3] = "Fallout3", [GameType.OblivionClassic] = "Oblivion",
        };

        public static bool Supports(GameType game) => Local.ContainsKey(game);
        private static string Root(GameType game, string appDataRoot) => Path.Combine(appDataRoot, "Performans", game.ToString(), "guvenli");

        private static IEnumerable<(string Source, string Name)> Settings(GameType game, string? documents, string? localAppData)
        {
            string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Local[game]);
            foreach (string f in new[] { "plugins.txt", "loadorder.txt" }) yield return (Path.Combine(list, f), "liste_" + f);
            string games = Path.Combine(documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", Local[game]);
            if (!Directory.Exists(games)) yield break;
            foreach (string f in Directory.GetFiles(games, "*.ini")) yield return (f, "ayar_" + Path.GetFileName(f));
        }

        public static string Create(GameType game, string appDataRoot, string? documents = null, string? localAppData = null, DateTime? now = null)
        {
            string folder = Path.Combine(Root(game, appDataRoot), (now ?? DateTime.Now).ToString("yyyy-MM-dd_HH-mm-ss"));
            Directory.CreateDirectory(folder);
            foreach (var (source, name) in Settings(game, documents, localAppData)) if (File.Exists(source)) File.Copy(source, Path.Combine(folder, name), true);
            string saves = Path.Combine(documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", Local[game], "Saves");
            if (Directory.Exists(saves))
            {
                // En yeni üç kayıt ve betik eşleri (.skse / .f4se / .nvse / .obse) birlikte kopyalanır.
                var recent = new DirectoryInfo(saves).GetFiles().Where(f => f.Extension.ToLowerInvariant() is ".ess" or ".fos").OrderByDescending(f => f.LastWriteTimeUtc).Take(3).ToList();
                foreach (var save in recent)
                    foreach (string f in Directory.GetFiles(saves, Path.GetFileNameWithoutExtension(save.Name) + ".*"))
                    {
                        Directory.CreateDirectory(Path.Combine(folder, "Saves"));
                        File.Copy(f, Path.Combine(folder, "Saves", Path.GetFileName(f)), true);
                    }
            }
            foreach (string old in List(game, appDataRoot).Skip(Keep)) Directory.Delete(old, true);
            return folder;
        }

        /// <summary>Yeniden eskiye.</summary>
        public static List<string> List(GameType game, string appDataRoot) => Directory.Exists(Root(game, appDataRoot))
            ? Directory.GetDirectories(Root(game, appDataRoot)).OrderByDescending(d => d, StringComparer.Ordinal).ToList() : new();

        /// <summary>Liste ve ayarlar geri konur; kayıtlardan yalnız silinmiş olanlar geri gelir, yeni kayıtların üstüne yazılmaz.</summary>
        public static int Restore(GameType game, string folder, string? documents = null, string? localAppData = null)
        {
            int count = 0;
            string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Local[game]);
            string games = Path.Combine(documents ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", Local[game]);
            foreach (string f in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(f), target = name.StartsWith("liste_", StringComparison.Ordinal) ? Path.Combine(list, name[6..]) : Path.Combine(games, name[5..]);
                if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(f))) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(f, target, true);
                count++;
            }
            string saves = Path.Combine(folder, "Saves");
            if (Directory.Exists(saves))
                foreach (string f in Directory.GetFiles(saves))
                {
                    string target = Path.Combine(games, "Saves", Path.GetFileName(f));
                    if (File.Exists(target)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(f, target);
                    count++;
                }
            return count;
        }
    }
}
