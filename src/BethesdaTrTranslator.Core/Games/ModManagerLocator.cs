using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>One installed mod found through Mod Organizer 2 or Vortex (read-only; nothing here is ever modified).</summary>
    public sealed class ManagedMod
    {
        public string Manager { get; init; } = string.Empty;   // "MO2" | "Vortex"
        public string Name { get; init; } = string.Empty;
        public string Directory { get; init; } = string.Empty; // mod root (plugins live here or in a Data subfolder)
        public string Label => $"{Manager}: {Name}";

        /// <summary>For mods copied straight into Data (Manager "Data"): the single plugin file; empty otherwise.</summary>
        public string PluginPath { get; init; } = string.Empty;

        /// <summary>Key used by the manual selection list: the mod folder, or the plugin path for Data mods.</summary>
        public string SelectionKey => PluginPath.Length > 0 ? PluginPath : Directory;

        /// <summary>False when the mod is switched off in the active MO2 profile (only listed when includeDisabled is requested).</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>MO2 profile modlist.txt that controls Enabled; empty for Vortex.</summary>
        public string ModListPath { get; init; } = string.Empty;

        /// <summary>Installed version as recorded by the manager (MO2 meta.ini "version"); empty if unknown.</summary>
        public string Version { get; init; } = string.Empty;

        /// <summary>Newest version the manager knows of (MO2 meta.ini "newestVersion", filled after "Check for updates" in MO2).</summary>
        public string LatestVersion { get; init; } = string.Empty;

        /// <summary>The manager reports a newer version than the installed one. Updating is done in MO2/Vortex itself.</summary>
        public bool HasUpdate =>
            LatestVersion.Length > 0 && Version.Length > 0 &&
            !string.Equals(LatestVersion, Version, StringComparison.OrdinalIgnoreCase) &&
            IsNewer(LatestVersion, Version);

        private static bool IsNewer(string latest, string current)
        {
            static int[] Parts(string s) => System.Text.RegularExpressions.Regex.Matches(s, @"\d+")
                .Select(m => int.TryParse(m.Value, out int n) ? n : 0).ToArray();
            int[] a = Parts(latest), b = Parts(current);
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y) return x > y;
            }
            return false;
        }
    }

    /// <summary>
    /// Finds mods installed via Mod Organizer 2 (default and portable instances, active profile's enabled list)
    /// and Vortex (staging folder from the deployment manifest, deployed mods only).
    /// Everything is read-only: mod files are only ever read, translations go to a separate output mod.
    /// </summary>
    public static class ModManagerLocator
    {
        public static List<ManagedMod> Discover(GameProfile profile, string installPath, IEnumerable<string>? extraFolders = null, bool includeDisabled = false)
        {
            var mods = new List<ManagedMod>();
            var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(IEnumerable<ManagedMod> found)
            {
                foreach (var m in found)
                    if (seenDirs.Add(Normalize(m.Directory)))
                        mods.Add(m);
            }

            var extras = (extraFolders ?? Array.Empty<string>())
                .Where(f => !string.IsNullOrWhiteSpace(f) && System.IO.Directory.Exists(f))
                .ToList();

            // Fallout 76 Mod Organizer kullanmaz; modları Quick Configuration ve Vortex kurar.
            if (profile.GameType == GameType.Fallout76) Add(OnlineMods.Discover(installPath, includeDisabled));
            else try { Add(DiscoverMo2(profile, installPath, extras, includeDisabled)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            try { Add(DiscoverVortex(profile, installPath, extras, includeDisabled)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            return mods;
        }

        /// <summary>
        /// Mod Kütüphanesi için yöneticide ŞİMDİ kurulu olanlar. Vortex taşınınca eski hazırlama klasöründe kalan ya da Vortex'in
        /// listesinden silinmiş modlar görünmez; açık/kapalı bilgisi dağıtımı beklemeden Vortex'in kendi kaydından gelir.
        /// </summary>
        public static List<ManagedMod> Installed(GameProfile profile, string installPath, IEnumerable<string>? extraFolders = null, IReadOnlyDictionary<string, VortexModInfo>? vortexMods = null)
        {
            var extras = (extraFolders ?? Array.Empty<string>()).Where(f => !string.IsNullOrWhiteSpace(f)).Select(Normalize).ToList();
            var staging = ReadVortexDeployment(installPath).StagingPaths.Select(Normalize).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var known = vortexMods ?? VortexStateReader.ReadMods(GameDetector.GetVortexGameDomain(profile.GameType));
            var result = new List<ManagedMod>();
            foreach (var mod in Discover(profile, installPath, extras, includeDisabled: true))
            {
                string folder = Normalize(Path.GetDirectoryName(mod.Directory) ?? string.Empty);
                if (mod.Manager != "Vortex" || extras.Contains(folder, StringComparer.OrdinalIgnoreCase)) { result.Add(mod); continue; }
                if (staging.Count > 0 && !staging.Contains(folder)) continue;
                if (known.Count > 0 && !known.ContainsKey(mod.Name)) continue;
                bool on = known.TryGetValue(mod.Name, out var info) && info.Enabled is { } state ? state : mod.Enabled;
                result.Add(on == mod.Enabled ? mod : new ManagedMod { Manager = mod.Manager, Name = mod.Name, Directory = mod.Directory, Version = mod.Version, LatestVersion = mod.LatestVersion, ModListPath = mod.ModListPath, Enabled = on });
            }
            return result;
        }

        /// <summary>
        /// Copies a finished mod folder into the matching MO2 instance (mods folder + top of the active profile's modlist, disabled-safe: never overwrites).
        /// Returns the new mod folder path, or null when no MO2 instance for this game exists or the name is taken.
        /// </summary>
        public static string? TryInstallIntoMo2(GameProfile profile, string installPath, string sourceModDir, string modName, string? pendingRoot = null, Func<bool>? mo2Running = null)
        {
            try
            {
                string mo2App = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModOrganizer");
                if (!System.IO.Directory.Exists(mo2App)) return null;
                foreach (string dir in System.IO.Directory.GetDirectories(mo2App))
                {
                    string ini = Path.Combine(dir, "ModOrganizer.ini");
                    if (!File.Exists(ini)) continue;
                    var kv = ReadIni(ini);
                    if (!MatchesGame(kv, profile, installPath)) continue;
                    string baseDir = kv.TryGetValue("base_directory", out var b) && System.IO.Directory.Exists(b) ? b : dir;
                    string modsDir = ResolveDir(kv.GetValueOrDefault("mod_directory"), baseDir) ?? Path.Combine(baseDir, "mods");
                    if (!System.IO.Directory.Exists(modsDir)) continue;
                    string dest = Path.Combine(modsDir, modName);
                    if (System.IO.Directory.Exists(dest))
                    {
                        // Yama zaten kurulu: yalnız dosyaları yenilenir, listedeki açık/kapalı durumu ve meta.ini kalır.
                        UpdateCopy(sourceModDir, dest, pendingRoot);
                        return dest;
                    }
                    CopyDir(sourceModDir, dest);
                    string profilesDir = ResolveDir(kv.GetValueOrDefault("profiles_directory"), baseDir) ?? Path.Combine(baseDir, "profiles");
                    string modlist = Path.Combine(profilesDir, kv.GetValueOrDefault("selected_profile") ?? "Default", "modlist.txt");
                    if (File.Exists(modlist))
                    {
                        // MO2 açıkken yazılan liste kapanışta ezilir: dosyalar hemen yerinde, liste satırı kapanınca eklenir.
                        if ((mo2Running ?? Mo2ModState.IsRunning)())
                            Deployment.PendingWork.Add(pendingRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder),
                                new Deployment.PendingWork.Item("mo2", modName, modlist, profile.GameType));
                        else AddToMo2List(modlist, modName);
                    }
                    return dest;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return null;
        }

        /// <summary>Mod yöneticisindeki kopyayı yeni çıktıyla günceller; değişen her dosyanın eskisi önce yedeklenir.</summary>
        internal static void UpdateCopy(string source, string dest, string? backupRoot = null)
        {
            string backup = Path.Combine(backupRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder),
                "ModBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_yonetici_kopyasi");
            foreach (string file in System.IO.Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(source, file), target = Path.Combine(dest, rel);
                if (rel.Equals("meta.ini", StringComparison.OrdinalIgnoreCase)) continue;
                byte[] bytes = File.ReadAllBytes(file);
                if (File.Exists(target))
                {
                    if (File.ReadAllBytes(target).AsSpan().SequenceEqual(bytes)) continue;
                    System.IO.Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(backup, rel))!);
                    File.Copy(target, Path.Combine(backup, rel), true);
                }
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                Deployment.LinkSafe.Write(target, bytes);
            }
        }

        /// <summary>Yama Vortex'e daha önce kurulduysa hazırlık klasöründeki kopyası da yenilenir.</summary>
        public static int UpdateVortexCopies(GameProfile profile, string installPath, string sourceModDir, string modName)
        {
            int n = 0;
            try
            {
                foreach (string staging in VortexStagingCandidates(profile, ReadVortexDeployment(installPath)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!System.IO.Directory.Exists(staging)) continue;
                    foreach (string dir in System.IO.Directory.GetDirectories(staging))
                    {
                        string name = Path.GetFileName(dir);
                        if (!name.Equals(modName, StringComparison.OrdinalIgnoreCase) && !name.StartsWith(modName + "-", StringComparison.OrdinalIgnoreCase)) continue;
                        UpdateCopy(sourceModDir, dir);
                        n++;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            return n;
        }

        internal static void AddToMo2List(string modlist, string modName)
        {
            var lines = File.ReadAllLines(modlist).ToList();
            if (lines.Any(l => l.Length > 1 && l.Substring(1).Equals(modName, StringComparison.OrdinalIgnoreCase))) return;
            int at = lines.FindIndex(l => l.Length > 0 && l[0] != '#');
            lines.Insert(at < 0 ? lines.Count : at, "+" + modName);
            File.WriteAllLines(modlist, lines);
        }

        /// <summary>Puts the mod ZIP into Vortex's downloads folder for this game; Vortex lists it there and installs it with one click.</summary>
        public static bool TryCopyZipToVortexDownloads(GameProfile profile, string zipPath)
        {
            try
            {
                string vortex = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vortex");
                if (!System.IO.Directory.Exists(vortex) || !File.Exists(zipPath)) return false;
                string dl = Path.Combine(vortex, "downloads", GameDetector.GetVortexGameDomain(profile.GameType));
                System.IO.Directory.CreateDirectory(dl);
                string dest = Path.Combine(dl, Path.GetFileName(zipPath));
                if (File.Exists(dest)) return false;
                File.Copy(zipPath, dest);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }

        private static void CopyDir(string src, string dst)
        {
            System.IO.Directory.CreateDirectory(dst);
            foreach (string f in System.IO.Directory.GetFiles(src))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), overwrite: false);
            foreach (string d in System.IO.Directory.GetDirectories(src))
                CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        // ---------------------------------------------------------------- MO2

        private static IEnumerable<ManagedMod> DiscoverMo2(GameProfile profile, string installPath, List<string> extras, bool includeDisabled)
        {
            var instanceDirs = new List<(string Dir, bool Explicit)>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string mo2App = Path.Combine(localApp, "ModOrganizer");
            if (System.IO.Directory.Exists(mo2App))
                foreach (string d in System.IO.Directory.GetDirectories(mo2App))
                    instanceDirs.Add((d, false));
            foreach (string e in extras)
                instanceDirs.Add((e, true));

            foreach (var (dir, isExplicit) in instanceDirs)
            {
                string ini = Path.Combine(dir, "ModOrganizer.ini");
                Dictionary<string, string> kv = File.Exists(ini) ? ReadIni(ini) : new(StringComparer.OrdinalIgnoreCase);

                string baseDir = kv.TryGetValue("base_directory", out var b) && System.IO.Directory.Exists(b) ? b : dir;
                string modsDir = ResolveDir(kv.GetValueOrDefault("mod_directory"), baseDir) ?? Path.Combine(baseDir, "mods");
                if (!System.IO.Directory.Exists(modsDir))
                {
                    // Explicit folder may itself be a "mods" folder (or a folder of mod folders).
                    if (isExplicit && LooksLikeModsFolder(dir)) modsDir = dir; else continue;
                }

                if (!isExplicit && !MatchesGame(kv, profile, installPath)) continue;

                string profilesDir = ResolveDir(kv.GetValueOrDefault("profiles_directory"), baseDir) ?? Path.Combine(baseDir, "profiles");
                string selected = kv.GetValueOrDefault("selected_profile") ?? "Default";
                string modlist = Path.Combine(profilesDir, selected, "modlist.txt");
                HashSet<string>? enabled = null;
                if (File.Exists(modlist))
                {
                    enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string line in File.ReadLines(modlist))
                        if (line.Length > 1 && line[0] == '+')
                            enabled.Add(line[1..].Trim());
                }

                foreach (string modDir in System.IO.Directory.GetDirectories(modsDir))
                {
                    string name = Path.GetFileName(modDir);
                    bool isOn = enabled == null || enabled.Contains(name);
                    if (!isOn && !includeDisabled) continue; // disabled in the active profile
                    string version = string.Empty, newest = string.Empty;
                    string meta = Path.Combine(modDir, "meta.ini");
                    if (File.Exists(meta))
                    {
                        try
                        {
                            var m = ReadIni(meta);
                            version = m.GetValueOrDefault("version") ?? string.Empty;
                            newest = m.GetValueOrDefault("newestVersion") ?? string.Empty;
                        }
                        catch (IOException) { }
                    }
                    yield return new ManagedMod { Manager = "MO2", Name = name, Directory = modDir, Version = version, LatestVersion = newest, Enabled = isOn, ModListPath = File.Exists(modlist) ? modlist : string.Empty };
                }
            }
        }

        /// <summary>MO2 instances of this game. Name is empty for a portable instance, whose folder also holds ModOrganizer.exe.</summary>
        public static List<(string Dir, string Name, IReadOnlyDictionary<string, string> Ini)> Mo2Instances(GameProfile profile, string installPath, IEnumerable<string>? extraFolders = null, string? localAppData = null)
        {
            string app = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModOrganizer");
            var dirs = System.IO.Directory.Exists(app) ? System.IO.Directory.GetDirectories(app).ToList() : new List<string>();
            dirs.AddRange(extraFolders ?? Array.Empty<string>());
            var found = new List<(string, string, IReadOnlyDictionary<string, string>)>();
            foreach (string dir in dirs)
            {
                string ini = Path.Combine(dir, "ModOrganizer.ini");
                if (!File.Exists(ini)) continue;
                var kv = ReadIni(ini);
                if (MatchesGame(kv, profile, installPath)) found.Add((dir, File.Exists(Path.Combine(dir, "ModOrganizer.exe")) ? "" : Path.GetFileName(dir.TrimEnd('\\')), kv));
            }
            return found;
        }

        /// <summary>Oyun MO2'de kurulu ve Vortex bu oyuna mod yerleştirmemiş.</summary>
        public static bool OnlyMo2(GameProfile profile, string installPath, IEnumerable<string>? extraFolders = null, string? localAppData = null) =>
            ReadVortexDeployment(installPath) is var vortex && !(vortex.Found && vortex.DeployedMods.Count > 0)
            && Mo2Instances(profile, installPath, extraFolders, localAppData).Count > 0;

        /// <summary>Switches a mod on/off in the MO2 profile modlist.txt ("+Name" / "-Name"). Returns false if not possible.</summary>
        public static bool SetMo2ModEnabled(ManagedMod mod, bool enable)
        {
            if (mod.ModListPath.Length == 0 || !File.Exists(mod.ModListPath)) return false;
            var lines = File.ReadAllLines(mod.ModListPath);
            bool changed = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > 1 && (lines[i][0] == '+' || lines[i][0] == '-') &&
                    string.Equals(lines[i][1..].Trim(), mod.Name, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = (enable ? "+" : "-") + mod.Name;
                    changed = true;
                    break;
                }
            }
            if (!changed) return false;
            File.WriteAllLines(mod.ModListPath, lines);
            return true;
        }

        private static bool LooksLikeModsFolder(string dir) =>
            System.IO.Directory.EnumerateDirectories(dir).Take(40).Any(d =>
                System.IO.Directory.EnumerateFiles(d, "*.es?", SearchOption.TopDirectoryOnly).Any());

        private static bool MatchesGame(Dictionary<string, string> ini, GameProfile profile, string installPath)
        {
            if (ini.TryGetValue("gamePath", out var gp) && !string.IsNullOrWhiteSpace(gp))
                return string.Equals(Normalize(gp), Normalize(installPath), StringComparison.OrdinalIgnoreCase);

            string gameName = ini.GetValueOrDefault("gameName") ?? string.Empty;
            if (gameName.Length == 0) return false;
            string key = Compact(gameName);
            string want = Compact(profile.DisplayName);
            return want.Contains(key, StringComparison.OrdinalIgnoreCase) || key.Contains(want, StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, string> ReadIni(string path)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0 || line[0] is '[' or ';' or '#') continue;
                string key = line[..eq].Trim();
                string val = line[(eq + 1)..].Trim();
                if (val.StartsWith("@ByteArray(", StringComparison.Ordinal) && val.EndsWith(')'))
                    val = val["@ByteArray(".Length..^1];
                val = val.Trim('"').Replace(@"\\", @"\").Replace('/', '\\');
                if (!result.ContainsKey(key)) result[key] = val;
            }
            return result;
        }

        private static string? ResolveDir(string? value, string baseDir)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string v = value.Replace("%BASE_DIR%", baseDir, StringComparison.OrdinalIgnoreCase);
            return Path.IsPathRooted(v) ? v : Path.GetFullPath(Path.Combine(baseDir, v));
        }

        // ---------------------------------------------------------------- Vortex

        /// <summary>What Vortex deployed into the game's Data folder (vortex.deployment*.json), read-only.</summary>
        public sealed class VortexDeployment
        {
            public List<string> StagingPaths { get; } = new();
            /// <summary>Data-relative file path → staging mod folder name that provided it.</summary>
            public Dictionary<string, string> FileSources { get; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> DeployedMods { get; } = new(StringComparer.OrdinalIgnoreCase);
            public bool Found { get; set; }

            /// <summary>Staging folder of the mod that deployed this Data file, or null.</summary>
            public string? SourceModDirectory(string dataRelativePath)
            {
                if (!FileSources.TryGetValue(dataRelativePath.Replace('/', '\\'), out string? src)) return null;
                foreach (string s in StagingPaths)
                {
                    string dir = Path.Combine(s, src);
                    if (System.IO.Directory.Exists(dir)) return dir;
                }
                return null;
            }
        }

        public static VortexDeployment ReadVortexDeployment(string installPath)
        {
            var result = new VortexDeployment();
            string dataDir = Path.Combine(installPath, "Data");
            if (!System.IO.Directory.Exists(dataDir)) return result;
            foreach (string manifest in System.IO.Directory.EnumerateFiles(dataDir, "vortex.deployment*.json"))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllBytes(manifest));
                    var root = doc.RootElement;
                    result.Found = true;
                    if (root.TryGetProperty("stagingPath", out var sp) && sp.GetString() is { Length: > 0 } staging && System.IO.Directory.Exists(staging))
                        result.StagingPaths.Add(Normalize(staging));
                    if (root.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array)
                        foreach (var f in files.EnumerateArray())
                        {
                            if (!f.TryGetProperty("source", out var s) || s.GetString() is not { Length: > 0 } src) continue;
                            result.DeployedMods.Add(src);
                            if (f.TryGetProperty("relPath", out var rp) && rp.GetString() is { Length: > 0 } rel)
                                result.FileSources[rel.Replace('/', '\\')] = src;
                        }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            }
            return result;
        }

        /// <summary>Vortex staging folders for a game: manifest staging path, per-user (%APPDATA%) and shared (%PROGRAMDATA%) defaults.</summary>
        public static List<string> VortexStagingCandidates(GameProfile profile, VortexDeployment deployment)
        {
            string domain = GameDetector.GetVortexGameDomain(profile.GameType);
            var dirs = new List<string>(deployment.StagingPaths);
            foreach (string baseDir in new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vortex"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "vortex")
            })
            {
                string d = Path.Combine(baseDir, domain, "mods");
                if (System.IO.Directory.Exists(d)) dirs.Add(Normalize(d));
            }
            return dirs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static IEnumerable<ManagedMod> DiscoverVortex(GameProfile profile, string installPath, List<string> extras, bool includeDisabled)
        {
            // Vortex records the staging folder and every deployed mod in the game's Data folder.
            var deployment = ReadVortexDeployment(installPath);
            var stagingDirs = VortexStagingCandidates(profile, deployment);
            // User-supplied folders that are not MO2 instances are treated as a Vortex staging / mods folder.
            foreach (string e in extras)
                if (!File.Exists(Path.Combine(e, "ModOrganizer.ini")) && !System.IO.Directory.Exists(Path.Combine(e, "mods")) && LooksLikeModsFolder(e))
                    stagingDirs.Add(Normalize(e));

            var manifestStaging = new HashSet<string>(deployment.StagingPaths, StringComparer.OrdinalIgnoreCase);
            var extraSet = new HashSet<string>(extras.Select(Normalize), StringComparer.OrdinalIgnoreCase);
            foreach (string staging in stagingDirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (string modDir in System.IO.Directory.GetDirectories(staging))
                {
                    string name = Path.GetFileName(modDir);
                    // With a manifest, only mods Vortex actually deployed into Data are active in the game. Mods in a
                    // staging folder the manifest does not point to are installed in Vortex but not deployed.
                    // Without a manifest Vortex has not deployed anything into this game: default staging mods are inactive.
                    bool on = extraSet.Contains(staging) ||
                              (!deployment.Found ? false :
                              (deployment.DeployedMods.Contains(name) && (manifestStaging.Count == 0 || manifestStaging.Contains(staging))));
                    if (!on && !includeDisabled) continue;
                    yield return new ManagedMod { Manager = "Vortex", Name = name, Directory = modDir, Enabled = on };
                }
            }
        }

        /// <summary>
        /// Mods copied straight into Data without a manager: plugins that are not base game / DLC / Creation Club /
        /// Bethesda files and were not deployed by Vortex. One entry per plugin (Directory = Data, PluginPath = plugin).
        /// </summary>
        public static List<ManagedMod> DiscoverDataMods(GameProfile profile, string installPath)
        {
            var result = new List<ManagedMod>();
            if (profile.GameType == GameType.Fallout76) return result; // Data içindeki eklentiler (NW.esm) Bethesda'nındır
            string dataDir = Path.Combine(installPath, "Data");
            if (!System.IO.Directory.Exists(dataDir)) return result;
            var deployment = ReadVortexDeployment(installPath);
            try
            {
                foreach (string f in System.IO.Directory.EnumerateFiles(dataDir, "*.*", SearchOption.TopDirectoryOnly))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext is not (".esp" or ".esm" or ".esl")) continue;
                    string fn = Path.GetFileName(f);
                    if (IsOfficialPluginName(profile, fn) || deployment.FileSources.ContainsKey(fn)) continue;
                    result.Add(new ManagedMod { Manager = "Data", Name = Path.GetFileNameWithoutExtension(f), Directory = dataDir, PluginPath = f });
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return result.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Base game, official DLC, Creation Club (cc*.es?) and other Bethesda-shipped plugins.</summary>
        public static bool IsOfficialPluginName(GameProfile profile, string fileName) =>
            profile.BasePluginNames.Contains(fileName, StringComparer.OrdinalIgnoreCase) ||
            profile.OfficialDlcNames.Contains(fileName, StringComparer.OrdinalIgnoreCase) ||
            ModTranslationAdvisor.OfficialNonModPlugins.Contains(fileName) ||
            (profile.SupportsCreationClub && fileName.StartsWith("cc", StringComparison.OrdinalIgnoreCase));

        private static string Normalize(string p)
        {
            try { return Path.GetFullPath(p.Replace('/', '\\')).TrimEnd('\\'); }
            catch (ArgumentException) { return p.TrimEnd('\\', '/'); }
        }

        private static string Compact(string s) =>
            new string(s.Where(char.IsLetterOrDigit).ToArray());
    }
}
