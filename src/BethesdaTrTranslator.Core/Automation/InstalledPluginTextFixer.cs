using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Automation
{
    /// <summary>
    /// Metni eklentinin içinde duran oyunlarda (Fallout: New Vegas, Fallout 3, klasik Oblivion) kurulu Türkçe oyunun
    /// yarım ya da İngilizce kalmış satırlarını elle yazılmış karşılıklarıyla ("kurulu:" satırları) yerinde düzeltir.
    /// İngilizce kurulu oyuna dokunmaz. Eski metinler geri alınabilsin diye ModLedger klasörüne yazılır.
    /// </summary>
    public static class InstalledPluginTextFixer
    {
        private const int MinTurkishLines = 200;

        private static bool Applies(GameProfile p) =>
            p.GameType is GameType.FalloutNV or GameType.Fallout3 or GameType.OblivionClassic;

        private static string Marker(GameType type, string appDataRoot) => Path.Combine(appDataRoot, "ModLedger", $"plugins_{type}.txt");

        private static string Signature(IEnumerable<string> plugins)
        {
            string rows = string.Join("\n", ModUiLabels.AllScriptTexts.Where(r => r.Key.StartsWith("kurulu:", StringComparison.Ordinal) || r.Key.StartsWith("yazim:", StringComparison.Ordinal))
                .OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => r.Key + "\t" + r.Value));
            return "3|" + BackupManager.ComputeSha256(Encoding.UTF8.GetBytes(rows)) + string.Concat(plugins.Select(p => $"|{Path.GetFileName(p)}:{new FileInfo(p).Length}"));
        }

        private static List<string> Plugins(GameProfile profile, string installPath)
        {
            string data = Path.Combine(installPath, "Data");
            if (!Applies(profile) || !Directory.Exists(data)) return new();
            return Directory.GetFiles(data, "*.es?").Where(p => p.EndsWith(".esm", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".esp", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static IEnumerable<(string Bad, string Good)> Rows() => ModUiLabels.AllScriptTexts
            .Where(kv => kv.Key.StartsWith("kurulu:", StringComparison.Ordinal)).Select(kv => (kv.Key[7..], kv.Value));

        public static bool IsNeeded(GameProfile profile, string installPath, string appDataRoot)
        {
            var plugins = Plugins(profile, installPath);
            if (plugins.Count == 0) return false;
            string marker = Marker(profile.GameType, appDataRoot);
            return !File.Exists(marker) || File.ReadAllText(marker).Trim() != Signature(plugins);
        }

        internal static string Fix(string text, IReadOnlyDictionary<string, string> whole, IReadOnlyList<(string Bad, string Good)> parts)
        {
            string plain = text.Replace("\r", "");
            string result = whole.TryGetValue(plain.Trim(), out string? good) ? good : plain;
            if (good == null)
                foreach (var (bad, better) in parts)
                    if (result.Contains(bad, StringComparison.Ordinal)) result = result.Replace(bad, better);
            result = AngleNotes.Apply(result);
            // Adların ekleri okunuşa uyar: Sheogorath'e → Sheogorath'a. İngilizce kalmış satıra dokunulmaz.
            if (TurkishTextHeuristics.LooksTurkish(result)) result = ScreenTextCleaner.RuneText(TurkishProofreader.Fix(SpellingFixer.Fix(NameSuffixFixer.Fix(result))));
            if (result == plain) return text;
            return text.Contains("\r\n") ? result.Replace("\n", "\r\n") : result;
        }

        public static TableRefreshReport Run(GameProfile profile, string installPath, string appDataRoot, bool write, CancellationToken ct)
        {
            var report = new TableRefreshReport();
            var plugins = Plugins(profile, installPath);
            if (plugins.Count == 0 || ModAutoTranslator.IsGameRunning(profile)) return report;
            Encoding enc = profile.GetStringsEncoding(false);
            var whole = Rows().ToDictionary(r => r.Bad, r => r.Good, StringComparer.Ordinal);
            // Kısa satırlar yalnız metnin tamamıysa değişir; uzun ve ayırt edici parçalar metnin içinde de aranır.
            var parts = Rows().Where(r => r.Bad.Length >= 20).ToList();
            foreach (string path in plugins)
            {
                ct.ThrowIfCancellationRequested();
                var entries = PluginRecordCodec.Extract(path, enc, profile.GameType).EmbeddedEntries;
                if (!IsTurkish(entries)) continue;
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var e in entries)
                {
                    string fixedText = Fix(e.OriginalText, whole, parts);
                    if (fixedText == e.OriginalText || !TagProtector.IsEngineSafe(e.OriginalText, fixedText)) continue;
                    map[e.UniqueKey] = fixedText;
                    report.Changes.Add((Path.GetFileName(path), 0, e.UniqueKey, e.OriginalText, fixedText));
                }
                if (map.Count == 0) continue;
                report.Files++;
                byte[] bytes = PluginRecordCodec.ApplyEmbeddedTranslations(path, map, enc, profile.GameType);
                if (!write) continue;
                if (ModAutoTranslator.IsGameRunning(profile)) return report;
                Directory.CreateDirectory(Path.Combine(appDataRoot, "ModLedger"));
                File.AppendAllLines(Path.Combine(appDataRoot, "ModLedger", $"plugins_{profile.GameType}_eski_metinler.tsv"),
                    report.Changes.Where(c => c.File == Path.GetFileName(path)).Select(c => $"{c.English}\t{Escape(c.Old)}\t{Escape(c.New)}"));
                // Bu oyunlarda yükleme sırası dosya tarihinden gelir; tarih korunur.
                DateTime stamp = File.GetLastWriteTimeUtc(path);
                byte[] before = File.ReadAllBytes(path);
                string temp = path + ".aether_yeni";
                try
                {
                    File.WriteAllBytes(temp, bytes);
                    File.SetLastWriteTimeUtc(temp, stamp);
                    File.Move(temp, path, overwrite: true);
                    PatchGuard.RecordRewrite(appDataRoot, path, before, bytes);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            report.Lines = report.Changes.Count;
            if (!write) return report;
            string marker = Marker(profile.GameType, appDataRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            File.WriteAllText(marker, Signature(plugins));
            report.Finished = true;
            return report;
        }

        private static bool IsTurkish(IReadOnlyCollection<TranslatableEntry> entries) =>
            entries.Count(e => e.OriginalText.IndexOfAny(TurkishOnly) >= 0) >= Math.Min(MinTurkishLines, entries.Count / 4 + 1);

        internal static bool IsTurkishPlugin(GameProfile profile, string path) =>
            Applies(profile) && IsTurkish(PluginRecordCodec.Extract(path, profile.GetStringsEncoding(false), profile.GameType).EmbeddedEntries);

        private static readonly char[] TurkishOnly = { 'ı', 'ş', 'ğ', 'İ', 'Ş', 'Ğ' };
        private static string Escape(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
    }
}
