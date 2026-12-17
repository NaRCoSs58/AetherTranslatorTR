using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModUiLabelsTests
    {
        private static TranslatableEntry Ui(string text, string file) => new()
        {
            SourceKind = TextSourceKind.InterfaceText,
            StringsFilePathInOutput = file,
            OriginalText = text,
            RecordType = "INTERFACE"
        };

        [Theory]
        [InlineData("ARM", "ZRH")]
        [InlineData("DAM", "HSR")]
        [InlineData("Light", "Hafif")]
        [InlineData("Spell", "Büyü")]
        [InlineData("WEAPONS", "SİLAHLAR")]
        [InlineData("d", "g")]
        [InlineData("m", "dk")]
        public void ModInterfaceLabels_UseCuratedTurkish(string en, string tr)
        {
            Assert.True(ModUiLabels.TryGet(Ui(en, @"interface\translations\skyui_se_english.txt"), out string got));
            Assert.Equal(tr, got);
        }

        [Fact]
        public void BaseGameTranslateFile_IsNotAffected()
        {
            Assert.False(ModUiLabels.TryGet(Ui("Spell", @"interface\translate_english.txt"), out _));
            Assert.False(ModUiLabels.IsTimeUnit(Ui("d", @"interface\translate_english.txt")));
        }

        [Fact]
        public void ContentAnalyzer_KeepsSingleLetterTimeUnitsOfModsOnly()
        {
            var mod = Ui("h", @"interface\translations\skyui_se_english.txt");
            var vanilla = Ui("E", @"interface\translate_english.txt");
            Assert.Equal(ContentDisposition.Translate, ContentAnalyzer.Classify(mod, true, GameFamily.Skyrim));
            Assert.Equal(ContentDisposition.SkipCodeOrTechnical, ContentAnalyzer.Classify(vanilla, true, GameFamily.Skyrim));
        }

        [Fact]
        public void LiteralNewlineMarkers_DoNotGainSpaces()
        {
            var g = new TurkishGlossary();
            string r = g.ApplyPostTranslationConsistency("Hello\\nDefault: {}", "Merhaba \\n Varsayılan: {}", GameFamily.Skyrim);
            Assert.Equal("Merhaba\\nVarsayılan: {}", r);
        }
    }
}