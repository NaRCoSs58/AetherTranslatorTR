using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BethesdaTrTranslator.Core.Games
{
    /// <summary>What Vortex stored about one installed mod (persistent###mods###&lt;game&gt;###&lt;id&gt;###attributes###*).</summary>
    public sealed class VortexModInfo
    {
        public string Id { get; init; } = string.Empty;            // staging folder name
        public string Name { get; init; } = string.Empty;          // modName / customFileName / name
        public string Author { get; init; } = string.Empty;
        public string Version { get; init; } = string.Empty;
        public string Source { get; init; } = string.Empty;        // "nexus", "website", "" ...
        public string HomepageUrl { get; init; } = string.Empty;
        public string ShortDescription { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string PictureUrl { get; init; } = string.Empty;
        public string LogicalFileName { get; init; } = string.Empty;
        public string InstallFile { get; init; } = string.Empty;
        public int NexusModId { get; init; }
        public int CategoryId { get; init; }
        public string CategoryName { get; init; } = string.Empty;  // from Vortex's own category table when present
        /// <summary>Nexus's own adult flag from the download record; null when Vortex has no information.</summary>
        public bool? Adult { get; init; }
        public bool? Enabled { get; init; }                        // active profile's modState, null if unknown
    }

    /// <summary>
    /// Reads Vortex's LevelDB state (read-only) from the per-user (%APPDATA%\Vortex) and shared (%PROGRAMDATA%\vortex)
    /// locations. No network. Results are cached until the database files change.
    /// </summary>
    public static class VortexStateReader
    {
        private static readonly object Gate = new();
        private static readonly Dictionary<string, (DateTime Stamp, Dictionary<string, VortexModInfo> Mods)> Cache = new(StringComparer.OrdinalIgnoreCase);

        public static IEnumerable<string> StateDirectories()
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vortex", "state.v2");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "vortex", "state.v2");
        }

        /// <summary>All mods Vortex knows for a game domain (e.g. "skyrimse"), keyed by staging folder name.</summary>
        public static Dictionary<string, VortexModInfo> ReadMods(string gameDomain, IEnumerable<string>? stateDirs = null)
        {
            var result = new Dictionary<string, VortexModInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in (stateDirs ?? StateDirectories()).Where(Directory.Exists))
            {
                foreach (var kv in ReadModsFrom(dir, gameDomain))
                    if (!result.TryGetValue(kv.Key, out var existing) || Score(kv.Value) > Score(existing))
                        result[kv.Key] = kv.Value;
            }
            return result;
        }

        private static int Score(VortexModInfo m) =>
            (m.NexusModId > 0 ? 4 : 0) + (m.CategoryId > 0 ? 2 : 0) + (m.ShortDescription.Length > 0 ? 1 : 0);

        private static Dictionary<string, VortexModInfo> ReadModsFrom(string stateDir, string gameDomain)
        {
            DateTime stamp;
            try
            {
                stamp = Directory.GetFiles(stateDir).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new(); }
            string cacheKey = stateDir + "|" + gameDomain;
            lock (Gate)
            {
                if (Cache.TryGetValue(cacheKey, out var c) && c.Stamp == stamp) return c.Mods;
            }

            string modsPrefix = $"persistent###mods###{gameDomain}###";
            string catPrefix = $"persistent###categories###{gameDomain}###";
            Dictionary<string, string> raw;
            try
            {
                raw = LevelDbReader.ReadAll(stateDir, k =>
                    k.StartsWith(modsPrefix, StringComparison.Ordinal) ||
                    k.StartsWith(catPrefix, StringComparison.Ordinal) ||
                    k.StartsWith("settings###profiles###lastActiveProfile###", StringComparison.Ordinal) ||
                    (k.StartsWith("persistent###downloads###files###", StringComparison.Ordinal) && k.EndsWith("###contains_adult_content", StringComparison.Ordinal)) ||
                    (k.StartsWith("persistent###profiles###", StringComparison.Ordinal) && k.Contains("###modState###", StringComparison.Ordinal)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { return new(); }

            var mods = Parse(raw, gameDomain);
            lock (Gate) Cache[cacheKey] = (stamp, mods);
            return mods;
        }

        /// <summary>Builds mod records from flat LevelDB key/value pairs (values are JSON literals).</summary>
        public static Dictionary<string, VortexModInfo> Parse(IReadOnlyDictionary<string, string> raw, string gameDomain)
        {
            string modsPrefix = $"persistent###mods###{gameDomain}###";
            string catPrefix = $"persistent###categories###{gameDomain}###";
            var categories = new Dictionary<int, string>();
            var attrs = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in raw)
            {
                if (key.StartsWith(catPrefix, StringComparison.Ordinal))
                {
                    var parts = key[catPrefix.Length..].Split("###");
                    if (parts.Length == 2 && parts[1] == "name" && int.TryParse(parts[0], out int cid))
                        categories[cid] = JsonString(value);
                    continue;
                }
                if (!key.StartsWith(modsPrefix, StringComparison.Ordinal)) continue;
                var p = key[modsPrefix.Length..].Split("###");
                if (p.Length < 2) continue;
                string id = p[0];
                if (!attrs.TryGetValue(id, out var a)) attrs[id] = a = new(StringComparer.OrdinalIgnoreCase);
                if (p.Length == 3 && p[1] == "attributes") a[p[2]] = value;
                else if (p.Length == 2) a["@" + p[1]] = value;
            }

            // Active profile enable state.
            var enabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (raw.TryGetValue($"settings###profiles###lastActiveProfile###{gameDomain}", out string? prof))
            {
                string profPrefix = $"persistent###profiles###{JsonString(prof)}###modState###";
                foreach (var (key, value) in raw)
                    if (key.StartsWith(profPrefix, StringComparison.Ordinal) && key.EndsWith("###enabled", StringComparison.Ordinal))
                        enabled[key[profPrefix.Length..^"###enabled".Length]] = value.Trim() == "true";
            }

            var result = new Dictionary<string, VortexModInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, a) in attrs)
            {
                string Get(string k) => a.TryGetValue(k, out string? v) ? JsonString(v) : string.Empty;
                int GetInt(string k) => a.TryGetValue(k, out string? v) && int.TryParse(JsonString(v), out int n) ? n : 0;
                int cat = GetInt("category");
                string name = FirstNonEmpty(Get("customFileName"), Get("modName"), Get("logicalFileName"), Get("name"), id);
                string install = Get("fileName");
                string installDir = Get("@installationPath");
                result[installDir.Length > 0 ? installDir : id] = new VortexModInfo
                {
                    Id = installDir.Length > 0 ? installDir : id,
                    Name = name,
                    Author = FirstNonEmpty(Get("author"), Get("uploader")),
                    Version = FirstNonEmpty(Get("version"), Get("modVersion")),
                    Source = Get("source"),
                    HomepageUrl = Get("homepage"),
                    ShortDescription = Get("shortDescription"),
                    Description = Get("description"),
                    PictureUrl = Get("pictureUrl"),
                    LogicalFileName = Get("logicalFileName"),
                    InstallFile = install,
                    NexusModId = GetInt("modId"),
                    CategoryId = cat,
                    CategoryName = cat > 0 && categories.TryGetValue(cat, out string? cn) ? cn : string.Empty,
                    Enabled = enabled.TryGetValue(id, out bool on) ? on : null,
                    Adult = AdultFlag(raw, Get("contains_adult_content"), a.TryGetValue("@archiveId", out string? archive) ? JsonString(archive) : string.Empty)
                };
            }
            return result;
        }

        private static bool? AdultFlag(IReadOnlyDictionary<string, string> raw, string attribute, string archiveId)
        {
            string value = attribute;
            if (value.Length == 0 && archiveId.Length > 0 && raw.TryGetValue($"persistent###downloads###files###{archiveId}###modInfo###nexus###modInfo###contains_adult_content", out string? v))
                value = JsonString(v);
            return bool.TryParse(value, out bool adult) ? adult : null;
        }

        private static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? string.Empty;

        /// <summary>Values are stored as JSON literals ("text", 42, true). Returns the plain string form.</summary>
        internal static string JsonString(string json)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            try
            {
                using var doc = JsonDocument.Parse(json);
                return doc.RootElement.ValueKind switch
                {
                    JsonValueKind.String => doc.RootElement.GetString() ?? string.Empty,
                    JsonValueKind.Number => doc.RootElement.GetRawText(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => string.Empty
                };
            }
            catch (JsonException) { return json.Trim('"'); }
        }
    }
}
