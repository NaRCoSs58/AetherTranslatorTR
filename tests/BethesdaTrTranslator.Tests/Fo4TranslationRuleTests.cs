using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class Fo4TranslationRuleTests
    {
        [Theory]
        [InlineData("Talk to <Alias=Preston> about <Global=Settlers>.")]
        [InlineData("Press [PIP-BOY] to open S.P.E.C.I.A.L. and V.A.T.S.")]
        [InlineData("Deal %0.0f damage<br>in %d turns")]
        [InlineData("<font color='#ff0000'>Legendary</font> item\\nCaps: %s")]
        public void MaskRestore_RoundTripsExactly(string text)
        {
            var p = TagProtector.Mask(text);
            string restored = TagProtector.Restore(p.MaskedText, p.Tokens);
            foreach (var t in p.Tokens)
                Assert.Contains(t, restored);
            Assert.True(TagProtector.ValidateTagParity(text, restored));
        }

        [Fact]
        public void Acronyms_AreProtected()
        {
            var p = TagProtector.Mask("Your S.P.E.C.I.A.L. stats");
            Assert.DoesNotContain("S.P.E.C.I.A.L.", p.MaskedText);
            Assert.Contains("S.P.E.C.I.A.L.", p.Tokens);
        }

        [Fact]
        public void AliasChange_FailsEngineSafety()
        {
            Assert.False(TagProtector.IsEngineSafe("Find <Alias=Nick>.", "Bul <Alias=Nick Valentine>."));
            Assert.True(TagProtector.IsEngineSafe("Find <Alias=Nick>.", "<Alias=Nick> kisisini bul."));
        }

        [Fact]
        public void Fo4Glossary_UsesNaturalTurkish()
        {
            var g = new TurkishGlossary();
            g.LoadEmbeddedForFamily(BethesdaTrTranslator.Core.Models.GameFamily.Fallout4);
            Assert.True(g.TryExactMatch("Brotherhood of Steel", out var b));
            Assert.Equal("Çelik Kardeşliği", b);
            Assert.True(g.TryExactMatch("Caps", out var c));
            Assert.Equal("Kapak", c);
            Assert.True(g.TryExactMatch("Settlement", out var s));
            Assert.Equal("Yerleşim", s);
            Assert.True(g.TryExactMatch("Institute", out var i));
            Assert.Equal("Enstitü", i);
        }

        [Fact]
        public void Auditor_FlagsUntranslatedFo4Line()
        {
            var g = new TurkishGlossary();
            g.LoadEmbeddedForFamily(BethesdaTrTranslator.Core.Models.GameFamily.Fallout4);
            Assert.True(TranslationAuditor.LooksUntranslatedEnglish("Build a settlement", "Build a settlement", g));
            Assert.False(TranslationAuditor.LooksUntranslatedEnglish("Pip-Boy", "Pip-Boy", g));
        }
    }
}
