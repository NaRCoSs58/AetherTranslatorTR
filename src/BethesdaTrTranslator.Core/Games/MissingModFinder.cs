using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    public enum MissingModState
    {
        Disabled,    // mod yöneticisinde kurulu ama kapalı
        Downloaded,  // arşivi bilgisayarda, kurulmamış
        NotFound     // indirilmesi gerekiyor
    }

    public sealed class MissingMod
    {
        /// <summary>Eksik dosya ya da araç ("SkyUI_SE.esp", "SKSE64").</summary>
        public string Requirement { get; init; } = string.Empty;
        /// <summary>Bilinen mod adı; bilinmiyorsa dosya adı.</summary>
        public string Title { get; init; } = string.Empty;
        public string Reason { get; init; } = string.Empty;
        public List<string> NeededBy { get; } = new();
        public int NexusId { get; init; }
        public MissingModState State { get; set; } = MissingModState.NotFound;
        public ManagedMod? DisabledMod { get; set; }
        public string ArchivePath { get; set; } = string.Empty;
        /// <summary>Arşivin içinde eksik dosya görüldü (true) ya da yalnızca adı benziyor (false).</summary>
        public bool ArchiveVerified { get; set; }
        public string SearchText => Regex.Replace(Path.GetFileNameWithoutExtension(Title), @"[_\-]+", " ").Trim();
    }

    /// <summary>
    /// Kurulu modların çalışması için gereken ama eksik olan modları bulur. Yalnızca yerel dosyaları okur, ağ kullanmaz ve
    /// hiçbir oyun dosyasını değiştirmez. Kurulum mod yöneticisine bırakılır.
    /// </summary>
    public static class MissingModFinder
    {
        // Dosya adı → Nexus mod sayfası (22.12.2026'da mod adlarıyla doğrulandı).
        private static readonly Dictionary<GameFamily, Dictionary<string, (string Title, int Id)>> Known = new()
        {
            [GameFamily.Skyrim] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["SkyUI_SE.esp"] = ("SkyUI", 12604),
                ["unofficial skyrim special edition patch.esp"] = ("Unofficial Skyrim Special Edition Patch", 266),
                ["RaceMenu.esp"] = ("RaceMenu", 19080), ["RaceMenuPlugin.esp"] = ("RaceMenu", 19080),
                ["Campfire.esm"] = ("Campfire", 667), ["FNIS.esp"] = ("FNIS SE", 3038),
                ["XPMSE.esp"] = ("XP32 Maximum Skeleton - XPMSSE", 1988), ["MCMHelper.esp"] = ("MCM Helper", 53000),
                ["LegacyoftheDragonborn.esm"] = ("Legacy of the Dragonborn SSE", 11802),
                ["Ordinator - Perks of Skyrim.esp"] = ("Ordinator - Perks of Skyrim", 1137),
                ["AI Overhaul.esp"] = ("AI Overhaul SSE", 21654)
            },
            [GameFamily.Fallout4] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Unofficial Fallout 4 Patch.esp"] = ("Unofficial Fallout 4 Patch", 4598),
                ["Armorsmith Extended.esp"] = ("Armorsmith Extended", 2228),
                ["ArmorKeywords.esm"] = ("Armor and Weapon Keywords (AWKCR)", 6091),
                ["HUDFramework.esm"] = ("HUDFramework", 20309), ["LooksMenu.esp"] = ("LooksMenu", 12631),
                ["WorkshopFramework.esm"] = ("Workshop Framework", 35004)
            },
            [GameFamily.FalloutNV] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["YUP - Base Game + All DLC.esm"] = ("YUP", 51664), ["The Mod Configuration Menu.esp"] = ("The Mod Configuration Menu", 42507)
            },
            [GameFamily.Fallout3] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Unofficial Fallout 3 Patch.esm"] = ("Updated Unofficial Fallout 3 Patch", 19122)
            },
            [GameFamily.OblivionClassic] = new(StringComparer.OrdinalIgnoreCase)
            {
                ["Unofficial Oblivion Patch.esp"] = ("Unofficial Oblivion Patch", 5296)
            }
        };

        private sealed record Extender(string Title, int Id, string Folder, string LoaderPattern, string AddressTitle = "", int AddressId = 0);

        private static Extender? ExtenderFor(GameType game) => game switch
        {
            GameType.SkyrimSE => new("SKSE64", 30379, "SKSE", "skse64_loader.exe", "Address Library for SKSE Plugins", 32444),
            GameType.Fallout4 => new("F4SE", 42147, "F4SE", "f4se_loader.exe", "Address Library for F4SE Plugins", 47327),
            GameType.FalloutNV => new("xNVSE", 67883, "NVSE", "nvse_*.dll"),
            GameType.Fallout3 => new("FOSE", 8606, "FOSE", "fose_*.dll"),
            GameType.OblivionClassic => new("xOBSE", 37952, "OBSE", "obse_*.dll"),
            _ => null
        };

        public static List<MissingMod> Find(
            GameProfile profile, string installPath, IReadOnlyList<ManagedMod> mods, IEnumerable<string>? downloadFolders = null, string? localAppData = null)
        {
            var result = new Dictionary<string, MissingMod>(StringComparer.OrdinalIgnoreCase);
            string data = Path.Combine(installPath, "Data");
            var roots = mods.Where(m => m.Enabled && m.Directory.Length > 0).Select(m => m.Directory)
                .Append(data).Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var plugins = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
                foreach (string file in PluginsIn(root))
                    plugins.TryAdd(Path.GetFileName(file), file);

            // Eklenti listesinde kapalı duran dosya oyuna yüklenmez; gerektirdiği mod da eksik sayılmaz (MO2'nin listesi kendi profilindedir).
            var off = mods.Any(m => m.ModListPath.Length > 0) ? new HashSet<string>() : BethesdaTrTranslator.Core.Performance.ConflictScanner.SwitchedOff(profile.GameType, localAppData);

            var known = Known.GetValueOrDefault(GameCatalog.GetFamily(profile.GameType));
            foreach (var (name, path) in plugins)
            {
                if (off.Contains(name)) continue;
                IReadOnlyList<string> masters;
                try { masters = PluginRecordCodec.ReadMasterNames(path, profile.GameType); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or OverflowException) { continue; }
                foreach (string master in masters)
                {
                    if (plugins.ContainsKey(master)) continue;
                    if (!result.TryGetValue(master, out var item))
                    {
                        (string Title, int Id) info = known != null && known.TryGetValue(master, out var k) ? k : (Path.GetFileNameWithoutExtension(master), 0);
                        bool official = ModManagerLocator.IsOfficialPluginName(profile, master);
                        result[master] = item = new MissingMod
                        {
                            Requirement = master, Title = info.Title, NexusId = info.Id,
                            Reason = official ? "Oyunun kendi dosyası ya da ek paketi eksik." : "Bu dosya olmadan oyun açılışta kapanabilir."
                        };
                    }
                    item.NeededBy.Add(name);
                }
            }

            FindExtenderProblems(profile, installPath, roots, result);

            var disabled = mods.Where(m => !m.Enabled && Directory.Exists(m.Directory)).ToList();
            var archives = Archives(downloadFolders ?? DefaultDownloadFolders(profile));
            foreach (var item in result.Values)
            {
                item.DisabledMod = disabled.FirstOrDefault(m => PluginsIn(m.Directory).Any(f => Path.GetFileName(f).Equals(item.Requirement, StringComparison.OrdinalIgnoreCase)));
                if (item.DisabledMod != null) { item.State = MissingModState.Disabled; continue; }
                var hit = archives.FirstOrDefault(a => ZipContains(a, item.Requirement));
                item.ArchiveVerified = hit != null;
                hit ??= archives.FirstOrDefault(a => NameMatches(a, item.SearchText));
                if (hit != null) { item.State = MissingModState.Downloaded; item.ArchivePath = hit; }
            }
            return result.Values.OrderBy(m => m.State).ThenByDescending(m => m.NeededBy.Count).ThenBy(m => m.Title, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void FindExtenderProblems(GameProfile profile, string installPath, List<string> roots, Dictionary<string, MissingMod> result)
        {
            if (ExtenderFor(profile.GameType) is not { } ext) return;
            var folders = roots.SelectMany(r => new[] { Path.Combine(r, ext.Folder, "Plugins"), Path.Combine(r, "Data", ext.Folder, "Plugins") })
                .Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var dlls = folders.SelectMany(f => SafeFiles(f, "*.dll")).Select(f => Path.GetFileName(f)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (dlls.Count == 0) return;

            // MO2 kök dosyalarını mod içinde ("Root" klasörü) tutabilir.
            bool loader = SafeFiles(installPath, ext.LoaderPattern).Any() ||
                roots.Any(r => SafeFiles(Path.Combine(r, "Root"), ext.LoaderPattern).Any());
            if (!loader)
            {
                var m = new MissingMod { Requirement = ext.Title, Title = ext.Title, NexusId = ext.Id, Reason = $"{dlls.Count} mod dosyası {ext.Title} olmadan çalışmaz." };
                m.NeededBy.AddRange(dlls);
                result[ext.Title] = m;
            }
            if (ext.AddressId == 0) return;
            string version = GameVersion(profile, installPath).Replace('.', '-');
            var bins = folders.SelectMany(f => SafeFiles(f, "version*.bin")).Select(f => Path.GetFileNameWithoutExtension(f)!).ToList();
            bool covers = version.Length == 0 ? bins.Count > 0 : bins.Any(b => b.EndsWith("-" + version, StringComparison.OrdinalIgnoreCase));
            if (covers) return;
            var a = new MissingMod
            {
                Requirement = ext.AddressTitle, Title = ext.AddressTitle, NexusId = ext.AddressId,
                Reason = bins.Count == 0
                    ? "Betik modlarının çoğu bu kitaplığı ister."
                    : $"Kurulu ama oyunun {version.Replace('-', '.')} sürümünü içermiyor; güncellenmeli."
            };
            a.NeededBy.AddRange(dlls);
            result[ext.AddressTitle] = a;
        }

        private static string GameVersion(GameProfile profile, string installPath)
        {
            foreach (string exe in profile.ExecutableNames)
            {
                string path = Path.Combine(installPath, exe);
                if (!File.Exists(path)) continue;
                var v = FileVersionInfo.GetVersionInfo(path);
                if (v.FileMajorPart > 0) return $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}.{v.FilePrivatePart}";
            }
            return string.Empty;
        }

        private static IEnumerable<string> PluginsIn(string root) =>
            new[] { root, Path.Combine(root, "Data") }.SelectMany(d => SafeFiles(d, "*.es?"))
                .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".esp" or ".esm" or ".esl");

        private static string[] SafeFiles(string dir, string pattern)
        {
            try { return Directory.Exists(dir) ? Directory.GetFiles(dir, pattern) : Array.Empty<string>(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
        }

        public static List<string> DefaultDownloadFolders(GameProfile profile)
        {
            string domain = GameDetector.GetVortexGameDomain(profile.GameType);
            string vortex = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vortex", "downloads");
            var list = new List<string>
            {
                Path.Combine(vortex, domain),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
            };
            if (profile.GameType == GameType.SkyrimSE) { list.Add(Path.Combine(vortex, "skyrimse")); list.Add(Path.Combine(vortex, "skyrimspecialedition")); }
            string mo2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModOrganizer");
            try { if (Directory.Exists(mo2)) list.AddRange(Directory.GetDirectories(mo2).Select(d => Path.Combine(d, "downloads"))); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static List<string> Archives(IEnumerable<string> folders) =>
            folders.SelectMany(f => SafeFiles(f, "*.*"))
                .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".zip" or ".7z" or ".rar")
                .OrderByDescending(File.GetLastWriteTimeUtc).ToList();

        private static bool ZipContains(string archive, string fileName)
        {
            if (!archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                using var zip = ZipFile.OpenRead(archive);
                return zip.Entries.Any(e => e.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { return false; }
        }

        // "SkyUI" ↔ "SkyUI_5_2_SE-12604-5-2SE.7z": addaki bütün anlamlı kelimeler dosya adında sırayla geçmeli.
        private static bool NameMatches(string archive, string title)
        {
            static string Key(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", " ").Trim();
            string file = " " + Key(Path.GetFileNameWithoutExtension(archive)) + " ", want = Key(title);
            return want.Length >= 5 && file.StartsWith(" " + want + " ", StringComparison.Ordinal);
        }
    }
}
