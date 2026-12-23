using System.Globalization;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Oblivion menü düğmeleri sığmalı ve anlamlı olmalı; insan çevirisi kitap düzenleri kabul edilmeli.</summary>
    public class OblivionMenuTests
    {
        private static Dictionary<string, List<string>> Menu()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "dictionaries", "gamebryo_ui_tr.txt"))) dir = dir.Parent;
            return File.ReadAllLines(Path.Combine(dir!.FullName, "dictionaries", "gamebryo_ui_tr.txt"))
                .Select(l => l.Split('\t')).Where(p => p.Length >= 3)
                .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.Select(p => p[2]).ToList());
        }

        [Theory]
        [InlineData("xml:_return", "Geri")]
        [InlineData("xml:_defaults", "Sıfırla")]
        [InlineData("xml:_takeall", "Topla")]
        [InlineData("sSkillLevelMaster", "Usta")]
        public void MenuWords_AreMeaningfulAndShort(string key, string expected) =>
            Assert.All(Menu()[key], t => Assert.Equal(expected, t));

        [Fact]
        public void SkillTerm_FollowsGame()
        {
            Assert.Equal("Yetenekler", GamebryoUiText.OblivionTerms("Beceriler"));
            Assert.Equal("Bir yetenek seç", GamebryoUiText.OblivionTerms("Bir beceri seç"));
        }

        [Fact]
        public void BookLayout_IsTrustedOnTurkishWindows_ButOtherTagsAreNot()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                Assert.True(TagProtector.TrustBookLayout(
                    "<DIV align=\"center\">The Book\r\n<IMG src=\"Book/fancy_font/t_52x61.dds\" width=52 height=61>he end",
                    "<DIV align=\"center\">Kitap<br>\r\n\r\nSon düzen denemesi"));
                // sonradan yazımı düzeltilen kitap İngilizceye geri dönmemeli
                Assert.True(TagProtector.IsEngineSafe(
                    "<DIV align=\"center\">The Book\r\n<IMG src=\"Book/fancy_font/t_52x61.dds\" width=52 height=61>he end",
                    "<DIV align=\"center\">Kitap<br>\r\n\r\nSon düzen denemesi, düzeltilmiş"));
                Assert.False(TagProtector.TrustBookLayout("Hello <Alias=Player>\r\n", "Merhaba deneme\r\n"));
                Assert.False(TagProtector.TrustBookLayout("You have %d gold\r\n", "Altının var deneme\r\n"));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }
    }
}
