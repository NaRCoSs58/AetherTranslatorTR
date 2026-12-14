using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Regression tests for the defects the first live network trial exposed (7 "broken tag" lines).</summary>
    public sealed class TagRobustnessTests
    {
        [Fact]
        public void PercentFollowedBySpaceAndWord_IsNotAFormatSpecifier()
        {
            // "% absorb" used to be read as the printf spec "% a", which split the word "absorb".
            const string text = "When equipped grants <15>% resist fire, <10>% absorb magic.";
            var m = TagProtector.Mask(text);
            Assert.Equal(2, m.Tokens.Count);
            Assert.Contains("absorb", m.MaskedText);
            Assert.True(TagProtector.ValidateTagParity(text, text.Replace("resist", "direnç")));
        }

        [Fact]
        public void PercentDirectlyAfterATag_StaysGluedToIt()
        {
            var m = TagProtector.Mask("Resist fire <15>% for a while.");
            Assert.Contains("<15>%", m.Tokens);
            Assert.False(TagProtector.ValidateTagParity("Resist <15>% fire", "Ateşe %<15> direnç"));
        }

        [Fact]
        public void LeftoverPlaceholderFragments_FailValidation()
        {
            Assert.False(TagProtector.ValidateTagParity("Grants <15>% resist.", "Verir <15>% %ZX direnç."));
            Assert.True(TagProtector.ValidateTagParity("Grants <15>% resist.", "Verir <15>% direnç."));
        }

        [Theory]
        [InlineData("Health: %d / %d")]
        [InlineData("%.0f points")]
        [InlineData("%1$s hits %2$s")]
        [InlineData("100%s")]
        public void RealFormatSpecifiers_AreStillProtected(string text)
        {
            var m = TagProtector.Mask(text);
            Assert.NotEmpty(m.Tokens);
            Assert.DoesNotContain("%", m.MaskedText);
            Assert.True(TagProtector.ValidateTagParity(text, TagProtector.Restore(m.MaskedText, m.Tokens)));
        }

        [Fact]
        public void Restore_KeepsTrailingLineBreakTokens()
        {
            const string original = "<font face=\"$HandwrittenFont\">This deed signifies ownership.\r\n\r\n";
            var m = TagProtector.Mask(original);
            string back = TagProtector.Restore("ZXT0ZX Bu senet sahipliği gösterir. ZXT1ZX ZXT2ZX", m.Tokens);
            Assert.True(TagProtector.ValidateTagParity(original, back));
            Assert.EndsWith("\r\n\r\n", back);
        }

        [Fact]
        public async Task SegmentedTranslation_KeepsEveryTag_EvenWhenTheEngineDropsPlaceholders()
        {
            const string book = "<font face='$HandwrittenFont'><font size='18'>\r\nHello there, friend.\r\n\r\nThe road is long.\r\n[pagebreak]<p align=\"center\">Chapter Two</p>\r\nGood night.";
            var engine = new PlaceholderEatingTranslator();
            string? result = await SegmentedTranslator.TranslateAsync(book, engine, names: null, CancellationToken.None);

            Assert.NotNull(result);
            Assert.True(TagProtector.ValidateTagParity(book, result!));
            Assert.Contains("TR:Hello there, friend.", result);
            Assert.Contains("TR:Chapter Two", result);
            Assert.Contains("TR:Good night.", result);
            // Only plain text segments (no tags) were sent to the engine.
            Assert.All(engine.Received, s => Assert.DoesNotContain("<", s));
            Assert.All(engine.Received, s => Assert.DoesNotContain("ZXT", s));
        }

        [Fact]
        public async Task SegmentedTranslation_ReturnsNull_WhenEngineReturnsWrongCount()
        {
            var engine = new PlaceholderEatingTranslator { DropLast = true };
            string? result = await SegmentedTranslator.TranslateAsync("<b>One.</b>\nTwo.", engine, null, CancellationToken.None);
            Assert.Null(result);
        }

        [Fact]
        public async Task SegmentedTranslation_KeepsProtectedNamesIntact()
        {
            var names = new ProtectedNameSet(new[] { "Kragrash" });
            var engine = new PlaceholderEatingTranslator();
            string? result = await SegmentedTranslator.TranslateAsync("<b>My name is Kragrash.</b>", engine, names, CancellationToken.None);
            Assert.NotNull(result);
            Assert.Contains("Kragrash", result!);
        }

        [Fact]
        public async Task SegmentedTranslation_SplitsVeryLongRuns_AndNeverSendsHugeRequests()
        {
            // 60 sentences x ~60 chars ≈ 3.6k chars of one paragraph, between two tags.
            string paragraph = string.Concat(Enumerable.Range(1, 60).Select(i => $"This is sentence number {i} of the long old tale. "));
            string book = "<font size='18'>\r\n" + paragraph.Trim() + "\r\n[pagebreak]\r\nThe end.";
            var engine = new PlaceholderEatingTranslator();
            string? result = await SegmentedTranslator.TranslateAsync(book, engine, null, CancellationToken.None);

            Assert.NotNull(result);
            Assert.True(TagProtector.ValidateTagParity(book, result!));
            Assert.All(engine.Received, s => Assert.True(s.Length <= SegmentedTranslator.MaxPieceChars, $"piece of {s.Length} chars"));
            Assert.All(engine.BatchSizes, n => Assert.True(n <= 40));
            Assert.Contains("TR:This is sentence number 1 of", result);
            Assert.Contains("sentence number 60 of the long old tale.", result);
            Assert.Contains("TR:The end.", result);
        }

        [Fact]
        public void SplitIntoPieces_HandlesTextWithoutSentenceBoundaries()
        {
            string blob = string.Join(" ", Enumerable.Repeat("word", 600)); // 2999 chars, no punctuation
            var pieces = SegmentedTranslator.SplitIntoPieces(blob);
            Assert.All(pieces, p => Assert.InRange(p.Length, 1, SegmentedTranslator.MaxPieceChars));
            Assert.Equal(blob, string.Join(" ", pieces));
        }

        [Theory]
        [InlineData(2400, false)]
        [InlineData(2600, true)]
        [InlineData(14000, true)]
        public void LongTexts_AreSegmentedUpFront(int length, bool expected) =>
            Assert.Equal(expected, SegmentedTranslator.ShouldSegmentUpFront(new string('a', length)));

        private sealed class PlaceholderEatingTranslator : IOnlineTranslator
        {
            public TranslationEngineMode EngineMode { get; set; }
            public bool DropLast { get; set; }
            public List<string> Received { get; } = new();
            public List<int> BatchSizes { get; } = new();
            public Task<bool> CheckInternetAsync(CancellationToken ct = default) => Task.FromResult(true);
            public Task<string> TranslateAsync(string t, CancellationToken ct = default) => Task.FromResult("TR:" + t);
            public Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
            {
                Received.AddRange(texts);
                BatchSizes.Add(texts.Count);
                var list = texts.Select(t => "TR:" + t).ToList();
                if (DropLast && list.Count > 0) list.RemoveAt(list.Count - 1);
                return Task.FromResult(list);
            }
        }
    }
}
