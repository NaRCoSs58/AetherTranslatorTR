using System.Runtime.InteropServices;
using System.Text.Json;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32.SafeHandles;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>Mod yöneticisinin (Vortex sabit bağı) kopyasını da güncel tutan dosya yazımı.</summary>
    public static class LinkSafe
    {
        /// <summary>
        /// Dosya başka bir yere sabit bağlıysa (Vortex hazırlık klasörü) üstüne yazar: iki kopya birlikte Türkçeleşir,
        /// sonraki dağıtımda İngilizcesi geri gelmez. Bağlı değilse yarım dosya kalmasın diye geçici dosyayla değiştirir.
        /// </summary>
        public static void Write(string target, byte[] bytes)
        {
            if (IsHardLinked(target)) { ModInPlaceWriter.WriteInPlace(target, bytes); return; } // tarih de korunur: Vortex Deploy'da "dışarıdan değişti" demez
            string temp = target + ".aether_yeni";
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, target, overwrite: true);
        }

        public static bool IsHardLinked(string path)
        {
            if (!OperatingSystem.IsWindows() || !File.Exists(path)) return false;
            using SafeFileHandle handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return GetFileInformationByHandle(handle, out var info) && info.NumberOfLinks > 1;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct FileInformation
        {
            public uint Attributes;
            public long Created, Accessed, Written;
            public uint VolumeSerial, SizeHigh, SizeLow, NumberOfLinks, IndexHigh, IndexLow;
        }

        // FILETIME alanları 4 bayt hizalıdır; Pack = 4 olmadan NumberOfLinks kayar.
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileInformation info);
    }

    /// <summary>
    /// Oyun ya da mod yöneticisi açık olduğu için şimdi yapılamayan işler. Diskte durur; kilit kalkınca
    /// (program yeniden açılsa da) kendiliğinden tamamlanır.
    /// </summary>
    public static class PendingWork
    {
        public const string FileName = "bekleyen_isler.json";
        private static readonly object Gate = new();

        /// <summary>
        /// Kind "plugins": Source = çıktı klasörü, Target = oyun klasörü. Kind "mo2": Source = mod adı, Target = modlist.txt.
        /// Kind "mods": Source = çıktı klasörü, Target = yedek klasörü, Files = yazılacak mod dosyaları.
        /// </summary>
        public sealed record Item(string Kind, string Source, string Target, GameType Game)
        {
            public List<ModInPlaceTarget>? Files { get; init; }
            /// <summary>Kuyruğa girerken hedeflerin özeti; oyun ya da mod güncellendiyse eski çıktı üstüne yazılmaz.</summary>
            public Dictionary<string, string>? Hashes { get; init; }
        }

        public static void AddPlugins(string root, string output, string install, GameType game)
        {
            string data = Path.Combine(install, "Data");
            var targets = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
                .Select(f => Path.Combine(data, Path.GetRelativePath(output, f)));
            Add(root, new Item("plugins", output, install, game) { Hashes = Hash(targets) });
        }

        public static void AddMods(string root, string output, string backupRoot, List<ModInPlaceTarget> files, GameType game) =>
            Add(root, new Item("mods", output, backupRoot, game) { Files = files, Hashes = Hash(files.Select(f => f.TargetPath)) });

        /// <summary>Doğrudan kurulum başarılı olunca aynı oyunun bekleyen eski işi düşer.</summary>
        public static void Cancel(string root, string kind, string target)
        {
            lock (Gate)
            {
                var items = Load(root);
                var left = items.Where(i => !(i.Kind == kind && i.Target.Equals(target, StringComparison.OrdinalIgnoreCase))).ToList();
                if (left.Count != items.Count) Save(root, left);
            }
        }

        private static Dictionary<string, string> Hash(IEnumerable<string> files) =>
            files.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(f => f, Sha);

        private static string Sha(string file)
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sha = System.Security.Cryptography.SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(stream));
        }

        public static IReadOnlyList<Item> Load(string root)
        {
            string path = Path.Combine(root, FileName);
            try { return File.Exists(path) ? JsonSerializer.Deserialize<List<Item>>(File.ReadAllText(path)) ?? new() : new List<Item>(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new List<Item>(); }
        }

        /// <summary>Aynı hedef için eski bekleyen iş yenisiyle değişir.</summary>
        public static void Add(string root, Item item)
        {
            lock (Gate)
            {
                var items = Load(root).Where(i => !(i.Kind == item.Kind && i.Target.Equals(item.Target, StringComparison.OrdinalIgnoreCase)
                    && ((i.Kind != "mo2" && i.Kind != "mods") || i.Source == item.Source))).ToList();
                items.Add(item);
                Save(root, items);
            }
        }

        /// <summary>Kilidi kalkan işleri bir kez uygular; ekranda gösterilecek kısa satırları döndürür.</summary>
        public static List<string> RunDue(string root, Func<string, bool> isRunning, Action<string>? log = null)
        {
            var done = new List<string>();
            lock (Gate)
            {
                var items = Load(root).ToList();
                if (items.Count == 0) return done;
                foreach (var item in items.ToList())
                {
                    try
                    {
                        string process = item.Kind == "mo2" ? "ModOrganizer"
                            : item.Game is GameType.SkyrimSE or GameType.SkyrimVR ? "Skyrim" + (item.Game == GameType.SkyrimVR ? "VR" : "SE")
                            : item.Game == GameType.SkyrimLE ? "TESV" : item.Game is GameType.Fallout4 ? "Fallout4"
                            : item.Game == GameType.Fallout4VR ? "Fallout4VR" : item.Game == GameType.Fallout76 ? "Fallout76"
                            : item.Game == GameType.Fallout3 ? "Fallout3" : item.Game == GameType.FalloutNV ? "FalloutNV" : "Oblivion";
                        if (isRunning(process)) continue;
                        if (item.Hashes != null && item.Hashes.Any(h => !File.Exists(h.Key) || Sha(h.Key) != h.Value))
                            done.Add("Bekleyen yama kurulmadı: dosyalar bu arada değişmiş, yeniden çevirin.");
                        else if (item.Kind == "mo2")
                        {
                            if (File.Exists(item.Target)) ModManagerLocator.AddToMo2List(item.Target, item.Source);
                            done.Add($"{item.Source} Mod Organizer listesine eklendi.");
                        }
                        else if (!Directory.Exists(item.Source))
                            done.Add("Bekleyen yama kurulmadı: çeviri çıktısı silinmiş, yeniden çevirin.");
                        else if (item.Kind == "mods")
                        {
                            var applied = ModInPlaceWriter.Apply(item.Files!, item.Target, item.Game);
                            done.Add($"Bekleyen mod çevirisi yazıldı: {applied.Replaced + applied.Created} dosya.");
                        }
                        else
                        {
                            var result = PluginGameInstaller.Install(item.Source, item.Target, root, log, item.Game);
                            if (result.Success)
                            {
                                done.Add($"Bekleyen Türkçe yama kuruldu: {result.Copied} dosya.");
                                try { Automation.GamebryoMenuLocalizer.Run(GameCatalog.GetByType(item.Game), item.Target, root, log); }
                                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                                { log?.Invoke("Menü resimleri Türkçeleştirilemedi: " + ex.Message); }
                            }
                            else if (result.Error.StartsWith("Yasak", StringComparison.Ordinal)) done.Add(result.Error);
                            else { log?.Invoke(result.Error); continue; } // geçici kilit: iş kuyrukta kalır
                        }
                        items.Remove(item);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log?.Invoke(ex.Message); } // sonra yeniden denenir
                }
                Save(root, items);
            }
            return done;
        }

        private static void Save(string root, List<Item> items)
        {
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, FileName);
            if (items.Count == 0) File.Delete(path);
            else File.WriteAllText(path, JsonSerializer.Serialize(items));
        }
    }
}
