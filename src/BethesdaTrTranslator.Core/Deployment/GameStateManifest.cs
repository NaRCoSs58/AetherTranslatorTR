using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class PluginVersionStamp
    {
        public string FileName { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public DateTime LastWriteUtc { get; set; }
        public int StringCount { get; set; }
    }

    public sealed class GameStateManifest
    {
        public string GameType { get; set; } = string.Empty;
        public string LastGameVersion { get; set; } = string.Empty;
        public string InstallPath { get; set; } = string.Empty;
        public DateTime UpdatedUtc { get; set; }
        public Dictionary<string, PluginVersionStamp> Plugins { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public static string GetManifestPath(Models.GameType gameType, string? archiveBaseDirectory = null, string? installPath = null)
        {
            string root = archiveBaseDirectory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
            return string.IsNullOrWhiteSpace(installPath)
                ? Path.Combine(root, "GameArchives", gameType.ToString(), "game_state.json")
                : Path.Combine(GameDataIsolation.GetScopeRoot(gameType, installPath, root), "game_state.json");
        }

        public static GameStateManifest? Load(Models.GameType gameType, string? archiveBaseDirectory = null, string? installPath = null)
        {
            string path = GetManifestPath(gameType, archiveBaseDirectory, installPath);
            if (!File.Exists(path)) return null;
            try
            {
                return JsonSerializer.Deserialize<GameStateManifest>(File.ReadAllText(path));
            }
            catch
            {
                return null;
            }
        }

        public void Save(Models.GameType gameType, string? archiveBaseDirectory = null)
        {
            string path = GetManifestPath(gameType, archiveBaseDirectory, InstallPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }

        public static GameStateManifest BuildFromRun(
            Models.GameType gameType,
            string gameVersion,
            IEnumerable<DiscoveredPlugin> plugins,
            string? installPath = null)
        {
            var manifest = new GameStateManifest
            {
                GameType = gameType.ToString(),
                LastGameVersion = gameVersion,
                InstallPath = installPath ?? string.Empty,
                UpdatedUtc = DateTime.UtcNow
            };

            foreach (var p in plugins)
            {
                if (!File.Exists(p.FilePath)) continue;
                var fi = new FileInfo(p.FilePath);
                manifest.Plugins[p.FileName] = new PluginVersionStamp
                {
                    FileName = p.FileName,
                    FileSize = fi.Length,
                    LastWriteUtc = fi.LastWriteTimeUtc,
                    StringCount = p.ExtractedTextCount
                };
            }

            return manifest;
        }
    }
}
