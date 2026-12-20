using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Sağlayıcıdan bağımsız yapay zeka köprüsü. Çevrilecek İngilizce satırları bir dosyaya çıkarır;
    /// kullanıcı bunu herhangi bir yapay zekaya (Claude, ChatGPT, Antigravity …) çevirtir; sonuç dosyası
    /// geri alınıp çeviri önbelleğine yazılır. Oyun/mod dosyaları BURADA DEĞİL, normal çeviri boru hattında
    /// (etiket/değişken doğrulaması, kalite denetimi, yedekleme ile) yazılır. Köprü yalnızca önbelleği doldurur.
    /// </summary>
    public static class AiTranslationBridge
    {
        public const string SourceFileName = "ai_kaynak.jsonl";
        public const string PromptFileName = "ai_cevir_prompt.txt";
        public const string ResultFileName = "ai_ceviri.jsonl";
        public const string ReviewPromptFileName = "ai_dogrula_prompt.txt";
        private const string Engine = "ai-bridge";

        public sealed class ExportResult
        {
            public int LineCount { get; set; }
            public int AlreadyCached { get; set; }
            public string SourcePath { get; set; } = string.Empty;
            public string PromptPath { get; set; } = string.Empty;
        }

        public sealed class ImportResult
        {
            public int Imported { get; set; }
            public int SkippedInvalid { get; set; }
            public int Unmatched { get; set; }
            public List<string> Notes { get; } = new();
        }

        /// <summary>Seçili oyun/modlardan, sözlükte ve önbellekte olmayan benzersiz İngilizce satırları çıkarır.</summary>
        public static ExportResult Export(
            GameProfile profile, string installPath, TranslationOptions options,
            TurkishGlossary glossary, TranslationCacheDb cache, string outDir,
            bool modsOnly, IEnumerable<string>? extraModFolders = null)
        {
            Directory.CreateDirectory(outDir);
            var scanned = PluginScanner.ScanPlugins(profile, installPath, extraModFolders);
            var selected = (modsOnly
                    ? scanned.Where(p => p.Selected && (p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory)))
                    : scanned.Where(p => p.Selected))
                .ToList();

            var workspace = PluginScanner.ExtractAllTranslatableText(profile, installPath, selected, options.ForceUtf8);
            var family = GameCatalog.GetFamily(profile.GameType);
            bool skipDragon = options.SkipSkyrimDragonLanguage && family == GameFamily.Skyrim;

            var sources = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in workspace.Entries)
            {
                if (ContentAnalyzer.Classify(e, skipDragon, family) != ContentDisposition.Translate) continue;
                string s = e.OriginalText ?? string.Empty;
                if (string.IsNullOrWhiteSpace(s) || !seen.Add(s)) continue;
                if (glossary.TryExactMatch(s, out _)) continue;
                sources.Add(s);
            }

            string scope = TranslationContextProfile.CacheScope(options);
            var cached = cache.LoadForSources(sources, scope);
            var need = sources.Where(s => !cached.ContainsKey(s) && !LooksTurkish(s)).ToList();

            string sourcePath = Path.Combine(outDir, SourceFileName);
            using (var sw = new StreamWriter(sourcePath, false, new UTF8Encoding(false)))
            {
                for (int i = 0; i < need.Count; i++)
                    sw.WriteLine(JsonSerializer.Serialize(new LineRecord { i = i + 1, en = need[i] }, Json));
            }

            string promptPath = Path.Combine(outDir, PromptFileName);
            promptPath = WritePromptParts(promptPath, BuildPrompt(profile.DisplayName, need));

            return new ExportResult
            {
                LineCount = need.Count,
                AlreadyCached = sources.Count - need.Count,
                SourcePath = sourcePath,
                PromptPath = promptPath
            };
        }

        /// <summary>
        /// Zaten çevrilmiş (önbellekteki) satırları, kaynağıyla birlikte yapay zekaya DOĞRULATMAK için çıkarır.
        /// Yapay zeka yalnızca yanlış/eksik bulduklarını düzeltip {"i","tr"} olarak döndürür; içe aktarma önbelleği günceller.
        /// </summary>
        public static ExportResult ExportForReview(
            GameProfile profile, string installPath, TranslationOptions options,
            TurkishGlossary glossary, TranslationCacheDb cache, string outDir,
            bool modsOnly, IEnumerable<string>? extraModFolders = null)
        {
            Directory.CreateDirectory(outDir);
            var scanned = PluginScanner.ScanPlugins(profile, installPath, extraModFolders);
            var selected = (modsOnly
                    ? scanned.Where(p => p.Selected && (p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory)))
                    : scanned.Where(p => p.Selected))
                .ToList();
            var workspace = PluginScanner.ExtractAllTranslatableText(profile, installPath, selected, options.ForceUtf8);
            var family = GameCatalog.GetFamily(profile.GameType);
            bool skipDragon = options.SkipSkyrimDragonLanguage && family == GameFamily.Skyrim;

            var sources = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in workspace.Entries)
            {
                if (ContentAnalyzer.Classify(e, skipDragon, family) != ContentDisposition.Translate) continue;
                string s = e.OriginalText ?? string.Empty;
                if (string.IsNullOrWhiteSpace(s) || !seen.Add(s)) continue;
                if (glossary.TryExactMatch(s, out _)) continue;
                sources.Add(s);
            }
            string scope = TranslationContextProfile.CacheScope(options);
            var cached = cache.LoadForSources(sources, scope);
            // Aynı kalan (çeviri yok) ve kaynağı zaten Türkçe olan (önceden yerinde çevrilmiş dosya) satırlar doğrulanmaz.
            var pairs = sources.Where(s => cached.ContainsKey(s) && !LooksTurkish(s) &&
                    !string.Equals(cached[s].Trim(), s.Trim(), StringComparison.Ordinal))
                .Select(s => (en: s, tr: cached[s])).ToList();

            string sourcePath = Path.Combine(outDir, SourceFileName);
            using (var sw = new StreamWriter(sourcePath, false, new UTF8Encoding(false)))
                for (int i = 0; i < pairs.Count; i++)
                    sw.WriteLine(JsonSerializer.Serialize(new LineRecord { i = i + 1, en = pairs[i].en }, Json));

            string promptPath = Path.Combine(outDir, ReviewPromptFileName);
            promptPath = WritePromptParts(promptPath, BuildReviewPrompt(profile.DisplayName, pairs));

            return new ExportResult { LineCount = pairs.Count, AlreadyCached = 0, SourcePath = sourcePath, PromptPath = promptPath };
        }

        /// <summary>Yapay zekadan gelen çeviri dosyasını doğrulayıp önbelleğe yazar (oyun dosyasına dokunmaz).</summary>
        public static ImportResult ImportToCache(
            TranslationOptions options, TranslationCacheDb cache, string sourceJsonlPath, string translatedPath,
            IEnumerable<string>? extraScopes = null)
        {
            var result = new ImportResult();
            var sources = ReadLineRecords(sourceJsonlPath, r => r.en);
            var translations = ReadTranslations(translatedPath);
            if (sources.Count == 0) { result.Notes.Add("Kaynak dosyası boş veya okunamadı: " + sourceJsonlPath); return result; }
            if (translations.Count == 0) { result.Notes.Add("Çeviri dosyası boş veya okunamadı: " + translatedPath); return result; }

            // Kaynak zaten Türkçeyse (ör. "SATIN AL") ve motor onu bozduysa ("SATEN AL"), yapay zekanın
            // "olduğu gibi kalsın" düzeltmesi (tr == kaynak) geçerlidir: yalnızca önbellekte farklı bir değer varsa kabul edilir.
            var current = cache.LoadForSources(sources.Values, TranslationContextProfile.CacheScope(options));
            var upserts = new List<(string, string, string)>();
            foreach (var kv in sources)
            {
                if (!translations.TryGetValue(kv.Key, out string? tr)) { result.Unmatched++; continue; }
                string src = kv.Value;
                tr = (tr ?? string.Empty).Trim();
                bool identity = string.Equals(tr, src.Trim(), StringComparison.Ordinal);
                bool restoresOriginal = identity && current.TryGetValue(src, out var cur) &&
                    !string.Equals(cur.Trim(), src.Trim(), StringComparison.Ordinal);
                bool ok = !string.IsNullOrWhiteSpace(tr) &&
                    (!string.Equals(tr, src.Trim(), StringComparison.OrdinalIgnoreCase) || restoresOriginal) &&
                    !TranslationQualityGuard.HasMojibake(tr) &&
                    !TranslationQualityGuard.HasUnexpectedForeignScript(src, tr) &&
                    TagProtector.ValidateTagParity(src, tr) &&
                    TagProtector.IsEngineSafe(src, tr);
                // Türkçe harf içermeyen kısa karşılıklar özel ad olabilir; yine de etiketleri sağlamsa kabul edilir.
                if (ok) upserts.Add((src, tr, Engine));
                else result.SkippedInvalid++;
            }

            if (upserts.Count > 0)
                // Ana oyun çevirisi (ör. Heroic + kitaplar) ve mod çevirisi (Neutral) ayrı önbellek kapsamları kullanır:
                // köprü çevirisi her ikisine de yazılır ki hangi çalıştırma olursa olsun önbellekten gelsin.
                foreach (string scope in new[] { TranslationContextProfile.CacheScope(options) }
                             .Concat(extraScopes ?? Enumerable.Empty<string>())
                             .Distinct(StringComparer.Ordinal))
                    cache.UpsertBatch(TranslationPipeline.CacheSafe(upserts), scope);
            result.Imported = upserts.Count;
            return result;
        }

        private static string BuildPrompt(string gameLabel, IReadOnlyList<string> lines)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Aşağıda '{gameLabel}' için {lines.Count} İngilizce oyun/mod metni var.");
            sb.AppendLine("Her satırı DOĞAL ve ANLAMLI Türkçeye çevir. Kurallar:");
            sb.AppendLine("- Yalnızca JSONL döndür; her satır: {\"i\":<numara>,\"tr\":\"<Türkçe>\"}");
            sb.AppendLine("- <...>, {}, %s, $Degisken, [ ] gibi etiket ve değişkenleri AYNEN koru, çevirme.");
            sb.AppendLine("- Satır başı/sonundaki boşlukları koru. Çeviremediğin satırı İngilizce bırakma, en doğal karşılığı ver.");
            sb.AppendLine("- Yeni satır yok; metindeki satır sonları \\n olarak kalsın.");
            sb.AppendLine($"- Sonucu {ResultFileName} olarak kaydet veya JSONL olarak yapıştır.");
            sb.AppendLine();
            for (int i = 0; i < lines.Count; i++)
                sb.AppendLine(JsonSerializer.Serialize(new LineRecord { i = i + 1, en = lines[i] }, Json));
            return sb.ToString();
        }

        private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>Büyük işleri yapay zeka sohbetine sığacak parçalara böler (her parçada aynı yönerge + en fazla 1500 satır).</summary>
        public const int PartSize = 1500;
        private static string WritePromptParts(string promptPath, string text)
        {
            var enc = new UTF8Encoding(false);
            var all = text.Replace("\r\n", "\n").Split('\n');
            int split = Array.IndexOf(all, string.Empty);
            if (split < 0) split = all.Length;
            var header = all.Take(split + 1).ToList();
            var data = all.Skip(split + 1).Where(l => l.Length > 0).ToList();
            foreach (var old in Directory.GetFiles(Path.GetDirectoryName(promptPath)!, Path.GetFileNameWithoutExtension(promptPath) + "_parca*.txt"))
                File.Delete(old);
            if (data.Count <= PartSize) { File.WriteAllText(promptPath, text, enc); return promptPath; }
            if (File.Exists(promptPath)) File.Delete(promptPath);
            int parts = (data.Count + PartSize - 1) / PartSize;
            string first = string.Empty;
            for (int k = 0; k < parts; k++)
            {
                string path = Path.Combine(Path.GetDirectoryName(promptPath)!, $"{Path.GetFileNameWithoutExtension(promptPath)}_parca{k + 1}.txt");
                var body = new List<string>(header) { $"(Parça {k + 1}/{parts}; numaralar dosyalar arasında süreklidir.)", string.Empty };
                body.AddRange(data.Skip(k * PartSize).Take(PartSize));
                File.WriteAllText(path, string.Join("\r\n", body) + "\r\n", enc);
                if (k == 0) first = path;
            }
            return first;
        }

        private static bool LooksTurkish(string s) => s.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0;

        private static string BuildReviewPrompt(string gameLabel, IReadOnlyList<(string en, string tr)> pairs)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Aşağıda '{gameLabel}' için makine çevirisi yapılmış {pairs.Count} satır var (en = İngilizce, tr = mevcut Türkçe).");
            sb.AppendLine("Görevin: her satırın Türkçesini KONTROL ET. Kurallar:");
            sb.AppendLine("- Yalnızca YANLIŞ, anlamı bozuk, eksik, garip veya İngilizce kalmış olanları düzelt.");
            sb.AppendLine("- Doğru olanları DÖNDÜRME. Sadece düzelttiklerini JSONL olarak ver: {\"i\":<numara>,\"tr\":\"<doğru Türkçe>\"}");
            sb.AppendLine("- <...>, {}, %s, $Degisken, [ ] gibi etiket ve değişkenleri AYNEN koru.");
            sb.AppendLine("- Oyun terimlerini doğal Türkçeyle ver (ör. 'Caps' → 'Kapak', 'Steal' → 'Çal').");
            sb.AppendLine($"- Sonucu {ResultFileName} olarak kaydet veya JSONL olarak yapıştır.");
            sb.AppendLine();
            for (int i = 0; i < pairs.Count; i++)
                sb.AppendLine(JsonSerializer.Serialize(new { i = i + 1, en = pairs[i].en, tr = pairs[i].tr }, Json));
            return sb.ToString();
        }

        private static Dictionary<int, string> ReadLineRecords(string path, Func<LineRecord, string?> pick)
        {
            var dict = new Dictionary<int, string>();
            if (!File.Exists(path)) return dict;
            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] != '{') continue;
                try
                {
                    var rec = JsonSerializer.Deserialize<LineRecord>(line);
                    if (rec != null && rec.i > 0)
                    {
                        string? v = pick(rec);
                        if (v != null) dict[rec.i] = v;
                    }
                }
                catch (JsonException) { }
            }
            return dict;
        }

        /// <summary>Çeviri dosyasını okur: JSONL ({"i":n,"tr":"..."}) veya "n&lt;TAB&gt;Türkçe" / "n: Türkçe" satırları.</summary>
        private static Dictionary<int, string> ReadTranslations(string path)
        {
            if (!File.Exists(path)) return new Dictionary<int, string>();
            var json = ReadLineRecords(path, r => r.tr);
            if (json.Count > 0) return json;

            var dict = new Dictionary<int, string>();
            foreach (string raw in File.ReadLines(path))
            {
                string line = raw.TrimEnd('\r', '\n');
                if (line.Length == 0) continue;
                int sep = line.IndexOf('\t');
                if (sep < 0) { int c = line.IndexOf(": ", StringComparison.Ordinal); if (c > 0) sep = c; }
                if (sep <= 0) continue;
                string numPart = line[..sep].Trim().TrimEnd(':');
                if (int.TryParse(numPart, out int idx))
                    dict[idx] = line[(sep + 1)..].TrimStart(' ');
            }
            return dict;
        }

        private sealed class LineRecord
        {
            public int i { get; set; }
            public string? en { get; set; }
            public string? tr { get; set; }
        }
    }
}
