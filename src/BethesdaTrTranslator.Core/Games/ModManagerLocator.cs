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

            try { Add(DiscoverMo2(profile, installPath, extras, includeDisabled)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            try { Add(DiscoverVortex(profile, installPath, extras)); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            return mods;
        }

        /// <summary>
        /// Copies a finished mod folder into the matching MO2 instance (mods folder + top of the active profile's modlist, disabled-safe: never overwrites).
        /// Returns the new mod folder path, or null when no MO2 instance for this game exists or the name is taken.
        /// </summary>
        public static string? TryInstallIntoMo2(GameProfile profile, string installPath, string sourceModDir, string modName)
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
                    if (System.IO.Directory.Exists(dest)) return null;
                    CopyDir(sourceModDir, dest);
                    string profilesDir = ResolveDir(kv.GetValueOrDefault("profiles_directory"), baseDir) ?? Path.Combine(baseDir, "profiles");
                    string modlist = Path.Combine(profilesDir, kv.GetValueOrDefault("selected_profile") ?? "Default", "modlist.txt");
                    if (File.Exists(modlist))
                    {
                        var lines = File.ReadAllLines(modlist).ToList();
                        int at = lines.FindIndex(l => l.Length > 0 && l[0] != '#');
                        lines.Insert(at < 0 ? lines.Count : at, "+" + modName);
                        File.WriteAllLines(modlist, lines);
                    }
                    return dest;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return null;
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

        private static IEnumerable<ManagedMod> DiscoverVortex(GameProfile profile, string installPath, List<string> extras)
        {
            var stagingDirs = new List<string>();
            string dataDir = Path.Combine(installPath, "Data");

            // Vortex records the staging folder and every deployed mod in the game's Data folder.
            HashSet<string>? deployed = null;
            if (System.IO.Directory.Exists(dataDir))
            {
                foreach (string manifest in System.IO.Directory.EnumerateFiles(dataDir, "vortex.deployment*.json"))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllBytes(manifest));
                    var root = doc.RootElement;
                    if (root.TryGetProperty("stagingPath", out var sp) && sp.GetString() is { Length: > 0 } staging
                        && System.IO.Directory.Exists(staging))
                        stagingDirs.Add(staging);
                    if (root.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array)
                    {
                        deployed ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var f in files.EnumerateArray())
                            if (f.TryGetProperty("source", out var s) && s.GetString() is { Length: > 0 } src)
                                deployed.Add(src);
                    }
                }
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string defaultStaging = Path.Combine(appData, "Vortex", GameDetector.GetVortexGameDomain(profile.GameType), "mods");
            if (System.IO.Directory.Exists(defaultStaging)) stagingDirs.Add(defaultStaging);
            // User-supplied folders that are not MO2 instances are treated as a Vortex staging / mods folder.
            foreach (string e in extras)
                if (!File.Exists(Path.Combine(e, "ModOrganizer.ini")) && !System.IO.Directory.Exists(Path.Combine(e, "mods")) && LooksLikeModsFolder(e))
                    stagingDirs.Add(e);

            foreach (string staging in stagingDirs.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (string modDir in System.IO.Directory.GetDirectories(staging))
                {
                    string name = Path.GetFileName(modDir);
                    // With a manifest, only mods Vortex actually deploys count (disabled ones are skipped).
                    if (deployed != null && !deployed.Contains(name)) continue;
                    yield return new ManagedMod { Manager = "Vortex", Name = name, Directory = modDir };
                }
            }
        }

        private static string Normalize(string p)
        {
            try { return Path.GetFullPath(p.Replace('/', '\\')).TrimEnd('\\'); }
            catch (ArgumentException) { return p.TrimEnd('\\', '/'); }
        }

        private static string Compact(string s) =>
            new string(s.Where(char.IsLetterOrDigit).ToArray());
    }
}
