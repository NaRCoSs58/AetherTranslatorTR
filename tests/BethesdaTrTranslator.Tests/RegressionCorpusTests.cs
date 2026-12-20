using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Denetimde bulunan gerçek sorunlu satırlar: kalite kapısı ve önbellek kapısı regresyon korpusu.</summary>
    public sealed class RegressionCorpusTests
    {
        private static QualityVerdict Eval(string src, string tr, out string norm) =>
            TranslationQualityGuard.Evaluate(src, tr, new TurkishGlossary(), GameFamily.Skyrim, out norm);

        [Fact]
        public void ActivateToken_Preserved_IsCacheSafe()
        {
            Assert.True(TranslationPipeline.IsCacheSafe("Press [Activate] to open the door.", "Kapıyı açmak için [Activate] tuşuna bas."));
        }

        [Fact]
        public void ActivateToken_TranslatedAway_IsRejectedFromCache()
        {
            Assert.False(TranslationPipeline.IsCacheSafe("Press [Activate] to open the door.", "Kapıyı açmak için [Etkinleştir] tuşuna bas."));
        }

        [Fact]
        public void AliasTag_Preserved_IsCacheSafe()
        {
            Assert.True(TranslationPipeline.IsCacheSafe("Deliver this to <Alias=Courier>.", "Bunu <Alias=Courier> kişisine teslim et."));
        }

        [Fact]
        public void AliasTag_Translated_IsRejectedFromCache()
        {
            Assert.False(TranslationPipeline.IsCacheSafe("Deliver this to <Alias=Courier>.", "Bunu <Alias=Kurye> kişisine teslim et."));
        }

        [Fact]
        public void AsciiTurkishSource_IsKeptVerbatim()
        {
            const string src = "Elbette. Iste 25 altin.";
            Assert.Equal(QualityVerdict.Clean, Eval(src, "Of course. Here is 25 gold.", out string norm));
            Assert.Equal(src, norm);
            Assert.True(TranslationPipeline.IsCacheSafe(src, src));
            Assert.False(TranslationPipeline.IsCacheSafe(src, "Of course. Here is 25 gold."));
        }

        [Fact]
        public void MixedLanguageTranslation_IsRejected()
        {
            const string src = "I understand. Walk with the All-Maker, Dragonborn.";
            const string tr = "Anladım. Walk with the All-Maker, Ejderdoğan.";
            Assert.Equal(QualityVerdict.NeedsRetranslation, Eval(src, tr, out _));
            Assert.False(TranslationPipeline.IsCacheSafe(src, tr));
        }

        [Fact]
        public void StatementTurnedIntoQuestion_IsRejected()
        {
            Assert.Equal(QualityVerdict.NeedsRetranslation, Eval("500 gold.", "500 altın mı?", out _));
            Assert.False(TranslationPipeline.IsCacheSafe("500 gold.", "500 altın mı?"));
        }

        [Fact]
        public void ProperNameEcho_CurrentBehavior_IsCacheSafe()
        {
            // Özel ad yankısı ("Ruin's Edge") önbellek kapısından geçer; yankı tespiti ayrı (IsUntranslatedEcho) yapılır.
            Assert.True(TranslationPipeline.IsCacheSafe("Ruin's Edge", "Ruin's Edge"));
        }
    }
}
