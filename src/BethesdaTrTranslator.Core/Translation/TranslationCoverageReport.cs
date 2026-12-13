using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>Outcome counts for one slice of the extracted text (whole run, one source kind, or one record type).</summary>
    public sealed class CoverageBucket
    {
        public int Total { get; set; }
        /// <summary>Verified and different from the English source.</summary>
        public int Translated { get; set; }
        /// <summary>Verified but identical to the source (place names, numbers, already-Turkish lines).</summary>
        public int VerifiedUnchanged { get; set; }
        public int ProtectedCharacterNames { get; set; }
        public int SkippedDragonOrNonEnglish { get; set; }
        public int SkippedTechnical { get; set; }
        public int BrokenTag { get; set; }
        /// <summary>Error, Pending or any other unresolved state.</summary>
        public int Failed { get; set; }

        /// <summary>Lines that are expected to end up in Turkish.</summary>
        public int TranslatableTotal => Total - ProtectedCharacterNames - SkippedDragonOrNonEnglish - SkippedTechnical;

        public double TranslatableCoveragePercent => TranslatableTotal <= 0
            ? 100.0
            : Math.Round((Translated + VerifiedUnchanged) * 100.0 / TranslatableTotal, 2);
    }

    public sealed class CoverageSample
    {
        public string UniqueKey { get; init; } = string.Empty;
        public string RecordType { get; init; } = string.Empty;
        public string Original { get; init; } = string.Empty;
        public string? Message { get; init; }
    }

    /// <summary>
    /// Evidence for "how Turkish is the patch": every extracted line is counted exactly once, per source kind
    /// (STRINGS / DLSTRINGS / ILSTRINGS / EMBEDDED / INTERFACE) and per record type, with capped samples of every
    /// non-translated category so skipped text can be inspected instead of assumed.
    /// </summary>
    public sealed class TranslationCoverageReport
    {
        public const string UnmappedRecordLabel = "(eşleşmemiş)";
        public const int MaxSamplesPerCategory = 50;

        public string GameLabel { get; set; } = string.Empty;
        public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
        public CoverageBucket Total { get; set; } = new();
        public SortedDictionary<string, CoverageBucket> BySource { get; set; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, CoverageBucket> ByRecordType { get; set; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, List<CoverageSample>> Samples { get; set; } = new(StringComparer.Ordinal);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

        /// <summary>Writes the report to &lt;root&gt;\CoverageReports\kapsam_&lt;game&gt;_&lt;utc&gt;.json and returns the path.</summary>
        public static string Save(TranslationCoverageReport report, string root, string gameLabel)
        {
            report.GameLabel = gameLabel;
            string dir = Path.Combine(root, "CoverageReports");
            Directory.CreateDirectory(dir);
            string safeGame = new string(gameLabel.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            string path = Path.Combine(dir, $"kapsam_{safeGame}_{report.GeneratedAtUtc:yyyyMMdd_HHmmss}.json");
            File.WriteAllText(path, report.ToJson(), new UTF8Encoding(false));
            return path;
        }
    }

    public static class CoverageReportBuilder
    {
        private enum Outcome { Translated, VerifiedUnchanged, ProtectedName, Dragon, Technical, BrokenTag, Failed }

        public static TranslationCoverageReport Build(IReadOnlyList<TranslatableEntry> entries)
        {
            var report = new TranslationCoverageReport();
            foreach (var e in entries)
            {
                Outcome outcome = Classify(e);
                Add(report.Total, outcome);
                Add(GetBucket(report.BySource, SourceLabel(e.SourceKind)), outcome);
                Add(GetBucket(report.ByRecordType, RecordLabel(e.RecordType)), outcome);

                string? sampleKey = SampleKey(outcome);
                if (sampleKey == null) continue;
                if (!report.Samples.TryGetValue(sampleKey, out var list))
                    report.Samples[sampleKey] = list = new List<CoverageSample>();
                if (list.Count < TranslationCoverageReport.MaxSamplesPerCategory)
                {
                    list.Add(new CoverageSample
                    {
                        UniqueKey = e.UniqueKey,
                        RecordType = e.RecordType,
                        Original = e.OriginalText,
                        Message = e.ErrorMessage
                    });
                }
            }
            return report;
        }

        private static Outcome Classify(TranslatableEntry e)
        {
            switch (e.SkipReason)
            {
                case TranslationSkipReason.ProtectedCharacterName: return Outcome.ProtectedName;
                case TranslationSkipReason.DragonOrNonEnglish: return Outcome.Dragon;
                case TranslationSkipReason.CodeOrTechnical: return Outcome.Technical;
            }

            if (e.Status == TranslationEntryStatus.SkippedBrokenTag)
                return Outcome.BrokenTag;

            if (e.Status == TranslationEntryStatus.Verified)
            {
                return string.Equals(e.OriginalText?.Trim(), e.TranslatedText?.Trim(), StringComparison.Ordinal)
                    ? Outcome.VerifiedUnchanged
                    : Outcome.Translated;
            }

            return Outcome.Failed;
        }

        private static void Add(CoverageBucket b, Outcome o)
        {
            b.Total++;
            switch (o)
            {
                case Outcome.Translated: b.Translated++; break;
                case Outcome.VerifiedUnchanged: b.VerifiedUnchanged++; break;
                case Outcome.ProtectedName: b.ProtectedCharacterNames++; break;
                case Outcome.Dragon: b.SkippedDragonOrNonEnglish++; break;
                case Outcome.Technical: b.SkippedTechnical++; break;
                case Outcome.BrokenTag: b.BrokenTag++; break;
                default: b.Failed++; break;
            }
        }

        private static string? SampleKey(Outcome o) => o switch
        {
            Outcome.Translated => null,
            Outcome.ProtectedName => nameof(TranslationSkipReason.ProtectedCharacterName),
            Outcome.Dragon => nameof(TranslationSkipReason.DragonOrNonEnglish),
            Outcome.Technical => nameof(TranslationSkipReason.CodeOrTechnical),
            Outcome.VerifiedUnchanged => "VerifiedUnchanged",
            Outcome.BrokenTag => "BrokenTag",
            _ => "Failed"
        };

        private static CoverageBucket GetBucket(SortedDictionary<string, CoverageBucket> map, string key)
        {
            if (!map.TryGetValue(key, out var b))
                map[key] = b = new CoverageBucket();
            return b;
        }

        private static string SourceLabel(TextSourceKind kind) => kind switch
        {
            TextSourceKind.StringsFile => "STRINGS",
            TextSourceKind.DlStringsFile => "DLSTRINGS",
            TextSourceKind.IlStringsFile => "ILSTRINGS",
            TextSourceKind.InterfaceText => "INTERFACE",
            TextSourceKind.EmbeddedSubrecord => "EMBEDDED",
            TextSourceKind.PapyrusScript => "PAPYRUS",
            _ => kind.ToString().ToUpperInvariant()
        };

        /// <summary>
        /// Localized entries carry "NPC_:FULL (EditorId)"; embedded entries carry "NPC_"; localized strings with
        /// no referencing record carry the bare extension ("STRINGS" / "DLSTRINGS" / "ILSTRINGS").
        /// </summary>
        private static string RecordLabel(string recordType)
        {
            if (string.IsNullOrWhiteSpace(recordType))
                return TranslationCoverageReport.UnmappedRecordLabel;
            string head = recordType.Split(':', ' ')[0];
            return head is "STRINGS" or "DLSTRINGS" or "ILSTRINGS"
                ? TranslationCoverageReport.UnmappedRecordLabel
                : head;
        }
    }
}
