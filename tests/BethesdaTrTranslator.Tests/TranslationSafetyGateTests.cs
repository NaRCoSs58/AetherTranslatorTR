using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class TranslationSafetyGateTests
    {
        private static QualityVerdict Eval(string src, string tr, out string outText) =>
            TranslationQualityGuard.Evaluate(src, tr, new TurkishGlossary(), out outText);

        [Theory]
        [InlineData("Press [Activate] to open.", "Açmak için [Activate] tuşuna bas.")]
        [InlineData("Hold [Sprint] and [Jump].", "[Sprint] tuşunu basılı tut ve [Jump] yap.")]
        [InlineData("[SURV=Hunger] You feel hungry.", "[SURV=Hunger] Acıktın.")]
        public void KeyPlaceholders_AreMaskedAndKept(string src, string tr)
        {
            var masked = TagProtector.Mask(src);
            Assert.DoesNotContain("[", masked.MaskedText);
            Assert.True(TagProtector.ValidateTagParity(src, tr));
        }

        [Theory]
        [InlineData("Press [Activate] to open.", "Açmak için [Etkinleştir] tuşuna bas.")]
        [InlineData("[SURV=Hunger] You feel hungry.", "[SURV=Açlık] Acıktın.")]
        [InlineData("Take <Alias=Item> to %d people.", "<Alias=Eşya> öğesini %d kişiye götür.")]
        [InlineData("You have $Gold coins.", "Altın paran var.")]
        public void AlteredTokens_AreRejected(string src, string tr)
        {
            Assert.Equal(QualityVerdict.NeedsRetranslation, Eval(src, tr, out _));
            Assert.False(TranslationPipeline.IsCacheSafe(src, tr));
        }

        [Theory]
        [InlineData("Elbette. Iste 25 altin.")]
        [InlineData("Satilik arazi hakkinda Jarl ile konusun.")]
        [InlineData("Ben... bunu düsünmemistim.")]
        [InlineData("Şimdi gitmeliyiz.")]
        public void TurkishSource_IsKeptAsIs(string src)
        {
            Assert.True(TurkishTextHeuristics.LooksTurkish(src));
            Assert.Equal(QualityVerdict.Clean, Eval(src, "Of course. Here is 25 gold.", out string outText));
            Assert.Equal(src, outText);
            Assert.False(TranslationPipeline.IsCacheSafe(src, "Of course. Here is 25 gold."));
        }

        [Theory]
        [InlineData("Of course. Here is 25 gold.")]
        [InlineData("I hadn't thought of that.")]
        [InlineData("Ben and Ulfric Stormcloak went to Windhelm.")]
        [InlineData("Talk to the Jarl about the land for sale.")]
        [InlineData("Iron Sword")]
        public void EnglishSource_NotDetectedAsTurkish(string src) =>
            Assert.False(TurkishTextHeuristics.LooksTurkish(src));

        [Fact]
        public void MixedLanguageOutput_NeedsRetranslation()
        {
            const string src = "I understand. Walk with the All-Maker, Dragonborn.";
            const string tr = "Anladım. Walk with the All-Maker, Ejderdoğan.";
            Assert.True(TurkishTextHeuristics.HasMixedEnglishClause(tr));
            Assert.Equal(QualityVerdict.NeedsRetranslation, Eval(src, tr, out _));
            Assert.False(TranslationPipeline.IsCacheSafe(src, tr));
        }

        [Theory]
        [InlineData("Ulfric Stormcloak'a git ve Windhelm'de onu bul.")]
        [InlineData("Ejderdoğan, Whiterun kapısında bekliyor.")]
        public void ProperNamesInTurkish_AreNotMixed(string tr) =>
            Assert.False(TurkishTextHeuristics.HasMixedEnglishClause(tr));

        [Fact]
        public void StatementTurnedIntoQuestion_NeedsRetranslation()
        {
            const string src = "You should talk to the Jarl.";
            Assert.Equal(QualityVerdict.NeedsRetranslation, Eval(src, "Jarl ile konuşmalısın?", out _));
            Assert.NotEqual(QualityVerdict.NeedsRetranslation, Eval(src, "Jarl ile konuşmalısın.", out _));
            Assert.False(TranslationPipeline.IsCacheSafe(src, "Jarl ile konuşmalısın?"));
        }

        [Fact]
        public void BracketedOptionUnwrap_StillWorks()
        {
            Assert.True(TranslationPipeline.TryUnwrapBracketedOption("<Tell me about the war>", out string inner));
            Assert.Equal("Tell me about the war", inner);
        }
    }
}
