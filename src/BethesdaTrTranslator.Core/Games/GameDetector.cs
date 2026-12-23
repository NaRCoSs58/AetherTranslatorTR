using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32;

namespace BethesdaTrTranslator.Core.Games
{
    public static class GameDetector
    {
        public static List<GameDetectionResult> AutoDetectAll()
        {
            var results = new List<GameDetectionResult>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var steamLibraries = OperatingSystem.IsWindows() ? FindSteamLibraryPaths() : new List<string>();
            var epicPaths = OperatingSystem.IsWindows() ? FindEpicInstallPaths() : new List<string>();
            var shallowCandidates = FindShallowGameFolders();

            foreach (var profile in GameCatalog.AllProfiles)
            {
                GameDetectionResult? detected = null;

                if (OperatingSystem.IsWindows())
                    detected = TryDetectFromRegistry(profile);

                detected ??= TryDetectFromSteamLibraries(profile, steamLibraries);
                detected ??= TryDetectFromPathList(profile, epicPaths, "Epic Games Manifest");
                detected ??= TryDetectFromPathList(profile, shallowCandidates, "Sürücü / Klasör Taraması");

                if (detected != null && seenPaths.Add(detected.InstallPath))
                {
                    PopulateVersionInfo(detected);
                    results.Add(detected);
                }
            }

            return results;
        }

        public static GameDetectionResult? AutoDetectForFamily(GameFamily family)
        {
            var all = AutoDetectAll();
            var candidates = GameCatalog.GetProfilesForFamily(family);
            foreach (var profile in candidates)
            {
                var hit = all.FirstOrDefault(r => r.Profile?.GameType == profile.GameType);
                if (hit != null) return hit;
            }
            return null;
        }

        public static GameDetectionResult DetectFromManualFolder(string selectedFolder, GameFamily family)
        {
            var profiles = GameCatalog.GetProfilesForFamily(family);
            foreach (var p in profiles)
            {
                var res = DetectFromManualFolder(selectedFolder, p.GameType);
                if (res.Found) return res;
            }
            return DetectFromManualFolder(selectedFolder, (GameType?)null);
        }

        public static void PopulateVersionInfo(GameDetectionResult result)
        {
            if (!result.Found || result.Profile == null || string.IsNullOrEmpty(result.InstallPath))
                return;

            foreach (string exe in result.Profile.ExecutableNames)
            {
                string exePath = Path.Combine(result.InstallPath, exe);
                if (!File.Exists(exePath)) continue;
                try
                {
                    var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);
                    string ver = !string.IsNullOrWhiteSpace(vi.FileVersion) ? vi.FileVersion : $"{vi.ProductMajorPart}.{vi.ProductMinorPart}.{vi.ProductBuildPart}";
                    result.GameVersion = ver;
                    result.EditionLabel = ClassifyEdition(result.Profile.GameType, vi);
                    break;
                }
                catch { }
            }

