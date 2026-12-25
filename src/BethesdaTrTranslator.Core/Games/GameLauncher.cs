using System.Text;
using System.Xml.Linq;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32;

namespace BethesdaTrTranslator.Core.Games
{
    public enum LaunchKind { ModOrganizer, Vortex, ScriptExtender, QuickConfiguration, Normal }

    /// <summary>Oyunu başlatmanın bir yolu. Problem doluysa başlatılmaz, nedeni kullanıcıya söylenir.</summary>
    public sealed record LaunchChoice(LaunchKind Kind, string Label, string File, string Arguments, string Folder, string? Problem = null)
    {
        public bool IsUrl => File.Contains("://", StringComparison.Ordinal);
    }

    /// <summary>
    /// Oyunun nereden başlatılacağını bulur; ilk seçenek en uygunudur. Script modu olan oyun hiçbir zaman eklentisiz (asıl exe ile)
    /// başlatılmaz. Vortex modları oyun klasörüne yerleştirir ve oyunu script yükleyicisiyle açar; burada da aynı dosya çalıştırılır.
    /// MO2'nin modları yalnız MO2 üzerinden görünür.
    /// </summary>
    public static class GameLauncher
    {
        private sealed record Extender(string Name, string Folder, string Loader);

        private static Extender? ExtenderOf(GameType game) => game switch
        {
            GameType.SkyrimSE => new("SKSE", "SKSE", "skse64_loader.exe"),
            GameType.SkyrimVR => new("SKSE", "SKSE", "sksevr_loader.exe"),
            GameType.SkyrimLE => new("SKSE", "SKSE", "skse_loader.exe"),
            GameType.Fallout4 => new("F4SE", "F4SE", "f4se_loader.exe"),
            GameType.Fallout4VR => new("F4SE", "F4SE", "f4sevr_loader.exe"),
            GameType.FalloutNV => new("NVSE", "NVSE", "nvse_loader.exe"),
            GameType.Fallout3 => new("FOSE", "FOSE", "fose_loader.exe"),
            GameType.OblivionClassic => new("OBSE", "OBSE", "obse_loader.exe"),
            GameType.OblivionRemastered => new("OBSE64", "OBSE", @"OblivionRemastered\Binaries\Win64\obse64_loader.exe"),
            _ => null
        };

        public static List<LaunchChoice> Choices(GameProfile profile, string install, IEnumerable<string>? extraFolders = null, string? localAppData = null, string? mo2Exe = null)
        {
            var game = profile.GameType;
            var list = new List<LaunchChoice>();
            var normal = Normal(profile, install);
            var deployment = ModManagerLocator.ReadVortexDeployment(install);
            bool vortex = deployment.Found && deployment.DeployedMods.Count > 0;

            if (game == GameType.Fallout76)
            {
                if (vortex) list.Add(normal with { Kind = LaunchKind.Vortex, Label = "Vortex modlarıyla" });
                if (QuickConfiguration(install, localAppData) is { } quick) list.Add(quick);
                list.Add(normal);
                return list;
            }

            var extender = ExtenderOf(game);
            var direct = extender == null ? null : Loader(game, install, extender);
            var instances = ModManagerLocator.Mo2Instances(profile, install, extraFolders, localAppData);
            // Script yükleyicisi kuruluysa ya da script modu varsa oyunun asıl exe'si seçenek olarak bile sunulmaz.
            bool scripts = direct != null || extender != null && (HasPlugins(Path.Combine(install, "Data"), extender)
                || instances.Count > 0 && ModManagerLocator.Discover(profile, install, extraFolders).Any(m => m.Manager == "MO2" && HasPlugins(m.Directory, extender)));

            var mo2 = instances.Select(i => ModOrganizer(profile, install, i, extender, direct, scripts, mo2Exe)).ToList();
            if (vortex)
                list.Add(direct != null ? direct with { Kind = LaunchKind.Vortex, Label = $"Vortex modlarıyla ({extender!.Name})" }
                    : scripts ? Missing(LaunchKind.Vortex, "Vortex modlarıyla", extender!) : normal with { Kind = LaunchKind.Vortex, Label = "Vortex modlarıyla" });
            // Vortex oyuna yerleştirme yapmamışsa asıl kurulum MO2'dedir.
            list.InsertRange(vortex ? list.Count : 0, mo2);
            if (direct != null) list.Add(direct);
            else if (scripts && list.Count == 0) list.Add(Missing(LaunchKind.ScriptExtender, $"{extender!.Name} ile", extender));
            if (!scripts) list.Add(normal);
            return list;
        }

        private static LaunchChoice Missing(LaunchKind kind, string label, Extender e) => new(kind, label, "", "", "",
            $"Oyunda {e.Name} isteyen modlar var ama {Path.GetFileName(e.Loader)} bulunamadı. Modlar çalışmayacağı için oyun açılmadı; önce {e.Name} kurulmalı.");

        private static bool HasPlugins(string data, Extender e)
        {
            string dir = Path.Combine(data, e.Folder, "Plugins");
            return Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.dll").Any();
        }

        private static LaunchChoice? Loader(GameType game, string install, Extender e)
        {
            string file = Path.Combine(install, e.Loader), label = $"{e.Name} ile";
            // 4 GB yamalı New Vegas NVSE'yi kendisi yükler; yükleyici yamalı dosyayı tanımayabilir.
            string exe = Path.Combine(install, "FalloutNV.exe");
            if (game == GameType.FalloutNV && File.Exists(Path.Combine(install, "nvse_1_4.dll")) && File.Exists(exe) && Contains(exe, "nvse_"))
                return new(LaunchKind.ScriptExtender, label, exe, "", install);
            // Steam sürümü Oblivion'da OBSE, oyun Steam'den açılınca bu dosyayla yüklenir.
            if (game == GameType.OblivionClassic && File.Exists(Path.Combine(install, "obse_steam_loader.dll")) && InSteam(install))
                return new(LaunchKind.ScriptExtender, label, "steam://rungameid/22330", "", "");
            return File.Exists(file) ? new(LaunchKind.ScriptExtender, label, file, "", Path.GetDirectoryName(file)!) : null;
        }

