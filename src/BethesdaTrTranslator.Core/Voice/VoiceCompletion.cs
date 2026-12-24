using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Voice
{
    /// <summary>Bir modun sessiz konuşmaları ve oyunun kendi kayıtlarıyla tamamlanabilenler.</summary>
    public sealed class VoiceGap
    {
        public DiscoveredPlugin Plugin { get; init; } = new();
        public int TotalLines { get; set; }
        /// <summary>Hiçbir ses dosyası olmayan satırlar (İngilizce asıl metinle).</summary>
        public List<(DialogueLine Line, string English)> Silent { get; } = new();
        /// <summary>Yazılacak dosya (Data'ya göre) → oyundaki kaynak kayıt.</summary>
        public Dictionary<string, VoiceSource> Ready { get; } = new(StringComparer.OrdinalIgnoreCase);
        public int ReadyLines { get; set; }
    }

    public sealed record VoiceSource(string ArchivePath, string VirtualPath);

    /// <summary>
    /// Modda sesi olmayan konuşmaları bulur; aynı cümleyi oyunda aynı karakter sesi zaten söylüyorsa o orijinal kaydı
    /// (dudak hareketiyle birlikte) modun beklediği adla ekler. Ses taklidi yapmaz, var olan dosyanın üstüne yazmaz.
    /// </summary>
    public sealed class VoiceCompletion
    {
        private static readonly Regex VoiceRx = new(@"^sound\\voice\\([^\\]+)\\([^\\]+)\\(.+_([0-9a-f]{8})_(\d+))\.(?:fuz|wav|xwm)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly string[] OfficialPlugins = { "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" };

        private readonly string _data;
        private readonly Dictionary<string, Dictionary<string, VoiceSource>> _byText = new(StringComparer.Ordinal);
        private readonly Dictionary<string, VoicePlugin> _official = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<(string Plugin, uint Info, int Response), List<(string Voice, VoiceSource Source)>> _modRecordings = new();
        private readonly List<(string Text, List<(string Voice, VoiceSource Source)> Voices)> _recordings = new();
        internal IReadOnlyList<(string Text, List<(string Voice, VoiceSource Source)> Voices)> Recordings => _recordings;
        private readonly HashSet<string> _existing = new(StringComparer.OrdinalIgnoreCase);

        public static bool Supports(GameType game) => game is GameType.SkyrimSE;

        private VoiceCompletion(string data) => _data = data;

        /// <summary>Oyunun kendi ses kayıtlarını cümleye göre dizinler (yaklaşık 1-2 sn, salt okunur).</summary>
        public static VoiceCompletion Load(string gamePath)
        {
            var c = new VoiceCompletion(Path.Combine(gamePath, "Data"));
            var recordings = new Dictionary<(string Plugin, uint Info, int Response), List<(string Voice, VoiceSource Source)>>();
            foreach (string archive in Directory.GetFiles(c._data, "*.bsa"))
            {
                bool official = Path.GetFileName(archive).StartsWith("Skyrim - Voices", StringComparison.OrdinalIgnoreCase);
                try
                {
                    using var bsa = BsaArchiveReader.Open(archive);
                    foreach (var f in bsa.Files)
                    {
                        var m = VoiceRx.Match(f.VirtualPath);
                        if (!m.Success) continue;
                        c._existing.Add(Key(m.Groups[1].Value, Convert.ToUInt32(m.Groups[4].Value, 16), int.Parse(m.Groups[5].Value)));
                        var key = (m.Groups[1].Value.ToLowerInvariant(), Convert.ToUInt32(m.Groups[4].Value, 16) & 0xFFFFFF, int.Parse(m.Groups[5].Value));
                        var target = official ? recordings : c._modRecordings;
                        if (!target.TryGetValue(key, out var list)) target[key] = list = new();
                        list.Add((m.Groups[2].Value, new VoiceSource(archive, f.VirtualPath)));
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            }
            string interfaceBsa = Path.Combine(c._data, "Skyrim - Interface.bsa");
            if (!File.Exists(interfaceBsa)) return c;
            using var ui = BsaArchiveReader.Open(interfaceBsa);
            foreach (string name in OfficialPlugins)
            {
                string file = Path.Combine(c._data, name);
                string strings = $"strings\\{Path.GetFileNameWithoutExtension(name).ToLowerInvariant()}_english.ilstrings";
                if (!File.Exists(file)) continue;
                var plugin = VoicePlugin.Read(File.ReadAllBytes(file));
                c._official[name] = plugin;
                if (!ui.Contains(strings)) continue;
                var table = new Dictionary<uint, string>();
                foreach (var e in StringsFileCodec.Read(ui.ReadFile(strings), StringsFileKind.IlStrings, Encoding.UTF8)) table[e.Id] = e.Text;
                foreach (var line in plugin.Lines)
                {
                    if (line.RawText.Length != 4 || !table.TryGetValue(BitConverter.ToUInt32(line.RawText), out string? text)) continue;
                    if (!recordings.TryGetValue((name.ToLowerInvariant(), line.InfoId & 0xFFFFFF, line.Response), out var voices)) continue;
                    string key = Normalize(text);
                    if (key.Length == 0) continue;
                    c._recordings.Add((text, voices));
                    if (!c._byText.TryGetValue(key, out var map)) c._byText[key] = map = new(StringComparer.OrdinalIgnoreCase);
                    foreach (var (voice, source) in voices) map.TryAdd(voice, source);
                }
            }
            return c;
        }

        /// <summary>Kurulu modların kendi arşivindeki kayıtlar da kaynak olur (ör. ilişki modlarının oyunun sesleriyle hazırlanmış cümleleri).</summary>
        public void AddMod(DiscoveredPlugin plugin, byte[] original)
        {
            string name = Path.GetFileName(plugin.FilePath).ToLowerInvariant();
            if (!_modRecordings.Keys.Any(k => k.Plugin == name)) return;
            var p = VoicePlugin.Read(original);
            if (p.IsLocalized) return;
            foreach (var line in p.Lines)
            {
                if (!_modRecordings.TryGetValue((name, line.InfoId & 0xFFFFFF, line.Response), out var voices)) continue;
                string text = Encoding.UTF8.GetString(line.RawText).TrimEnd('\0').Trim(), key = Normalize(text);
                if (key.Length == 0) continue;
                _recordings.Add((text, voices));
                if (!_byText.TryGetValue(key, out var map)) _byText[key] = map = new(StringComparer.OrdinalIgnoreCase);
                foreach (var (voice, source) in voices) map.TryAdd(voice, source); // oyunun kendi kaydı önceliklidir
            }
        }

        /// <param name="original">Çevrilmiş eklentinin İngilizce aslı; yoksa eklentinin kendisi okunur.</param>
        public VoiceGap Inspect(DiscoveredPlugin plugin, byte[] original)
        {
            var gap = new VoiceGap { Plugin = plugin };
            var p = VoicePlugin.Read(original);
            if (p.IsLocalized || p.Lines.Count == 0) return gap;
            string pluginName = Path.GetFileName(plugin.FilePath);
            // Mod başka eklentinin konuşmasını değiştiriyorsa ses o eklentinin klasöründe aranır; yalnızca modun kendi satırları tamamlanır.
            var loose = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in new[] { _data, plugin.SourceDirectory ?? string.Empty }.Where(r => r.Length > 0))
            {
                string dir = Path.Combine(root, "Sound", "Voice", pluginName);
                if (!Directory.Exists(dir)) continue;
                foreach (string f in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
                {
                    var m = Regex.Match(Path.GetFileNameWithoutExtension(f), @"_([0-9a-fA-F]{8})_(\d+)$");
                    if (m.Success) loose.Add(Key(pluginName, Convert.ToUInt32(m.Groups[1].Value, 16), int.Parse(m.Groups[2].Value)));
                }
            }
            foreach (var line in p.Lines.Where(l => l.InfoId >> 24 == p.Masters.Count))
            {
                string english = Encoding.UTF8.GetString(line.RawText).TrimEnd('\0').Trim();
                string key = Normalize(english);
                if (key.Length < 2) continue;
                gap.TotalLines++;
                string id = Key(pluginName, line.InfoId, line.Response);
                if (_existing.Contains(id) || loose.Contains(id)) continue;
                gap.Silent.Add((line, english));
                if (!_byText.TryGetValue(key, out var voices)) continue;
                // Görev ana oyundaysa adı oradan alınır; bulunamazsa dosya adı bilinemez, ses eklenmez.
                string quest = line.Quest;
                if (quest.Length == 0) { var (owner, questId) = Resolve(line.QuestId, p); quest = owner?.Quests.GetValueOrDefault(questId) ?? string.Empty; }
                if (quest.Length == 0) continue;
                string stem = VoiceFileName.Stem(quest, line.Topic, line.InfoId, line.Response);
                var allowed = AllowedVoices(line, p);
                int before = gap.Ready.Count;
                foreach (var (voice, source) in voices)
                    if (!voice.Contains("child", StringComparison.OrdinalIgnoreCase) && (allowed == null || allowed.Contains(voice)))
                        gap.Ready[Path.Combine("Sound", "Voice", pluginName, voice, stem + Path.GetExtension(source.VirtualPath))] = source;
                if (gap.Ready.Count > before) gap.ReadyLines++;
            }
            return gap;
        }

        /// <summary>Koşullar belirli ses tipi ya da karakter istiyorsa onların ses tipleri; istemiyorsa null (herkes).</summary>
        private HashSet<string>? AllowedVoices(DialogueLine line, VoicePlugin p)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool limited = false;
            foreach (var (function, parameter, wanted, _) in line.Conditions)
            {
                if (!wanted || function is not (426 or 72)) continue;
                limited = true;
                var (owner, id) = Resolve(parameter, p);
                if (owner == null) continue;
                if (function == 72) { if (owner.NpcVoice.TryGetValue(id, out uint v)) AddVoice(owner, v); }
                else if (owner.Lists.TryGetValue(id, out var list)) foreach (uint v in list) AddVoice(owner, v);
                else AddVoice(owner, id);
            }
            return limited ? allowed : null;

            void AddVoice(VoicePlugin from, uint id)
            {
                var (owner, own) = Resolve(id, from);
                if (owner != null && owner.VoiceTypes.TryGetValue(own, out var voice)) allowed.Add(voice.Name);
            }
        }

        private (VoicePlugin? Owner, uint Id) Resolve(uint id, VoicePlugin from)
        {
            int index = (int)(id >> 24);
            if (index >= from.Masters.Count) return (from, id);
            if (!_official.TryGetValue(from.Masters[index], out var master)) return (null, 0);
            return (master, (uint)master.Masters.Count << 24 | id & 0xFFFFFF);
        }

        /// <summary>Hazır kayıtları yazar. Liste, çeviri yedeklerinden ayrı klasöre konur; "Sesleri kaldır" yalnızca bunları siler.</summary>
        public int Apply(VoiceGap gap, string voiceBackupRoot)
        {
            // Vortex ve elle kurulan modlarda Data'ya, MO2'de modun kendi klasörüne.
            string root = gap.Plugin.SourceDirectory is { Length: > 0 } dir && string.IsNullOrEmpty(gap.Plugin.StagingFilePath) &&
                !Path.GetFullPath(gap.Plugin.FilePath).StartsWith(Path.GetFullPath(_data), StringComparison.OrdinalIgnoreCase) ? dir : _data;
            var manifest = new List<object>();
            int written = 0;
            string backup = Path.Combine(voiceBackupRoot, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            var archives = new Dictionary<string, BsaArchiveReader>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var (relative, source) in gap.Ready)
                {
                    string target = Path.Combine(root, relative);
                    if (File.Exists(target)) continue;
                    if (!archives.TryGetValue(source.ArchivePath, out var bsa)) archives[source.ArchivePath] = bsa = BsaArchiveReader.Open(source.ArchivePath);
                    byte[] sound = bsa.ReadFile(source.VirtualPath);
                    if (sound.Length < 64) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.WriteAllBytes(target, sound);
                    manifest.Add(new { Target = target, Created = true, NewSha = Convert.ToHexString(SHA256.HashData(sound)) });
                    written++;
                }
            }
            finally
            {
                foreach (var a in archives.Values) a.Dispose();
                if (manifest.Count > 0)
                {
                    Directory.CreateDirectory(backup);
                    File.WriteAllText(Path.Combine(backup, "manifest.json"), JsonSerializer.Serialize(manifest));
                }
            }
            return written;
        }

        /// <summary>
        /// Modlar değiştiyse sessiz konuşmaları kendiliğinden tamamlar; değişmediyse hiçbir şey okumaz. Oyun açıkken çalışmaz.
        /// </summary>
        public static int CompleteNew(GameProfile profile, string gamePath, IReadOnlyList<string> extraFolders, string appDataRoot)
        {
            if (!Supports(profile.GameType) || Automation.ModAutoTranslator.IsGameRunning(profile)) return 0;
            var plugins = PluginScanner.ScanPlugins(profile, gamePath, extraFolders).Where(p => p.Category == PluginCategory.Mod && !p.IsTextCarrier).ToList();
            string signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", plugins.Select(p => p.FilePath).OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(f => $"{f}|{new FileInfo(f).Length}")))));
            string marker = Path.Combine(appDataRoot, "ModLedger", $"sesler_{profile.GameType}.txt");
            if (File.Exists(marker) && File.ReadAllText(marker) == signature) return 0;
            var voices = Load(gamePath);
            string modBackups = Path.Combine(appDataRoot, "ModBackups"), voiceBackups = Path.Combine(appDataRoot, "VoiceBackups");
            int written = 0;
            var originals = plugins.Select(p => (Plugin: p, Bytes: ReadOriginal(p.FilePath, modBackups))).ToList();
            foreach (var (plugin, bytes) in originals) voices.AddMod(plugin, bytes);
            foreach (var (plugin, bytes) in originals)
            {
                var gap = voices.Inspect(plugin, bytes);
                if (gap.Ready.Count == 0) continue;
                if (Automation.ModAutoTranslator.IsGameRunning(profile)) return written;
                written += voices.Apply(gap, voiceBackups);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            File.WriteAllText(marker, signature);
            return written;
        }

        /// <summary>Programın eklediği sesleri siler; sonradan değişmiş dosyaya dokunmaz.</summary>
        public static int RemoveAll(string voiceBackupRoot)
        {
            int removed = 0;
            if (!Directory.Exists(voiceBackupRoot)) return 0;
            foreach (string dir in Directory.GetDirectories(voiceBackupRoot))
            {
                string file = Path.Combine(dir, "manifest.json");
                if (!File.Exists(file)) continue;
                bool complete = true;
                using (var doc = JsonDocument.Parse(File.ReadAllBytes(file)))
                    foreach (var e in doc.RootElement.EnumerateArray())
                    {
                        string target = e.GetProperty("Target").GetString()!;
                        if (!File.Exists(target)) continue;
                        try
                        {
                            if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target))) != e.GetProperty("NewSha").GetString()) continue;
                            File.Delete(target);
                            removed++;
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { complete = false; }
                    }
                if (complete) Directory.Delete(dir, true);
            }
            return removed;
        }

        /// <summary>Program bu eklentiyi çevirdiyse yedekteki İngilizce aslını, çevirmediyse dosyanın kendisini döndürür.</summary>
        public static byte[] ReadOriginal(string pluginPath, string backupRoot)
        {
            byte[] current = File.ReadAllBytes(pluginPath);
            if (!Directory.Exists(backupRoot)) return current;
            string name = Path.GetFileName(pluginPath);
            var steps = new Dictionary<string, (string Backup, string Sha)>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in Directory.GetDirectories(backupRoot))
            {
                string file = Path.Combine(dir, "manifest.json");
                if (!File.Exists(file)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
                    if (doc.RootElement.ValueKind != JsonValueKind.Array) continue;
                    foreach (var e in doc.RootElement.EnumerateArray())
                    {
                        string Get(string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                        if (Get("Backup").Length == 0 || !Path.GetFileName(Get("Target")).Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                        steps.TryAdd(Get("NewSha"), (Path.Combine(dir, Get("Backup")), Get("OriginalSha")));
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
            }
            string sha = Convert.ToHexString(SHA256.HashData(current)), best = string.Empty;
            for (int i = 0; i < 100 && steps.Remove(sha, out var step); i++)
            {
                if (File.Exists(step.Backup)) best = step.Backup;
                sha = step.Sha;
            }
            return best.Length > 0 ? File.ReadAllBytes(best) : current;
        }

        private static string Key(string plugin, uint info, int response) => $"{plugin.ToLowerInvariant()}|{info & 0xFFFFFF:x6}|{response}";

        internal static string Normalize(string text) =>
            Regex.Replace(Regex.Replace(text.ToLowerInvariant().Replace('’', '\''), @"[^a-z0-9' ]", " "), @"\s+", " ").Trim();
    }
}
