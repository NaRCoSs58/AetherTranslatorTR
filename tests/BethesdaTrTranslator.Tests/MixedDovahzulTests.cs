using System.Linq;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class MixedDovahzulTests
    {
        [Fact]
        public void MixedLineKeepsStrongDovahzulWords()
        {
            var w = ContentAnalyzer.CollectMixedDovahzulWords("Kruziikrel! Relonikiv! Now!");
            Assert.Equal(new[] { "Kruziikrel", "Relonikiv" }, w.ToArray());
        }

        [Fact]
        public void PureDragonSpeechAndPlainEnglishYieldNothing()
        {
            Assert.Empty(ContentAnalyzer.CollectMixedDovahzulWords("Kruziikrel Dovahkiin Fus"));
            Assert.Empty(ContentAnalyzer.CollectMixedDovahzulWords("Go on. Grind the wheat now."));
        }

        [Fact]
        public void ProtectedWordSurvivesMasking()
        {
            var names = new ProtectedNameSet(ContentAnalyzer.CollectMixedDovahzulWords("Kruziikrel! Relonikiv! Now!"));
            var masked = TagProtector.Mask("Now bow to Kruziikrel, mortal.", names);
            Assert.DoesNotContain("Kruziikrel", masked.MaskedText);
            Assert.Equal("Now bow to Kruziikrel, mortal.", TagProtector.Restore(masked.MaskedText, masked.Tokens));
        }
    }
}