            if (result.Profile.SupportsCreationClub && Directory.Exists(result.DataPath))
            {
                result.CreationClubCount = Directory.GetFiles(result.DataPath, "cc*.*", SearchOption.TopDirectoryOnly)
                    .Count(f => f.EndsWith(".esl", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".esm", StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                result.CreationClubCount = 0;
            }
        }

        private static string ClassifyEdition(GameType type, System.Diagnostics.FileVersionInfo vi)
        {
            int major = vi.FileMajorPart;
            int minor = vi.FileMinorPart;
            int build = vi.FileBuildPart;

            return type switch
            {
                GameType.SkyrimSE => (major > 1 || (major == 1 && minor >= 6))
                    ? $"Special / Anniversary Edition Güncel (v{vi.FileVersion})"
                    : $"Special Edition Klasik (v{vi.FileVersion})",
                GameType.SkyrimVR => $"Skyrim VR (v{vi.FileVersion})",
                GameType.SkyrimLE => $"Original / Legendary Edition 2011 (v{vi.FileVersion})",
                GameType.Fallout4 => (major > 1 || (major == 1 && minor >= 11) || (major == 1 && minor == 10 && build >= 980))
                    ? $"Next-Gen / Anniversary Edition (v{vi.FileVersion})"
                    : $"Standard / GOTY Klasik (v{vi.FileVersion})",
                GameType.Fallout4VR => $"Fallout 4 VR (v{vi.FileVersion})",
                GameType.Fallout76 => $"Fallout 76 (v{vi.FileVersion})",
                GameType.Fallout3 => $"Fallout 3 (v{vi.FileVersion})",
                GameType.FalloutNV => $"Fallout: New Vegas (v{vi.FileVersion})",
                _ => $"v{vi.FileVersion}"
            };
        }

        public static GameDetectionResult DetectFromManualFolder(string selectedFolder, GameType? preferredGame = null)
        {
            if (string.IsNullOrWhiteSpace(selectedFolder) || !Directory.Exists(selectedFolder))
            {
                return new GameDetectionResult
                {
                    Found = false,
                    StatusMessage = "Seçilen klasör bulunamadı."
                };
            }

            string candidateRoot = selectedFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(Path.GetFileName(candidateRoot), "Data", StringComparison.OrdinalIgnoreCase))
            {
                string? parent = Path.GetDirectoryName(candidateRoot);
                if (!string.IsNullOrEmpty(parent))
                    candidateRoot = parent;
            }

            var profilesToCheck = new List<GameProfile>();
            if (preferredGame.HasValue)
                profilesToCheck.Add(GameCatalog.GetByType(preferredGame.Value));
            profilesToCheck.AddRange(GameCatalog.AllProfiles);

            foreach (var profile in profilesToCheck)
            {
                if (MatchesGameFolder(candidateRoot, profile))
                {
                    var res = new GameDetectionResult
                    {
                        Found = true,
                        Profile = profile,
                        InstallPath = candidateRoot,
                        DataPath = Path.Combine(candidateRoot, "Data"),
                        DetectionSource = "Manuel Klasör Seçimi",
                        StatusMessage = $"{profile.DisplayName} doğrulandı."
                    };
                    PopulateVersionInfo(res);
                    return res;
                }
            }

            return new GameDetectionResult
            {
                Found = false,
                InstallPath = candidateRoot,
                StatusMessage = "Seçilen klasörde Skyrim veya Fallout kurulumu (Data klasörü ve oyun .exe / ana .esm) bulunamadı."
            };
        }

        public static string? DetectModOrganizerModsFolder(GameProfile profile)
        {
            var candidateRoots = new List<string>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string mo2App = Path.Combine(localApp, "ModOrganizer");

            if (Directory.Exists(mo2App))
            {
                foreach (string instDir in Directory.GetDirectories(mo2App))
                {
                    string ini = Path.Combine(instDir, "ModOrganizer.ini");
                    if (File.Exists(ini))
                    {
                        foreach (string line in File.ReadAllLines(ini))
                        {
                            if (line.StartsWith("mod_directory=", StringComparison.OrdinalIgnoreCase))
                            {
                                string modDir = line["mod_directory=".Length..].Trim().Replace('/', '\\');
                                if (Directory.Exists(modDir))
                                    candidateRoots.Add(modDir);
                            }
                        }
                    }

                    string defaultMods = Path.Combine(instDir, "mods");
                    if (Directory.Exists(defaultMods))
                        candidateRoots.Add(defaultMods);
                }
            }

            foreach (string root in candidateRoots)
            {
                bool isSkyrim = profile.GameType is GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR;
                bool isFallout = profile.GameType is GameType.Fallout4 or GameType.Fallout4VR or GameType.Fallout3 or GameType.FalloutNV or GameType.Fallout76;

                if (profile.GameType == GameType.SkyrimVR && root.Contains("Skyrim VR", StringComparison.OrdinalIgnoreCase))
                    return root;
                if (isSkyrim && root.Contains("Skyrim", StringComparison.OrdinalIgnoreCase))
                    return root;
                if (profile.GameType == GameType.Fallout4VR && root.Contains("Fallout 4 VR", StringComparison.OrdinalIgnoreCase))
                    return root;
                if (profile.GameType == GameType.FalloutNV && (root.Contains("New Vegas", StringComparison.OrdinalIgnoreCase) || root.Contains("FalloutNV", StringComparison.OrdinalIgnoreCase)))
                    return root;
                if (profile.GameType == GameType.Fallout3 && root.Contains("Fallout 3", StringComparison.OrdinalIgnoreCase))
                    return root;
                if (isFallout && root.Contains("Fallout", StringComparison.OrdinalIgnoreCase))
                    return root;
            }

            return candidateRoots.FirstOrDefault();
        }

        public static string GetVortexGameDomain(GameType gameType) => gameType switch
        {
            GameType.SkyrimSE => "skyrimse",
            GameType.SkyrimLE => "skyrim",
            GameType.SkyrimVR => "skyrimvr",
            GameType.Fallout4 => "fallout4",
            GameType.Fallout4VR => "fallout4vr",
            GameType.Fallout76 => "fallout76",
            GameType.Fallout3 => "fallout3",
            GameType.FalloutNV => "falloutnv",
            GameType.OblivionClassic => "oblivion",
            _ => "skyrimse"
        };

