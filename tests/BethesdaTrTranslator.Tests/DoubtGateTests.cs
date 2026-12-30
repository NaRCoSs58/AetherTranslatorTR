using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Tests
{
    public class DoubtGateTests
    {
        [Theory]
        [InlineData("Welcome to the Commonwealth", "Commonwealth'te hoş geldin", true)]
        [InlineData("Welcome to the Commonwealth", "Birliğe hoş geldin", false)]
        [InlineData("A Deathclaw attacks", "Bir Ölümpençesi saldırıyor", false)]
        [InlineData("Visit Red Rocket", "Kızıl Roket'e uğra", false)]
        [InlineData("The Mechanist has a Sentry Bot", "Mekanist'in bir Bekçibot'u var", true)]
        [InlineData("The Mechanist is here", "Tamirci burada", false)]
        [InlineData("It costs 5 caps", "6 kapak tutar", false)]
        [InlineData("Born on 3/4/2287", "2287'de 4/3 tarihinde doğdu", true)]
        [InlineData("Chance +2.5%", "Şans %2,5 artar", true)]
        [InlineData("Hello %s, take {0}", "Merhaba, al {0}", false)]
        [InlineData("Go to <Alias=Town>", "<Alias=Town> yerine git", true)]
        [InlineData("Open the door", "Kapıyı kapat", false)]
        public void Lines(string english, string turkish, bool accepted) =>
            Assert.Equal(accepted, DoubtGate.Reason(english, turkish, GameFamily.Fallout4) == null);

        [Fact]
        public void Skyrim_Vault_Is_An_Ordinary_Word() => Assert.Null(DoubtGate.Reason("Open the Vault", "Mahzeni aç", GameFamily.Skyrim));

        [Fact]
        public void Doubtful_Mod_Line_Stays_Original_And_Is_Listed()
        {
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".tsv");
            TranslatableEntry Line(string plugin) => new() { PluginFileName = plugin, RecordType = "INFO", OriginalText = "Pay 100 caps", TranslatedText = "10 kapak öde" };
            var mod = Line("Mod.esp");
            var baseGame = Line("Fallout4.esm");
            var plugins = new[]
            {
                new DiscoveredPlugin { FileName = "Mod.esp", Category = PluginCategory.Mod },
                new DiscoveredPlugin { FileName = "Fallout4.esm", Category = PluginCategory.BaseGame }
            };
            try
            {
                Assert.Equal(1, DoubtGate.Apply(new[] { mod, baseGame }, plugins, GameFamily.Fallout4, file));
                Assert.Equal("Pay 100 caps", mod.TranslatedText);
                Assert.Equal("10 kapak öde", baseGame.TranslatedText);
                Assert.Contains("Mod.esp\tPay 100 caps\t10 kapak öde\tINFO\t", File.ReadAllText(file));
            }
            finally { File.Delete(file); }
        }

        [Fact]
        public void Character_Names_Match_Whole_Words_Only()
        {
            var names = new ProtectedNameSet(new[] { "Jun" });
            Assert.Null(DoubtGate.Reason("Junk pile", "Hurda yığını", GameFamily.Fallout4, names));
            Assert.NotNull(DoubtGate.Reason("Ask Jun now", "Haziran'a sor", GameFamily.Fallout4, names));
            Assert.Null(DoubtGate.Reason("two hundred years", "200 yıl", GameFamily.Fallout4));
        }
    }
}
