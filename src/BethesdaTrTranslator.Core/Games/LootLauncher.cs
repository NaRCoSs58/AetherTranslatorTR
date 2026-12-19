using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>LOOT (yükleme sırası aracı) bulma ve başlatma. LOOT'un kendisine dokunmaz; yalnızca açar.</summary>
    public static class LootLauncher
    {
        public static string? FindLoot()
        {
            string[] roots =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LOOT"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "LOOT"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LOOT"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "LOOT"),
            };
            foreach (var r in roots)
            {
                string p = Path.Combine(r, "LOOT.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        public static string? GameId(GameType t) => t switch
        {
            GameType.SkyrimSE => "Skyrim Special Edition",
            GameType.SkyrimLE => "Skyrim",
            GameType.SkyrimVR => "Skyrim VR",
            GameType.Fallout4 => "Fallout4",
            GameType.Fallout4VR => "Fallout4VR",
            GameType.Fallout3 => "Fallout3",
            GameType.FalloutNV => "FalloutNV",
            GameType.OblivionClassic => "Oblivion",
            _ => null
        };

        private static void BackupLoadOrder(string id)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), id);
                string bak = Path.Combine(dir, "AetherLootYedek_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                foreach (var f in new[] { "plugins.txt", "loadorder.txt" })
                {
                    string p = Path.Combine(dir, f);
                    if (!File.Exists(p)) continue;
                    Directory.CreateDirectory(bak);
                    File.Copy(p, Path.Combine(bak, f), true);
                }
            }
            catch { }
        }

        /// <summary>LOOT'u seçili oyun için açar. autoSort true ise açılır açılmaz sıralar ve uygular.</summary>
        public static string? Launch(GameType type, string? gameInstallPath, bool autoSort = false)
        {
            string? exe = FindLoot();
            if (exe == null) return "LOOT bulunamadı. LOOT'u kurun (loot.github.io).";
            string? id = GameId(type);
            if (id == null) return "Bu oyun LOOT tarafından desteklenmiyor.";
            var args = new List<string> { $"--game=\"{id}\"" };
            if (!string.IsNullOrWhiteSpace(gameInstallPath) && Directory.Exists(gameInstallPath))
                args.Add($"--game-path=\"{gameInstallPath.TrimEnd('\\', '/')}\"");
            if (autoSort) args.Add("--auto-sort");
            try
            {
                if (autoSort) BackupLoadOrder(id);
                Process.Start(new ProcessStartInfo(exe, string.Join(" ", args)) { UseShellExecute = true, WindowStyle = autoSort ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal, WorkingDirectory = Path.GetDirectoryName(exe)! });
                return null;
            }
            catch (Exception ex) { return "LOOT açılamadı: " + ex.Message; }
        }
    }
}