        /// <summary>
        /// Returns Vortex Downloads folder for the target game if Vortex is installed on this PC.
        /// Placing a mod ZIP here makes it appear ready-to-install inside Vortex.
        /// </summary>
        public static string? DetectVortexDownloadsFolder(GameProfile profile)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string vortexRoot = Path.Combine(appData, "Vortex");
            if (!Directory.Exists(vortexRoot))
                return null;

            string domain = GetVortexGameDomain(profile.GameType);
            string gameDownloads = Path.Combine(vortexRoot, "downloads", domain);
            if (Directory.Exists(gameDownloads))
                return gameDownloads;

            string downloadsRoot = Path.Combine(vortexRoot, "downloads");
            return Directory.Exists(downloadsRoot) ? gameDownloads : null;
        }

        public static string? DetectVortexStagingFolder(GameProfile profile)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string vortexRoot = Path.Combine(appData, "Vortex");
            if (!Directory.Exists(vortexRoot))
                return null;

            string domain = GetVortexGameDomain(profile.GameType);
            string candidate = Path.Combine(vortexRoot, domain, "mods");
            return Directory.Exists(candidate) ? candidate : null;
        }

        private static bool MatchesGameFolder(string rootPath, GameProfile profile)
        {
            string dataPath = Path.Combine(rootPath, "Data");
            if (!Directory.Exists(dataPath) && profile.GameType != GameType.OblivionRemastered)
                return false;

            foreach (string exe in profile.ExecutableNames)
            {
                if (File.Exists(Path.Combine(rootPath, exe)))
                    return true;
            }

            foreach (string basePlugin in profile.BasePluginNames)
            {
                if (File.Exists(Path.Combine(dataPath, basePlugin)))
                    return true;
            }

            return false;
        }

        private static GameDetectionResult? TryDetectFromPathList(GameProfile profile, IEnumerable<string> paths, string sourceLabel)
        {
            foreach (string p in paths)
            {
                if (MatchesGameFolder(p, profile))
                {
                    return new GameDetectionResult
                    {
                        Found = true,
                        Profile = profile,
                        InstallPath = p,
                        DataPath = Path.Combine(p, "Data"),
                        DetectionSource = sourceLabel,
                        StatusMessage = $"{profile.DisplayName} tespit edildi."
                    };
                }
            }
            return null;
        }

        [SupportedOSPlatform("windows")]
        private static GameDetectionResult? TryDetectFromRegistry(GameProfile profile)
        {
            foreach (string subKey in profile.RegistrySubKeys)
            {
                foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                {
                    try
                    {
                        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                        using var key = baseKey.OpenSubKey(subKey);
                        string? path = key?.GetValue("Installed Path") as string ?? key?.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrWhiteSpace(path) && MatchesGameFolder(path.TrimEnd('\\'), profile))
                        {
                            string clean = path.TrimEnd('\\');
                            return new GameDetectionResult
                            {
                                Found = true,
                                Profile = profile,
                                InstallPath = clean,
                                DataPath = Path.Combine(clean, "Data"),
                                DetectionSource = "Windows Kayıt Defteri",
                                StatusMessage = $"{profile.DisplayName} otomatik tespit edildi."
                            };
                        }
                    }
                    catch { }
                }
            }

            // Check GOG registry keys
            try
            {
                using var gogRoot = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                    .OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
                if (gogRoot != null)
                {
                    foreach (string sub in gogRoot.GetSubKeyNames())
                    {
                        using var gKey = gogRoot.OpenSubKey(sub);
                        string? path = gKey?.GetValue("path") as string;
                        if (!string.IsNullOrWhiteSpace(path) && MatchesGameFolder(path.TrimEnd('\\'), profile))
                        {
                            string clean = path.TrimEnd('\\');
                            return new GameDetectionResult
                            {
                                Found = true,
                                Profile = profile,
                                InstallPath = clean,
                                DataPath = Path.Combine(clean, "Data"),
                                DetectionSource = "GOG Galaxy Kayıt Defteri",
                                StatusMessage = $"{profile.DisplayName} GOG kurulumunda bulundu."
                            };
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        private static GameDetectionResult? TryDetectFromSteamLibraries(GameProfile profile, List<string> libraryPaths)
        {
            foreach (string lib in libraryPaths)
            {
                // 1. Parse appmanifest_<AppId>.acf if present
                if (!string.IsNullOrEmpty(profile.SteamAppId))
                {
                    string acf = Path.Combine(lib, "steamapps", $"appmanifest_{profile.SteamAppId}.acf");
                    if (File.Exists(acf))
                    {
                        try
                        {
                            string txt = File.ReadAllText(acf);
                            var m = Regex.Match(txt, "\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                            if (m.Success)
                            {
                                string candidate = Path.Combine(lib, "steamapps", "common", m.Groups[1].Value);
                                if (MatchesGameFolder(candidate, profile))
                                {
                                    return new GameDetectionResult
                                    {
                                        Found = true,
                                        Profile = profile,
                                        InstallPath = candidate,
                                        DataPath = Path.Combine(candidate, "Data"),
                                        DetectionSource = "Steam AppManifest",
                                        StatusMessage = $"{profile.DisplayName} Steam manifestinden bulundu."
                                    };
                                }
                            }
                        }
                        catch { }
                    }
                }

                // 2. Fallback folder names under steamapps/common
                foreach (string folderName in profile.SteamFolderNames)
                {
                    string candidate = Path.Combine(lib, "steamapps", "common", folderName);
                    if (MatchesGameFolder(candidate, profile))
                    {
                        return new GameDetectionResult
                        {
                            Found = true,
                            Profile = profile,
                            InstallPath = candidate,
                            DataPath = Path.Combine(candidate, "Data"),
                            DetectionSource = "Steam Kütüphanesi",
                            StatusMessage = $"{profile.DisplayName} Steam kütüphanesinde bulundu."
                        };
                    }
                }
            }

            return null;
        }

        [SupportedOSPlatform("windows")]
        private static List<string> FindSteamLibraryPaths()
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string? steamPath = null;

            foreach (string subKey in new[] { @"SOFTWARE\WOW6432Node\Valve\Steam", @"SOFTWARE\Valve\Steam" })
            {
                try
                {
                    using var key = Registry.LocalMachine.OpenSubKey(subKey);
                    steamPath = key?.GetValue("InstallPath") as string;
                    if (!string.IsNullOrWhiteSpace(steamPath)) break;
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(steamPath))
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Valve\Steam");
                    steamPath = key?.GetValue("SteamPath") as string;
                }
                catch { }
            }

            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
                return new List<string>(paths);

            paths.Add(steamPath.Replace('/', '\\'));

            foreach (string vdfRel in new[] { @"steamapps\libraryfolders.vdf", @"config\libraryfolders.vdf" })
            {
                string vdfPath = Path.Combine(steamPath, vdfRel);
                if (!File.Exists(vdfPath)) continue;

                try
                {
                    string content = File.ReadAllText(vdfPath);
                    foreach (Match m in Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        string libPath = m.Groups[1].Value.Replace(@"\\", @"\");
                        if (Directory.Exists(libPath))
                            paths.Add(libPath);
                    }
                }
                catch { }
            }

            return new List<string>(paths);
        }

        private static List<string> FindEpicInstallPaths()
        {
            var list = new List<string>();
            string manifestsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Epic", "EpicGamesLauncher", "Data", "Manifests");

            if (!Directory.Exists(manifestsDir))
                return list;

            foreach (string file in Directory.GetFiles(manifestsDir, "*.item"))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    if (doc.RootElement.TryGetProperty("InstallLocation", out var loc) && loc.ValueKind == JsonValueKind.String)
                    {
                        string? p = loc.GetString();
                        if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
                            list.Add(p);
                    }
                }
                catch { }
            }

            return list;
        }

        private static List<string> FindShallowGameFolders()
        {
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parentContainers = new List<string>();

            foreach (var drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                string root = drive.RootDirectory.FullName;

                foreach (string sub in new[]
                {
                    "Games", "Oyunlar", "GOG Games", "XboxGames", "Epic Games",
                    @"SteamLibrary\steamapps\common",
                    @"Program Files\Epic Games",
                    @"Program Files (x86)\Steam\steamapps\common",
                    @"Program Files\ModifiableWindowsApps"
                })
                {
                    string full = Path.Combine(root, sub);
                    if (Directory.Exists(full))
                        parentContainers.Add(full);
                }
            }

            foreach (string deskSub in new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "oyunlar"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop", "oyunlar"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Desktop", "oyunlar")
            })
            {
                if (Directory.Exists(deskSub))
                    parentContainers.Add(deskSub);
            }

            foreach (string container in parentContainers)
            {
                try
                {
                    foreach (string dir in Directory.GetDirectories(container))
                    {
                        candidates.Add(dir);
                        // XboxGames puts actual Data inside <Game>\Content
                        string contentDir = Path.Combine(dir, "Content");
                        if (Directory.Exists(contentDir))
                            candidates.Add(contentDir);
                    }
                }
                catch { }
            }

            return candidates.ToList();
        }
    }
}
