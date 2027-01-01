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
            if (IsHardLinked(target)) { File.WriteAllBytes(target, bytes); return; }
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

        /// <summary>Kind "plugins": Source = çıktı klasörü, Target = oyun klasörü. Kind "mo2": Source = mod adı, Target = modlist.txt.</summary>
        public sealed record Item(string Kind, string Source, string Target, GameType Game);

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
                    && (i.Kind != "mo2" || i.Source == item.Source))).ToList();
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
                            : item.Game == GameType.Fallout3 ? "Fallout3" : item.Game == GameType.FalloutNV ? "FalloutNV" : "Oblivion";
                        if (isRunning(process)) continue;
                        if (item.Kind == "mo2")
                        {
                            if (File.Exists(item.Target)) ModManagerLocator.AddToMo2List(item.Target, item.Source);
                            done.Add($"{item.Source} Mod Organizer listesine eklendi.");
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
                            else done.Add("Bekleyen yama kurulamadı: " + result.Error);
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
