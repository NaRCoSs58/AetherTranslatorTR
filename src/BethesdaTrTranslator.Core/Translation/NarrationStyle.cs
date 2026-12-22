using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Anlatım profili. Bütün çeviri motorlarında çalışır: çeviri bittikten sonra konuşma, kitap ve görev metinlerinin
    /// bağlaç, zarf ve selamlaşma sözlerini seçilen anlatıma çevirir. Ad, menü ve ayar yazılarına dokunmaz; önbelleğe yazılmaz.
    /// </summary>
    public static class NarrationStyle
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private static readonly (Regex Rx, string To)[] Historical = Rules(
            ("ama|fakat", "lakin"), ("çünkü", "zira"), ("eğer", "şayet"), ("hemen", "derhal"), ("özellikle", "bilhassa"),
            ("mutlaka", "muhakkak"), ("aniden|birdenbire|birden bire", "ansızın"), ("gerçekten", "hakikaten"), ("her zaman", "daima"),
            ("örneğin", "mesela"), ("tabii ki|tabi ki", "elbette"), ("teşekkür ederim", "minnettarım"), ("teşekkürler", "var ol"),
            ("bu yüzden|bu nedenle", "bu sebeple"), ("o yüzden", "o sebeple"), ("kesinlikle", "şüphesiz"), ("muhtemelen", "galiba"),
            ("oldukça", "hayli"), (@"merhaba(?=\s*[,.!?]|$)", "selam olsun"));

        private static readonly (Regex Rx, string To)[] Colloquial = Rules(
            ("fakat|lakin", "ama"), ("zira", "çünkü"), ("şayet", "eğer"), ("derhal", "hemen"), ("bilhassa", "özellikle"),
            ("muhakkak", "mutlaka"), ("daima", "her zaman"), ("mesela|örneğin", "mesela"), ("teşekkür ederim|teşekkürler", "sağ ol"),
            ("bu nedenle|bu sebeple", "bu yüzden"), ("dolayısıyla", "o yüzden"), ("muhtemelen", "herhalde"), ("oldukça", "epey"),
            ("hakikaten", "gerçekten"), (@"merhaba(?=\s*[,.!?]|$)", "selam"));

        private static readonly (Regex Rx, string To)[] Formal = Rules(
            ("ama|fakat|lakin", "ancak"), ("hemen", "derhal"), (@"tamam(?=\s*[,.!]|$)", "anlaşıldı"), ("teşekkürler|sağ ol|sağol", "teşekkür ederim"),
            ("bu yüzden|bu sebeple", "bu nedenle"), ("o yüzden", "dolayısıyla"), ("epey", "oldukça"), ("herhalde", "muhtemelen"),
            ("tabii ki|tabi ki", "elbette"), (@"selam(?=\s*[,.!?]|$)", "merhaba"));

        public static int Apply(IEnumerable<TranslatableEntry> entries, string? profile)
        {
            var rules = For(profile);
            if (rules.Length == 0) return 0;
            int changed = 0;
            System.Threading.Tasks.Parallel.ForEach(entries, e =>
            {
                if (string.IsNullOrWhiteSpace(e.TranslatedText) || !IsProse(e)) return;
                string text = Rewrite(e.TranslatedText, rules);
                if (text == e.TranslatedText || !TagProtector.IsEngineSafe(e.TranslatedText, text)) return;
                e.TranslatedText = text;
                Interlocked.Increment(ref changed);
            });
            return changed;
        }

        public static string Rewrite(string turkish, string? profile) => Rewrite(turkish, For(profile));

        private static (Regex Rx, string To)[] For(string? profile) => profile switch
        {
            "Heroic" => Historical, "Formal" => Formal, "Colloquial" => Colloquial, _ => Array.Empty<(Regex, string)>()
        };

        /// <summary>Konuşma, kitap, not, terminal ve görev günlüğü. Eşya/büyü/yer adı, menü ve betik yazısı değil.</summary>
        private static bool IsProse(TranslatableEntry e)
        {
            string type = e.RecordType ?? string.Empty;
            string record = type.Length >= 4 ? type[..4] : type;
            bool full = type.Contains(":FULL", StringComparison.Ordinal) || string.Equals(e.SubrecordType, "FULL", StringComparison.OrdinalIgnoreCase);
            return record is "INFO" or "DIAL" || record is "BOOK" or "QUST" or "NOTE" or "TERM" && !full;
        }

        private static string Rewrite(string text, (Regex Rx, string To)[] rules)
        {
            var sb = new StringBuilder(text.Length + 16);
            int at = 0;
            foreach (Match p in TurkishSpelling.ProtectedRx.Matches(text))
            {
                sb.Append(Plain(text[at..p.Index], rules)).Append(p.Value);
                at = p.Index + p.Length;
            }
            return sb.Append(Plain(text[at..], rules)).ToString();
        }

        private static string Plain(string part, (Regex Rx, string To)[] rules)
        {
            foreach (var (rx, to) in rules)
                part = rx.Replace(part, m =>
                {
                    if (m.Value.Length > 1 && m.Value.All(c => !char.IsLower(c))) return to.ToUpper(Tr);
                    return char.IsUpper(m.Value[0]) ? char.ToUpper(to[0], Tr) + to[1..] : to;
                });
            return part;
        }

        private static (Regex, string)[] Rules(params (string From, string To)[] rules) =>
            rules.Select(r => (new Regex($@"(?<![\p{{L}}'’-])(?:{r.From})(?![\p{{L}}'’-])", RegexOptions.IgnoreCase | RegexOptions.Compiled), r.To)).ToArray();
    }
}