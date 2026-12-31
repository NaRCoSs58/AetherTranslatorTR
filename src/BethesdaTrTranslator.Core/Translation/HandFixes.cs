using System;
using System.Collections.Generic;
using System.IO;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Bu bilgisayardaki elle yazılmış düzeltmeler (pakete girmez). Çeviri hafızası dahil her yolun sonucunu ezer.
    /// Satır biçimi: "Oyun\tİngilizce\tTürkçe" ya da "@eklenti\tFormID\tSUB\tTürkçe" (İngilizcesi elde olmayan eklenti metni).
    /// </summary>
    public static class HandFixes
    {
        public static string FilePath { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "elle_duzeltmeler.tsv");

        public static int Apply(IEnumerable<TranslatableEntry> entries, GameFamily family)
        {
            if (!File.Exists(FilePath)) return 0;
            var byText = new Dictionary<string, string>(StringComparer.Ordinal);
            var byRecord = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadLines(FilePath))
            {
                var p = line.Split('\t');
                if (p.Length == 4 && p[0].StartsWith('@')) byRecord[Key(p[0].Substring(1), Convert.ToUInt32(p[1], 16), p[2])] = p[3];
                else if (p.Length == 3 && p[0] == family.ToString()) byText[Unescape(p[1])] = Unescape(p[2]);
            }

            int applied = 0;
            foreach (var e in entries)
            {
                if (!(e.RecordType == "AMMO" && byRecord.TryGetValue(Key(e.PluginFileName, e.FormId, e.SubrecordType), out string? tr))
                    && !byText.TryGetValue(e.OriginalText, out tr))
                    continue;
                e.TranslatedText = tr;
                e.Status = TranslationEntryStatus.GlossaryMatched;
                e.QualityValidated = true;
                applied++;
            }
            return applied;
        }

        // FormID'nin ilk baytı yükleme sırasıdır; eşleşmede kullanılmaz.
        private static string Key(string plugin, uint formId, string sub) => $"{plugin}|{formId & 0xFFFFFF:X6}|{sub}";

        private static string Unescape(string s) => s.Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");
    }
}
