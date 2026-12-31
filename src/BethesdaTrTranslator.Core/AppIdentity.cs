using System;
using System.Diagnostics;
using System.IO;

namespace BethesdaTrTranslator.Core
{
    /// <summary>Programın adı ve kullanıcı verisinin klasörü. Eski adla (AetherTranslatorTR) kalmış veri ilk açılışta yeni klasöre taşınır.</summary>
    public static class AppIdentity
    {
        public const string Name = "Arvelion Translator";
        public const string NewFolder = "ArvelionTranslator";
        public const string OldFolder = "AetherTranslatorTR";
        private static string? _folder;

        /// <summary>%LOCALAPPDATA% altındaki klasör adı. Taşıma yapılamadıysa eski klasör okunmaya devam eder.</summary>
        public static string DataFolder => _folder ??= Pick(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        internal static string Pick(string root) =>
            !Directory.Exists(Path.Combine(root, NewFolder)) && Directory.Exists(Path.Combine(root, OldFolder)) ? OldFolder : NewFolder;

        /// <summary>Eski klasörü yeni ada taşır ve eski yola bağlantı bırakır (Vortex köprüsü ve kayıtlı tam yollar çalışsın). Dosya silmez.</summary>
        public static void MigrateData(string? root = null)
        {
            string local = root ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string old = Path.Combine(local, OldFolder), now = Path.Combine(local, NewFolder);
            try
            {
                if (Directory.Exists(old) && !Directory.Exists(now)) Directory.Move(old, now);
                if (Directory.Exists(now) && !Directory.Exists(old))
                {
                    using var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c mklink /J \"{old}\" \"{now}\"") { CreateNoWindow = true, UseShellExecute = false });
                    p?.WaitForExit(5000);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
            if (root == null) _folder = null;
        }
    }
}
