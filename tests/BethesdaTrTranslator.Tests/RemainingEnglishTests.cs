using System;
using System.Collections.Generic;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class RemainingEnglishTests
    {
        private static readonly HashSet<string> English = new(StringComparer.OrdinalIgnoreCase) { "maker", "keep", "listen", "battleaxe", "can" };

        [Theory]
        [InlineData("What do you have for sale?", null, true)]
        [InlineData("Staff of Ice Spikes", "Buz Dikeni Asası", true)]
        [InlineData("Whiterun", null, false)]
        [InlineData("Lydia", "Lydia", false)]
        [InlineData("Seni gördüğüme sevindim!", null, false)]
        [InlineData("Delvin'den Vex'e not", null, false)]
        [InlineData("Her zaman", null, false)]
        [InlineData("Bound Battleaxe", null, true)]
        public void EnglishLinesAreFoundButNamesAreNot(string text, string? turkish, bool expected) =>
            Assert.Equal(expected, RemainingEnglishScanner.IsEnglish(text, turkish, false, English));

        [Theory]
        [InlineData("Benden istediğin gibi Asa maker hazırladım.", "maker")]
        [InlineData("Garip bir can sıkıntısı var.", null)]
        [InlineData("Bakmak için [Keep] düğmesini kullan.", null)]
        [InlineData("<img src='x.png'>Keep çok eskiydi.", null)]
        public void LeftoverWordsInsideTurkishAreReported(string text, string? word) => Assert.Equal(word, RemainingEnglishScanner.MixedWord(text, English));

        [Theory]
        [InlineData("DB06GabriellaTopic1", "", true)]
        [InlineData("WaterDamage", "", true)]
        [InlineData("this is a test page", "QABook", true)]
        [InlineData("Water Damage", "", false)]
        [InlineData("Lydia", "HousecarlWhiterun", false)]
        public void InternalNamesAreNotCounted(string text, string editorId, bool expected) => Assert.Equal(expected, RemainingEnglishScanner.IsInternalName(text, editorId));

        [Theory]
        [InlineData("INFO:NAM1 (x)", "", "Konuşmalar")]
        [InlineData("INFO", "RNAM", "Konuşma seçenekleri")]
        [InlineData("BOOK", "DESC", "Kitaplar")]
        [InlineData("BOOK:FULL (x)", "STRINGS", "Eşyalar")]
        [InlineData("QUST", "NNAM", "Görevler")]
        public void LinesAreGroupedByWhatThePlayerSees(string record, string sub, string expected) =>
            Assert.Equal(expected, RemainingEnglishScanner.CategoryOf(new TranslatableEntry { SourceKind = TextSourceKind.EmbeddedSubrecord, RecordType = record, SubrecordType = sub }));

        [Fact]
        public void TurkishLineWithABetterTranslationInMemoryIsNotEnglish()
        {
            var turkish = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Teskin", "Etme" };
            Assert.False(RemainingEnglishScanner.IsEnglish("Teskin Etme", "Teskin Etmek", false, English, turkish));
            Assert.True(RemainingEnglishScanner.IsEnglish("Beauty Mark", "Güzellik Beni", false, English, turkish));
        }

        [Fact]
        public void PercentNeverHidesALeftoverLine()
        {
            Assert.Equal(99.9, new RemainingGroup { Total = 100000, English = 1 }.TurkishPercent);
            Assert.Equal(100, new RemainingGroup { Total = 10 }.TurkishPercent);
        }
    }
}