using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Audits every translated string for 100% coverage, tag parity, non-empty output,
    /// script purity, and detects genuinely untranslated English text without false-flagging proper nouns.
    /// </summary>
    public static class TranslationAuditor
    {
        internal static readonly HashSet<string> CommonEnglishWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "or", "with", "from", "this", "that", "have", "has", "had",
            "your", "you", "for", "are", "is", "was", "were", "will", "would", "could",
            "should", "into", "about", "which", "there", "their", "what", "when", "where",
            "who", "they", "them", "some", "more", "than", "then", "only", "been", "must",
            "can", "cannot", "not", "take", "find", "give", "make", "kill", "speak", "talk",
            "return", "enter", "leave", "open", "close", "read", "write", "unlock", "locked",
            "sword", "shield", "armor", "helmet", "boots", "gauntlets", "ring", "amulet",
            "potion", "scroll", "book", "journal", "letter", "note", "quest", "dragon",
            "magic", "health", "magicka", "stamina", "chest", "door", "key", "gold",
            "iron", "steel", "silver", "elven", "dwarven", "glass", "ebony", "daedric",
            "of", "in", "on", "to", "at", "by", "as", "an", "my", "our", "his", "her",
            "he", "she", "it", "we", "do", "does", "did", "please", "welcome", "hello",
            "greetings", "thank", "thanks", "sorry", "help", "wait", "follow", "stop",
            "attack", "defend", "destroy", "bring", "go", "come", "get", "see", "know",
            "need", "want", "try", "use", "buy", "sell", "steal", "search", "activate",
            "heavy", "light", "minor", "major", "greater", "lesser", "petty", "grand",
            "fire", "frost", "shock", "damage", "restore", "fortify", "resist", "cure",
            "press", "choose", "select", "requires", "overseer", "wasteland", "radiation",
            "terminal", "holotape", "scrap", "transfer", "empty", "bottlecaps", "bobby",
            "settlement", "settlers", "settler", "legendary", "workbench", "ammo", "weapon", "weapons",
            "perk", "irradiated", "raiders",
            "yes", "no", "never", "always", "nothing", "something", "everything",
            "anyone", "everyone", "someone", "here", "now", "just", "very", "good",
            "well", "right", "wrong", "look", "tell", "think", "mean", "away",
            "stay", "still", "again", "why", "how", "out", "off", "down", "over",
            "under", "before", "after", "until", "while", "because", "though",
            "since", "between", "through", "without", "during", "really", "maybe",
            "almost", "enough", "might", "shall", "keep", "feel", "seem", "hear",
            "heard", "found", "told", "gave", "made", "came", "went", "took",
            "knew", "seen", "got", "sure", "luck", "mind", "way", "life", "death",
            "dead", "alive", "friend", "enemy", "sir", "guard", "captain", "die"
        };

        public static readonly HashSet<string> StrictEnglishFunctionWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "of", "and", "that", "which", "with", "their", "these", "those", "this", "are", "was", "were",
            "have", "has", "from", "they", "been", "may", "would", "could", "there", "such", "into", "its", "than"
        };

        private static readonly Regex WordRx = new(@"\b[A-Za-z]{2,}\b", RegexOptions.Compiled);

        public static bool LooksUntranslatedEnglish(string original, string translated, TurkishGlossary glossary)
        {
            if (string.IsNullOrWhiteSpace(original))
                return false;
            if (string.IsNullOrWhiteSpace(translated))
                return true;

            if (glossary.TryExactMatch(original, out _))
                return false;

            string trimmedOrig = original.Trim();
            string trimmedTrans = translated.Trim();

            if (string.Equals(trimmedOrig, trimmedTrans, StringComparison.OrdinalIgnoreCase))
            {
                // Identical text: flag only if it contains genuine common English words/verbs/articles.
                // Proper nouns like "Jarl Balgruuf", "Raldbthar", "Aventus Aretino", "Pip-Boy" stay untouched.
                string noTags = TagProtector.TokenPattern.Replace(trimmedOrig, " ");
                // Zaten Türkçe olan metin (önceki çalıştırmada yazılmış): Türkçe harf veya ek varsa İngilizce sayma.
                if (noTags.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0)
                    return false;
                // Ek kısmı (Nick'in, Sentetik'in) ayrı kelime sayılmasın.
                noTags = System.Text.RegularExpressions.Regex.Replace(noTags, @"['’][A-Za-zçğıöşü]+", " ");
                var words = WordRx.Matches(noTags).Select(m => m.Value).ToList();
                if (words.Count == 0)
                    return false;
                // Karakter adı "Bobby" ("[Bobby]") İngilizce sayılmaz.
                if (words.Count == 1 && words[0] == "Bobby")
                    return false;

                return words.Any(w => CommonEnglishWords.Contains(w));
            }

            // Catch half-baked translations where a long English sentence stayed overwhelmingly English (>= 5 stopwords)
            string strippedTrans = TagProtector.TokenPattern.Replace(trimmedTrans, " ");
            var transWords = WordRx.Matches(strippedTrans).Select(m => m.Value).ToList();
            // Sözlük düzeltmeleri İngilizce metne dokunsa bile (kitap içi) yalnızca İngilizce'ye özgü işlev kelimelerinden yakala.
            if (transWords.Count >= 6)
            {
                int strict = transWords.Count(w => StrictEnglishFunctionWords.Contains(w));
                if (strict >= 3 && (double)strict / transWords.Count >= 0.10)
                    return true;
            }
            if (transWords.Count >= 6)
            {
                int stopCount = transWords.Count(w => CommonEnglishWords.Contains(w));
                if (stopCount >= 5 && (double)stopCount / transWords.Count >= 0.65)
                    return true;
            }

            return false;
        }

        public static AuditSummary AuditAll(IReadOnlyList<TranslatableEntry> entries, TurkishGlossary glossary) =>
            AuditAll(entries, glossary, glossary.ActiveGameFamily);

        public static AuditSummary AuditAll(IReadOnlyList<TranslatableEntry> entries, TurkishGlossary glossary, GameFamily family)
        {
            var summary = new AuditSummary
            {
                TotalEntries = entries.Count
            };

            if (entries.Count == 0)
                return summary;

            object gate = new();
            System.Threading.Tasks.Parallel.For(
                0,
                entries.Count,
                () => new LocalAuditState(),
                (i, _, state) =>
                {
                    var entry = entries[i];
                    if (entry.Status == TranslationEntryStatus.SkippedUntouched)
                    {
                        entry.TranslatedText = entry.OriginalText;
                        entry.ErrorMessage = null;
                        state.VerifiedZeroError++;
                        return state;
                    }

                    if (entry.Status == TranslationEntryStatus.SkippedBrokenTag)
                    {
                        entry.TranslatedText = entry.OriginalText;
                        entry.QualityValidated = false;
                        entry.ErrorMessage ??= "SkippedBrokenTag: orijinal satır korunarak paket dışında bırakıldı.";
                        state.TagErrors++;
                        state.FailedKeys.Add(entry.UniqueKey);
                        return state;
                    }

                    switch (entry.Status)
                    {
                        case TranslationEntryStatus.GlossaryMatched:
                            state.GlossaryMatched++;
                            break;
                        case TranslationEntryStatus.Cached:
                            state.CacheMatched++;
                            break;
                        case TranslationEntryStatus.Translated:
                            state.OnlineTranslated++;
                            break;
                    }

                    if (!string.IsNullOrWhiteSpace(entry.OriginalText) && string.IsNullOrWhiteSpace(entry.TranslatedText) &&
                        !(entry.QualityValidated && entry.TranslatedText == " "))
                    {
                        entry.QualityValidated = false;
                        state.EmptyErrors++;
                        entry.Status = TranslationEntryStatus.Error;
                        entry.ErrorMessage = "Çeviri çıktısı boş döndü.";
                        state.FailedKeys.Add(entry.UniqueKey);
                        return state;
                    }

                    if (entry.QualityValidated)
                    {
                        entry.Status = TranslationEntryStatus.Verified;
                        entry.ErrorMessage = null;
                        state.VerifiedZeroError++;
                        return state;
                    }

                    var verdict = TranslationQualityGuard.Evaluate(entry.OriginalText, entry.TranslatedText, glossary, family,
                        out string normalized, entry.RecordType, entry.SubrecordType);
                    if (verdict == QualityVerdict.NeedsRetranslation)
                    {
                        entry.QualityValidated = false;
                        if (!TagProtector.ValidateTagParity(entry.OriginalText, entry.TranslatedText))
                        {
                            state.TagErrors++;
                            entry.Status = TranslationEntryStatus.Error;
                            entry.ErrorMessage = "Etiket/değişken eşleşmesi (<...>, $Global, %s vb.) bozuldu.";
                            state.FailedKeys.Add(entry.UniqueKey);
                            return state;
                        }

                        state.UntranslatedRemaining++;
                        entry.Status = TranslationEntryStatus.Error;
                        entry.ErrorMessage = "Bozuk/eksik, yabancı alfabe veya İngilizce kalmış çeviri tespit edildi.";
                        state.FailedKeys.Add(entry.UniqueKey);
                        return state;
                    }
                    else if (!string.Equals(normalized, entry.TranslatedText, StringComparison.Ordinal))
                    {
                        entry.TranslatedText = normalized;
                        state.RepairedCount++;
                    }

                    entry.Status = TranslationEntryStatus.Verified;
                    entry.QualityValidated = true;
                    entry.ErrorMessage = null;
                    state.VerifiedZeroError++;
                    return state;
                },
                state =>
                {
                    lock (gate)
                    {
                        summary.GlossaryMatched += state.GlossaryMatched;
                        summary.CacheMatched += state.CacheMatched;
                        summary.OnlineTranslated += state.OnlineTranslated;
                        summary.VerifiedZeroError += state.VerifiedZeroError;
                        summary.UntranslatedRemaining += state.UntranslatedRemaining;
                        summary.TagErrors += state.TagErrors;
                        summary.EmptyErrors += state.EmptyErrors;
                        summary.RepairedCount += state.RepairedCount;
                        if (state.FailedKeys.Count > 0)
                            summary.FailedKeys.AddRange(state.FailedKeys);
                    }
                });

            return summary;
        }

        private sealed class LocalAuditState
        {
            public int GlossaryMatched;
            public int CacheMatched;
            public int OnlineTranslated;
            public int VerifiedZeroError;
            public int UntranslatedRemaining;
            public int TagErrors;
            public int EmptyErrors;
            public int RepairedCount;
            public readonly List<string> FailedKeys = new();
        }
    }
}