        private static bool Contains(string file, string text)
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[stream.Length];
            for (int at = 0, n; at < bytes.Length && (n = stream.Read(bytes, at, bytes.Length - at)) > 0; at += n) { }
            return bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(text)) >= 0;
        }

        public static bool InSteam(string install) => install.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase);

        private static LaunchChoice Normal(GameProfile profile, string install)
        {
            if (InSteam(install) && profile.SteamAppId.Length > 0) return new(LaunchKind.Normal, "Steam'den, normal", "steam://rungameid/" + profile.SteamAppId, "", "");
            string? exe = profile.ExecutableNames.Select(e => Path.Combine(install, e)).FirstOrDefault(File.Exists);
            return exe == null ? new(LaunchKind.Normal, "Normal", "", "", "", "Oyunun dosyası bulunamadı.") : new(LaunchKind.Normal, "Normal", exe, "", install);
        }

        private static LaunchChoice ModOrganizer(GameProfile profile, string install, (string Dir, string Name, IReadOnlyDictionary<string, string> Ini) i, Extender? extender, LaunchChoice? direct, bool scripts, string? mo2Exe)
        {
            string label = "Mod Organizer 2" + (i.Name.Length > 0 ? $" ({i.Name})" : "");
            string? app = i.Name.Length == 0 ? Path.Combine(i.Dir, "ModOrganizer.exe") : mo2Exe ?? FindMo2();
            if (app == null || !File.Exists(app)) return new(LaunchKind.ModOrganizer, label, "", "", "", "Oyunun modları Mod Organizer 2'de ama ModOrganizer.exe bulunamadı.");
            // MO2'nin kendi listesindeki kısayol: önce script yükleyicisi, script modu yoksa oyunun kendisi.
            string? Title(string binary) => i.Ini.Where(k => k.Key.EndsWith(@"\binary", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(k.Value).Equals(binary, StringComparison.OrdinalIgnoreCase))
                .Select(k => i.Ini.TryGetValue(k.Key[..^"binary".Length] + "title", out var t) ? t : null).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            string? title = extender == null ? null : Title(Path.GetFileName(extender.Loader));
            if (title == null && direct is { IsUrl: false }) title = Title(Path.GetFileName(direct.File));
            if (title != null) return Shortcut(title, $"{label}, {extender!.Name}");
            if (scripts) return Missing(LaunchKind.ModOrganizer, label, extender!) with { Problem = $"Mod Organizer 2'nin program listesinde {Path.GetFileName(extender!.Loader)} yok. MO2'de listeye eklenince buradan başlar; modlar çalışmayacağı için oyun açılmadı." };
            title = profile.ExecutableNames.Select(Title).FirstOrDefault(t => t != null);
            return title != null ? Shortcut(title, label) : new(LaunchKind.ModOrganizer, label, "", "", "", "Mod Organizer 2'nin program listesinde bu oyun yok.");

            LaunchChoice Shortcut(string t, string text) => new(LaunchKind.ModOrganizer, text, app!, $"\"moshortcut://{i.Name}:{t}\"", Path.GetDirectoryName(app)!);
        }

        /// <summary>MO2 kendini bağlantı açıcı olarak kaydeder; yolu oradan ya da olağan klasörden okunur.</summary>
        private static string? FindMo2()
        {
            var folders = new List<string> { @"C:\Modding\MO2", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mod Organizer 2") };
            if (OperatingSystem.IsWindows())
                foreach (string name in new[] { "moshortcut", "nxm", "modl" })
                    if (Registry.GetValue($@"HKEY_CURRENT_USER\Software\Classes\{name}\shell\open\command", null, null) is string command && command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) is > 0 and var end
                        && Path.GetDirectoryName(command[..(end + 4)].Trim('"')) is { Length: > 0 } dir) folders.Insert(0, dir);
            return folders.Select(f => Path.Combine(f, "ModOrganizer.exe")).FirstOrDefault(File.Exists);
        }

        /// <summary>Quick Configuration'ın "oyunu başlat" düğmesiyle aynı komut, onun kendi profilinden okunur.</summary>
        private static LaunchChoice? QuickConfiguration(string install, string? localAppData)
        {
            string file = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fallout 76 Quick Configuration", "profiles.xml");
            if (!File.Exists(file)) return null;
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                foreach (var p in XDocument.Load(stream).Descendants("InstallationPath").Where(p => p.Value.Trim().TrimEnd('\\').Equals(install.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).Select(p => p.Parent!))
                {
                    string Get(string name) => p.Element(name)?.Value.Trim() ?? "";
                    const string label = "Quick Configuration ayarıyla";
                    if (Get("LaunchOption") == "OpenURL" && Get("LauncherURL") is var url && (url.StartsWith("steam://") || url.StartsWith("bethesdanet://"))) return new(LaunchKind.QuickConfiguration, label, url, "", "");
                    string exe = Path.Combine(install, Path.GetFileName(Get("ExecutableName")));
                    if (File.Exists(exe)) return new(LaunchKind.QuickConfiguration, label, exe, Get("ExecParameters"), install);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException) { }
            return null;
        }
    }
}