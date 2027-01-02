using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Automation
{
    public sealed record LeftoverResult(int Lines, int Files, string Backup, IReadOnlyList<string> Skipped);

    /// <summary>
    /// Denetimin bulduğu, doğrusu bilinen yarım satırları kurulu dosyalara yazar. Önce her dosyanın yedeği alınır; dosyalar yerinde
    /// yazılır ki Vortex'in bağlı kopyası da aynı kalsın. Yükleme sırası dosya tarihinden gelen oyunlar için tarih korunur.
    /// </summary>
    public static class LeftoverFixer
    {
        /// <summary>Oyunu ve modları kendi sözlüğü ve çeviri hafızasıyla okur; hiçbir dosyaya yazmaz.</summary>
        public static RemainingEnglishReport Read(GameProfile profile, string installPath, IEnumerable<string>? extraFolders, string appDataRoot, CancellationToken ct = default)
        {
            var glossary = new TurkishGlossary();
            glossary.LoadEmbeddedForFamily(Games.GameCatalog.GetFamily(profile.GameType));
            string games = Path.Combine(appDataRoot, "Games", profile.GameType.ToString());
            string? db = Directory.Exists(games) ? Directory.GetFiles(games, "translation_cache.db", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null;
            using var memory = db == null ? null : new TranslationCacheDb(db);
            return RemainingEnglishScanner.Scan(profile, installPath, extraFolders, glossary, memory, null, ct);
        }

        private static string StampFile(GameProfile profile, string appDataRoot) => Path.Combine(appDataRoot, "Raporlar", profile.GameType + "_tamamlama.txt");

        // Program sürümü, mod dosyaları ya da metinler değişmediyse yeniden okumaya gerek yoktur.
        private static string Stamp(string installPath)
        {
            string data = Path.Combine(installPath, "Data");
            var files = new[] { data, Path.Combine(data, "Strings"), Path.Combine(data, "Interface") }.Where(Directory.Exists)
                .SelectMany(d => new DirectoryInfo(d).EnumerateFiles()).Where(f => f.Extension.ToLowerInvariant() is ".esp" or ".esm" or ".esl" or ".strings" or ".dlstrings" or ".ilstrings" or ".txt")
                .OrderBy(f => f.FullName, StringComparer.OrdinalIgnoreCase).Select(f => $"{f.Name}|{f.Length}|{f.LastWriteTimeUtc.Ticks}");
            return typeof(LeftoverFixer).Assembly.ManifestModule.ModuleVersionId + " " + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", files))));
        }

        /// <summary>Arka planda çalışır: yalnız bir şey değiştiyse okur, doğrusu bilinen satırları yedekli yazar. Gerek yoksa null döner.</summary>
        public static LeftoverResult? CompleteIfChanged(GameProfile profile, string installPath, IEnumerable<string>? extraFolders, string appDataRoot, CancellationToken ct = default)
        {
            if (ModAutoTranslator.IsGameRunning(profile)) return null;
            string file = StampFile(profile, appDataRoot);
            if (File.Exists(file) && File.ReadAllText(file) == Stamp(installPath)) return null;
            RepairMaps(profile, installPath, appDataRoot);
            var result = Apply(profile, installPath, Read(profile, installPath, extraFolders, appDataRoot, ct), appDataRoot);
            if (ModAutoTranslator.IsGameRunning(profile)) return result;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, Stamp(installPath));
            return result;
        }

        /// <summary>
        /// Eski sürümlerin kurduğu çevirilerde dünya tablosu kaymış olabilir (harita gri ve boş görünür). Fallout 3, New Vegas ve
        /// Oblivion'da yedek alıp düzeltir; doğru dosyaya dokunmaz. Düzeltilen dosya sayısını döndürür.
        /// </summary>
        public static int RepairMaps(GameProfile profile, string installPath, string appDataRoot)
        {
            if (profile.GameType is not (GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic)) return 0;
            string data = Path.Combine(installPath, "Data"), backup = Path.Combine(appDataRoot, "ModLedger", "kalanlar_yedek", $"Harita_{profile.GameType}_{DateTime.Now:yyyyMMdd_HHmmss}");
            if (!Directory.Exists(data)) return 0;
            int files = 0;
            foreach (string file in Directory.EnumerateFiles(data).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".esm" or ".esp").ToList())
            {
                if (ModAutoTranslator.IsGameRunning(profile)) break;
                try
                {
                    byte[] old = File.ReadAllBytes(file), fixedBytes = (byte[])old.Clone();
                    if (PluginRecordCodec.RepairWorldOffsets(fixedBytes, profile.GameType) == 0) continue;
                    PluginRecordCodec.VerifyPluginBinaryIntegrity(fixedBytes, profile.GameType);
                    Directory.CreateDirectory(backup);
                    File.WriteAllBytes(Path.Combine(backup, Path.GetFileName(file)), old);
                    ModInPlaceWriter.WriteInPlace(file, fixedBytes);
                    PatchGuard.RecordRewrite(appDataRoot, file, old, fixedBytes);
                    files++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { }
            }
            return files;
        }

        public static LeftoverResult Apply(GameProfile profile, string installPath, RemainingEnglishReport report, string appDataRoot, IProgress<string>? log = null)
        {
            var skipped = new List<string>();
            if (report.Fixable.Count == 0) return new(0, 0, string.Empty, skipped);
            if (report.All.TurkishPercent < 60) return new(0, 0, string.Empty, new[] { "Bu oyuna henüz Türkçe yama kurulmamış; önce Oyunu Çevir ile kur." });
            if (ModAutoTranslator.IsGameRunning(profile)) return new(0, 0, string.Empty, new[] { "Oyun açık; dosyalara dokunulmadı." });
            string data = Path.Combine(installPath, "Data"), backup = Path.Combine(appDataRoot, "ModLedger", "kalanlar_yedek", $"{profile.GameType}_{DateTime.Now:yyyyMMdd_HHmmss}");
            var plugins = report.Plugins.GroupBy(p => p.FileName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var encoding = profile.GetStringsEncoding(false);

            // 1) Bütün yeni içerikler bellekte hazırlanır ve denetlenir; hiçbiri yazılmadan hata çıkarsa o dosya atlanır.
            var work = new List<(string Path, string Rel, byte[] Old, byte[] New, int Lines)>();
            foreach (var group in report.Fixable.GroupBy(f => FileOf(f.Entry, data, plugins), StringComparer.OrdinalIgnoreCase))
            {
                if (group.Key.Length == 0 || !File.Exists(group.Key)) { skipped.Add($"{group.First().Entry.PluginFileName}: {group.Count()} satırın dosyası mod arşivinin içinde"); continue; }
                log?.Report(Path.GetFileName(group.Key));
                try
                {
                    byte[] old = File.ReadAllBytes(group.Key);
                    var (bytes, lines) = Build(group.Key, old, group.ToList(), encoding, profile.GameType);
                    if (lines > 0 && !bytes.AsSpan().SequenceEqual(old)) work.Add((group.Key, Path.GetRelativePath(data, group.Key), old, bytes, lines));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException) { skipped.Add($"{Path.GetFileName(group.Key)}: {ex.Message}"); }
            }
            if (work.Count == 0) return new(0, 0, string.Empty, skipped);

            // 2) Yedek.
            foreach (var w in work)
            {
                string copy = Path.Combine(backup, w.Rel.StartsWith("..") || Path.IsPathRooted(w.Rel) ? Path.Combine("Mod", Path.GetFileName(w.Path)) : w.Rel);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.WriteAllBytes(copy, w.Old);
            }
            File.WriteAllLines(Path.Combine(backup, "satirlar.tsv"), report.Fixable.Select(f => $"{f.Entry.UniqueKey}\t{OneLine(f.Now)}\t{OneLine(f.Fixed)}"));

            // 3) Yazma. Mod defteri yalnız değişiklikten önce bizim son halimizi taşıyan modlar için güncellenir.
            var ledger = new ModLedger(ModLedger.DefaultPathFor(profile.GameType, appDataRoot));
            ledger.Load();
            var paths = work.Select(w => Path.GetFullPath(w.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var tracked = report.Plugins.Where(p => ModAutoTranslator.FilesOf(p).Any(f => paths.Contains(Path.GetFullPath(f))) && ledger.Get(p.FilePath) is { } e && e.TranslatedHash == ModLedger.HashFiles(ModAutoTranslator.FilesOf(p))).ToList();
            var manifests = BackupManager.ListBackups(installPath);
            int lineCount = 0, files = 0;
            foreach (var w in work)
            {
                if (ModAutoTranslator.IsGameRunning(profile)) { skipped.Add("Oyun açıldı; kalan dosyalara dokunulmadı."); break; }
                try
                {
                    WriteKeepingDate(w.Path, w.New);
                    foreach (string copy in report.Plugins.Where(p => !string.IsNullOrEmpty(p.SourceDirectory)).Select(p => Path.Combine(p.SourceDirectory!, w.Rel)).Distinct(StringComparer.OrdinalIgnoreCase))
                        if (File.Exists(copy) && File.ReadAllBytes(copy).AsSpan().SequenceEqual(w.Old)) WriteKeepingDate(copy, w.New);
                    PatchGuard.RecordRewrite(appDataRoot, w.Path, w.Old, w.New);
                    string oldSha = BackupManager.ComputeSha256(w.Old);
                    foreach (var m in manifests.Where(m => m.Files.Any(f => f.RelativeDataPath.Equals(w.Rel, StringComparison.OrdinalIgnoreCase) && oldSha.Equals(f.InstalledSha256, StringComparison.OrdinalIgnoreCase))))
                        BackupManager.RecordInstalledFileHashes(m, new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [w.Rel] = w.New });
                    files++;
                    lineCount += w.Lines;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped.Add($"{Path.GetFileName(w.Path)}: yazılamadı ({ex.Message})"); }
            }
            foreach (var p in tracked) { var e = ledger.Get(p.FilePath)!; ledger.Record(p.FilePath, e.OriginalHash, ModLedger.HashFiles(ModAutoTranslator.FilesOf(p)), e.BackupDirectory); }
            if (tracked.Count > 0) ledger.Save();
            return new(lineCount, files, backup, skipped);
        }

        private static string FileOf(TranslatableEntry e, string data, IReadOnlyDictionary<string, DiscoveredPlugin> plugins) =>
            e.SourceKind == TextSourceKind.EmbeddedSubrecord ? plugins.TryGetValue(e.PluginFileName, out var p) ? p.FilePath : string.Empty : CheckedLanguageFiles.IsChecked(Path.Combine(data, e.StringsFilePathInOutput)) ? CheckedLanguageFiles.TurkishPath(Path.Combine(data, e.StringsFilePathInOutput)) : Path.Combine(data, e.StringsFilePathInOutput);

        private static (byte[] Bytes, int Lines) Build(string path, byte[] old, List<(TranslatableEntry Entry, string Now, string Fixed)> fixes, System.Text.Encoding encoding, GameType game)
        {
            switch (fixes[0].Entry.SourceKind)
            {
                case TextSourceKind.EmbeddedSubrecord:
                {
                    var map = fixes.ToDictionary(f => f.Entry.UniqueKey, f => f.Fixed);
                    byte[] bytes = PluginRecordCodec.ApplyEmbeddedTranslations(path, map, encoding, game);
                    string temp = Path.Combine(Path.GetTempPath(), "aether_" + Guid.NewGuid().ToString("N") + Path.GetExtension(path));
                    try
                    {
                        File.WriteAllBytes(temp, bytes);
                        var before = PluginRecordCodec.Extract(path, encoding, game).EmbeddedEntries;
                        var after = PluginRecordCodec.Extract(temp, encoding, game).EmbeddedEntries;
                        if (before.Count != after.Count) throw new InvalidDataException("denetimden geçmedi, yazılmadı");
                        for (int i = 0; i < before.Count; i++)
                            if (after[i].OriginalText != (map.TryGetValue(before[i].UniqueKey, out var good) ? good : before[i].OriginalText)) throw new InvalidDataException("denetimden geçmedi, yazılmadı: " + before[i].UniqueKey);
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                    return (bytes, map.Count);
                }
                case TextSourceKind.StringsFile or TextSourceKind.DlStringsFile or TextSourceKind.IlStringsFile:
                {
                    var kind = StringsFileCodec.DetectKind(path);
                    var entries = StringsFileCodec.Read(old, kind, encoding);
                    int n = 0;
                    var byId = fixes.GroupBy(f => f.Entry.StringId).ToDictionary(g => g.Key, g => g.First());
                    foreach (var item in entries) if (byId.TryGetValue(item.Id, out var f) && item.Text == f.Now) { item.Text = f.Fixed; n++; }
                    return (StringsFileCodec.Write(entries, kind, encoding), n);
                }
                case TextSourceKind.PapyrusScript:
                {
                    var script = PexFileCodec.Read(old);
                    var map = fixes.Where(f => (int)f.Entry.StringId < script.StringCount && script.GetString((int)f.Entry.StringId, encoding) == f.Now).ToDictionary(f => (int)f.Entry.StringId, f => f.Fixed);
                    return (map.Count == 0 ? old : PexFileCodec.ApplyTranslations(script, map, encoding), map.Count);
                }
                default:
                {
                    string rel = fixes[0].Entry.StringsFilePathInOutput;
                    if (MenuJsonCodec.IsMenuJson(rel))
                    {
                        var texts = MenuJsonCodec.Read(old, rel);
                        var json = fixes.Select(f => (f, t: texts.FirstOrDefault(t => f.Entry.UniqueKey.EndsWith("::" + t.Index) && t.Value == f.Now))).Where(x => x.t != null).ToDictionary(x => x.t!.Index, x => x.f.Fixed);
                        return (json.Count == 0 ? old : MenuJsonCodec.Write(old, rel, json), json.Count);
                    }
                    var document = InterfaceTextCodec.Read(old);
                    var lines = new Dictionary<int, string>();
                    foreach (var line in document.Lines)
                        if (fixes.FirstOrDefault(f => f.Entry.InterfaceKey == line.Key && f.Now == line.Value) is { Entry: not null } hit) lines[line.Index] = hit.Fixed;
                    if (lines.Count == 0) return (old, 0);
                    byte[] written = InterfaceTextCodec.Write(document, lines);
                    // Oyunun kendi dosyasında bazı satırlarda fazladan sekme vardır; codec onları değiştirmez, sekmeler korunarak burada yazılır.
                    var tabbed = document.Lines.Where(l => l.Value?.Contains('\t') == true && lines.ContainsKey(l.Index)).ToList();
                    if (tabbed.Count == 0 || written.Length < 2 || written[0] != 0xFF || written[1] != 0xFE) return (written, lines.Count);
                    string all = System.Text.Encoding.Unicode.GetString(written, 2, written.Length - 2);
                    foreach (var l in tabbed) all = all.Replace(l.RawLine + l.Value + document.NewLine, l.RawLine + lines[l.Index] + document.NewLine);
                    return (new byte[] { 0xFF, 0xFE }.Concat(System.Text.Encoding.Unicode.GetBytes(all)).ToArray(), lines.Count);
                }
            }
        }

        private static void WriteKeepingDate(string path, byte[] bytes)
        {
            var stamp = File.GetLastWriteTimeUtc(path);
            File.WriteAllBytes(path, bytes);
            File.SetLastWriteTimeUtc(path, stamp);
        }

        private static string OneLine(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
    }
}