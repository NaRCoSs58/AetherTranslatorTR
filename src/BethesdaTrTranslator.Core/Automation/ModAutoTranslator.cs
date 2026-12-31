using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Translation;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Automation
{
    public enum AutoModRunStatus
    {
        Completed,
        Unsupported,      // Fallout 76 (and Remastered): no mod flow
        GameRunning,      // game process is running: nothing written
        Busy,             // another auto run is already in progress
        Cancelled,
        Failed
    }

    public sealed class AutoModRunReport
    {
        public AutoModRunStatus Status { get; set; } = AutoModRunStatus.Completed;
        public int Translated { get; set; }
        public int SkippedAlready { get; set; }
        public int SkippedNotTranslatable { get; set; }
        public int SkippedByUser { get; set; }
        public int Failed { get; set; }
        /// <summary>The game exe changed since the last run: base-game translation should be refreshed by the caller.</summary>
        public bool GameUpdated { get; set; }
        public string BackupDirectory { get; set; } = string.Empty;
        public List<string> Messages { get; } = new();
        public bool AnyChange => Translated > 0;
    }

    /// <summary>
    /// Background "translate my mods automatically" engine (headless). Scans mods like the mod button does, skips mods
    /// already translated (ledger hash), re-translates mods whose files changed (mod update), and writes only after a
    /// verified backup (ModInPlaceWriter). Never runs while the game is running; one run at a time.
    /// </summary>
    public static class ModAutoTranslator
    {
        private static readonly SemaphoreSlim Gate = new(1, 1);

        /// <summary>Test seam: returns true when a process with this name (no .exe) is running.</summary>
        public static Func<string, bool> IsProcessRunning { get; set; } = name =>
        {
            try { return Process.GetProcessesByName(name).Length > 0; }
            catch (Exception) { return false; }
        };

        public static bool IsSupported(GameType game) => game != GameType.Fallout76 && game != GameType.OblivionRemastered;

        /// <summary>
        /// <paramref name="translate"/>: runs the normal translation pipeline for the given mod plugins writing into the
        /// given (empty) output folder; returns the folder the pipeline actually produced (result.Deployment.OutputFolder),
        /// or null/empty when nothing was produced. Options must be mod-mode (OutputDirectory = given folder, no manager add).
        /// <paramref name="isAllowed"/>: false for plugins the user unselected (ModSelectionStore); null = allow all.
        /// <paramref name="appDataRoot"/>: default %LOCALAPPDATA%\ArvelionTranslator (ledger + backups + temp output live here).
        /// </summary>
        public static async Task<AutoModRunReport> RunAsync(
            GameProfile profile,
            string gameInstallPath,
            Func<IReadOnlyList<DiscoveredPlugin>, string, CancellationToken, Task<string?>> translate,
            IProgress<string>? log,
            CancellationToken ct,
            Func<string, bool>? isAllowed = null,
            string? appDataRoot = null,
            IEnumerable<string>? extraModFolders = null,
            string? narration = null)
        {
            var report = new AutoModRunReport();
            if (!IsSupported(profile.GameType))
            {
                report.Status = AutoModRunStatus.Unsupported;
                report.Messages.Add("Bu oyun için otomatik mod çevirisi yok.");
                return report;
            }
            if (!await Gate.WaitAsync(0, CancellationToken.None))
            {
                report.Status = AutoModRunStatus.Busy;
                report.Messages.Add("Başka bir otomatik mod çevirisi sürüyor.");
                return report;
            }
            try
            {
                return await RunCoreAsync(profile, gameInstallPath, translate, log, ct, isAllowed, appDataRoot, extraModFolders, report, narration);
            }
            catch (OperationCanceledException)
            {
                report.Status = AutoModRunStatus.Cancelled;
                return report;
            }
            catch (Exception ex)
            {
                report.Status = AutoModRunStatus.Failed;
                report.Messages.Add("Otomatik mod çevirisi hatası: " + ex.Message);
                return report;
            }
            finally { Gate.Release(); }
        }

        private static async Task<AutoModRunReport> RunCoreAsync(
            GameProfile profile, string installPath,
            Func<IReadOnlyList<DiscoveredPlugin>, string, CancellationToken, Task<string?>> translate,
            IProgress<string>? log, CancellationToken ct, Func<string, bool>? isAllowed, string? appDataRoot,
            IEnumerable<string>? extraModFolders, AutoModRunReport report, string? narration)
        {
            if (IsGameRunning(profile))
            {
                report.Status = AutoModRunStatus.GameRunning;
                report.Messages.Add("Oyun açık; mod dosyalarına yazılmadı. Oyunu kapatınca tekrar denenecek.");
                return report;
            }

            string root = appDataRoot ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
            var ledger = new ModLedger(ModLedger.DefaultPathFor(profile.GameType, root));
            ledger.Load();
            ledger.UseNarration(narration);

            report.GameUpdated = ledger.UpdateGameSignature(GameExeSignature(profile, installPath));
            if (report.GameUpdated) log?.Report("Oyun güncellenmiş; ana oyun çevirisi yenilenmeli.");

            var scanned = await Task.Run(() => PluginScanner.ScanPlugins(profile, installPath, extraModFolders), ct);
            var mods = scanned.Where(p => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory)).ToList();

            var renew = OutdatedOwnTranslations(mods, ledger, Path.Combine(root, "ModBackups"));
            var toTranslate = new List<(DiscoveredPlugin Plugin, string OrigHash)>();
            foreach (var p in mods)
            {
                ct.ThrowIfCancellationRequested();
                if (isAllowed != null && !isAllowed(p.FilePath)) { report.SkippedByUser++; continue; }
                string hash;
                try { hash = ModLedger.HashFiles(FilesOf(p)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    report.Failed++; report.Messages.Add($"{p.FileName}: okunamadı ({ex.Message})"); continue;
                }
                var entry = ledger.Get(p.FilePath);
                var action = ModLedger.Decide(entry, hash, p.Selected || renew.Contains(p.FilePath));
                switch (action)
                {
                    case ModLedgerAction.SkipAlreadyTranslated: report.SkippedAlready++; break;
                    case ModLedgerAction.SkipNotTranslatable: report.SkippedNotTranslatable++; break;
                    default:
                        if (entry != null && !string.Equals(entry.TranslatedHash, hash, StringComparison.OrdinalIgnoreCase))
                            log?.Report($"{p.FileName}: dosya değişmiş (mod güncellenmiş), yeniden çevrilecek.");
                        p.Selected = true;
                        toTranslate.Add((p, hash));
                        break;
                }
            }

            if (toTranslate.Count == 0)
            {
                ledger.Save(); // keeps the game signature
                return report;
            }

            if (IsGameRunning(profile))
            {
                report.Status = AutoModRunStatus.GameRunning;
                report.Messages.Add("Oyun açık; mod dosyalarına yazılmadı.");
                return report;
            }

            // Daha önce çevirdiğimiz modlar yeniden çevrilirken kaynak modun orijinali olur, eski Türkçemiz değil.
            using var originals = ModOriginalSession.Begin(toTranslate.Select(t => t.Plugin), Path.Combine(installPath, "Data"), Path.Combine(root, "ModBackups"));
            if (originals.Count > 0)
                toTranslate = toTranslate.Select(t => (t.Plugin, ModLedger.HashFiles(FilesOf(t.Plugin)))).ToList();

            string outFolder = Path.Combine(root, "ModTranslations", "auto_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(outFolder);
            log?.Report($"{toTranslate.Count} mod çevriliyor…");
            // Oyun çeviri sürerken açılırsa beklemeden durulur; oturum kapanınca modların Türkçesi hemen yerine döner.
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var done = new CancellationTokenSource();
            _ = Task.Run(async () =>
            {
                try
                {
                    while (!done.IsCancellationRequested)
                    {
                        await Task.Delay(1000, done.Token);
                        if (IsGameRunning(profile)) { originals.Dispose(); stop.Cancel(); return; }
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { }
            });
            string? produced;
            try { produced = await translate(toTranslate.Select(t => t.Plugin).ToList(), outFolder, stop.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && stop.IsCancellationRequested)
            {
                report.Status = AutoModRunStatus.GameRunning;
                report.Messages.Add("Oyun açıldı; çeviri oyun kapanınca sürecek.");
                return report;
            }
            finally { done.Cancel(); }
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(produced) || !Directory.Exists(produced))
            {
                report.Failed += toTranslate.Count;
                report.Messages.Add("Çeviri çıktısı üretilemedi.");
                ledger.Save();
                return report;
            }

            // Mods may have changed while translating: only write plugins whose files are still what we translated from.
            var stable = new List<(DiscoveredPlugin Plugin, string OrigHash)>();
            foreach (var t in toTranslate)
            {
                string now;
                try { now = ModLedger.HashFiles(FilesOf(t.Plugin)); } catch (Exception) { now = string.Empty; }
                if (string.Equals(now, t.OrigHash, StringComparison.OrdinalIgnoreCase)) stable.Add(t);
                else { report.Failed++; report.Messages.Add($"{t.Plugin.FileName}: çeviri sırasında değişti, atlandı."); }
            }
            if (IsGameRunning(profile))
            {
                report.Status = AutoModRunStatus.GameRunning;
                report.Messages.Add("Oyun açıldı; mod dosyalarına yazılmadı.");
                return report;
            }

            var targets = ModInPlaceWriter.Plan(stable.Select(s => s.Plugin), produced, Path.Combine(installPath, "Data"));
            var result = await Task.Run(() => ModInPlaceWriter.Apply(targets, Path.Combine(root, "ModBackups"), profile.GameType), CancellationToken.None);
            report.BackupDirectory = result.BackupDirectory;
            foreach (string m in result.Messages.Take(30)) report.Messages.Add("atlandı: " + m);
            AddCreatedTables(stable.Select(s => s.Plugin), targets);
            originals.Dispose(); // yeni çevirisi yazılmayan dosyaya eski Türkçesi döner; defter son hali kaydeder

            foreach (var s in stable)
            {
                string after;
                try { after = ModLedger.HashFiles(FilesOf(s.Plugin)); } catch (Exception) { after = string.Empty; }
                bool changed = after.Length > 0 && !string.Equals(after, s.OrigHash, StringComparison.OrdinalIgnoreCase);
                if (!changed) // plugin itself unchanged (already Turkish): menu scripts / interface files may still have been written
                    changed = targets.Any(t => string.Equals(t.OwnerPlugin, s.Plugin.FilePath, StringComparison.OrdinalIgnoreCase) &&
                        !t.IsPlugin && File.Exists(t.TargetPath) &&
                        ModLedger.HashFiles(new[] { t.TargetPath }) == ModLedger.HashFiles(new[] { t.OutputFile }));
                if (changed)
                {
                    ledger.Record(s.Plugin.FilePath, s.OrigHash, after, result.BackupDirectory);
                    report.Translated++;
                }
                else if (after.Length > 0 && !targets.Any(t => string.Equals(t.OwnerPlugin, s.Plugin.FilePath, StringComparison.OrdinalIgnoreCase)) && NothingToTranslate(profile, s.Plugin.FilePath))
                {
                    // Oyuncunun okuyacağı yazı yok: her açılışta yeniden denenmesin.
                    ledger.Record(s.Plugin.FilePath, s.OrigHash, after, string.Empty);
                    report.SkippedNotTranslatable++;
                }
                else
                {
                    report.Failed++;
                    report.Messages.Add($"{s.Plugin.FileName}: yazılamadı.");
                }
            }
            ledger.Save();
            log?.Report($"Otomatik mod çevirisi: {report.Translated} çevrildi, {report.SkippedAlready} zaten yapılmış, {report.Failed} hata.");
            return report;
        }

        /// <summary>
        /// "Zaten Türkçe" görünen ama Türkçesi bizim eski çevirimiz olan ve defterde güncel kaydı bulunmayan modlar
        /// (program kuralları veya anlatım profili değişmiş): yeniden çevrilmeleri gerekir.
        /// </summary>
        private static HashSet<string> OutdatedOwnTranslations(IEnumerable<DiscoveredPlugin> mods, ModLedger ledger, string backupRoot) =>
            ModOriginalSession.WrittenByUs(mods.Where(p => !p.Selected && p.ModVerdict == "ZATEN TÜRKÇE" && ledger.Get(p.FilePath) == null).Select(p => p.FilePath), backupRoot);

        public static HashSet<string> OutdatedOwnTranslations(GameProfile profile, IEnumerable<DiscoveredPlugin> mods, string appDataRoot, string? narration)
        {
            var ledger = new ModLedger(ModLedger.DefaultPathFor(profile.GameType, appDataRoot));
            ledger.Load();
            ledger.UseNarration(narration);
            return OutdatedOwnTranslations(mods, ledger, Path.Combine(appDataRoot, "ModBackups"));
        }

        /// <summary>Elle yapılan mod çevirisini deftere işler (Mod Kütüphanesi "Türkçe çevirisi yapıldı" der; otomatik çalışma tekrar çevirmez).</summary>
        public static void RecordManual(GameProfile profile, IEnumerable<DiscoveredPlugin> plugins, IReadOnlyList<ModInPlaceTarget> targets, ModInPlaceResult result, string? appDataRoot = null, string? narration = null)
        {
            try
            {
                string root = appDataRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
                var ledger = new ModLedger(ModLedger.DefaultPathFor(profile.GameType, root));
                ledger.Load();
                ledger.UseNarration(narration);
                AddCreatedTables(plugins, targets);
                foreach (var p in plugins)
                {
                    bool written = targets.Any(t => string.Equals(t.OwnerPlugin, p.FilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(t.TargetPath) && File.Exists(t.OutputFile) &&
                        ModLedger.HashFiles(new[] { t.TargetPath }) == ModLedger.HashFiles(new[] { t.OutputFile }));
                    if (written)
                        ledger.Record(p.FilePath, string.Empty, ModLedger.HashFiles(FilesOf(p)), result.BackupDirectory);
                }
                ledger.Save();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        /// <summary>Arşivden gevşek dosyaya ilk kez çıkarılan metin tabloları defter özetine girer; yoksa sonraki tarama modu "değişmiş" sanır.</summary>
        private static void AddCreatedTables(IEnumerable<DiscoveredPlugin> plugins, IReadOnlyList<ModInPlaceTarget> targets)
        {
            foreach (var p in plugins)
                foreach (var t in targets)
                    if (string.Equals(t.OwnerPlugin, p.FilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(t.TargetPath) &&
                        Path.GetExtension(t.TargetPath).EndsWith("STRINGS", StringComparison.OrdinalIgnoreCase) &&
                        !p.LooseStringsFiles.Contains(t.TargetPath, StringComparer.OrdinalIgnoreCase))
                        p.LooseStringsFiles.Add(t.TargetPath);
        }

        // Eklentide oyuncunun okuyacağı tek satır bile yoksa true (yalnız sayı değiştiren modlar).
        internal static bool NothingToTranslate(GameProfile profile, string pluginPath)
        {
            try
            {
                var x = PluginRecordCodec.Extract(pluginPath, profile.GetStringsEncoding(false), profile.GameType);
                var family = GameCatalog.GetFamily(profile.GameType);
                return !x.Header.IsLocalized && x.EmbeddedEntries.All(e => ContentAnalyzer.Classify(e, true, family) != ContentDisposition.Translate);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { return false; }
        }

        internal static IEnumerable<string> FilesOf(DiscoveredPlugin p)
        {
            yield return p.FilePath;
            foreach (string s in p.LooseStringsFiles) yield return s;
        }

        public static bool IsGameRunning(GameProfile profile) =>
            profile.ExecutableNames.Any(e => IsProcessRunning(Path.GetFileNameWithoutExtension(e)));

        /// <summary>version|size|mtime of the game exe, or empty when not found.</summary>
        public static string GameExeSignature(GameProfile profile, string installPath)
        {
            foreach (string exe in profile.ExecutableNames)
            {
                string path = Path.Combine(installPath, exe);
                if (!File.Exists(path)) continue;
                try
                {
                    var fi = new FileInfo(path);
                    string ver = FileVersionInfo.GetVersionInfo(path).FileVersion ?? string.Empty;
                    return $"{ver}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return string.Empty;
        }
    }
}
