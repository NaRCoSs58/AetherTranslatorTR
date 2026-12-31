using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Automation
{
    /// <summary>What the ledger knows about one mod plugin.</summary>
    public sealed class ModLedgerEntry
    {
        public string PluginPath { get; set; } = string.Empty;
        /// <summary>SHA256 over the ORIGINAL plugin + loose strings bytes (before our translation).</summary>
        public string OriginalHash { get; set; } = string.Empty;
        /// <summary>SHA256 over the same files right after our translation was written.</summary>
        public string TranslatedHash { get; set; } = string.Empty;
        public DateTime TranslatedUtc { get; set; }
        public string BackupDirectory { get; set; } = string.Empty;
    }

    public sealed class ModLedgerData
    {
        public int Version { get; set; } = 13;
        public string GameExeSignature { get; set; } = string.Empty;
        /// <summary>Modların çevrildiği anlatım profili; değişirse modlar yeni profille yeniden çevrilir.</summary>
        public string Narration { get; set; } = string.Empty;
        public DateTime GameExeCheckedUtc { get; set; }
        public Dictionary<string, ModLedgerEntry> Mods { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public enum ModLedgerAction
    {
        /// <summary>File still equals our translated result: nothing to do.</summary>
        SkipAlreadyTranslated,
        /// <summary>Not translated by us (never, restored, or mod updated): translate if the advisor allows.</summary>
        Translate,
        /// <summary>Would translate, but the advisor says no (framework/already Turkish...).</summary>
        SkipNotTranslatable
    }

    /// <summary>Persistent per-game record of which mod files were translated (JSON in %LOCALAPPDATA%\ArvelionTranslator\ModLedger).</summary>
    public sealed class ModLedger
    {
        private readonly string _path;
        public ModLedgerData Data { get; private set; } = new();

        public ModLedger(string path) { _path = path; }

        public static string DefaultPathFor(GameType game, string? appDataRoot = null)
        {
            string root = appDataRoot ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
            return Path.Combine(root, "ModLedger", game + ".json");
        }

        public static string Key(string pluginPath)
        {
            try { return Path.GetFullPath(pluginPath).ToLowerInvariant(); }
            catch (Exception) { return pluginPath.ToLowerInvariant(); }
        }

        public void Load()
        {
            try
            {
                if (File.Exists(_path))
                    Data = JsonSerializer.Deserialize<ModLedgerData>(File.ReadAllText(_path)) ?? new ModLedgerData();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                Data = new ModLedgerData(); // corrupt ledger: worst case we re-evaluate mods (backups still taken)
            }
            // v2: menu/MCM scripts are now processed too; earlier done-records are re-evaluated once.
            if (Data.Version < 2) { Data.Mods = new(); Data.Version = 2; }
            // v3: oyun içi mod yöneticisi menüleri (JSON), Türkçe yazım onarımı ve harf düzeni eklendi; modlar bir kez yeniden denetlenir.
            if (Data.Version < 3) { Data.Mods = new(); Data.Version = 3; }
            // v4: Skyrim görev/yetenek adları Türkçe büyük harfle yazılıyor; modlar bir kez yeniden denetlenir.
            if (Data.Version < 4) { Data.Mods = new(); Data.Version = 4; }
            // v5: oyunun kendi terimleri, yanlış anlam onarımı ve anlatım profili modlara da uygulanıyor.
            // v6: motorun çevirmeden geri verdiği cümleler ikinci motora soruluyor.
            // v7: betiklerin parça parça kurduğu iletiler, liste menüleri ve MCM sayfa adları da çevriliyor.
            // v8: metni kendi arşivinde duran modlar oyuna ulaşıyor; İngilizce kalan cümleler ve kutucuk çıkaran işaretler düzeltiliyor.
            if (Data.Version < 13) { Data.Mods = new(); Data.Version = 13; }
            if (Data.Mods == null || Data.Mods.Comparer != StringComparer.OrdinalIgnoreCase)
                Data.Mods = new Dictionary<string, ModLedgerEntry>(Data.Mods ?? new(), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Anlatım profili değiştiyse eski kayıtlar geçersizdir; modlar yeni profille yeniden çevrilir.</summary>
        public void UseNarration(string? narration)
        {
            if (narration == null || Data.Narration == narration) return;
            Data.Mods.Clear();
            Data.Narration = narration;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Data, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, _path, overwrite: true);
        }

        public ModLedgerEntry? Get(string pluginPath) => Data.Mods.TryGetValue(Key(pluginPath), out var e) ? e : null;

        public void Record(string pluginPath, string originalHash, string translatedHash, string backupDirectory)
        {
            Data.Mods[Key(pluginPath)] = new ModLedgerEntry
            {
                PluginPath = pluginPath,
                OriginalHash = originalHash,
                TranslatedHash = translatedHash,
                TranslatedUtc = DateTime.UtcNow,
                BackupDirectory = backupDirectory
            };
        }

        /// <summary>
        /// Core decision. Our translated hash still matches -> skip. Anything else (never translated, user restored the
        /// original, or the mod was updated and replaced our translation) -> translate when the advisor allows it.
        /// </summary>
        public static ModLedgerAction Decide(ModLedgerEntry? entry, string currentHash, bool advisorAllows)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.TranslatedHash) &&
                string.Equals(entry.TranslatedHash, currentHash, StringComparison.OrdinalIgnoreCase))
                return ModLedgerAction.SkipAlreadyTranslated;
            return advisorAllows ? ModLedgerAction.Translate : ModLedgerAction.SkipNotTranslatable;
        }

        /// <summary>True when the game exe signature differs from the stored one (first run records only, returns false).</summary>
        public bool UpdateGameSignature(string signature)
        {
            if (string.IsNullOrEmpty(signature)) return false;
            string old = Data.GameExeSignature;
            Data.GameExeSignature = signature;
            Data.GameExeCheckedUtc = DateTime.UtcNow;
            return !string.IsNullOrEmpty(old) && !string.Equals(old, signature, StringComparison.Ordinal);
        }

        /// <summary>SHA256 over the given files (sorted by name, missing files ignored), name+bytes mixed in.</summary>
        public static string HashFiles(IEnumerable<string> files)
        {
            using var sha = SHA256.Create();
            foreach (string f in files.Where(File.Exists).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                byte[] name = System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f).ToLowerInvariant() + "\n");
                sha.TransformBlock(name, 0, name.Length, null, 0);
                using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var buf = new byte[81920];
                int n;
                while ((n = fs.Read(buf, 0, buf.Length)) > 0) sha.TransformBlock(buf, 0, n, null, 0);
            }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(sha.Hash!);
        }
    }
}
