using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Thread-safe persistent SQLite translation memory cache so repeated strings are instant
    /// and interrupted large runs resume cleanly with zero duplicate requests.
    /// </summary>
    public sealed class TranslationCacheDb : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly object _gate = new();
        public string? RecoveryWarning { get; }

        public TranslationCacheDb(string dbPath)
        {
            SqliteConnection? connection = null;
            try
            {
                string? dir = Path.GetDirectoryName(dbPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                connection = OpenConnection(dbPath);
                InitializeSchema(connection);
                _connection = connection;
            }
            catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                if (connection != null)
                {
                    try { SqliteConnection.ClearPool(connection); } catch { }
                    connection.Dispose();
                }
                RecoveryWarning = $"Kalıcı çeviri önbelleği açılamadı ({ex.GetType().Name}); bu oturum için geçici bellek önbelleği kullanılıyor.";
                _connection = OpenConnection(":memory:");
                InitializeSchema(_connection);
            }
        }

        private static SqliteConnection OpenConnection(string path)
        {
            var builder = new SqliteConnectionStringBuilder { DataSource = path, DefaultTimeout = 2 };
            var connection = new SqliteConnection(builder.ToString());
            connection.Open();
            using var timeout = connection.CreateCommand();
            timeout.CommandText = "PRAGMA busy_timeout=2000";
            timeout.ExecuteNonQuery();
            return connection;
        }

        private static void InitializeSchema(SqliteConnection connection)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS translations (
                    source_hash TEXT NOT NULL,
                    source_normalized_hash TEXT NOT NULL DEFAULT '',
                    target_lang TEXT NOT NULL,
                    source_text TEXT NOT NULL,
                    translated_text TEXT NOT NULL,
                    engine TEXT NOT NULL,
                    updated_utc TEXT NOT NULL,
                    PRIMARY KEY (source_hash, target_lang)
                );";
            cmd.ExecuteNonQuery();

            using var columns = connection.CreateCommand();
            columns.CommandText = "PRAGMA table_info(translations)";
            bool hasNormalizedHash = false;
            using (var reader = columns.ExecuteReader())
            {
                while (reader.Read())
                    hasNormalizedHash |= string.Equals(reader.GetString(1), "source_normalized_hash", StringComparison.OrdinalIgnoreCase);
            }
            if (!hasNormalizedHash)
            {
                using var migrate = connection.CreateCommand();
                migrate.CommandText = "ALTER TABLE translations ADD COLUMN source_normalized_hash TEXT NOT NULL DEFAULT ''";
                migrate.ExecuteNonQuery();
            }

            using var index = connection.CreateCommand();
            index.CommandText = "CREATE INDEX IF NOT EXISTS idx_translations_normalized ON translations(target_lang, source_normalized_hash)";
            index.ExecuteNonQuery();
        }

        /// <summary>Bilinen yanlış önbellek eşleşmeleri (kaynak → hatalı hedef); yüklenmez, bakımda silinir.</summary>
        public static readonly IReadOnlyList<(string Source, string BadTarget)> KnownBadPairs = new[]
        {
            ("Courser", "Daha kaba"),
            ("synth", "sentez"),
            ("Synth", "Sentez"),
            ("hip-fire", "kalça ateşi"),
            ("Hip-fire", "Kalça ateşi"),
        };

        public static bool IsKnownBadPair(string source, string translated)
        {
            foreach (var (s, t) in KnownBadPairs)
                if (string.Equals(source?.Trim(), s, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(translated?.Trim(), t, StringComparison.CurrentCultureIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>Önbellek satırı güvenli değil mi (Türkçe→başka, etiket uyumsuz, karışık dil, İngilizce yankı, kara liste)?</summary>
        public static bool IsUnsafeRow(string source, string translated) =>
            IsKnownBadPair(source, translated) ||
            TranslationPipeline.IsUntranslatedEcho(source, translated) ||
            !TranslationPipeline.IsCacheSafe(source, translated);

        /// <summary>
        /// Bakım: güvensiz satırları siler. Silmeden önce yanına zaman damgalı .yedek kopyası alınır.
        /// Silinen satır sayısını döndürür (dosya yoksa 0).
        /// </summary>
        public static int PurgeUnsafe(string dbPath)
        {
            if (!File.Exists(dbPath)) return 0;
            using var connection = OpenConnection(dbPath);
            using (var cp = connection.CreateCommand())
            {
                cp.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
                cp.ExecuteNonQuery();
            }
            var toDelete = new List<(string Hash, string Lang)>();
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT source_hash, target_lang, source_text, translated_text FROM translations";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    if (IsUnsafeRow(r.GetString(2), r.GetString(3))) toDelete.Add((r.GetString(0), r.GetString(1)));
            }
            if (toDelete.Count == 0) { SqliteConnection.ClearPool(connection); return 0; }

            string backup = dbPath + "." + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".yedek";
            using (var bk = connection.CreateCommand())
            {
                bk.CommandText = "VACUUM INTO $p";
                bk.Parameters.AddWithValue("$p", backup);
                bk.ExecuteNonQuery();
            }
            if (!File.Exists(backup)) throw new IOException("Önbellek yedeği alınamadı: " + backup);

            using (var tx = connection.BeginTransaction())
            {
                using var del = connection.CreateCommand();
                del.Transaction = tx;
                del.CommandText = "DELETE FROM translations WHERE source_hash = $h AND target_lang = $l";
                var ph = del.Parameters.Add("$h", SqliteType.Text);
                var pl = del.Parameters.Add("$l", SqliteType.Text);
                foreach (var (h, l) in toDelete) { ph.Value = h; pl.Value = l; del.ExecuteNonQuery(); }
                tx.Commit();
            }
            SqliteConnection.ClearPool(connection);
            return toDelete.Count;
        }

        public int GetEntryCount()
        {
            lock (_gate)
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM translations";
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public Dictionary<string, string> LoadAllForLanguage(string targetLang = "tr")
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            lock (_gate)
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT source_text, translated_text FROM translations WHERE target_lang = $lang";
                cmd.Parameters.AddWithValue("$lang", targetLang);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    dict[reader.GetString(0)] = reader.GetString(1);
                }
            }
            return dict;
        }

        /// <summary>
        /// Hafızadaki özgün metinlerde sık geçen ama Türkçelerinde neredeyse hiç kalmayan sözcükler. Oyunun kendi sözlüğüdür:
        /// "Whiterun" iki tarafta da geçtiği için ad sayılır, "sword" yalnız özgününde geçtiği için İngilizcedir.
        /// </summary>
        public HashSet<string> EnglishOnlyWords() => EnglishOnlyWords(out _);

        /// <param name="turkishWords">Çevirilerde en az yarısı kadar geçen sözcükler: Türkçe ya da özel ad; İngilizce kanıtı sayılmaz.</param>
        public HashSet<string> EnglishOnlyWords(out HashSet<string> turkishWords)
        {
            var counts = new Dictionary<string, (int Source, int Target)>(StringComparer.OrdinalIgnoreCase);
            var word = new System.Text.RegularExpressions.Regex(@"(?<![\p{L}'\u2019])[A-Za-z]{3,}(?![\p{L}'\u2019])", System.Text.RegularExpressions.RegexOptions.Compiled);
            lock (_gate)
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT source_text, translated_text FROM translations WHERE source_text <> translated_text AND length(source_text) < 400";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    foreach (System.Text.RegularExpressions.Match m in word.Matches(reader.GetString(0))) counts[m.Value] = counts.TryGetValue(m.Value, out var c) ? (c.Source + 1, c.Target) : (1, 0);
                    foreach (System.Text.RegularExpressions.Match m in word.Matches(reader.GetString(1))) counts[m.Value] = counts.TryGetValue(m.Value, out var c) ? (c.Source, c.Target + 1) : (0, 1);
                }
            }
            turkishWords = counts.Where(c => c.Value.Target * 2 >= c.Value.Source).Select(c => c.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return counts.Where(c => c.Value.Source >= 12 && c.Value.Target * 50 < c.Value.Source).Select(c => c.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        /// <summary>Verilenlerden, hafızada başka bir metnin Türkçesi olarak geçenler: bunlar İngilizce değildir.</summary>
        public HashSet<string> FindTranslated(IReadOnlyCollection<string> texts)
        {
            var wanted = new HashSet<string>(texts, StringComparer.Ordinal);
            var found = new HashSet<string>(StringComparer.Ordinal);
            if (wanted.Count == 0) return found;
            lock (_gate)
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT translated_text FROM translations WHERE length(translated_text) <= $max AND source_text <> translated_text";
                cmd.Parameters.AddWithValue("$max", wanted.Max(t => t.Length));
                using var reader = cmd.ExecuteReader();
                while (reader.Read()) if (reader.GetString(0) is var t && wanted.Contains(t)) found.Add(t);
            }
            return found;
        }

        /// <summary>Topluluk yamasından aktarılmış satırlar: oyunun kendi Türkçesi (yalnız bu bilgisayardaki hafızada bulunur).</summary>
        public Dictionary<string, string> LoadReference(IEnumerable<string> sources) =>
            LoadForSources(sources, "target_lang = $lang AND engine = 'community-tm'", "tr");

        /// <summary>Hafızadaki bütün kısa satırlar, her kapsamdan (İngilizce, Türkçe).</summary>
        public List<(string Source, string Translated)> LoadAllPairs(int maxLength = 220)
        {
            var list = new List<(string, string)>();
            lock (_gate)
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT source_text, translated_text FROM translations WHERE target_lang LIKE 'tr%' AND length(source_text) <= $max";
                cmd.Parameters.AddWithValue("$max", maxLength);
                using var reader = cmd.ExecuteReader();
                while (reader.Read()) list.Add((reader.GetString(0), reader.GetString(1)));
            }
            return list;
        }

        public Dictionary<string, string> LoadReferenceAll()
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            lock (_gate)
            {
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT source_text, translated_text FROM translations WHERE target_lang = 'tr' AND engine = 'community-tm'";
                using var reader = cmd.ExecuteReader();
                while (reader.Read()) dict[reader.GetString(0)] = reader.GetString(1);
            }
            return dict;
        }

        /// <summary>Asıl kapsamda bulunmayan satırlar için aynı oyunun eski profil kapsamlarına da bakar.</summary>
        public Dictionary<string, string> LoadForSourcesWithOlderScopes(IReadOnlyCollection<string> sources, string scope, string scopePrefix)
        {
            var result = LoadForSources(sources, scope);
            var missing = sources.Where(s => !string.IsNullOrWhiteSpace(s) && !result.ContainsKey(s)).ToList();
            if (missing.Count > 0)
                foreach (var kv in LoadForSources(missing, "substr(target_lang, 1, length($lang)) = $lang", scopePrefix))
                    result.TryAdd(kv.Key, kv.Value);
            return result;
        }

        public Dictionary<string, string> LoadForSources(IEnumerable<string> sources, string targetLang = "tr") =>
            LoadForSources(sources, "target_lang = $lang", targetLang);

        private Dictionary<string, string> LoadForSources(IEnumerable<string> sources, string filter, string targetLang)
        {
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            var seenSources = new HashSet<string>(StringComparer.Ordinal);
            foreach (string source in sources)
            {
                if (string.IsNullOrWhiteSpace(source) || !seenSources.Add(source)) continue;
                hashes.Add(ComputeHash(source));
                hashes.Add(ComputeNormalizedHash(source));
            }

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (hashes.Count == 0) return result;

            string[] requestedHashes = hashes.ToArray();
            const int chunkSize = 400;
            lock (_gate)
            {
                using (var prepare = _connection.CreateCommand())
                {
                    prepare.CommandText = @"
                        CREATE TEMP TABLE IF NOT EXISTS requested_translation_hashes (
                            hash TEXT PRIMARY KEY
                        ) WITHOUT ROWID;
                        DELETE FROM requested_translation_hashes;";
                    prepare.ExecuteNonQuery();
                }

                using (var tx = _connection.BeginTransaction())
                using (var insert = _connection.CreateCommand())
                {
                    insert.Transaction = tx;
                    for (int offset = 0; offset < requestedHashes.Length; offset += chunkSize)
                    {
                        int count = Math.Min(chunkSize, requestedHashes.Length - offset);
                        insert.Parameters.Clear();
                        var values = new string[count];
                        for (int i = 0; i < count; i++)
                        {
                            string name = "$h" + i;
                            insert.Parameters.AddWithValue(name, requestedHashes[offset + i]);
                            values[i] = $"({name})";
                        }
                        insert.CommandText = $"INSERT OR IGNORE INTO requested_translation_hashes(hash) VALUES {string.Join(",", values)}";
                        insert.ExecuteNonQuery();
                    }
                    tx.Commit();
                }

                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = $@"SELECT source_text, translated_text FROM translations
                        WHERE {filter} AND source_hash IN
                            (SELECT hash FROM requested_translation_hashes)
                        UNION
                        SELECT source_text, translated_text FROM translations
                        WHERE {filter} AND source_normalized_hash IN
                            (SELECT hash FROM requested_translation_hashes)";
                    cmd.Parameters.AddWithValue("$lang", targetLang);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                        result[reader.GetString(0)] = reader.GetString(1);
                }
            }
            // Yalnız harf büyüklüğü farklı kayıt ("Nightingale Armor" / "Nightingale armor") istenen satıra da verilir.
            // Tamamı büyük harfli başlıkla normal satır birbirinin yerine kullanılmaz.
            var bySpelling = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in result) bySpelling.TryAdd(kv.Key.Trim(), kv.Key);
            foreach (string source in seenSources)
                if (!result.ContainsKey(source) && bySpelling.TryGetValue(source.Trim(), out string? stored) &&
                    char.IsUpper(stored.TrimStart()[0]) == char.IsUpper(source.TrimStart()[0]) && AllCaps(stored) == AllCaps(source))
                {
                    string tr = result[stored];
                    result[source] = source[..(source.Length - source.TrimStart().Length)] + tr.Trim() + source[source.TrimEnd().Length..];
                }
            return result;
        }

        public void UpsertBatch(IEnumerable<(string Source, string Translated, string Engine)> items, string targetLang = "tr")
        {
            lock (_gate)
            {
                using var tx = _connection.BeginTransaction();
                using var cmd = _connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"
                    INSERT INTO translations (source_hash, source_normalized_hash, target_lang, source_text, translated_text, engine, updated_utc)
                    VALUES ($hash, $normalized, $lang, $src, $dst, $eng, $utc)
                    ON CONFLICT(source_hash, target_lang) DO UPDATE SET
                        source_normalized_hash = excluded.source_normalized_hash,
                        translated_text = excluded.translated_text,
                        engine = excluded.engine,
                        updated_utc = excluded.updated_utc;";

                var pHash = cmd.Parameters.Add("$hash", SqliteType.Text);
                var pNormalized = cmd.Parameters.Add("$normalized", SqliteType.Text);
                var pLang = cmd.Parameters.Add("$lang", SqliteType.Text);
                var pSrc = cmd.Parameters.Add("$src", SqliteType.Text);
                var pDst = cmd.Parameters.Add("$dst", SqliteType.Text);
                var pEng = cmd.Parameters.Add("$eng", SqliteType.Text);
                var pUtc = cmd.Parameters.Add("$utc", SqliteType.Text);

                string now = DateTime.UtcNow.ToString("O");
                foreach (var (source, translated, engine) in items)
                {
                    if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(translated))
                        continue;
                    pHash.Value = ComputeHash(source);
                    pNormalized.Value = ComputeNormalizedHash(source);
                    pLang.Value = targetLang;
                    pSrc.Value = source;
                    pDst.Value = translated;
                    pEng.Value = engine;
                    pUtc.Value = now;
                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
            }
        }

        private static bool AllCaps(string s) => !s.Any(char.IsLower);

        private static string ComputeHash(string text)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
            return Convert.ToHexString(bytes);
        }

        private static string ComputeNormalizedHash(string text) =>
            ComputeHash(text.Trim().ToUpperInvariant());

        public void Dispose()
        {
            SqliteConnection.ClearPool(_connection);
            _connection.Dispose();
        }
    }
}
