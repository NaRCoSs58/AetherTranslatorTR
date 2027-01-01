using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>Satır düzeltme ekranı: çeviri hafızasında arar, düzeltmeyi elle_duzeltmeler.tsv'ye yazar.</summary>
    public static class LineFixes
    {
        public sealed record Line(string Source, string Translation);

        public static List<Line> Search(string cachePath, GameFamily family, string text, int limit = 200)
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            var fixes = Read(family);
            // Önce elle düzeltilenler: hafızada olmasalar da listede çıkar.
            foreach (var pair in fixes)
                if (found.Count < limit && (Has(pair.Key, text) || Has(pair.Value, text)))
                    found[pair.Key] = pair.Value;
            if (File.Exists(cachePath))
            {
                var builder = new SqliteConnectionStringBuilder { DataSource = cachePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
                using var connection = new SqliteConnection(builder.ToString());
                connection.Open();
                // SQLite LIKE yalnız İngiliz harflerinde büyük/küçük ayırmaz; İ/ı için kendi karşılaştırmamız.
                connection.CreateFunction("icerir", (string s) => Has(s, text));
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT source_text, translated_text FROM translations WHERE icerir(source_text) OR icerir(translated_text) ORDER BY length(source_text) LIMIT $n";
                command.Parameters.AddWithValue("$n", limit);
                using var reader = command.ExecuteReader();
                while (reader.Read() && found.Count < limit)
                {
                    var source = reader.GetString(0);
                    if (!found.ContainsKey(source)) found[source] = fixes.TryGetValue(source, out var fix) ? fix : reader.GetString(1);
                }
            }
            return found.Select(p => new Line(p.Key, p.Value)).ToList();
        }

        /// <summary>Aynı satırın eski düzeltmesi değiştirilir; dosyanın önceki hâli .yedek olarak kalır.</summary>
        public static void Save(GameFamily family, string source, string translation)
        {
            var lines = File.Exists(HandFixes.FilePath) ? File.ReadAllLines(HandFixes.FilePath).ToList() : new List<string>();
            string start = family + "\t" + Escape(source) + "\t";
            lines.RemoveAll(l => l.StartsWith(start, StringComparison.Ordinal));
            lines.Add(start + Escape(translation));
            Directory.CreateDirectory(Path.GetDirectoryName(HandFixes.FilePath)!);
            var temporary = HandFixes.FilePath + ".tmp";
            File.WriteAllLines(temporary, lines);
            if (File.Exists(HandFixes.FilePath)) File.Replace(temporary, HandFixes.FilePath, HandFixes.FilePath + ".yedek");
            else File.Move(temporary, HandFixes.FilePath);
        }

        private static Dictionary<string, string> Read(GameFamily family)
        {
            var fixes = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!File.Exists(HandFixes.FilePath)) return fixes;
            foreach (var parts in File.ReadLines(HandFixes.FilePath).Select(l => l.Split('\t')))
                if (parts.Length == 3 && parts[0] == family.ToString()) fixes[Unescape(parts[1])] = Unescape(parts[2]);
            return fixes;
        }

        private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        private static bool Has(string s, string part) =>
            s.Contains(part, StringComparison.OrdinalIgnoreCase) || Turkish.IndexOf(s, part, CompareOptions.IgnoreCase) >= 0;

        private static string Escape(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        private static string Unescape(string s) => s.Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");
    }
}
