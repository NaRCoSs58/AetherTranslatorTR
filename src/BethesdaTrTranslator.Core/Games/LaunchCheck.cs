using System.Diagnostics;
using System.Text;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>
    /// Script eklentileri oyunun tam sürümüne bağlıdır. Oyun güncellenince Address Library ya da script yükleyicisi eski kalırsa
    /// oyun açılırken "failed to open address library file" gibi bir hata verir. Başlatmadan önce yalnız okuyarak denetler.
    /// </summary>
    public static class LaunchCheck
    {
        public static string? Warning(GameType game, string install)
        {
            var (exe, folder, core) = game switch
            {
                GameType.SkyrimSE => ("SkyrimSE.exe", "SKSE", "skse64"),
                GameType.Fallout4 => ("Fallout4.exe", "F4SE", "f4se"),
                _ => ("", "", "")
            };
            string file = Path.Combine(install, exe);
            if (exe.Length == 0 || !File.Exists(file)) return null;
            var v = FileVersionInfo.GetVersionInfo(file);
            return Warning(install, folder, core, new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart));
        }

        public static string? Warning(string install, string folder, string core, Version version)
        {
            try
            {
                string plugins = Path.Combine(install, "Data", folder, "Plugins"), name = $"{version.Major}.{version.Minor}.{version.Build}";
                if (!Directory.Exists(plugins)) return null;
                var needing = Directory.EnumerateFiles(plugins, "*.dll").Where(UsesLibrary).Select(Path.GetFileNameWithoutExtension).ToList();
                if (needing.Count > 0 && !Directory.EnumerateFiles(plugins, $"version*-{version.Major}-{version.Minor}-{version.Build}-*.bin").Any())
                    return $"Address Library dosyası oyunun {name} sürümü için eksik. Buna ihtiyaç duyan {needing.Count} mod var ({string.Join(", ", needing.Take(3))}{(needing.Count > 3 ? "…" : "")}); oyun açılırken hata verir. Nexus'tan \"Address Library\" modunun güncel sürümünü kur.";
                bool loader = Directory.EnumerateFiles(install, core + "_*.dll").Any(f => !f.Contains("steam", StringComparison.OrdinalIgnoreCase));
                if (loader && !File.Exists(Path.Combine(install, $"{core}_{version.Major}_{version.Minor}_{version.Build}.dll")))
                    return $"Kurulu {folder}, oyunun {name} sürümüne ait değil. {folder}'nin bu sürüme uygun olanını kur.";
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        /// <summary>
        /// Son kayıtta kullanılan ama şimdi kapalı ya da silinmiş eklentiler. Skyrim böyle bir kaydı açarken kapalı eklentileri kendisi açıp
        /// oyunu kapatmadan yeniden yükler (plugins.txt dosyasını da değiştirir); çok modlu oyun bu sırada kapanabiliyor.
        /// </summary>
        public static string? SaveWarning(GameType game, string install, string? documents = null, string? localAppData = null)
        {
            string folder = PluginSaveFolder(game);
            bool starred = game is GameType.SkyrimSE or GameType.Fallout4; // eski oyunlarda listede yazan her eklenti açıktır
            if (folder.Length == 0 || SaveFacts.Latest(folder, documents) is not { Plugins.Count: > 0 } save) return null;
            try
            {
                string list = Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), folder, "plugins.txt"), data = Path.Combine(install, "Data");
                if (!File.Exists(list)) return null;
                var lines = File.ReadAllLines(list).Where(l => l.Trim().Length > 0 && !l.StartsWith('#')).ToList();
                if (!starred && lines.Count == 0) return null;
                var on = lines.Where(l => !starred || l.StartsWith('*')).Select(l => l.TrimStart('*').Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var known = lines.Select(l => l.TrimStart('*').Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (!starred) { on.Add("FalloutNV.esm"); on.Add("Oblivion.esm"); } // ana dosya her zaman yüklenir
                foreach (string ccc in Directory.GetFiles(install, "*.ccc")) foreach (string l in File.ReadAllLines(ccc)) on.Add(l.Trim());
                // Resmî eklentiler listede yazmaz; Data içindeyse yüklenir.
                var closed = save.Plugins.Where(p => !on.Contains(p) && (!starred || known.Contains(p)) &&File.Exists(Path.Combine(data, p))).ToList();
                var gone = save.Plugins.Where(p => !File.Exists(Path.Combine(data, p))).ToList();
                if (closed.Count + gone.Count == 0) return null;
                string Names(List<string> l) => string.Join(", ", l.Take(4).Select(Path.GetFileNameWithoutExtension)) + (l.Count > 4 ? "…" : "");
                return $"Son kaydın ({save.Player}, seviye {save.Level}) şu an kullanılmayan modlara bağlı."
                    + (closed.Count > 0 ? $" Kapalı: {Names(closed)}." : "") + (gone.Count > 0 ? $" Silinmiş: {Names(gone)}." : "")
                    + " Bu kayıt yüklenirken oyun kapanabilir. " + (closed.Count > 0 ? "Kapalı olanları açman ya da" : "Modu geri kurman ya da") + " bu modlardan önceki bir kaydı seçmen önerilir.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        /// <summary>Kaydındaki eklenti listesi okunabilen oyunların "My Games" klasörü; diğerlerinde boş.</summary>
        internal static string PluginSaveFolder(GameType game) => game switch
        {
            GameType.SkyrimSE => "Skyrim Special Edition", GameType.Fallout4 => "Fallout4",
            GameType.FalloutNV => "FalloutNV", GameType.OblivionClassic => "Oblivion", _ => ""
        };

        private static bool UsesLibrary(string dll)
        {
            using var stream = new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > 64 << 20) return false;
            var bytes = new byte[stream.Length];
            for (int at = 0, n; at < bytes.Length && (n = stream.Read(bytes, at, bytes.Length - at)) > 0; at += n) { }
            return new[] { "Plugins/version", @"Plugins\version" }.Any(t => bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(t)) >= 0 || bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(t)) >= 0);
        }
    }
}
