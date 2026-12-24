using System;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    public enum QualityVerdict
    {
        Clean,
        FixedInPlace,
        NeedsRetranslation
    }

    /// <summary>
    /// Strict RAM quality guard that inspects cached, existing-mod, and newly translated strings.
    /// Zero tolerance for corrupted patches: rejects mojibake, leaked markers, broken tags,
    /// foreign non-Latin scripts, neural stutters, severe truncations, missing stats, or raw error pages.
    /// </summary>
    public static class TranslationQualityGuard
    {
        private static readonly Regex LeakedMarkerRx = new(
            @"ZXT[\s_-]*\d*[\s_-]*ZX|===\s*999\s*===|ZXB999ZX|</?i\s*>|</?x\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ErrorPayloadRx = new(
            @"(?:older version of deepl|mymemory warning|we're sorry\.\.\.|<!doctype\s+html|<html\b|automated queries|linux\.do/t/topic)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex UrlRx = new(@"https?://\S+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex HtmlEntityRx = new(@"&(quot|#39|apos|amp|lt|gt|nbsp);", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex StutterRx = new(@"\b([A-Za-zÇĞIİÖŞÜçğıöşü]{3,})(?:\s+\1){3,}\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MultiDigitRx = new(@"\b\d{2,}\b", RegexOptions.Compiled);
        private static readonly Regex AnyDigitRx = new(@"\d", RegexOptions.Compiled);

        private static readonly string[] TurkishNumberWords =
        {
            "on", "yirmi", "otuz", "kırk", "elli", "altmış", "yetmiş", "seksen", "doksan", "yüz", "bin", "milyon"
        };

        private static readonly string[] MojibakeSignatures =
        {
            "Ã§", "Ã¼", "Ã¶", "Ã‡", "Ãœ", "Ã–", "Ä±", "Ä°", "ÅŸ", "Åž", "ÄŸ", "Äž", "â€™", "â€œ", "â€”", "\uFFFD"
        };

        private static readonly (Regex Pattern, string Replacement)[] DeterministicTypos =
        {
            (new Regex(@"\bEjderdogan\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ejderdoğan"),
            (new Regex(@"\bEjderdogan'in\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ejderdoğan'ın"),
            (new Regex(@"\bSiçanyolu\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Sıçanyolu"),
            (new Regex(@"\bAyaga\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ayağa"),
            (new Regex(@"\bKulagi\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kulağı"),
            (new Regex(@"\bKollugu\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kolluğu"),
            (new Regex(@"\bSaglik\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Sağlık"),
            (new Regex(@"\bDayaniklilik\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Dayanıklılık"),
            (new Regex(@"\bIyilestirme\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "İyileştirme"),
            (new Regex(@"\bRüzgarkale\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Miğferyeli"),
            (new Regex(@"\bAhir\b", RegexOptions.Compiled), "Ahır")
        };

        internal static bool IsNonProseSource(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            if (s.IndexOf('\uFFFD') >= 0) return true;
            // Bozuk terminal ekranı ("W¤lcom¤ ¤o R¤¤Co") ve oyundaki Norveççe konuşma özgün haliyle kalır.
            if (s.Count(c => c is '¤' or '§') >= 2 || s.IndexOfAny(new[] { 'å', 'ø' }) >= 0) return true;
            foreach (char c in s)
                if (char.IsControl(c) && c != '\n' && c != '\r' && c != '\t') return true;
            string t = s.Trim();
            if (t.StartsWith("%") && t.Contains('#') && t.Contains('>') && !t.Contains(' ')) return true;
            if (t.Contains("{-{") || t.Contains("1234567890")) return true;
            return false;
        }

        public static QualityVerdict Evaluate(
            string originalEnglish,
            string? candidateTurkish,
            TurkishGlossary glossary,
            out string normalizedTurkish) =>
            Evaluate(originalEnglish, candidateTurkish, glossary, glossary.ActiveGameFamily, out normalizedTurkish);

        public static QualityVerdict Evaluate(
            string originalEnglish,
            string? candidateTurkish,
            TurkishGlossary glossary,
            GameFamily family,
            out string normalizedTurkish,
            string? recordType = null,
            string? subrecordType = null)
        {
            normalizedTurkish = candidateTurkish ?? string.Empty;

            if (string.IsNullOrWhiteSpace(originalEnglish))
            {
                normalizedTurkish = originalEnglish ?? string.Empty;
                return QualityVerdict.Clean;
            }

            // Bilerek bozuk "glitch" terminal metinleri, tuş dizileri, komut yolları: çevrilmez, olduğu gibi korunur.
            if (IsNonProseSource(originalEnglish))
            {
                normalizedTurkish = originalEnglish;
                return QualityVerdict.Clean;
            }

            // Kaynak zaten Türkçe (ASCII'leştirilmiş Türkçe dahil): çevrilmez, olduğu gibi korunur.
            if (TurkishTextHeuristics.LooksTurkish(originalEnglish))
            {
                normalizedTurkish = originalEnglish;
                return QualityVerdict.Clean;
            }

            if (string.IsNullOrWhiteSpace(normalizedTurkish))
                return QualityVerdict.NeedsRetranslation;

            // İfade soruya dönmüş veya Türkçe cümlede İngilizce artık parça kalmış.
            if (TurkishTextHeuristics.StatementTurnedIntoQuestion(originalEnglish, normalizedTurkish) ||
                TurkishTextHeuristics.HasMixedEnglishClause(normalizedTurkish) ||
                normalizedTurkish != originalEnglish && TurkishTextHeuristics.HasStrayEnglishWord(normalizedTurkish) ||
                TurkishTextHeuristics.HasLeftoverEnglish(originalEnglish, normalizedTurkish))
                return QualityVerdict.NeedsRetranslation;

            // Motor çevirmeden İngilizceyi aynen döndürdüyse kabul edilmez (yarım Türkçe kalmasın).
            if (TranslationPipeline.IsUntranslatedEcho(originalEnglish, normalizedTurkish))
                return QualityVerdict.NeedsRetranslation;

            if (HasMojibake(normalizedTurkish) ||
                LeakedMarkerRx.IsMatch(normalizedTurkish) ||
                ErrorPayloadRx.IsMatch(normalizedTurkish))
            {
                return QualityVerdict.NeedsRetranslation;
            }

            // Reject URL injection if original had no URL
            if (!UrlRx.IsMatch(originalEnglish) && UrlRx.IsMatch(normalizedTurkish))
                return QualityVerdict.NeedsRetranslation;

            // Reject foreign non-Latin script leakage (Cyrillic/CJK/Arabic/Hangul/Thai/Devanagari) absent from source
            if (HasUnexpectedForeignScript(originalEnglish, normalizedTurkish))
                return QualityVerdict.NeedsRetranslation;

            // Reject neural decoder stutter loops ("kılıç kılıç kılıç kılıç")
            if (StutterRx.IsMatch(normalizedTurkish) && !StutterRx.IsMatch(originalEnglish))
                return QualityVerdict.NeedsRetranslation;

            // Unescape stray HTML entities if source did not use HTML entities
            string updated = normalizedTurkish;
            if (HtmlEntityRx.IsMatch(updated) && !HtmlEntityRx.IsMatch(originalEnglish))
                updated = WebUtility.HtmlDecode(updated);

            if (!TagProtector.ValidateTagParity(originalEnglish, updated))
                return QualityVerdict.NeedsRetranslation;

            if (IsExcessivelyExpandedShortLabel(recordType, subrecordType, originalEnglish, updated))
                return QualityVerdict.NeedsRetranslation;

            // Reject severe truncation or silently dropped multi-digit RPG stat numbers outside tags
            string origStripped = TagProtector.TokenPattern.Replace(originalEnglish, " ").Trim();
            string updStripped = TagProtector.TokenPattern.Replace(updated, " ").Trim();
            if (origStripped.Length >= 50 && updStripped.Length < Math.Max(6, (int)(origStripped.Length * 0.14)))
                return QualityVerdict.NeedsRetranslation;

            if (!glossary.TryExactMatch(originalEnglish, out _) &&
                MultiDigitRx.IsMatch(origStripped) &&
                !AnyDigitRx.IsMatch(updStripped) &&
                !TurkishNumberWords.Any(w => updStripped.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                return QualityVerdict.NeedsRetranslation;
            }

            if (TranslationAuditor.LooksUntranslatedEnglish(originalEnglish, updated, glossary))
                return QualityVerdict.NeedsRetranslation;

            string validated = updated;
            foreach (var (rx, rep) in DeterministicTypos)
            {
                if (rx.IsMatch(updated))
                    updated = rx.Replace(updated, rep);
            }
            updated = glossary.ApplyPostTranslationConsistency(originalEnglish, updated, family);
            // Düzeltmeler doğrulamadan sonra çalıştı; motor etiketlerini bozduysa doğrulanmış hali koru.
            if (!TagProtector.IsEngineSafe(originalEnglish, updated))
                updated = validated;

            if (!string.Equals(updated, normalizedTurkish, StringComparison.Ordinal))
            {
                normalizedTurkish = updated;
                return QualityVerdict.FixedInPlace;
            }

            return QualityVerdict.Clean;
        }

        public static bool IsExcessivelyExpandedShortLabel(
            string? recordType, string? subrecordType, string original, string translated)
        {
            bool isShortLabel = string.Equals(recordType, "GMST", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(subrecordType, "SHRT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(subrecordType, "FULL", StringComparison.OrdinalIgnoreCase);
            int sourceLength = (original ?? string.Empty).Trim().Length;
            int translatedLength = (translated ?? string.Empty).Trim().Length;
            if (!isShortLabel || sourceLength == 0 || sourceLength > 48)
                return false;

            return translatedLength > Math.Max(96, sourceLength * 4);
        }

        public static bool HasMojibake(string text)
        {
            foreach (string sig in MojibakeSignatures)
            {
                if (text.Contains(sig, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static bool HasUnexpectedForeignScript(string source, string translated)
        {
            if (!ContainsNonLatinScript(translated)) return false;
            if (!ContainsNonLatinScript(source)) return true;
            // Yabancı dilde yazılmış mod (Rusça, Korece…): çıktının harflerinin çoğu hâlâ o alfabedeyse satır çevrilmemiş demektir.
            int letters = translated.Count(char.IsLetter), foreign = translated.Count(c => char.IsLetter(c) && ContainsNonLatinScript(c.ToString()));
            return foreign * 4 > letters;
        }

        private static bool ContainsNonLatinScript(string text)
        {
            foreach (char c in text)
            {
                if ((c >= '\u0400' && c <= '\u04FF') || // Cyrillic
                    (c >= '\u0600' && c <= '\u06FF') || // Arabic
                    (c >= '\u4E00' && c <= '\u9FFF') || // CJK
                    (c >= '\u3040' && c <= '\u30FF') || // Hiragana/Katakana
                    (c >= '\uAC00' && c <= '\uD7AF') || // Hangul
                    (c >= '\u0900' && c <= '\u097F') || // Devanagari
                    (c >= '\u0E00' && c <= '\u0E7F'))   // Thai
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsCleanApiPayload(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (ErrorPayloadRx.IsMatch(text)) return false;
            return true;
        }
    }
}
