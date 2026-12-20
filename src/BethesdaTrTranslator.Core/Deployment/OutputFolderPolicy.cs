using System;
using System.IO;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Tüm varsayılan çıktılar masaüstünde tek klasörde toplanır: Desktop\AetherTranslatorTR_Ciktilar\&lt;Oyun&gt;.
    /// Kayıtlı yol çıkarılmış bir sürücüyü (USB) veya doğrudan masaüstü kökünü gösteriyorsa varsayılana dönülür.
    /// </summary>
    public static class OutputFolderPolicy
    {
        public const string RootFolderName = "AetherTranslatorTR_Ciktilar";

        public static string GetRoot(string? desktopPath = null) =>
            Path.Combine(desktopPath ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), RootFolderName);

        public static string GetDefault(string gameShortName, string? desktopPath = null)
        {
            string name = string.IsNullOrWhiteSpace(gameShortName) ? "Genel" : gameShortName.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return Path.Combine(GetRoot(desktopPath), name);
        }

        /// <summary>Kayıtlı yol kullanılabilir mi? Değilse varsayılan döner ve <paramref name="replaced"/> true olur.</summary>
        public static string Resolve(string? stored, string gameShortName, out bool replaced, string? desktopPath = null)
        {
            string fallback = GetDefault(gameShortName, desktopPath);
            replaced = false;
            if (string.IsNullOrWhiteSpace(stored)) { replaced = true; return fallback; }
            string desktop = desktopPath ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            try
            {
                string full = Path.GetFullPath(stored.Trim());
                string? root = Path.GetPathRoot(full);
                bool driveMissing = string.IsNullOrEmpty(root) || !Directory.Exists(root);
                string trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string desk = Path.GetFullPath(desktop).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                bool isDesktopRoot = string.Equals(trimmed, desk, StringComparison.OrdinalIgnoreCase);
                string? parent = Path.GetDirectoryName(trimmed);
                // Eski sürümlerin masaüstü köküne açtığı "AetherTranslator_*" klasörleri artık varsayılan değil.
                bool legacyDesktopChild = parent != null &&
                    string.Equals(parent, desk, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(trimmed).StartsWith("AetherTranslator_", StringComparison.OrdinalIgnoreCase);
                if (driveMissing || isDesktopRoot || legacyDesktopChild || !Directory.Exists(full))
                {
                    replaced = true;
                    return fallback;
                }
                return full;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
            {
                replaced = true;
                return fallback;
            }
        }
    }
}
