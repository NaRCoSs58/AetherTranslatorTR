using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Automation
{
    public sealed class TableRefreshReport
    {
        public int Files { get; set; }
        public int Lines { get; set; }
        public List<(string File, uint Id, string English)> StillEnglish { get; } = new();
        public bool FontUpdated { get; set; }
        public bool Finished { get; set; }
        /// <summary>Düzeltilen satırlar: dosya, kimlik, İngilizce, eski, yeni.</summary>
        public List<(string File, uint Id, string English, string Old, string New)> Changes { get; } = new();
    }

    /// <summary>
    /// Oyuna daha önce kurulmuş ana oyun, DLC ve Creation Club metin tablolarını (Data\\Strings) arşivdeki İngilizcesiyle
    /// karşılaştırır; İngilizce kalmış, yarım çevrilmiş, elle düzeltilmiş ya da kutucuk çıkaran satırları yerinde düzeltir.
    /// Bütün oyunu yeniden çevirtmeden programdaki düzeltmeler kurulu oyuna ulaşır. Yalnız bizim kurduğumuz dosyalara
    /// dokunur; her dosyanın yedeği alınır ve kaldırma kaydı güncellenir.
    /// </summary>
    public static class InstalledTableRefresher
    {
        public const int Version = 11;
        private static string MarkerPath(GameType type, string appDataRoot) => Path.Combine(appDataRoot, "ModLedger", $"tables_{type}.txt");

        private static string Signature(BackupManifest m) => $"{Version}|{m.BackupId}";

        public static bool IsNeeded(GameProfile profile, string installPath, string appDataRoot)
        {
            var m = Installed(profile, installPath);
            if (m == null) return false;
            string marker = MarkerPath(profile.GameType, appDataRoot);
            return Pending(File.Exists(marker) ? File.ReadAllText(marker) : null, Signature(m)) || NewCreationTables(profile, installPath, m).Count > 0;
        }

        /// <summary>
        /// Yamadan sonra inen Creation Club içeriğinin henüz hiç yazılmamış metin tabloları. Oyun açılmadan, yalnız
        /// dosyalara bakarak bulunur. Adı kurulu tablonun dil ekinden alınır (…_english.strings gibi).
        /// </summary>
        internal static List<string> NewCreationTables(GameProfile profile, string installPath, BackupManifest manifest)
        {
            var found = new List<string>();
            string data = Path.Combine(installPath, "Data");
            if (!profile.SupportsCreationClub || !Directory.Exists(data)) return found;
            string? known = manifest.Files.Select(f => Path.GetFileNameWithoutExtension(f.RelativeDataPath))
                .FirstOrDefault(n => n.Contains('_'));
            if (known == null) return found;
            string language = known[(known.LastIndexOf('_') + 1)..];
            var wanted = Directory.GetFiles(data, "cc*.es?")
                .Select(p => Path.GetFileNameWithoutExtension(p))
                .Select(n => new[] { "strings", "dlstrings", "ilstrings" }.Select(ext => $@"Strings\{n}_{language}.{ext}").ToArray())
                .Where(set => !set.Any(rel => File.Exists(Path.Combine(data, rel))))
                .SelectMany(set => set).ToList();
            if (wanted.Count == 0) return found;
            var archived = ReadArchived(data, wanted);
            found.AddRange(wanted.Where(rel => archived.ContainsKey(EnglishName(rel))));
            return found;
        }

        // İnternet yokken İngilizce kalan satırlar için sonraki açılışlarda yeniden denenir: "imza#1" ... "imza#4".
        private const int MaxTries = 4;

        internal static bool Pending(string? marker, string signature)
        {
            string[] p = (marker ?? string.Empty).Trim().Split('#');
            return p[0] != signature || p.Length > 1 && int.TryParse(p[1], out int tries) && tries < MaxTries;
        }

        internal static string NextMarker(string? marker, string signature, bool complete)
        {
            if (complete) return signature;
            string[] p = (marker ?? string.Empty).Trim().Split('#');
            int tries = p[0] == signature && p.Length > 1 && int.TryParse(p[1], out int n) ? n : 0;
            return $"{signature}#{tries + 1}";
        }

        private static BackupManifest? Installed(GameProfile profile, string installPath) =>
            GameCatalog.GetFamily(profile.GameType) is GameFamily.Skyrim or GameFamily.Fallout4
                ? BackupManager.ListBackups(installPath).FirstOrDefault(b => b.Files.Any(f => f.RelativeDataPath.StartsWith(@"Strings\", StringComparison.OrdinalIgnoreCase)))
                : null;

        public static async Task<TableRefreshReport> RunAsync(GameProfile profile, string installPath, TurkishGlossary glossary,
            TranslationCacheDb cache, IOnlineTranslator translator, string cacheScope, string appDataRoot, bool write, CancellationToken ct)
        {
            var report = new TableRefreshReport();
            var manifest = Installed(profile, installPath);
            if (manifest == null || ModAutoTranslator.IsGameRunning(profile)) return report;
            GameFamily family = GameCatalog.GetFamily(profile.GameType);
            string data = Path.Combine(installPath, "Data");
            Encoding enc = profile.GetStringsEncoding(false);

            // Yalnız bizim yazdığımız haliyle duran dosyalar: başka bir yamanın dosyası değiştirilmez.
            var ours = new List<(string Rel, string Path, byte[] Bytes)>();
            foreach (var f in manifest.Files)
            {
                if (!f.RelativeDataPath.StartsWith(@"Strings\", StringComparison.OrdinalIgnoreCase)) continue;
                string path = Path.Combine(data, f.RelativeDataPath);
                if (!File.Exists(path)) continue;
                byte[] bytes = File.ReadAllBytes(path);
                if (string.Equals(BackupManager.ComputeSha256(bytes), f.InstalledSha256, StringComparison.OrdinalIgnoreCase)) ours.Add((f.RelativeDataPath, path, bytes));
            }
            var creations = NewCreationTables(profile, installPath, manifest);
            var english = ReadArchived(data, ours.Select(o => o.Rel).Concat(creations));
            // Yeni içeriğin tablosu İngilizcesinden başlar; tek satırı bile çevrilemezse yazılmaz, sonra yeniden denenir.
            foreach (string rel in creations) ours.Add((rel, Path.Combine(data, rel), english[EnglishName(rel)]));

            var tables = new List<(string Rel, string Path, StringsFileKind Kind, List<StringsEntry> Entries, bool[] Touched)>();
            var pending = new Dictionary<string, List<(StringsEntry Item, int Table)>>(StringComparer.Ordinal);
            void Set(int table, StringsEntry item, string en, string tr)
            {
                // Yeni çevrilen satırda bir düzeltme ötekinin önünü açar; ikinci geçiş aynı açılışta bitirir.
                tr = ScreenTextCleaner.Clean(en, ScreenTextCleaner.Clean(en, tr, profile.GameType), profile.GameType);
                if (tr == item.Text || !TagProtector.IsEngineSafe(en, tr)) return;
                report.Changes.Add((Path.GetFileName(tables[table].Rel), item.Id, en, item.Text, tr));
                item.Text = tr;
                tables[table].Touched[0] = true;
            }
            foreach (var (rel, path, bytes) in ours)
            {
                if (!english.TryGetValue(EnglishName(rel), out byte[]? enBytes)) continue;
                var kind = StringsFileCodec.DetectKind(rel);
                var source = new Dictionary<uint, string>();
                foreach (var e in StringsFileCodec.Read(enBytes, kind, enc)) source[e.Id] = e.Text;
                var entries = StringsFileCodec.Read(bytes, kind, enc);
                tables.Add((rel, path, kind, entries, new bool[1]));
                int t = tables.Count - 1;
                foreach (var item in entries)
                {
                    if (!source.TryGetValue(item.Id, out string? en) || string.IsNullOrWhiteSpace(en) || string.IsNullOrWhiteSpace(item.Text)) continue;
                    if (ModUiLabels.TryGetName(en.Trim(), out string curated)) { Set(t, item, en, KeepEdges(en, curated)); continue; }
                    if (item.Text.Contains('\uFFFD') && TranslationQualityGuard.IsNonProseSource(en)) Set(t, item, en, en);
                    else if (item.Text.Contains('\uFFFD') && !en.Contains('\uFFFD') || NeedsTranslation(en, item.Text, glossary) && IsProse(en, family))
                    {
                        if (!pending.TryGetValue(en, out var list)) pending[en] = list = new();
                        list.Add((item, t));
                    }
                    else Set(t, item, en, item.Text);
                }
            }

            var known = cache.LoadForSources(pending.Keys, cacheScope);
            var learned = new List<(string, string, string)>();
            using var gate = new SemaphoreSlim(4);
            var results = await Task.WhenAll(pending.Keys.Select(async en =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    if (known.TryGetValue(en, out string? hit) && Accept(en, hit, glossary)) return (en, (string?)hit);
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    limit.CancelAfter(TimeSpan.FromSeconds(90));
                    string? tr = await SegmentedTranslator.TranslateAsync(en, translator, null, limit.Token);
                    if (tr == null || !Accept(en, tr, glossary)) return (en, null);
                    tr = SenseRepair.Apply(en, tr, family);
                    lock (learned) learned.Add((en, tr, "tablo-onarim"));
                    return (en, tr);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return (en, null); }
                catch (Exception ex) when (ex is not OperationCanceledException) { return (en, null); }
                finally { gate.Release(); }
            }));
            foreach (var (en, tr) in results)
                foreach (var (item, t) in pending[en])
                {
                    if (tr != null) Set(t, item, en, tr);
                    else { report.StillEnglish.Add((Path.GetFileName(tables[t].Rel), item.Id, en)); if (item.Text.Contains('\uFFFD') && !en.Contains('\uFFFD')) Set(t, item, en, en); }
                }
            if (learned.Count > 0) cache.UpsertBatch(TranslationPipeline.CacheSafe(learned), cacheScope);

            var changed = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tables.Where(t => t.Touched[0])) changed[t.Rel] = StringsFileCodec.Write(t.Entries, t.Kind, enc);
            if (profile.GameType is GameType.SkyrimSE or GameType.Fallout4 && RefreshedFont(profile, data, installPath) is { } font) { changed[profile.FontSwfRelativePath] = font; report.FontUpdated = true; }
            report.Files = changed.Count;
            report.Lines = report.Changes.Count;
            if (!write) return report;
            if (ModAutoTranslator.IsGameRunning(profile)) return report;
            if (changed.Count > 0)
            {
                string backup = Path.Combine(BackupManager.GetBackupRoot(installPath), manifest.BackupId, "tablo_onarimi_v" + Version);
                foreach (var (rel, bytes) in changed)
                {
                    string target = Path.Combine(data, rel), copy = Path.Combine(backup, rel);
                    if (creations.Contains(rel))
                    {
                        // Yeni dosya: kayda "önceden yoktu" diye girer, yamayı kaldırınca silinir.
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        manifest.Files.Add(new BackupFileRecord { RelativeDataPath = rel, ExistedOriginally = false });
                        File.WriteAllBytes(target, bytes);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                    if (!File.Exists(copy)) File.Copy(target, copy);
                    string old = BackupManager.ComputeSha256(File.ReadAllBytes(target));
                    File.WriteAllBytes(target, bytes);
                    // Dosya eski bir kurulumun kaydındaysa o kayıt da güncellenir; yoksa sonraki düzeltme dosyayı yabancı sanır.
                    foreach (var other in BackupManager.ListBackups(installPath).Where(m => m.BackupId != manifest.BackupId && m.Files.Any(f => f.RelativeDataPath.Equals(rel, StringComparison.OrdinalIgnoreCase) && old.Equals(f.InstalledSha256, StringComparison.OrdinalIgnoreCase))))
                        BackupManager.RecordInstalledFileHashes(other, new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [rel] = bytes });
                }
                BackupManager.RecordInstalledFileHashes(manifest, changed);
            }
            string marker = MarkerPath(profile.GameType, appDataRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            File.WriteAllText(marker, NextMarker(File.Exists(marker) ? File.ReadAllText(marker) : null, Signature(manifest), report.StillEnglish.Count == 0));
            report.Finished = true;
            return report;
        }

        // Ejderha dili, kod adı, ses ve bilerek bozuk terminal yazısı çevrilmez.
        private static bool IsProse(string en, GameFamily family) =>
            ContentAnalyzer.Classify(new TranslatableEntry { OriginalText = en, SourceKind = TextSourceKind.StringsFile }, true, family) == ContentDisposition.Translate;

        internal static bool NeedsTranslation(string en, string tr, TurkishGlossary glossary) =>
            !TranslationQualityGuard.IsNonProseSource(en) && !TurkishTextHeuristics.LooksTurkish(en) &&
            (TranslationAuditor.LooksUntranslatedEnglish(en, tr, glossary) || TranslationPipeline.IsUntranslatedEcho(en, tr) ||
             // Baştan sona Türkçe uzun kitap, içindeki bir dükkân adı ("Plot and Plaster") yüzünden yeniden çevrilmez.
             tr.Length <= 600 && TurkishTextHeuristics.HasMixedEnglishClause(tr) ||
             en != tr && TurkishTextHeuristics.HasStrayEnglishWord(tr) || TurkishTextHeuristics.HasLeftoverEnglish(en, tr));

        private static bool Accept(string en, string tr, TurkishGlossary glossary) =>
            !string.IsNullOrWhiteSpace(tr) && !TranslationQualityGuard.HasMojibake(tr) && !NeedsTranslation(en, tr, glossary) &&
            !TurkishTextHeuristics.StatementTurnedIntoQuestion(en, tr) && !TranslationQualityGuard.HasUnexpectedForeignScript(en, tr) &&
            TagProtector.ValidateTagParity(en, tr) && TagProtector.IsEngineSafe(en, tr);

        private static string KeepEdges(string en, string tr)
        {
            string core = en.Trim();
            int start = en.IndexOf(core, StringComparison.Ordinal);
            return en[..start] + tr.Trim() + en[(start + core.Length)..];
        }

        /// <summary>
        /// Kurulu oyunun kendi metinleri (İngilizce, Türkçe). Modların içindeki aynı kitap ve konuşma yeniden çevrilmez,
        /// oyundaki karşılığını alır. Anahtar boşluk ve noktalama farkından arındırılmıştır.
        /// </summary>
        public static Dictionary<string, string> LoadGameTexts(GameProfile profile, string installPath, int minLength = 30)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            string data = Path.Combine(installPath, "Data"), strings = Path.Combine(data, "Strings");
            if (GameCatalog.GetFamily(profile.GameType) is not (GameFamily.Skyrim or GameFamily.Fallout4) || !Directory.Exists(strings)) return map;
            Encoding enc = profile.GetStringsEncoding(false);
            var loose = Directory.GetFiles(strings, "*STRINGS").Where(f => f.EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            var english = ReadArchived(data, loose);
            foreach (string file in loose)
            {
                if (!english.TryGetValue(EnglishName(file), out byte[]? enBytes)) continue;
                try
                {
                    var kind = StringsFileCodec.DetectKind(file);
                    var turkish = new Dictionary<uint, string>();
                    foreach (var e in StringsFileCodec.Read(File.ReadAllBytes(file), kind, enc)) turkish[e.Id] = e.Text;
                    foreach (var e in StringsFileCodec.Read(enBytes, kind, enc))
                        if (e.Text.Length >= minLength && turkish.TryGetValue(e.Id, out string? tr) && !string.IsNullOrWhiteSpace(tr) && tr != e.Text && TurkishTextHeuristics.LooksTurkish(tr))
                            map.TryAdd(TextKey(e.Text), tr);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            }
            return map;
        }

        public static string TextKey(string text) => System.Text.RegularExpressions.Regex.Replace(ScreenTextCleaner.PlainPunctuation(text), @"\s+", " ").Trim();

        private static string EnglishName(string rel) =>
            System.Text.RegularExpressions.Regex.Replace(Path.GetFileName(rel), @"_Turkish(?=\.[^.]+$)", "_English", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static Dictionary<string, byte[]> ReadArchived(string data, IEnumerable<string> rels)
        {
            var wanted = rels.Select(EnglishName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var found = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string arch in Directory.GetFiles(data, "*.bsa").Concat(Directory.GetFiles(data, "*.ba2")).OrderBy(a => a, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    using var reader = ArchiveFactory.Open(arch);
                    foreach (var e in reader.Files)
                    {
                        string name = Path.GetFileName(e.VirtualPath);
                        if (e.VirtualPath.StartsWith("Strings", StringComparison.OrdinalIgnoreCase) && wanted.Contains(name) && !found.ContainsKey(name))
                            found[name] = reader.ReadFile(e.VirtualPath);
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException) { }
            }
            return found;
        }

        private static byte[]? RefreshedFont(GameProfile profile, string data, string installPath)
        {
            string path = Path.Combine(data, profile.FontSwfRelativePath), arch = Path.Combine(data, profile.FontArchiveName);
            // Font eski bir kurulumda yazılmış olabilir; kaydı hangi kurulumdaysa oradan aranır.
            var records = BackupManager.ListBackups(installPath).SelectMany(m => m.Files).Where(f => string.Equals(f.RelativeDataPath, profile.FontSwfRelativePath, StringComparison.OrdinalIgnoreCase)).ToList();
            if (records.Count == 0 || !File.Exists(path) || !File.Exists(arch)) return null;
            byte[] now = File.ReadAllBytes(path);
            string sha = BackupManager.ComputeSha256(now);
            if (!records.Any(r => string.Equals(sha, r.InstalledSha256, StringComparison.OrdinalIgnoreCase))) return null;
            using var reader = ArchiveFactory.Open(arch);
            if (!reader.Contains(profile.FontSwfRelativePath)) return null;
            var (patched, rep) = SwfTurkishFontPatcher.PatchTurkishGlyphs(reader.ReadFile(profile.FontSwfRelativePath), regenerate: true);
            return rep.WasModified && !patched.AsSpan().SequenceEqual(now) ? patched : null;
        }
    }
}
