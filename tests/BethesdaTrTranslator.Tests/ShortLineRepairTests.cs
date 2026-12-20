using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ShortLineRepairTests
    {
        [Theory]
        [InlineData("Ask", "Sormak", "Sor")]
        [InlineData("Refuse", "Reddetmek", "Reddet")]
        [InlineData("Take bribe", "Rüşvet almak", "Rüşvet al")]
        [InlineData("FALLOUT 4", "DÖKÜM 4", "FALLOUT 4")]
        public void Fixes(string en, string tr, string expected)
        {
            Assert.True(ShortLineRepair.TryFix(en, tr, out string fixedTr));
            Assert.Equal(expected, fixedTr);
        }

        [Theory]
        [InlineData("Saving humanity", "İnsanlığı kurtarmak")]
        [InlineData("Bread", "Ekmek")]
        [InlineData("Cream", "Kaymak")]
        [InlineData("Where are you going?", "Nereye gidiyorsun?")]
        public void LeavesAlone(string en, string tr)
        {
            Assert.False(ShortLineRepair.TryFix(en, tr, out _));
        }
    }
}
