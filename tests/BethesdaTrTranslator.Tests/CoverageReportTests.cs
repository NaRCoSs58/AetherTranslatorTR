using System;
using System.IO;
using System.Text.Json;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class CoverageReportTests
    {
        private static TranslatableEntry E(TextSourceKind kind, string recordType, string original, string translated,
            TranslationEntryStatus status, TranslationSkipReason reason = TranslationSkipReason.None) => new()
        {
            UniqueKey = Guid.NewGuid().ToString("N"),
            SourceKind = kind,
            RecordType = recordType,
            OriginalText = original,
            TranslatedText = translated,
            Status = status,
            SkipReason = reason
        };

        [Fact]
        public void BuildsOutcomeCountsPerSourceAndRecordType()
        {
            var entries = new[]
            {
                E(TextSourceKind.StringsFile, "WEAP:FULL (IronSword)", "Iron Sword", "Demir Kılıç", TranslationEntryStatus.Verified),
                E(TextSourceKind.StringsFile, "NPC_:FULL (Hadvar)", "Hadvar", "Hadvar", TranslationEntryStatus.SkippedUntouched, TranslationSkipReason.ProtectedCharacterName),
                E(TextSourceKind.StringsFile, "LCTN:FULL (Helgen)", "Helgen", "Helgen", TranslationEntryStatus.Verified),
                E(TextSourceKind.StringsFile, "STRINGS", "meshes\\x.nif", "meshes\\x.nif", TranslationEntryStatus.SkippedUntouched, TranslationSkipReason.CodeOrTechnical),
                E(TextSourceKind.IlStringsFile, "INFO:NAM1 (Greeting)", "Fus Ro Dah", "Fus Ro Dah", TranslationEntryStatus.SkippedUntouched, TranslationSkipReason.DragonOrNonEnglish),
                E(TextSourceKind.DlStringsFile, "BOOK:DESC (Book1)", "Text <b>x</b>", "Text <b>x</b>", TranslationEntryStatus.SkippedBrokenTag),
                E(TextSourceKind.EmbeddedSubrecord, "MESG", "Hello there", "", TranslationEntryStatus.Error),
                E(TextSourceKind.InterfaceText, "INTERFACE", "Quit", "Çık", TranslationEntryStatus.Verified)
            };

            var r = CoverageReportBuilder.Build(entries);

            Assert.Equal(8, r.Total.Total);
            Assert.Equal(2, r.Total.Translated);
            Assert.Equal(1, r.Total.VerifiedUnchanged);
            Assert.Equal(1, r.Total.ProtectedCharacterNames);
            Assert.Equal(1, r.Total.SkippedTechnical);
            Assert.Equal(1, r.Total.SkippedDragonOrNonEnglish);
            Assert.Equal(1, r.Total.BrokenTag);
            Assert.Equal(1, r.Total.Failed);

            Assert.Equal(4, r.BySource["STRINGS"].Total);
            Assert.Equal(1, r.BySource["ILSTRINGS"].Total);
            Assert.Equal(1, r.BySource["DLSTRINGS"].Total);
            Assert.Equal(1, r.BySource["EMBEDDED"].Total);
            Assert.Equal(1, r.BySource["INTERFACE"].Total);

            Assert.Equal(1, r.ByRecordType["WEAP"].Translated);
            Assert.Equal(1, r.ByRecordType["NPC_"].ProtectedCharacterNames);
            Assert.Equal(1, r.ByRecordType[TranslationCoverageReport.UnmappedRecordLabel].SkippedTechnical);
            Assert.Equal(1, r.ByRecordType["MESG"].Failed);

            // Translatable denominator excludes protected names, dragon/non-English and technical skips: 8 - 3 = 5.
            Assert.Equal(5, r.Total.TranslatableTotal);
            Assert.Equal(60.0, r.Total.TranslatableCoveragePercent, 1); // (2 translated + 1 verified-unchanged) / 5

            Assert.Contains(r.Samples[nameof(TranslationSkipReason.CodeOrTechnical)], s => s.Original == "meshes\\x.nif");
            Assert.Contains(r.Samples["Failed"], s => s.Original == "Hello there");
            Assert.Contains(r.Samples["VerifiedUnchanged"], s => s.Original == "Helgen");
        }

        [Fact]
        public void SamplesAreCappedPerCategory()
        {
            var entries = new TranslatableEntry[TranslationCoverageReport.MaxSamplesPerCategory + 10];
            for (int i = 0; i < entries.Length; i++)
                entries[i] = E(TextSourceKind.StringsFile, "STRINGS", $"path{i}.dds", $"path{i}.dds",
                    TranslationEntryStatus.SkippedUntouched, TranslationSkipReason.CodeOrTechnical);

            var r = CoverageReportBuilder.Build(entries);

            Assert.Equal(entries.Length, r.Total.SkippedTechnical);
            Assert.Equal(TranslationCoverageReport.MaxSamplesPerCategory, r.Samples[nameof(TranslationSkipReason.CodeOrTechnical)].Count);
        }

        [Fact]
        public void SaveWritesReadableJsonUnderCoverageReports()
        {
            string root = Path.Combine(Path.GetTempPath(), $"Coverage_{Guid.NewGuid():N}");
            try
            {
                var r = CoverageReportBuilder.Build(new[]
                {
                    E(TextSourceKind.StringsFile, "WEAP:FULL (X)", "Iron Sword", "Demir Kılıç", TranslationEntryStatus.Verified)
                });

                string path = TranslationCoverageReport.Save(r, root, "Skyrim SE");

                Assert.StartsWith(Path.Combine(root, "CoverageReports"), path);
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                Assert.Equal(1, doc.RootElement.GetProperty("Total").GetProperty("Translated").GetInt32());
                Assert.Equal("Skyrim SE", doc.RootElement.GetProperty("GameLabel").GetString());
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }
    }
}
