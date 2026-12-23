using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Fallout 3 / New Vegas: finds translated ESM/ESP files present in Data that are not active in
    /// %LOCALAPPDATA%\&lt;Fallout3|FalloutNV&gt;\plugins.txt (the game would ignore their Turkish text).
    /// </summary>
    public static class PluginActivationChecker
    {
        /// <summary>Etkin eklentilerin yükleme sırası (uzantısız ad → sıra). Liste okunamazsa boş döner.</summary>
        public static IReadOnlyDictionary<string, int> LoadOrder(GameType gameType, string? localAppDataOverride = null)
        {
            var order = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string? folder = gameType switch
            {
                GameType.SkyrimSE => "Skyrim Special Edition",
                GameType.Fallout4 => "Fallout4",
                GameType.FalloutNV => "FalloutNV",
                GameType.Fallout3 => "Fallout3",
                GameType.OblivionClassic => "Oblivion",
                _ => null
            };
            if (folder == null) return order;
            string file = Path.Combine(localAppDataOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), folder, "plugins.txt");
            try
            {
                if (File.Exists(file))
                    foreach (string raw in File.ReadAllLines(file))
                    {
                        string line = raw.Trim();
                        if (line.Length > 0 && line[0] != '#') order[Path.GetFileNameWithoutExtension(line.TrimStart('*').Trim())] = order.Count;
                    }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            return order;
        }

        /// <summary>Arşivin sahibi olan eklentinin sırası ("Mod - Main.ba2" → Mod); bilinmiyorsa -1.</summary>
        public static int ArchiveRank(IReadOnlyDictionary<string, int> order, string archivePath)
        {
            string name = Path.GetFileNameWithoutExtension(archivePath);
            if (order.TryGetValue(name, out int rank)) return rank;
            int cut = name.LastIndexOf(" - ", StringComparison.Ordinal);
            return cut > 0 && order.TryGetValue(name[..cut], out rank) ? rank : -1;
        }

        /// <param name="translatedPluginNames">File names (e.g. "CombinedArmsNV.esp") we translated.</param>
        /// <param name="localAppDataOverride">For tests; defaults to %LOCALAPPDATA%.</param>
        /// <returns>Names that exist in Data but are not listed in plugins.txt. Empty for other games.</returns>
        public static IReadOnlyList<string> FindInactiveTranslatedPlugins(GameType gameType, string gameInstallPath,
            IEnumerable<string> translatedPluginNames, string? localAppDataOverride = null)
        {
            string folder, baseMaster;
            switch (gameType)
            {
                case GameType.FalloutNV: folder = "FalloutNV"; baseMaster = "FalloutNV.esm"; break;
                case GameType.Fallout3: folder = "Fallout3"; baseMaster = "Fallout3.esm"; break;
                default: return Array.Empty<string>();
            }
            string localAppData = localAppDataOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pluginsTxt = Path.Combine(localAppData, folder, "plugins.txt");
            var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { baseMaster }; // base master always loads
            try
            {
                if (File.Exists(pluginsTxt))
                    foreach (string raw in File.ReadAllLines(pluginsTxt))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith('#')) continue;
                        active.Add(line.TrimStart('*').Trim());
                    }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

            string data = Path.Combine(gameInstallPath, "Data");
            var result = new List<string>();
            foreach (string name in translatedPluginNames.Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(name)) continue;
                if (!name.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".esp", StringComparison.OrdinalIgnoreCase)) continue;
                if (!File.Exists(Path.Combine(data, name))) continue;
                if (!active.Contains(name)) result.Add(name);
            }
            return result;
        }
    }
}
