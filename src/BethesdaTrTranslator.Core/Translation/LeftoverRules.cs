using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>Yarım kalmış çevirilerin elle yazılmış doğruları ve bilerek özgün kalan adlar (dictionaries\kalanlar_tr.txt).</summary>
    public sealed class LeftoverRules
    {
        private readonly Dictionary<string, string> _whole = new(StringComparer.Ordinal);
        private readonly List<(string Bad, string Good, Regex Rx)> _parts = new();
        private readonly List<string> _kept = new();

        private static readonly Lazy<string[]> Lines = new(() =>
        {
            using var s = typeof(LeftoverRules).Assembly.GetManifestResourceStream("BethesdaTrTranslator.Core.Resources.kalanlar_tr.txt");
            return s == null ? Array.Empty<string>() : new StreamReader(s, Encoding.UTF8).ReadToEnd().Replace("\r", "").Split('\n');
        });
        private static readonly Dictionary<char, LeftoverRules> Cache = new();

        public static LeftoverRules For(GameType game)
        {
            char code = GameCatalog.GetFamily(game) switch { GameFamily.Skyrim => 'S', GameFamily.OblivionClassic => 'O', _ => 'F' };
            lock (Cache) return Cache.TryGetValue(code, out var r) ? r : Cache[code] = new LeftoverRules(Lines.Value, code);
        }

        internal LeftoverRules(IEnumerable<string> lines, char code)
        {
            foreach (string line in lines)
            {
                string[] p = line.Split('\t');
                if (p.Length < 2 || p[0].Length != 2 || p[0][0] != code && p[0][0] != '*' || p[1].Length == 0) continue;
                if (p[0][1] == '!') _kept.Add(p[1]);
                else if (p.Length < 3) continue;
                else if (p[0][1] == '=') _whole[p[1].Replace("\\r\\n", "\r\n")] = p[2].Replace("\\r\\n", "\r\n");
                else _parts.Add((p[1], p[2], new Regex((char.IsLetterOrDigit(p[1][0]) ? @"(?<!\p{L})" : "") + Regex.Escape(p[1]) + (char.IsLetterOrDigit(p[1][^1]) ? @"(?!\p{L})" : ""), RegexOptions.CultureInvariant)));
            }
        }

        /// <summary>Kenar boşlukları korunur; değişen bir şey yoksa metnin kendisi döner.</summary>
        public string Fix(string text)
        {
            string core = text.Trim();
            if (core.Length == 0) return text;
            if (_whole.TryGetValue(core, out var good)) return text[..text.IndexOf(core, StringComparison.Ordinal)] + good + text[(text.IndexOf(core, StringComparison.Ordinal) + core.Length)..];
            foreach (var (bad, better, rx) in _parts)
                if (text.Contains(bad, StringComparison.Ordinal)) text = rx.Replace(text, better.Replace("$", "$$"));
            return text;
        }

        /// <summary>Bilerek özgün kalan adlar çıkarılmış metin; hiç yoksa metnin kendisi döner.</summary>
        internal string WithoutKept(string text)
        {
            foreach (string name in _kept)
                if (text.Contains(name, StringComparison.Ordinal)) text = text.Replace(name, " ");
            return text;
        }
    }
}