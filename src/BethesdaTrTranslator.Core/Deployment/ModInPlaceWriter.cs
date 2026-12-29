using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>One translated file that replaces (or is added next to) a mod's own file.</summary>
    public sealed class ModInPlaceTarget
    {
        public string OutputFile { get; init; } = string.Empty;   // translated file produced by the pipeline
        public string TargetPath { get; init; } = string.Empty;   // mod's file to replace / create
        /// <summary>Other copies of the same file (Vortex staging ↔ deployed Data). Hardlinks are detected and not written twice.</summary>
        public IReadOnlyList<string> LinkedCopies { get; init; } = Array.Empty<string>();
        public bool IsPlugin { get; init; }
        /// <summary>F4SE/SKSE eklenti arayüz metni (UTF-16 "$ANAHTAR&lt;TAB&gt;değer"): yazmadan önce anahtar kümesi doğrulanır.</summary>
        public bool IsPluginText { get; init; }
        /// <summary>Oyun içi mod menüsü JSON dosyası: yazmadan önce anahtar düzeninin aynı kaldığı doğrulanır.</summary>
        public bool IsMenuJson { get; init; }
        /// <summary>The target may not exist yet (loose Interface\Translations file overriding the mod's BSA copy).</summary>
        public bool AllowCreate { get; init; }
        /// <summary>Plugin path whose translation this file belongs to (ledger bookkeeping).</summary>
        public string OwnerPlugin { get; set; } = string.Empty;
    }

    public sealed class ModInPlaceResult
    {
        public int Replaced { get; set; }
        public int Created { get; set; }
        public int Skipped { get; set; }
        public string BackupDirectory { get; set; } = string.Empty;
        public List<string> Messages { get; } = new();
    }

    /// <summary>
    /// Writes translated mod files over the mod's own files (MO2 mod folder, Vortex staging + deployed copy, or Data)
    /// ONLY after a verified byte-for-byte backup of every file that will change. A manifest with before/after hashes
    /// allows exact restore; restore never touches a file that has changed since (e.g. the mod was updated).
    /// Files are rewritten in place (same file object) so Vortex hardlinks stay intact.
    /// </summary>
    public static class ModInPlaceWriter
    {
        internal sealed class ManifestEntry
        {
            public string Target { get; set; } = string.Empty;
            public string Backup { get; set; } = string.Empty;   // empty when the file was created
            public string OriginalSha { get; set; } = string.Empty;
            public string NewSha { get; set; } = string.Empty;
            public bool Created { get; set; }
            public string Owner { get; set; } = string.Empty;    // plugin this file belongs to; empty in older manifests
        }

        public const string ManifestName = "manifest.json";

        /// <summary>Maps pipeline output files to the selected mod plugins' own files (plugin, loose Strings, MCM/Interface translations).</summary>
        public static List<ModInPlaceTarget> Plan(IEnumerable<DiscoveredPlugin> plugins, string outputFolder, string gameDataPath)
        {
            var targets = new List<ModInPlaceTarget>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string curOwner = string.Empty;
            string? curDir = null;
            void Add(ModInPlaceTarget t)
            {
                string live = t.LinkedCopies.FirstOrDefault() ?? t.TargetPath;
                bool menuText = live.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
                if (menuText) UseShippedTurkish(t);
                bool refused = menuText && Games.TurkishRoute.IsRefused(live, curDir);
                if (refused && !Games.TurkishRoute.CanStandBeside(live, IsSkyrimSE(gameDataPath) ? GameType.SkyrimSE : null)) return; // mod kabul etmiyor, güvenli yol da yok
                if (refused) // modun denetlediği dosya değişmez, Türkçesi yanına konur
                    t = new ModInPlaceTarget { OutputFile = t.OutputFile, TargetPath = CheckedLanguageFiles.TurkishPath(live), AllowCreate = true };
                if (seen.Add(Path.GetFullPath(t.TargetPath))) { t.OwnerPlugin = curOwner; targets.Add(t); }
            }

            // Oyun değiştirilirken başka oyunun mod listesi gelebilir; o dosyalar bu oyunun Data klasörüne yazılmaz.
            plugins = plugins.Where(p => !BelongsToAnotherGame(p.FilePath, gameDataPath)).ToList();

            var archiveNames = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> NamesIn(string arch)
            {
                if (archiveNames.TryGetValue(arch, out var s)) return s;
                s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using var reader = ArchiveFactory.Open(arch);
                    foreach (var e in reader.Files)
                    {
                        string v = e.VirtualPath.Replace('/', '\\');
                        if (v.StartsWith(@"Scripts\", StringComparison.OrdinalIgnoreCase) || v.StartsWith(@"Strings\", StringComparison.OrdinalIgnoreCase)) s.Add(v);
                    }
                }
                catch (Exception) { }
                return archiveNames[arch] = s;
            }

            foreach (var p in plugins)
            {
                if (string.IsNullOrEmpty(p.FilePath) || !File.Exists(p.FilePath)) continue;
                curOwner = p.FilePath; curDir = p.SourceDirectory;
                string baseName = Path.GetFileNameWithoutExtension(p.FilePath);
                string pluginDir = Path.GetDirectoryName(p.FilePath)!;
                var linked = string.IsNullOrEmpty(p.StagingFilePath) ? Array.Empty<string>() : new[] { p.StagingFilePath! };

                string outPlugin = Path.Combine(outputFolder, Path.GetFileName(p.FilePath));
                if (File.Exists(outPlugin))
                    Add(new ModInPlaceTarget { OutputFile = outPlugin, TargetPath = p.FilePath, LinkedCopies = linked, IsPlugin = true });

                string outStrings = Path.Combine(outputFolder, "Strings");
                if (Directory.Exists(outStrings))
                    foreach (string f in Directory.GetFiles(outStrings, baseName + "_*"))
                    {
                        string dst = Path.Combine(pluginDir, "Strings", Path.GetFileName(f));
                        // Metin tablosu modun kendi arşivindeyse gevşek dosya olarak eklenir (oyun gevşek dosyayı öne alır);
                        // ne gevşek ne arşivde olan tablo bu eklentinin değildir.
                        bool inArchive = !File.Exists(dst) && p.LinkedArchivePaths.Any(a => File.Exists(a) && NamesIn(a).Contains(@"Strings\" + Path.GetFileName(f)));
                        if (!File.Exists(dst) && !inArchive) continue;
                        var l = linked.Select(s => Path.Combine(Path.GetDirectoryName(s)!, "Strings", Path.GetFileName(f))).Where(File.Exists).ToArray();
                        Add(new ModInPlaceTarget { OutputFile = f, TargetPath = dst, LinkedCopies = l, AllowCreate = inArchive });
                    }

                // MCM / SkyUI translation files (Interface\Translations\<plugin>_<LANG>.txt). A loose copy overrides the
                // one inside the mod's BSA. Vortex mods: written to Data only (Vortex never deploys over it);
                // MO2 mods: into the mod folder (virtual file system); manual Data mods: Data.
                string outTr = Path.Combine(outputFolder, "Interface", "Translations");
                if (Directory.Exists(outTr))
                    foreach (string f in Directory.GetFiles(outTr, baseName + "_*.txt"))
                    {
                        string root = string.IsNullOrEmpty(p.SourceDirectory) || !string.IsNullOrEmpty(p.StagingFilePath) ||
                                      IsUnder(p.FilePath, gameDataPath)
                            ? gameDataPath
                            : p.SourceDirectory!;
                        string dst = Path.Combine(root, "Interface", "Translations", Path.GetFileName(f));
                        Add(new ModInPlaceTarget { OutputFile = f, TargetPath = dst, AllowCreate = true });
                    }
            }

            // Eklentisiz menü modları ve adı eklentiyle aynı olmayan menü metin dosyaları: dosyayı gerçekten içeren moda yazılır.
            string outMenus = Path.Combine(outputFolder, "Interface", "Translations");
            if (Directory.Exists(outMenus))
                foreach (string f in Directory.GetFiles(outMenus, "*.txt"))
                {
                    string rel = Path.Combine("Interface", "Translations", Path.GetFileName(f));
                    string deployed = Path.Combine(gameDataPath, rel);
                    if (seen.Contains(Path.GetFullPath(deployed))) continue;
                    foreach (var p in plugins.Where(p => !string.IsNullOrEmpty(p.FilePath) && !string.IsNullOrEmpty(p.SourceDirectory)))
                    {
                        string own = Path.Combine(p.SourceDirectory!, rel);
                        if (!File.Exists(own)) continue;
                        curOwner = p.FilePath; curDir = p.SourceDirectory;
                        Add(new ModInPlaceTarget
                        {
                            OutputFile = f, TargetPath = own,
                            LinkedCopies = File.Exists(deployed) ? new[] { deployed } : Array.Empty<string>()
                        });
                        break;
                    }
                }

            // Translated compiled Papyrus scripts (MCM / menu labels; only proven UI literals were rewritten).
            // A loose copy overrides the one inside the mod's BSA. Owner = plugin that ships the script
            // (loose, else one of its linked archives); same root rules as the MCM translation files.
            string outScripts = Path.Combine(outputFolder, "Scripts");
            if (Directory.Exists(outScripts))
            {
                var plist = plugins.Where(p => !string.IsNullOrEmpty(p.FilePath) && File.Exists(p.FilePath)).ToList();
                foreach (string f in Directory.EnumerateFiles(outScripts, "*.pex", SearchOption.AllDirectories))
                {
                    string rel = Path.Combine("Scripts", Path.GetRelativePath(outScripts, f));
                    DiscoveredPlugin? owner = null;
                    foreach (var p in plist)
                    {
                        string? loose = string.IsNullOrEmpty(p.SourceDirectory) ? null : Path.Combine(p.SourceDirectory!, rel);
                        string pdir = Path.GetDirectoryName(p.FilePath)!;
                        if ((loose != null && File.Exists(loose)) || File.Exists(Path.Combine(pdir, rel)) ||
                            p.LinkedArchivePaths.Any(a => File.Exists(a) && NamesIn(a).Contains(rel)))
                        { owner = p; break; }
                    }
                    if (owner == null) continue;
                    string root = string.IsNullOrEmpty(owner.SourceDirectory) || !string.IsNullOrEmpty(owner.StagingFilePath) ||
                                  IsUnder(owner.FilePath, gameDataPath)
                        ? gameDataPath
                        : owner.SourceDirectory!;
                    curOwner = owner.FilePath; curDir = owner.SourceDirectory;
                    Add(new ModInPlaceTarget { OutputFile = f, TargetPath = Path.Combine(root, rel), AllowCreate = true });
                }
            }
            // F4SE / SKSE eklentilerinin arayüz metinleri (Data\F4SE\Plugins\<Mod>_en.txt): modun kendi dosyası yerinde çevrilir.
            foreach (string pluginsSub in new[] { Path.Combine("F4SE", "Plugins"), Path.Combine("SKSE", "Plugins") })
            {
                string outPl = Path.Combine(outputFolder, pluginsSub);
                if (!Directory.Exists(outPl)) continue;
                foreach (string f in Directory.GetFiles(outPl, "*.txt"))
                {
                    string rel = Path.Combine(pluginsSub, Path.GetFileName(f));
                    foreach (var p in plugins.Where(p => !string.IsNullOrEmpty(p.FilePath)))
                    {
                        string? staged = string.IsNullOrEmpty(p.SourceDirectory) ? null : Path.Combine(p.SourceDirectory!, rel);
                        string deployed = Path.Combine(gameDataPath, rel);
                        string? target = staged != null && File.Exists(staged) ? staged
                            : IsUnder(p.FilePath, gameDataPath) && File.Exists(deployed) ? deployed : null;
                        if (target == null) continue;
                        var links = new List<string>();
                        if (File.Exists(deployed) && !string.Equals(Path.GetFullPath(deployed), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                            links.Add(deployed);
                        curOwner = p.FilePath; curDir = p.SourceDirectory;
                        Add(new ModInPlaceTarget { OutputFile = f, TargetPath = target, LinkedCopies = links, IsPluginText = true });
                        break;
                    }
                }
            }
            // Oyun içi mod yöneticisi menüleri (JSON) ve Türkçe harf ayarı: yalnızca modun kendi dosyası değişir, yeni dosya eklenmez.
            foreach (string f in MenuJsonCodec.FindIn(outputFolder).Select(x => x.Full).Append(Path.Combine(outputFolder, MenuJsonCodec.MenuFrameworkIni)).Where(File.Exists))
            {
                string rel = Path.GetRelativePath(outputFolder, f);
                foreach (var p in plugins.Where(p => !string.IsNullOrEmpty(p.FilePath) && !string.IsNullOrEmpty(p.SourceDirectory)))
                {
                    string own = new[] { Path.Combine(p.SourceDirectory!, rel), Path.Combine(p.SourceDirectory!, "Data", rel) }.FirstOrDefault(File.Exists) ?? string.Empty;
                    if (own.Length == 0) continue;
                    string deployed = Path.Combine(gameDataPath, rel);
                    curOwner = p.FilePath; curDir = p.SourceDirectory;
                    Add(new ModInPlaceTarget
                    {
                        OutputFile = f, TargetPath = own, IsMenuJson = f.EndsWith(".json", StringComparison.OrdinalIgnoreCase),
                        LinkedCopies = File.Exists(deployed) ? new[] { deployed } : Array.Empty<string>()
                    });
                    break;
                }
            }
            return targets;
        }

        private static bool IsSkyrimSE(string data) => File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(data).TrimEnd('\\'))!, "SkyrimSE.exe"));

        /// <summary>Mod kendi Türkçe metniyle geliyorsa o satırlar makine çevirisinin yerine geçer.</summary>
        private static void UseShippedTurkish(ModInPlaceTarget t)
        {
            if (Games.TurkishRoute.ShippedTurkish(t.TargetPath) is not { } shipped || !File.Exists(t.TargetPath)) return;
            try { File.WriteAllBytes(t.OutputFile, Games.TurkishRoute.WithShipped(File.ReadAllBytes(t.OutputFile), ReadShared(t.TargetPath), ReadShared(shipped))); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }

        /// <summary>Eklenti, hedeften farklı bir oyunun Data klasöründe mi duruyor?</summary>
        public static bool BelongsToAnotherGame(string pluginPath, string gameDataPath)
        {
            if (string.IsNullOrEmpty(pluginPath) || string.IsNullOrEmpty(gameDataPath) || IsUnder(pluginPath, gameDataPath)) return false;
            string? dir = Path.GetDirectoryName(Path.GetFullPath(pluginPath));
            if (dir == null || !Path.GetFileName(dir).Equals("Data", StringComparison.OrdinalIgnoreCase)) return false;
            string? otherRoot = Path.GetDirectoryName(dir);
            string? library = otherRoot == null ? null : Path.GetDirectoryName(otherRoot);
            string? myLibrary = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(gameDataPath).TrimEnd('\\')));
            bool sameLibrary = library != null && string.Equals(library, myLibrary, StringComparison.OrdinalIgnoreCase);
            return sameLibrary || BethesdaTrTranslator.Core.Games.GameCatalog.AllProfiles.Any(g => g.ExecutableNames.Any(x => File.Exists(Path.Combine(otherRoot!, x))));
        }

        private static bool IsUnder(string path, string dir) =>
            !string.IsNullOrEmpty(dir) &&
            Path.GetFullPath(path).StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        public static ModInPlaceResult Apply(IReadOnlyList<ModInPlaceTarget> targets, string backupRoot, GameType? gameType)
        {
            var result = new ModInPlaceResult();
            if (targets.Count == 0) return result;
            string dir = Path.Combine(backupRoot, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(dir);
            result.BackupDirectory = dir;

            // 1) Validate and back up EVERYTHING first. Nothing is written unless every backup is verified.
            var entries = new List<ManifestEntry>();
            var work = new List<(ModInPlaceTarget T, byte[] NewBytes, string OrigSha, string NewSha, List<string> Copies)>();
            int n = 0;
            foreach (var t in targets)
            {
                byte[] newBytes;
                try { newBytes = File.ReadAllBytes(t.OutputFile); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Skip(result, t.TargetPath, "çeviri çıktısı okunamadı: " + ex.Message); continue; }

                if (ForbiddenTranslations.Found(newBytes, gameType)) { Skip(result, t.TargetPath, "yasak çeviri (İngiliz Milletler Topluluğu) içeriyor; yazılmadı"); continue; }

                bool exists = File.Exists(t.TargetPath);
                if (!exists && !t.AllowCreate) { Skip(result, t.TargetPath, "hedef dosya yok"); continue; }
                if (t.IsPlugin && !ValidPluginReplacement(t.TargetPath, newBytes, gameType, dir, out string why)) { Skip(result, t.TargetPath, why); continue; }
                if (t.IsMenuJson && !MenuJsonCodec.SameShape(ReadShared(t.TargetPath), newBytes)) { Skip(result, t.TargetPath, "menü dosyasının düzeni değişmiş; güvenlik için yazılmadı"); continue; }
                if (t.IsPluginText && !ValidPluginTextReplacement(t.TargetPath, newBytes, out string whyText)) { Skip(result, t.TargetPath, whyText); continue; }

                string newSha = Sha(newBytes);
                var copies = new List<string> { t.TargetPath };
                copies.AddRange(t.LinkedCopies.Where(c => !string.Equals(Path.GetFullPath(c), Path.GetFullPath(t.TargetPath), StringComparison.OrdinalIgnoreCase)));
                string origSha = string.Empty;
                bool ok = true;
                foreach (string c in copies)
                {
                    if (!File.Exists(c))
                    {
                        if (c == t.TargetPath) entries.Add(new ManifestEntry { Target = c, Created = true, NewSha = newSha, Owner = t.OwnerPlugin });
                        continue;
                    }
                    try
                    {
                        byte[] orig = ReadShared(c);
                        string sha = Sha(orig);
                        if (c == t.TargetPath) origSha = sha;
                        if (sha == newSha) continue; // already translated
                        string backupName = $"{n++:D4}_{Path.GetFileName(c)}";
                        string backupPath = Path.Combine(dir, backupName);
                        File.WriteAllBytes(backupPath, orig);
                        if (Sha(File.ReadAllBytes(backupPath)) != sha) throw new IOException("yedek doğrulanamadı");
                        entries.Add(new ManifestEntry { Target = c, Backup = backupName, OriginalSha = sha, NewSha = newSha, Owner = t.OwnerPlugin });
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Skip(result, c, "yedek alınamadı, dosyaya dokunulmadı: " + ex.Message);
                        ok = false;
                        break;
                    }
                }
                if (!ok) { entries.RemoveAll(e => copies.Contains(e.Target)); continue; }
                if (exists && origSha == newSha) continue; // nothing to do
                work.Add((t, newBytes, origSha, newSha, copies));
            }
            File.WriteAllText(Path.Combine(dir, ManifestName), JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
            if (work.Count == 0) return result;

            // 2) Write. Linked copies are written only when they were identical to the target (same original) and
            //    did not already change through a hardlink.
            foreach (var (t, newBytes, origSha, newSha, copies) in work)
            {
                try
                {
                    bool created = !File.Exists(t.TargetPath);
                    if (created)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(t.TargetPath)!);
                        File.WriteAllBytes(t.TargetPath, newBytes);
                        result.Created++;
                    }
                    else
                    {
                        WriteInPlace(t.TargetPath, newBytes);
                        result.Replaced++;
                    }
                    foreach (string c in copies.Skip(1))
                    {
                        if (!File.Exists(c)) continue;
                        string sha = Sha(ReadShared(c));
                        if (sha == newSha) continue;               // hardlink: already updated
                        if (sha != origSha) { Skip(result, c, "kopya farklı içerikte, dokunulmadı"); continue; }
                        WriteInPlace(c, newBytes);
                        result.Replaced++;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Skip(result, t.TargetPath, "yazılamadı: " + ex.Message);
                }
            }
            return result;
        }

        private static bool ValidPluginTextReplacement(string originalPath, byte[] newBytes, out string why)
        {
            why = string.Empty;
            try
            {
                var a = InterfaceTextCodec.Read(ReadShared(originalPath));
                var b = InterfaceTextCodec.Read(newBytes);
                var ka = a.Lines.Where(l => l.Key != null).Select(l => l.Key!).ToList();
                var kb = b.Lines.Where(l => l.Key != null).Select(l => l.Key!).ToList();
                if (!ka.SequenceEqual(kb, StringComparer.Ordinal)) { why = "arayüz metni anahtarları değişmiş; güvenlik için yazılmadı"; return false; }
                var va = a.Lines.Where(l => l.Key != null).GroupBy(l => l.Key!).ToDictionary(g => g.Key, g => g.First().Value ?? string.Empty);
                foreach (var l in b.Lines.Where(l => l.Key != null))
                    if (!string.IsNullOrWhiteSpace(va[l.Key!]) && string.IsNullOrWhiteSpace(l.Value)) { why = "boş çeviri satırı; güvenlik için yazılmadı"; return false; }
                return true;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
            { why = "arayüz metni doğrulanamadı: " + ex.Message; return false; }
        }

        private static bool ValidPluginReplacement(string originalPath, byte[] newBytes, GameType? gameType, string scratchDir, out string why)
        {
            why = string.Empty;
            if (newBytes.Length < 24 || newBytes[0] != 'T' || newBytes[1] != 'E' || newBytes[2] != 'S' || newBytes[3] != '4')
            { why = "çeviri eklentisi geçersiz (TES4 yok)"; return false; }
            string tmp = Path.Combine(scratchDir, "_check_" + Guid.NewGuid().ToString("N") + Path.GetExtension(originalPath));
            try
            {
                PluginRecordCodec.VerifyPluginBinaryIntegrity(newBytes, gameType);
                File.WriteAllBytes(tmp, newBytes);
                var a = PluginRecordCodec.ReadMasterNames(originalPath, gameType);
                var b = PluginRecordCodec.ReadMasterNames(tmp, gameType);
                if (!a.SequenceEqual(b, StringComparer.OrdinalIgnoreCase)) { why = "ana dosya (master) listesi değişmiş; güvenlik için yazılmadı"; return false; }
                var ha = PluginRecordCodec.ReadHeader(originalPath, gameType);
                var hb = PluginRecordCodec.ReadHeader(tmp, gameType);
                if (ha.IsEslFlagged != hb.IsEslFlagged || ha.IsMaster != hb.IsMaster || ha.IsLocalized != hb.IsLocalized)
                { why = "eklenti bayrakları değişmiş; güvenlik için yazılmadı"; return false; }
                // Whole TES4 record flags (ESM 0x1, localized 0x80, ESL 0x200, ...), form version and HEDR version
                // (Fallout 4: 0.95 / 1.0; Skyrim SE 1.70/1.71) must stay as the mod author shipped them.
                var oa = Tes4Identity(ReadShared(originalPath), gameType);
                var ob = Tes4Identity(newBytes, gameType);
                if (oa.Flags != ob.Flags || oa.FormVersion != ob.FormVersion || oa.HedrVersionBits != ob.HedrVersionBits)
                { why = "eklenti başlığı (HEDR sürümü / bayraklar) değişmiş; güvenlik için yazılmadı"; return false; }
                return true;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                why = "çeviri eklentisi doğrulanamadı: " + ex.Message;
                return false;
            }
            finally { try { File.Delete(tmp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
        }

        /// <summary>TES4 record flags, form version (24-byte headers only) and the raw HEDR version float bits (-1 if absent).</summary>
        internal static (uint Flags, ushort FormVersion, int HedrVersionBits) Tes4Identity(byte[] raw, GameType? gameType)
        {
            int hs = gameType == GameType.OblivionClassic ? 20 : 24;
            if (raw.Length < hs || raw[0] != 'T' || raw[1] != 'E' || raw[2] != 'S' || raw[3] != '4') return (0, 0, -1);
            uint flags = BitConverter.ToUInt32(raw, 8);
            ushort formVersion = hs == 24 ? BitConverter.ToUInt16(raw, 20) : (ushort)0;
            int size = (int)Math.Min(BitConverter.ToUInt32(raw, 4), (uint)(raw.Length - hs));
            int p = hs, end = hs + size, hedr = -1;
            while (p + 6 <= end)
            {
                string type = System.Text.Encoding.ASCII.GetString(raw, p, 4);
                int sl = BitConverter.ToUInt16(raw, p + 4);
                p += 6;
                if (type == "HEDR" && sl >= 4 && p + 4 <= raw.Length) { hedr = BitConverter.ToInt32(raw, p); break; }
                p += sl;
            }
            return (flags, formVersion, hedr);
        }

        /// <summary>Puts every file listed in a backup's manifest back, unless it changed since our write.</summary>
        public static ModInPlaceResult Restore(string backupDirectory)
        {
            var result = new ModInPlaceResult { BackupDirectory = backupDirectory };
            string manifest = Path.Combine(backupDirectory, ManifestName);
            if (!File.Exists(manifest)) { result.Messages.Add("Yedek bilgisi (manifest.json) yok."); return result; }
            var entries = JsonSerializer.Deserialize<List<ManifestEntry>>(File.ReadAllText(manifest)) ?? new();
            PatchGuard.MarkReleased(backupDirectory);
            foreach (var e in entries)
            {
                try
                {
                    if (e.Created)
                    {
                        if (File.Exists(e.Target) && Sha(ReadShared(e.Target)) == e.NewSha) { File.Delete(e.Target); result.Replaced++; }
                        continue;
                    }
                    if (!File.Exists(e.Target)) { Skip(result, e.Target, "dosya artık yok"); continue; }
                    string cur = Sha(ReadShared(e.Target));
                    if (cur == e.OriginalSha) continue; // already original (e.g. restored through a hardlink)
                    if (cur != e.NewSha) { Skip(result, e.Target, "dosya sonradan değişmiş (mod güncellenmiş olabilir); dokunulmadı"); continue; }
                    byte[] orig = File.ReadAllBytes(Path.Combine(backupDirectory, e.Backup));
                    if (Sha(orig) != e.OriginalSha) { Skip(result, e.Target, "yedek bozuk; dokunulmadı"); continue; }
                    WriteInPlace(e.Target, orig);
                    result.Replaced++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Skip(result, e.Target, ex.Message);
                }
            }
            return result;
        }

        /// <summary>Newest backup folder under the root that has a manifest, or null.</summary>
        public static string? LatestBackup(string backupRoot) =>
            Directory.Exists(backupRoot)
                ? Directory.GetDirectories(backupRoot).Where(d => File.Exists(Path.Combine(d, ManifestName)))
                    .OrderBy(d => d, StringComparer.Ordinal).LastOrDefault()
                : null;

        // FNV/FO3/Oblivion load order follows file dates: keep the original LastWriteTime across write and restore.
        internal static void WriteInPlace(string path, byte[] bytes)
        {
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read))
            {
                fs.SetLength(0);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            try { File.SetLastWriteTimeUtc(path, stamp); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        private static byte[] ReadShared(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var ms = new MemoryStream();
            fs.CopyTo(ms);
            return ms.ToArray();
        }

        private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b));

        private static void Skip(ModInPlaceResult r, string path, string why)
        {
            r.Skipped++;
            r.Messages.Add($"{Path.GetFileName(path)}: {why}");
        }
    }
}
