using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment
{
    public sealed class PatchGuardReport
    {
        public int Tracked { get; set; }
        /// <summary>Turkish files whose safety copy was taken in this run.</summary>
        public int Saved { get; set; }
        public List<string> Restored { get; } = new();
        /// <summary>English again, but no Turkish copy of ours exists (the normal translation has to run).</summary>
        public List<string> NoCopy { get; } = new();
        /// <summary>Content that is neither ours nor the known original: an updated or different mod.</summary>
        public List<string> LeftAlone { get; } = new();
        public List<string> Messages { get; } = new();
    }

    /// <summary>
    /// Keeps the installed Turkish patch in the game no matter who touches the files afterwards: Vortex or Mod Organizer 2
    /// (deploy, purge, reinstall), Fallout 76 Quick Configuration or Steam's file check. None of them has to be installed or
    /// running: only our own backup manifests and the files themselves are read. A verified copy of every file we wrote is
    /// kept; when the game file is missing or has gone back to a known original, the Turkish copy is put back.
    /// Files with unknown content (an updated or different mod) and removed mods are left alone, and a patch the user
    /// removed on purpose (<see cref="ReleaseMarker"/> next to the manifest) does not come back.
    /// </summary>
    public static class PatchGuard
    {
        /// <summary>Written next to a manifest when its originals are put back on purpose; holds the UTC time.</summary>
        public const string ReleaseMarker = "geri_alindi.txt";

        private sealed class Track
        {
            public string Path = string.Empty, Rel = string.Empty, Data = string.Empty, Sha = string.Empty, Owner = string.Empty;
            public bool Base, Created;
            public DateTime At, OriginalUtc;
            public string ManifestDir = string.Empty;
            public readonly HashSet<string> Ours = new(StringComparer.OrdinalIgnoreCase), Originals = new(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class Event
        {
            public string Path = string.Empty, Rel = string.Empty, Data = string.Empty, Installed = string.Empty, Owner = string.Empty;
            public string[] Originals = Array.Empty<string>();
            public bool Base, Created;
            public DateTime At, OriginalUtc;
            public string ManifestDir = string.Empty;
        }

        internal sealed class Entry
        {
            public string Sha { get; set; } = string.Empty;       // our safety copy
            public long Length { get; set; }                      // game file as last seen in Turkish
            public DateTime SeenUtc { get; set; }
            public DateTime FileUtc { get; set; }                 // plugin date (load order of the older games)
            public bool Writing { get; set; }                     // a write was started and not finished
            public bool Online { get; set; }                      // Fallout 76: the user's own Turkish table
            public string Source { get; set; } = string.Empty;    // Fallout 76: "qc", "vortex" or empty
        }

        private static readonly object Sync1 = new();
        private static readonly ConcurrentDictionary<string, DateTime> FirstSeen = new(StringComparer.OrdinalIgnoreCase);

        // Files read before and found to need nothing (or to have no copy): read again only when they change.
        private static readonly ConcurrentDictionary<string, (long Length, DateTime Utc, string Sha)> Settled = new(StringComparer.OrdinalIgnoreCase);
        private static (string Key, List<(Track, GameProfile?)> Tracks) _lastTracks;
        private static readonly Dictionary<string, (DateTime Utc, List<string> Folders)> ManagerProfiles = new(StringComparer.OrdinalIgnoreCase);

        private static string Root(string appData) => Path.Combine(appData, "PatchGuard");
        private static string ObjectPath(string appData, string sha) => Path.Combine(Root(appData), "kopya", sha + ".gz");

        /// <summary>Remembers that the originals of the manifest in <paramref name="dir"/> were put back on purpose.</summary>
        public static void MarkReleased(string dir)
        {
            try { File.WriteAllText(Path.Combine(dir, ReleaseMarker), DateTime.UtcNow.ToString("o")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        /// <param name="deep">Hash every file; otherwise only files whose size or date changed are read.</param>
        /// <param name="settle">How long a file must stay untranslated before it is put back (a manager may still be deploying).</param>
        /// <param name="pause">True while a translation runs: nothing is read or written.</param>
        /// <param name="write">False: report only.</param>
        public static PatchGuardReport Sync(IReadOnlyList<(GameProfile Profile, string InstallPath)> games, string appDataRoot, bool deep,
            TimeSpan settle = default, Func<bool>? pause = null, bool write = true, Func<GameProfile, bool>? isRunning = null, string? localAppData = null)
        {
            lock (Sync1)
            {
                var report = new PatchGuardReport();
                isRunning ??= ModAutoTranslator.IsGameRunning;
                bool Paused() => pause?.Invoke() == true;
                var running = games.Where(g => isRunning(g.Profile)).Select(g => g.Profile.GameType).ToHashSet();
                bool anyRunning = running.Count > 0;
                var state = LoadState(appDataRoot);
                if (deep && write && !Paused() && !ModOriginalSession.AnyActive(Path.Combine(appDataRoot, "ModBackups")))
                    foreach (var (profile, install) in games.Where(g => !running.Contains(g.Profile.GameType)))
                        try
                        {
                            int n = CheckedLanguageFiles.Repair(Path.Combine(install, "Data"), Path.Combine(appDataRoot, "ModBackups"), profile.GameType);
                            if (n > 0) report.Messages.Add($"{profile.DisplayName}: modun kendi denetlediği {n} dil dosyası aslına döndü; Türkçesi yanındaki ayrı dosyada.");
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { report.Messages.Add(ex.Message); }
                if (write && !Paused() && !ModOriginalSession.AnyActive(Path.Combine(appDataRoot, "ModBackups")))
                    foreach (var (profile, install) in games.Where(g => !running.Contains(g.Profile.GameType)))
                        try
                        {
                            int n = LanguageLayer.Apply(Path.Combine(install, "Data"), Path.Combine(appDataRoot, "ModBackups"), profile.GameType, localAppData);
                            if (n > 0) report.Messages.Add($"{profile.DisplayName}: ayrı Türkçe dil katmanı yenilendi ({n} dosya); modların İngilizce dosyalarına dokunulmadı.");
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { report.Messages.Add(ex.Message); }
                string key = ManifestKey(games, appDataRoot);
                if (deep || _lastTracks.Key != key) { _lastTracks = (key, Collect(games, appDataRoot)); Settled.Clear(); }
                var tracks = _lastTracks.Tracks;
                bool translating = ModOriginalSession.AnyActive(Path.Combine(appDataRoot, "ModBackups"));
                report.Tracked = tracks.Count;
                bool dirty = false, complete = true;

                foreach (var (track, game) in tracks)
                {
                    if (CheckedLanguageFiles.IsChecked(track.Path)) continue;
                    // Ayrı Türkçe dil dosyasını LanguageLayer yazar; eski kopyayı üstüne koymak güncel satırları geri alırdı.
                    if (CheckedLanguageFiles.IsOurs(track.Path) && track.Path.EndsWith("_ENGLISH.txt", StringComparison.OrdinalIgnoreCase) && File.Exists(track.Path)) continue;
                    if (Paused()) { complete = false; break; }
                    if (translating && !track.Base || (game is { } g ? running.Contains(g.GameType) : anyRunning)) { complete = false; continue; }
                    try { Check(track, game, () => Paused() || (game is { } p ? isRunning(p) : games.Any(x => isRunning(x.Profile)))); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                    { complete = false; report.Messages.Add($"{Path.GetFileName(track.Path)}: {ex.Message}"); }
                }
                foreach (var (profile, install) in games)
                {
                    if (Paused() || isRunning(profile)) { complete = false; continue; }
                    try
                    {
                        // OnlineTurkish kuruluysa dosyaları o yeniler; eski kopyayı geri koymak güncel satırları silerdi.
                        if (profile.GameType == GameType.Fallout76 && Performance.OnlineTurkish.IsInstalled(appDataRoot)) continue;
                        if (profile.GameType == GameType.Fallout76) CheckOnline(install, () => Paused() || isRunning(profile));
                        else if (write) KeepSettings(profile, install, tracks, appDataRoot, localAppData, report);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException)
                    { complete = false; report.Messages.Add($"{profile.DisplayName}: {ex.Message}"); }
                }
                if (write && dirty) SaveState(appDataRoot, state);
                if (write && deep) RefreshScripts(games, appDataRoot);
                if (write && complete && report.Saved > 0) DropUnused(appDataRoot, state);
                return report;

                void Check(Track t, GameProfile? game, Func<bool> stop)
                {
                    state.TryGetValue(t.Path, out var st);
                    if (File.Exists(t.Path))
                    {
                        var fi = new FileInfo(t.Path);
                        if (!deep && st is { Writing: false } && t.Ours.Contains(st.Sha) && st.Length == fi.Length && st.SeenUtc == fi.LastWriteTimeUtc) return;
                        if (!deep && Settled.TryGetValue(t.Path, out var s0) && s0 == (fi.Length, fi.LastWriteTimeUtc, t.Sha)) { report.LeftAlone.Add(t.Path); return; }
                        byte[] bytes = ReadShared(t.Path);
                        string cur = Sha(bytes);
                        if (t.Ours.Contains(cur) && (cur.Equals(t.Sha, StringComparison.OrdinalIgnoreCase) || !File.Exists(ObjectPath(appDataRoot, t.Sha))))
                        {
                            FirstSeen.TryRemove(t.Path, out _);
                            if (!write) return;
                            Remember(t.Path, cur, bytes, fi, new Entry());
                            return;
                        }
                        if (write && game != null && !t.Originals.Contains(cur) && !t.Ours.Contains(cur) && st == null && CorrectedByOldVersion(t, game, fi))
                        {
                            SetInstalled(t.ManifestDir, t.Path, null, cur);
                            Remember(t.Path, cur, bytes, fi, new Entry());
                            return;
                        }
                        bool interrupted = st is { Writing: true };
                        bool replaced = t.Ours.Contains(cur) || t.Originals.Contains(cur) || interrupted || t.Base && OverridesTable(t.Rel, bytes);
                        if (!replaced) { report.LeftAlone.Add(t.Path); Settled[t.Path] = (fi.Length, fi.LastWriteTimeUtc, t.Sha); return; } // another or newer mod file
                    }
                    else if (!MayReturn(t)) return;

                    string sha = new[] { t.Sha, st?.Sha ?? string.Empty }.FirstOrDefault(s => s.Length > 0 && t.Ours.Contains(s) && File.Exists(ObjectPath(appDataRoot, s))) ?? string.Empty;
                    if (sha.Length == 0)
                    {
                        report.NoCopy.Add(t.Path);
                        if (File.Exists(t.Path) && new FileInfo(t.Path) is var now) Settled[t.Path] = (now.Length, now.LastWriteTimeUtc, t.Sha);
                        return;
                    }
                    PutBack(t.Path, sha, st ?? new Entry(), keepLink: !t.Base, keepDate: t.Base && IsPlugin(t.Path), stop);
                }

                void CheckOnline(string install, Func<bool> stop)
                {
                    string folder = Path.Combine(install, "Data", "strings");
                    var present = Directory.Exists(folder) ? Directory.GetFiles(folder, "*_en.*strings") : Array.Empty<string>();
                    foreach (string path in present)
                    {
                        state.TryGetValue(path, out var st);
                        var fi = new FileInfo(path);
                        if (!deep && st is { Writing: false } && st.Length == fi.Length && st.SeenUtc == fi.LastWriteTimeUtc) continue;
                        byte[] bytes = ReadShared(path);
                        if (IsReadableTurkish(path, bytes))
                        {
                            FirstSeen.TryRemove(path, out _);
                            report.Tracked++;
                            if (write) Remember(path, Sha(bytes), bytes, fi, new Entry { Online = true, Source = OnlineSource(install, path) });
                        }
                        else if (st is { Online: true } && StillWanted(install, path, st)) PutBack(path, st.Sha, st, keepLink: false, keepDate: false, stop);
                    }
                    string prefix = folder.TrimEnd('\\') + "\\";
                    foreach (var (path, st) in state.Where(s => s.Value.Online && s.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
                        if (!File.Exists(path) && st.Source.Length > 0 && StillWanted(install, path, st)) PutBack(path, st.Sha, st, keepLink: false, keepDate: false, stop);
                }

                void Remember(string path, string sha, byte[] bytes, FileInfo fi, Entry fresh)
                {
                    string copy = ObjectPath(appDataRoot, sha);
                    if (!File.Exists(copy)) { SaveCopy(copy, sha, bytes); report.Saved++; }
                    fresh.Sha = sha; fresh.Length = fi.Length; fresh.SeenUtc = fresh.FileUtc = fi.LastWriteTimeUtc;
                    if (state.TryGetValue(path, out var old) && !old.Writing && old.Sha == sha && old.Length == fresh.Length && old.SeenUtc == fresh.SeenUtc && old.Source == fresh.Source) return;
                    state[path] = fresh;
                    dirty = true;
                }

                void PutBack(string path, string sha, Entry st, bool keepLink, bool keepDate, Func<bool> stop)
                {
                    if (settle > TimeSpan.Zero && DateTime.UtcNow - FirstSeen.GetOrAdd(path, DateTime.UtcNow) < settle) return;
                    if (!write) { report.Restored.Add(path); return; }
                    byte[] bytes = LoadCopy(ObjectPath(appDataRoot, sha), sha);
                    if (stop()) return;
                    st.Writing = true;
                    st.Sha = sha;
                    state[path] = st;
                    SaveState(appDataRoot, state); // a crash during the write is noticed on the next start
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    if (keepLink && File.Exists(path)) ModInPlaceWriter.WriteInPlace(path, bytes); // Vortex staging copy gets it as well
                    else
                    {
                        string temp = path + ".aether_yeni";
                        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, overwrite: true); }
                        finally { if (File.Exists(temp)) File.Delete(temp); }
                        if (keepDate && st.FileUtc > DateTime.MinValue) File.SetLastWriteTimeUtc(path, st.FileUtc);
                    }
                    var fi = new FileInfo(path);
                    st.Writing = false;
                    st.Length = fi.Length;
                    st.SeenUtc = fi.LastWriteTimeUtc;
                    dirty = true;
                    FirstSeen.TryRemove(path, out _);
                    report.Restored.Add(path);
                }
            }
        }

        // Changes when a manifest or release marker is added or rewritten.
        private static string ManifestKey(IReadOnlyList<(GameProfile Profile, string InstallPath)> games, string appDataRoot)
        {
            var key = new System.Text.StringBuilder(appDataRoot);
            foreach (string root in games.Select(g => BackupManager.GetBackupRoot(g.InstallPath)).Append(Path.Combine(appDataRoot, "ModBackups")).Where(Directory.Exists))
                foreach (string dir in Directory.GetDirectories(root))
                {
                    key.Append('|').Append(dir);
                    foreach (string name in new[] { "backup_manifest.json", ModInPlaceWriter.ManifestName, ReleaseMarker })
                        key.Append(':').Append(File.GetLastWriteTimeUtc(Path.Combine(dir, name)).Ticks);
                }
            foreach (var (profile, install) in games) key.Append('|').Append(profile.GameType).Append(install);
            return Sha(System.Text.Encoding.UTF8.GetBytes(key.ToString()));
        }

        // ---- What belongs to us -----------------------------------------------------------------------------

        private static List<(Track Track, GameProfile? Game)> Collect(IReadOnlyList<(GameProfile Profile, string InstallPath)> games, string appDataRoot)
        {
            var events = new List<Event>();
            var released = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            void Release(string dir, IEnumerable<string> paths)
            {
                string marker = Path.Combine(dir, ReleaseMarker);
                if (!File.Exists(marker)) return;
                DateTime at = DateTime.TryParse(File.ReadAllText(marker).Trim(), System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? t : File.GetLastWriteTimeUtc(marker);
                foreach (string p in paths) if (!released.TryGetValue(p, out var old) || old < at) released[p] = at;
            }

            foreach (var (profile, install) in games)
            {
                if (profile.GameType == GameType.Fallout76) continue;
                string data = Path.GetFullPath(Path.Combine(install, "Data"));
                foreach (var m in BackupManager.ListBackups(install))
                {
                    if (!SamePath(m.GameInstallPath, install)) continue;
                    var mine = m.Files.Where(f => Inside(data, f.RelativeDataPath)).ToList();
                    foreach (var f in mine)
                        events.Add(new Event { Path = Path.GetFullPath(Path.Combine(data, f.RelativeDataPath)), Rel = f.RelativeDataPath, Data = data, Base = true,
                            Created = !f.ExistedOriginally, Installed = f.InstalledSha256, Originals = new[] { f.OriginalSha256, f.TrustedSourceSha256 }, At = m.CreatedUtc.ToUniversalTime() });
                    Release(Path.Combine(BackupManager.GetBackupRoot(install), m.BackupId), mine.Select(f => Path.GetFullPath(Path.Combine(data, f.RelativeDataPath))));
                }
            }
            string root = Path.Combine(appDataRoot, "ModBackups");
            foreach (string dir in Directory.Exists(root) ? Directory.GetDirectories(root) : Array.Empty<string>())
            {
                string file = Path.Combine(dir, ModInPlaceWriter.ManifestName);
                if (!File.Exists(file)) continue;
                try
                {
                    string json = File.ReadAllText(file);
                    if (json.TrimStart().StartsWith("["))
                    {
                        var list = JsonSerializer.Deserialize<List<ModInPlaceWriter.ManifestEntry>>(json) ?? new();
                        DateTime at = FolderTime(dir);
                        foreach (var e in list)
                            events.Add(new Event { Path = Path.GetFullPath(e.Target), Created = e.Created, Installed = e.NewSha, Originals = new[] { e.OriginalSha }, Owner = e.Owner, At = at });
                        Release(dir, list.Select(e => Path.GetFullPath(e.Target)));
                    }
                    else if (JsonSerializer.Deserialize<PluginGameInstaller.Manifest>(json) is { } m && games.Any(g => SamePath(Path.Combine(g.InstallPath, "Data"), m.GameDataPath)))
                    {
                        string data = Path.GetFullPath(m.GameDataPath);
                        var mine = m.Files.Where(f => Inside(data, f.Path)).ToList();
                        foreach (var f in mine)
                            events.Add(new Event { Path = Path.GetFullPath(Path.Combine(data, f.Path)), Rel = f.Path, Data = data, Base = true, Created = !f.Existed,
                                Installed = f.InstalledSha256, Originals = new[] { f.OriginalSha256 }, At = m.CreatedUtc.ToUniversalTime(),
                                OriginalUtc = f.OriginalWriteUtc.ToUniversalTime(), ManifestDir = dir });
                        Release(dir, mine.Select(f => Path.GetFullPath(Path.Combine(data, f.Path))));
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException) { }
            }

            var result = new List<(Track, GameProfile?)>();
            foreach (var group in events.GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase))
            {
                var all = group.OrderBy(e => e.At).ToList();
                var live = all.Where(e => e.Installed.Length > 0 && (!released.TryGetValue(group.Key, out var until) || e.At > until)).ToList();
                if (live.Count == 0) continue;
                var last = live[^1];
                var t = new Track { Path = last.Path, Rel = last.Rel, Data = last.Data, Sha = last.Installed, Base = last.Base, At = last.At, OriginalUtc = last.OriginalUtc, ManifestDir = last.ManifestDir,
                    Created = all[0].Created, Owner = live.LastOrDefault(e => e.Owner.Length > 0)?.Owner ?? string.Empty };
                foreach (var e in live) t.Ours.Add(e.Installed);
                foreach (string o in all.SelectMany(e => e.Originals).Where(o => o.Length > 0 && !all.Any(e => e.Installed.Equals(o, StringComparison.OrdinalIgnoreCase)))) t.Originals.Add(o);
                var game = games.Where(g => t.Path.StartsWith(Path.GetFullPath(g.InstallPath).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)).Select(g => g.Profile).FirstOrDefault();
                result.Add((t, game));
            }
            // Data ve Vortex/MO2 kopyası aynı mod dosyasıdır (çoğu kez tek dosyaya bağlı iki yol). İki yol ayrı sürüm
            // beklerse koruma dosyayı birinden ötekine durmadan yazar; ikisi de en yeni Türkçeyi bekler.
            foreach (var twins in result.Select(r => r.Item1).Where(t => !t.Base && !t.Created)
                         .SelectMany(t => t.Originals.Select(o => (Key: Path.GetFileName(t.Path).ToUpperInvariant() + "|" + o.ToUpperInvariant(), Track: t)))
                         .GroupBy(x => x.Key, x => x.Track).Where(g => g.Count() > 1))
            {
                var newest = twins.OrderByDescending(t => t.At).First();
                foreach (var t in twins)
                {
                    t.Ours.UnionWith(newest.Ours);
                    newest.Ours.UnionWith(t.Ours);
                    t.Sha = newest.Sha;
                }
            }
            return result;
        }

        /// <summary>A missing file comes back only while what it translates is still installed; a removed mod stays removed.</summary>
        private static bool MayReturn(Track t)
        {
            if (t.Base)
            {
                if (!Directory.Exists(t.Data) || !t.Created && IsPlugin(t.Path)) return false;
                return !IsTable(t.Rel) || OwnerExists(t.Data, t.Path);
            }
            if (!t.Created) return false;
            if (t.Owner.Length > 0) return File.Exists(t.Owner);
            // Older manifests have no owner: <root>\Interface\Translations\Mod_english.txt or <root>\Strings\Mod_en.strings.
            string? folder = Path.GetDirectoryName(t.Path);
            if (folder == null) return false;
            string? root = Path.GetFileName(folder).Equals("Translations", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(Path.GetDirectoryName(folder))
                : Path.GetFileName(folder).Equals("Strings", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(folder) : null;
            return root != null && OwnerExists(root, t.Path);
        }

        private static bool OwnerExists(string root, string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            int cut = name.LastIndexOf('_');
            return cut > 0 && new[] { ".esm", ".esp", ".esl" }.Any(x => File.Exists(Path.Combine(root, name[..cut] + x)));
        }

        private static bool IsTable(string rel) => Path.GetExtension(rel).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase);

        // The game's own text tables and interface files: whatever replaced them, the patch goes back unless that is Turkish too.
        private static bool OverridesTable(string rel, byte[] bytes) =>
            IsTable(rel) ? !LocalizationSourceValidator.LooksTurkishStringsFile(rel, bytes)
                         : rel.Replace('/', '\\').StartsWith(@"Interface\", StringComparison.OrdinalIgnoreCase);

        private static bool IsReadableTurkish(string path, byte[] bytes)
        {
            try { if (StringsFileCodec.Read(bytes, StringsFileCodec.DetectKind(path), new System.Text.UTF8Encoding(false)).Count == 0) return false; }
            catch (Exception) { return false; }
            return LocalizationSourceValidator.LooksTurkishStringsFile(path, bytes);
        }

        // Uninstall scripts written by older versions do not leave the release marker.
        private static void RefreshScripts(IReadOnlyList<(GameProfile Profile, string InstallPath)> games, string appDataRoot)
        {
            try
            {
                foreach (var (_, install) in games)
                {
                    string ps = Path.Combine(install, PatchInstaller.UninstallScriptName);
                    if (File.Exists(ps) && !File.ReadAllText(ps).Contains(ReleaseMarker, StringComparison.Ordinal))
                        File.WriteAllText(ps, PatchInstaller.UninstallPowerShellScript, new System.Text.UTF8Encoding(false));
                }
                string root = Path.Combine(appDataRoot, "ModBackups");
                if (Directory.Exists(root)) foreach (string dir in Directory.GetDirectories(root, "*_plugin_oyun")) PluginGameInstaller.RefreshRestoreScript(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        // ---- Fallout 76 -------------------------------------------------------------------------------------

        private static string OnlineSource(string install, string path) =>
            QuickConfiguration(install, path) == true ? "qc" : InVortexDeployment(install, path) ? "vortex" : string.Empty;

        /// <summary>The user switched the mod off or removed it in Quick Configuration / Vortex: that decision is kept.</summary>
        private static bool StillWanted(string install, string path, Entry st) => st.Source switch
        {
            "qc" => QuickConfiguration(install, path) == true,
            "vortex" => InVortexDeployment(install, path),
            _ => true
        };

        /// <summary>True: listed and enabled in Quick Configuration; false: it has a list without this file; null: not used here.</summary>
        private static bool? QuickConfiguration(string install, string path)
        {
            string list = Path.Combine(install, "Mods", "managed.xml");
            if (!File.Exists(list)) return null;
            string rel = Path.GetRelativePath(Path.Combine(install, "Data"), path);
            using var stream = new FileStream(list, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var root = XDocument.Load(stream).Root;
            if (root == null || (string?)root.Attribute("enabled") == "false" || (string?)root.Attribute("nwmode") == "true") return false;
            return root.Elements("Mod").Any(m =>
                m.Descendants("Pending").Any(p => (string?)p.Attribute("isEnabled") == "true") &&
                m.Descendants("InstalledLooseFiles").Descendants("File").Any(f =>
                    ((string?)f.Attribute("path") ?? string.Empty).Replace('/', '\\').TrimStart('.', '\\').Equals(rel, StringComparison.OrdinalIgnoreCase)));
        }

        private static bool InVortexDeployment(string install, string path)
        {
            string data = Path.Combine(install, "Data");
            string name = JsonEncodedText.Encode(Path.GetFileName(path)).ToString();
            return Directory.Exists(data) && Directory.GetFiles(data, "vortex.deployment*.json").Any(f => File.ReadAllText(f).Contains(name, StringComparison.OrdinalIgnoreCase));
        }

        // ---- Settings the managers rewrite ------------------------------------------------------------------

        /// <summary>
        /// Vortex and MO2 rewrite the plugin list of the older games; our menu text plugin must stay switched on there,
        /// and loose menu files must stay allowed in the ini.
        /// </summary>
        private static void KeepSettings(GameProfile profile, string install, List<(Track Track, GameProfile? Game)> tracks, string appDataRoot, string? localAppData, PatchGuardReport report)
        {
            string data = Path.Combine(install, "Data"), plugin = Path.Combine(data, GamebryoUiText.PluginName);
            if (!File.Exists(plugin) || !tracks.Any(t => t.Track.Base && SamePath(t.Track.Path, plugin))) return;
            string backup = Path.Combine(Root(appDataRoot), "ayar_yedegi", profile.GameType.ToString());
            PluginGameInstaller.ActivateUiPlugin(profile.GameType, data, backup, localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), report.Messages.Add);
            if (localAppData != null) return; // tests: the real manager profiles and Documents folder stay out
            if (!ManagerProfiles.TryGetValue(install, out var known) || DateTime.UtcNow - known.Utc > TimeSpan.FromMinutes(10))
                ManagerProfiles[install] = known = (DateTime.UtcNow, ModManagerLocator.Discover(profile, install, null, includeDisabled: true).Select(m => m.ModListPath)
                    .Where(p => p.Length > 0).Select(p => Path.GetDirectoryName(p)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
            foreach (string profileDir in known.Folders)
                PluginGameInstaller.AddToPluginList(Path.Combine(profileDir, "plugins.txt"), Path.Combine(backup, "MO2_" + Path.GetFileName(profileDir)), report.Messages.Add);
            GamebryoMenuLocalizer.EnableLooseFiles(profile.GameType, install, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        }

        // ---- Manifest upkeep --------------------------------------------------------------------------------

        /// <summary>
        /// Our own later corrections of an installed plugin: the newest manifest that knows <paramref name="oldBytes"/> learns the
        /// new content, so uninstall and this guard still recognise the file as ours.
        /// </summary>
        public static void RecordRewrite(string appDataRoot, string path, byte[] oldBytes, byte[] newBytes)
        {
            string old = Sha(oldBytes), now = Sha(newBytes);
            string root = Path.Combine(appDataRoot, "ModBackups");
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root).OrderByDescending(d => d, StringComparer.Ordinal))
            {
                string file = Path.Combine(dir, ModInPlaceWriter.ManifestName);
                if (!File.Exists(file)) continue;
                try
                {
                    string json = File.ReadAllText(file);
                    if (json.Contains(old, StringComparison.OrdinalIgnoreCase) && SetInstalled(dir, path, old, now)) return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { }
            }
        }

        private static bool SetInstalled(string dir, string path, string? old, string now)
        {
            string file = Path.Combine(dir, ModInPlaceWriter.ManifestName), json = File.ReadAllText(file);
            bool Match(string p, string sha) => SamePath(p, path) && (old == null || sha.Equals(old, StringComparison.OrdinalIgnoreCase));
            bool hit = false;
            object? updated = null;
            if (json.TrimStart().StartsWith("["))
            {
                var list = JsonSerializer.Deserialize<List<ModInPlaceWriter.ManifestEntry>>(json) ?? new();
                foreach (var e in list.Where(e => Match(e.Target, e.NewSha))) { e.NewSha = now; hit = true; }
                updated = list;
            }
            else if (JsonSerializer.Deserialize<PluginGameInstaller.Manifest>(json) is { } m)
            {
                foreach (var r in m.Files.Where(r => Match(Path.Combine(m.GameDataPath, r.Path), r.InstalledSha256))) { r.InstalledSha256 = now; hit = true; }
                updated = m;
            }
            if (!hit) return false;
            string temp = file + ".yeni";
            File.WriteAllText(temp, JsonSerializer.Serialize(updated, updated!.GetType(), new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, file, overwrite: true);
            return true;
        }

        // Versions before this guard corrected installed plugins without telling the manifest: such a file still has the
        // original date (we always keep it; a mod update or Steam changes it) and Turkish text.
        private static bool CorrectedByOldVersion(Track t, GameProfile game, FileInfo fi) =>
            t.Base && t.ManifestDir.Length > 0 && IsPlugin(t.Path) && t.OriginalUtc.Year > 1990 && fi.LastWriteTimeUtc == t.OriginalUtc &&
            InstalledPluginTextFixer.IsTurkishPlugin(game, t.Path);

        // ---- Store ------------------------------------------------------------------------------------------

        private static Dictionary<string, Entry> LoadState(string appData)
        {
            string file = Path.Combine(Root(appData), "durum.json");
            try
            {
                if (File.Exists(file) && JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(file)) is { } d)
                    return new Dictionary<string, Entry>(d, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
            return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        }

        private static void SaveState(string appData, Dictionary<string, Entry> state)
        {
            Directory.CreateDirectory(Root(appData));
            string file = Path.Combine(Root(appData), "durum.json");
            File.WriteAllText(file + ".yeni", JsonSerializer.Serialize(state));
            File.Move(file + ".yeni", file, overwrite: true);
        }

        private static void SaveCopy(string target, string sha, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string root = Path.GetPathRoot(Path.GetFullPath(target))!;
            if (!root.StartsWith(@"\\") && new DriveInfo(root).AvailableFreeSpace < bytes.LongLength + 1_000_000_000L) throw new IOException("koruma kopyası için diskte yer yok");
            string temp = target + ".yeni";
            using (var file = File.Create(temp))
            using (var gz = new GZipStream(file, CompressionLevel.Fastest))
                gz.Write(bytes, 0, bytes.Length);
            try { LoadCopy(temp, sha); }
            catch { File.Delete(temp); throw; }
            File.Move(temp, target, overwrite: true);
        }

        private static byte[] LoadCopy(string path, string sha)
        {
            using var gz = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gz.CopyTo(ms);
            byte[] bytes = ms.ToArray();
            if (!Sha(bytes).Equals(sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("koruma kopyası bozuk");
            return bytes;
        }

        // Superseded copies in our own store; the current copy of every known file stays.
        private static void DropUnused(string appData, Dictionary<string, Entry> state)
        {
            string dir = Path.Combine(Root(appData), "kopya");
            if (!Directory.Exists(dir)) return;
            var used = state.Values.Select(e => e.Sha).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(dir))
                if (!used.Contains(Path.GetFileName(f).Split('.')[0]))
                    try { File.Delete(f); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        private static DateTime FolderTime(string dir) =>
            DateTime.TryParseExact(Path.GetFileName(dir), new[] { "yyyyMMdd_HHmmss_fff", "yyyyMMdd_HHmmss" }, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeLocal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) ? t : Directory.GetCreationTimeUtc(dir);

        private static bool IsPlugin(string p) => Path.GetExtension(p).ToLowerInvariant() is ".esm" or ".esp" or ".esl";
        private static bool SamePath(string a, string b) => Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        private static bool Inside(string root, string rel) => Path.GetFullPath(Path.Combine(root, rel)).StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        private static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b));

        private static byte[] ReadShared(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] b = new byte[fs.Length];
            int at = 0;
            while (at < b.Length) { int n = fs.Read(b, at, b.Length - at); if (n == 0) throw new EndOfStreamException(path); at += n; }
            return b;
        }
    }
}
