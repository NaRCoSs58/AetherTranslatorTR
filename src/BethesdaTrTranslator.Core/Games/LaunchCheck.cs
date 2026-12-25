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
