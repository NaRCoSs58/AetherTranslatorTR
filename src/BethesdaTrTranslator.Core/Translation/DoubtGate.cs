using System.Text;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>Mod çevirisinin son kapısı: şüpheli satır moda yazılmaz; İngilizcesi kalır ve okunabilir bir listeye eklenir.</summary>
    public static class DoubtGate
    {
        // Kullanıcının ad kararları: özgün kalanlar. Markalar ItemTerms listesinden gelir.
        private static readonly string[] Originals = { "Commonwealth", "Vault", "Vault-Tec", "Deathclaw", "Mirelurk", "Silver Shroud" };
        // Kullanıcının Türkçe istediği adlar.
        private static readonly (string English, string Turkish)[] Translated = { ("Mechanist", "Mekanist"), ("Sentry Bot", "Bekçibot") };
        private static readonly Regex Digits = new(@"\d+", RegexOptions.Compiled);

        private static bool Fallout(GameFamily f) => f is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76;

        /// <summary>Satır şüpheliyse nedeni, değilse null.</summary>
        public static string? Reason(string english, string turkish, GameFamily family, ProtectedNameSet? names = null)
        {
            if (!TagProtector.IsEngineSafe(english, turkish)) return "yer tutucu veya etiket değişmiş";
            // İngilizcedeki her sayı durmalı; yazıyla söylenenin rakama dönmesi ("two hundred" → "200") kayıp değildir.
            var numbers = Numbers(turkish).ToList();
            if (!Numbers(english).All(numbers.Remove)) return "sayı, fiyat veya tarih değişmiş";
            if (Fallout(family))
            {
                foreach (string name in Originals.Concat(ItemTerms.KeptNames(english)))
                    if (Regex.IsMatch(english, $@"\b{Regex.Escape(name)}(?:s\b|\b)") && !turkish.Contains(name, StringComparison.OrdinalIgnoreCase))
                        return "özel ad çevrilmiş: " + name;
                foreach (var (en, tr) in Translated)
                    if (Regex.IsMatch(english, $@"\b{en}(?:s\b|\b)") && !turkish.Contains(tr, StringComparison.OrdinalIgnoreCase))
                        return $"ad kararı uygulanmamış: {en} → {tr}";
            }
            if (names != null)
            {
                var found = new List<string>();
                names.Replace(english, m => { found.Add(m.Value); return m.Value; }); // tam sözcük: "Jun", "Junk" içinde sayılmaz
                foreach (string name in found)
                    if (name != english.Trim() && !turkish.Contains(name, StringComparison.Ordinal))
                        return "kişi adı çevrilmiş: " + name;
            }
            return MeaningCheck.Find(english, turkish) switch
            {
                MeaningCheck.Fault.Opposite => "ters anlam",
                MeaningCheck.Fault.Number => "sayı, fiyat veya tarih değişmiş",
                _ => null
            };
        }

        /// <summary>Denetimden önce bilinen ad yanlışlarını onarır.</summary>
        public static string Repair(string english, string turkish, GameFamily family)
        {
            if (!Fallout(family)) return turkish;
            turkish = family == GameFamily.Fallout4 ? ItemTerms.Fix(english, turkish) : ItemTerms.FixNames(english, turkish);
            foreach (var (en, tr) in Translated)
                if (english.Contains(en, StringComparison.Ordinal)) turkish = turkish.Replace(en, tr);
            return turkish;
        }

        private static IEnumerable<string> Numbers(string text) =>
            Digits.Matches(TagProtector.TokenPattern.Replace(text, " ")).Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal);

        /// <summary>Mod eklentilerinin satırlarını denetler; liste dosyasında yalnız bu çalışmadaki eklentilerin satırları yenilenir.</summary>
        public static int Apply(IEnumerable<TranslatableEntry> entries, IReadOnlyCollection<DiscoveredPlugin> plugins, GameFamily family,
            string listFile, ProtectedNameSet? names = null, IReadOnlySet<TranslatableEntry>? bracketed = null,
            Func<string, bool>? fromGame = null)
        {
            var mods = plugins.Where(IsMod).Select(p => p.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (mods.Count == 0) return 0;
            // Arayüz ve betik satırları eklenti adı taşımaz; seçimin tamamı modsa onlar da modundur.
            if (plugins.All(IsMod)) mods.UnionWith(new[] { "Interface", "Scripts", GamebryoUiText.PluginName });

            var rows = new List<string>();
            foreach (var e in entries)
            {
                if (!mods.Contains(e.PluginFileName) || e.TranslatedText == e.OriginalText || string.IsNullOrEmpty(e.TranslatedText)) continue;
                string english = e.OriginalText, turkish = e.TranslatedText;
                if (bracketed?.Contains(e) == true) (english, turkish) = (english.Trim().Trim('<', '>'), turkish.Trim().Trim('<', '>'));
                else turkish = e.TranslatedText = Repair(english, turkish, family);

                string? reason = Reason(english, turkish, family, e.IsCharacterNameCandidate || fromGame?.Invoke(e.OriginalText) == true ? null : names);
                if (reason == null) continue;
                rows.Add(string.Join("\t", new[] { e.PluginFileName, e.OriginalText, e.TranslatedText, $"{e.RecordType} {e.SubrecordType}".Trim(), reason }.Select(OneLine)));
                e.TranslatedText = e.OriginalText;
                e.Status = TranslationEntryStatus.SkippedUntouched;
                e.QualityValidated = true;
                e.ErrorMessage = "Şüpheli çeviri yazılmadı: " + reason;
            }

            try { Write(listFile, mods, rows); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) // liste Excel'de açıksa çalışma düşmesin
            {
                Write(Path.ChangeExtension(listFile, $"{DateTime.Now:yyyyMMdd_HHmmss}.tsv"), mods, rows);
            }
            return rows.Count;
        }

        private static void Write(string listFile, HashSet<string> mods, List<string> rows)
        {
            if (!File.Exists(listFile) && rows.Count == 0) return;
            var old = File.Exists(listFile)
                ? File.ReadAllLines(listFile).Skip(1).Where(l => !mods.Contains(l.Split('\t')[0])).ToList()
                : new List<string>();
            Directory.CreateDirectory(Path.GetDirectoryName(listFile)!);
            File.WriteAllLines(listFile, old.Concat(rows).Prepend("Eklenti\tÖzgün\tÖnerilen çeviri\tKayıt türü\tNeden"), new UTF8Encoding(true));
        }

        public static bool IsMod(DiscoveredPlugin p) => p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory);

        private static string OneLine(string s) => s.Replace("\r", "").Replace("\n", "\\n").Replace("\t", "\\t");
    }
}
