using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Translation
{
    public sealed class ProtectedText
    {
        public string MaskedText { get; init; } = string.Empty;
        public List<string> Tokens { get; init; } = new();
    }

    /// <summary>
    /// Masks and restores Skyrim/Fallout engine tags, HUD global variables, BBCode, format specifiers,
    /// and line breaks so online translation never corrupts game variables or UI markup.
    /// </summary>
    public static class TagProtector
    {
        // Order matters: longest/most specific patterns first.
        internal static readonly Regex TokenPattern = new(
            @"(<(?!<?[^<>=]* [^<>=]*>>)(?!(?-i:[A-Z])[^<>=/]* [^<>=/]*>)[^>]+>%?|&[A-Za-z][A-Za-z0-9_]*;|\[(?:pip-?boy|vats|special|camp)\]|\b(?:S\.P\.E\.C\.I\.A\.L|V\.A\.T\.S|C\.A\.M\.P)\.|\[pagebreak\]|\[[A-Za-z]+=[^\[\]]*\]|\[(?:Activate|Jump|Sprint|Sneak|Crouch|Attack|Left Attack(?:/Block)?|Right Attack(?:/Block)?|Block|Shout|Power|Wait|Journal|Favorites|Tween Menu|Ready Weapon|Toggle POV|Run|Always Run|Auto-?Move|Forward|Back|Strafe Left|Strafe Right|Quick ?Save|Quick ?Load|Use|Reload|Grab|Pip-?Boy|Pipboy|Hotkey ?\d*|Melee|Throw|Bash|Workshop|Command|Favorites Menu|Quick Inventory|Map|Inventory|Magic|Skills|Sprint/Run)\]|\[/?(?:b|i|u|font[^\]]*|color[^\]]*)\]|\\n|\\r|\r\n|\n|\t|%(?:\d+\$)?[+\-#0]*(?:\d+|\*)?(?:\.(?:\d+|\*))?[hlL]?[diuoxXfFeEgGaAcspn%]|\{\d+(?:,[^}]+)?(?::[^}]+)?\}|\$[A-Za-z][A-Za-z0-9_]{1,})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex RestorePattern = new(
            @"ZXT[\s_-]*(\d+)[\s_-]*ZX",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static ProtectedText Mask(string input) => Mask(input, null);

        /// <summary>
        /// Masks engine tags and, when given, protected character names. Names get unpadded placeholders so
        /// Turkish suffixes can attach to them ("ZXT1ZX'ın" → "Hadvar'ın").
        /// </summary>
        public static ProtectedText Mask(string input, ProtectedNameSet? names)
        {
            if (string.IsNullOrEmpty(input))
                return new ProtectedText { MaskedText = input ?? string.Empty };

            var tokens = new List<string>();
            string masked = TokenPattern.Replace(input, match =>
            {
                int idx = tokens.Count;
                tokens.Add(match.Value);
                return $" ZXT{idx}ZX ";
            });

            if (names != null && !names.IsEmpty)
            {
                masked = names.Replace(masked, match =>
                {
                    int idx = tokens.Count;
                    tokens.Add(match.Value);
                    return $"ZXT{idx}ZX";
                });
            }

            masked = Regex.Replace(masked, @"[ ]{2,}", " ").Trim();

            return new ProtectedText
            {
                MaskedText = masked,
                Tokens = tokens
            };
        }

        public static string Restore(string translatedMasked, IReadOnlyList<string> tokens)
        {
            if (tokens == null || tokens.Count == 0 || string.IsNullOrEmpty(translatedMasked))
                return translatedMasked ?? string.Empty;

            string restored = RestorePattern.Replace(translatedMasked, match =>
            {
                if (int.TryParse(match.Groups[1].Value, out int idx) && idx >= 0 && idx < tokens.Count)
                    return tokens[idx];
                return match.Value;
            });

            restored = restored
                .Replace(" \r\n ", "\r\n")
                .Replace(" \r\n", "\r\n")
                .Replace("\r\n ", "\r\n")
                .Replace(" \n ", "\n")
                .Replace(" \n", "\n")
                .Replace("\n ", "\n")
                .Replace(" [pagebreak] ", "[pagebreak]");

            // Trim only padding spaces: a line-break/tab token at the edge belongs to the original text.
            return restored.Trim(' ');
        }

        // A half-eaten placeholder ("%ZX", "ZXT 3") that Restore could not map back means the engine garbled the line.
        private static readonly Regex PlaceholderResidue = new(@"ZXT|ZX(?![A-Za-z])", RegexOptions.Compiled);

        public static bool ValidateTagParity(string original, string translated)
        {
            if (IsTrusted(original, translated)) return true;
            if (original?.Trim() is "[Back]" or "[SPECIAL]") return translated?.Trim() is "[Geri]" or "[ÖZEL]" || translated == original; // tek başına menü seçeneği, tuş kodu değil
            // Hayatta kalma kipinin eşya açıklaması: köşeli parantezin içi oyuncunun okuduğu cümledir.
            if (Survival.Match(original ?? string.Empty) is { Success: true } o)
                return translated == original || Survival.Match(translated ?? string.Empty) is { Success: true } t && TokensMatch(o.Groups[1].Value, t.Groups[1].Value);
            return TokensMatch(original, translated);
        }

        private static readonly Regex Survival = new(@"^\[SURV=([^\[\]]*)\]$", RegexOptions.Compiled);

        private static bool TokensMatch(string original, string? translated)
        {
            // <sigh> gibi okunan notlar çevrilebilir; iki taraf da aynı karşılığa indirilerek karşılaştırılır.
            original = AngleNotes.Apply(original ?? string.Empty);
            translated = AngleNotes.Apply(translated ?? string.Empty);
            if (original.StartsWith("[Attack] ", StringComparison.Ordinal) && translated.StartsWith("[Saldır] ", StringComparison.Ordinal)) (original, translated) = (original[9..], translated[9..]);

            if (PlaceholderResidue.IsMatch(translated ?? string.Empty) &&
                !PlaceholderResidue.IsMatch(original ?? string.Empty))
                return false;

            if ((original ?? string.Empty).Count(ch => ch == '<') != (translated ?? string.Empty).Count(ch => ch == '<') ||
                (original ?? string.Empty).Count(ch => ch == '>') != (translated ?? string.Empty).Count(ch => ch == '>'))
                return false;

            var origMatches = TokenPattern.Matches(original ?? string.Empty);
            var transMatches = TokenPattern.Matches(translated ?? string.Empty);

            if (origMatches.Count != transMatches.Count)
                return false;

            // Ordinal: <Alias=Vampire> → <Alias=vampir> must fail; the engine resolves alias/global names by exact text.
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in origMatches)
            {
                counts.TryGetValue(m.Value, out int c);
                counts[m.Value] = c + 1;
            }

            foreach (Match m in transMatches)
            {
                if (!counts.TryGetValue(m.Value, out int c) || c <= 0)
                    return false;
                counts[m.Value] = c - 1;
            }

            return true;
        }

        /// <summary>
        /// Son yazım kapısı (tüm oyunlar): etiketler/değişkenler birebir aynı ve '%', '&lt;', '&gt;' sayıları
        /// İngilizceyle eşit olmalı. Aksi halde motorun çözümlediği metin (Alias/Global/printf) bozulur ve oyun
        /// yüklemede çökebilir; çağıran taraf orijinal İngilizce metni yazmalıdır.
        /// </summary>
        public static bool IsEngineSafe(string? original, string? translated)
        {
            if (string.IsNullOrEmpty(translated) || string.Equals(original, translated, StringComparison.Ordinal))
                return true;
            original ??= string.Empty;
            // Tuş ayarlarında görünen "<NOT BOUND>" etiket değil, okunan metindir.
            if (original == "<NOT BOUND>") return true;
            // Dosya yolu / motor tanımlayıcısı hiç değişmemeli: Skyrim GMST sFirstPersonSkeleton
            // ("Actors\Character\_1stPerson\Skeleton.NIF") çevrilince kayıt yüklenirken oyun çöküyordu.
            if (IsEnginePathOrIdentifier(original))
                return false;
            // <font..>Steal</font> → <font..> </font>'i çaldı: metin etiketin dışına kaçmış, renkli kısım boş kalmış.
            if (IsTrusted(original, translated)) return true;
            if (CountEmptyPairs(translated) > CountEmptyPairs(original))
                return false;
            return ValidateTagParity(original, translated) &&
                CountChar(original, '%') == CountChar(translated, '%') &&
                CountChar(original, '<') == CountChar(translated, '<') &&
                CountChar(original, '>') == CountChar(translated, '>') &&
                (original.Length > 300 || (CountChar(original, '[') == CountChar(translated, '[') &&
                CountChar(original, ']') == CountChar(translated, ']')));
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> TrustedLayouts = new(StringComparer.Ordinal);
        private static readonly Regex LayoutTag = new(@"</?(?:font|div|br|hr|p|b|i|u)\b[^<>]*>|<img\s+src\s*=\s*""Book/[^<>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LayoutBreak = new(@"[\r\n\t]+", RegexOptions.Compiled);

        /// <summary>
        /// Oblivion kitapları: insan çevirmen sayfa düzenini (satır sonu, hizalama, süslü ilk harf resmi) Türkçeye göre değiştirebilir.
        /// Yalnızca sayfa düzeni etiketleri farklıysa, geri kalan her etiket aynıysa çeviri güvenli sayılır.
        /// </summary>
        internal static bool TrustBookLayout(string original, string translated)
        {
            if (string.IsNullOrEmpty(original) || string.IsNullOrWhiteSpace(translated)) return false;
            string bareOriginal = LayoutBreak.Replace(LayoutTag.Replace(original, ""), " "), bare = LayoutBreak.Replace(LayoutTag.Replace(translated, ""), " ");
            if (bare.IndexOfAny(new[] { '<', '>' }) >= 0 || bareOriginal.IndexOfAny(new[] { '<', '>' }) >= 0) return false;
            if (CountChar(bareOriginal, '%') != CountChar(bare, '%') || !TokensMatch(bareOriginal, bare)) return false;
            TrustedLayouts[translated] = true;
            TrustedOriginals[original] = true;
            return true;
        }

        // Sonraki adımlar (yazım, üslup) metne küçük dokunuşlar yapar; aynı kitabın düzeltilmiş hali de güvenli sayılmalı.
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> TrustedOriginals = new(StringComparer.Ordinal);
        private static bool IsTrusted(string? original, string? translated) =>
            translated != null && (original is { Length: > 2 } && original[0] == '<' && ModUiLabels.TryGetName(original, out string curated) && curated == translated || TrustedLayouts.ContainsKey(translated) ||
            original != null && TrustedOriginals.ContainsKey(original) && TrustBookLayout(original, translated));

        internal static bool IsTrustedLayout(string translated) => TrustedLayouts.ContainsKey(translated);

        private static readonly Regex PathLike = new(
            @"^[^\s<>]*[\\/][^<>]*$|^[^\s<>]+\.(?:nif|dds|hkx|swf|wav|xwm|fuz|lip|pex|psc|esp|esm|esl|bsa|ba2|txt|ini|xml|tri|egm|bto|btr|kf|gfx)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        // Menü seçenekleri: Wait/Follow, Cancel/Disable. Yol değil, okunan yazıdır.
        private static readonly Regex SlashChoice = new(@"^[A-Z][a-z]+(?:/[A-Z][a-z]+)+$", RegexOptions.Compiled);
        private static readonly Regex IdentifierLike = new(
            @"^(?=[A-Za-z0-9_]*(?:[a-z][A-Z]|[A-Za-z]\d|_))[A-Za-z][A-Za-z0-9_]*$", RegexOptions.Compiled);

        /// <summary>
        /// Motorun dosya yolu ya da kod adı olarak kullandığı metin mi (Skeleton.NIF yolu, AllyKilled, sHairColor1,
        /// REF_ATTACH_NODE). Bunlar oyuncuya görünmez; çevrilirse dosya/anahtar bulunamaz ve oyun çöker.
        /// </summary>
        public static bool IsEnginePathOrIdentifier(string? text)
        {
            string t = (text ?? string.Empty).Trim();
            if (t.Length < 3 || ModUiLabels.AllScriptTexts.ContainsKey(t) || ModUiLabels.AllScriptTexts.ContainsKey("ad:" + t)) return false;
            if (PathLike.IsMatch(t) && !SlashChoice.IsMatch(t) && !t.Contains("://", StringComparison.Ordinal) && t.IndexOf(' ') < 0)
                return true;
            if (t.IndexOfAny(new[] { '\\' }) >= 0 && Regex.IsMatch(t, @"\.[A-Za-z0-9]{2,4}$"))
                return true;
            return IdentifierLike.IsMatch(t);
        }

        private static readonly Regex EmptyPair = new(@"<(font|b|i|u)\b[^>]*>\s*</\1>", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static int CountEmptyPairs(string text) => EmptyPair.Matches(text).Count;

        private static readonly Regex AngleTag = new(@"<[^<>]*>", RegexOptions.Compiled);

        /// <summary>
        /// Çeviriyi atmadan önce bozulan &lt;etiket&gt;leri İngilizcedeki eşiyle onarır: İngilizcede eşleşmeyen tek bir
        /// aynı türden etiket kaldıysa (Alias=, font, img, p…) çevirideki bozuk etiket onunla değiştirilir.
        /// Sonuç <see cref="IsEngineSafe"/> değilse false döner; çağıran İngilizceyi yazar.
        /// </summary>
        public static bool TryRepairEngineText(string? original, string? translated, out string repaired)
        {
            repaired = translated ?? string.Empty;
            if (IsEngineSafe(original, translated))
                return true;
            original ??= string.Empty;

            var pool = AngleTag.Matches(original).Select(m => m.Value).ToList();
            var bad = new List<string>();
            foreach (Match m in AngleTag.Matches(repaired))
            {
                int i = pool.IndexOf(m.Value);
                if (i >= 0) pool.RemoveAt(i); else bad.Add(m.Value);
            }
            if (bad.Count == 0 || pool.Count < bad.Count)
                return false;

            foreach (string b in bad)
            {
                string key = TagKey(b);
                var same = pool.Where(p => TagKey(p) == key).ToList();
                string? pick = same.Count == 1 ? same[0] : (pool.Count == 1 && bad.Count == 1 ? pool[0] : null);
                if (pick == null)
                    return false;
                int at = repaired.IndexOf(b, StringComparison.Ordinal);
                repaired = repaired.Substring(0, at) + pick + repaired.Substring(at + b.Length);
                pool.Remove(pick);
            }
            return IsEngineSafe(original, repaired);
        }

        private static string TagKey(string tag)
        {
            string inner = tag.Trim('<', '>').Trim();
            int cut = inner.IndexOfAny(new[] { '=', ' ', '.' });
            return (cut < 0 ? inner : inner.Substring(0, cut)).ToLowerInvariant();
        }

        private static int CountChar(string text, char c)
        {
            int n = 0;
            foreach (char ch in text)
                if (ch == c) n++;
            return n;
        }
    }
}


