using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public class TranslationRuleTests
{
    [Theory]
    [InlineData("<Say nothing.>", "Say nothing.")]
    [InlineData("<Log Off>", "Log Off")]
    [InlineData("<Donate 100 caps.>", "Donate 100 caps.")]
    public void BracketedPlayerOptionsAreUnwrapped(string src, string inner)
    {
        Assert.True(TranslationPipeline.TryUnwrapBracketedOption(src, out string got));
        Assert.Equal(inner, got);
    }

    [Theory]
    [InlineData("<Alias=Player>")]
    [InlineData("<br>")]
    [InlineData("<Follow Protocol::Wait>")]
    [InlineData("< Debug: Ulysses high level topics, do not translate. >")]
    [InlineData("Plain text")]
    public void TagsAndDebugNotesStayUntouched(string src) =>
        Assert.False(TranslationPipeline.TryUnwrapBracketedOption(src, out _));

    [Fact]
    public void EngineEchoOfEnglishSentenceIsRejected()
    {
        Assert.True(TranslationPipeline.IsUntranslatedEcho("You've been unconscious for a few days.", "You've been unconscious for a few days."));
        Assert.False(TranslationPipeline.IsUntranslatedEcho("Ivarstead Vilemyr Inn", "Ivarstead Vilemyr Inn"));
        Assert.False(TranslationPipeline.IsUntranslatedEcho("Wait.", "Bekle."));
    }

    [Fact]
    public void GenericTitlesAreNotProtectedNames()
    {
        Assert.True(CharacterNameGuard.IsGenericTitle("NCR Ranger"));
        Assert.True(CharacterNameGuard.IsGenericTitle("Dead Yangtze Camp Survivor"));
        Assert.False(CharacterNameGuard.IsGenericTitle("Joshua Graham"));
        Assert.False(CharacterNameGuard.IsGenericTitle("Colonel Royez"));
    }

    [Fact]
    public void ShortInfinitiveWithPeriodBecomesImperative()
    {
        Assert.True(ShortLineRepair.TryFix("Wait.", "Beklemek.", out string fixedTr));
        Assert.Equal("Bekle.", fixedTr);
    }
}
