using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ForbiddenTranslationTests
    {
        [Theory]
        [InlineData("İngiliz Milletler Topluluğu'nda", true)]
        [InlineData("Massachusetts Uluslar Topluluğu", true)]
        [InlineData("İNGİLİZ MİLLETLER TOPLULUĞU", true)]
        [InlineData("Commonwealth'te", false)]
        public void Banned_Commonwealth_forms_are_caught(string text, bool banned)
        {
            Assert.Equal(banned, ForbiddenTranslations.Found(Encoding.UTF8.GetBytes(text), GameType.Fallout4));
            Assert.False(ForbiddenTranslations.Found(Encoding.UTF8.GetBytes(text), GameType.SkyrimSE));
        }
    }
}
