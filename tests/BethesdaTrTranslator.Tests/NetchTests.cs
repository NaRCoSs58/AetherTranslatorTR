using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Tests;

public class NetchTests
{
    [Theory]
    [InlineData("Netch Leather Armor", "Çıban Derisi Zırhı", "Netch Derisi Zırhı")]
    [InlineData("The Retching Netch", "Öğüren Çıban", "Öğüren Netch")]
    public void Netch_IsNotABoil(string english, string bad, string good) =>
        Assert.Equal(good, SenseRepair.Apply(english, bad, GameFamily.Skyrim));

    [Fact]
    public void Suffixes_AreCarriedOver()
    {
        string fixedText = SenseRepair.Apply("Hunt the netches.", "Çıbanları avla; çıbanın derisini, çıbandan ve çıbana bak.", GameFamily.Skyrim);
        Assert.DoesNotContain("ıban", fixedText);
        Assert.StartsWith("Netchleri avla; Netchin derisini, Netchte", fixedText);
    }
}
