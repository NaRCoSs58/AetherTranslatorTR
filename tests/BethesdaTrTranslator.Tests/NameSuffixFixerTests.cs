using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class NameSuffixFixerTests
    {
        [Theory]
        [InlineData("Caesar'nin Lejyonu", "Caesar'ın Lejyonu")]
        [InlineData("Benny'i bul", "Benny'yi bul")]
        [InlineData("NCR'ın askerleri", "NCR'nin askerleri")]
        [InlineData("Vegas'daki kumarhane", "Vegas'taki kumarhane")]
        [InlineData("Vegas'dakilerin", "Vegas'takilerin")]
        [InlineData("Novac'dan gel", "Novac'tan gel")]
        [InlineData("Sığınak 3'de", "Sığınak 3'te")]
        [InlineData("Sığınak 11'in", "Sığınak 11'in")]
        [InlineData("Sığınak 22'in kapısı", "Sığınak 22'nin kapısı")]
        [InlineData("2077'den, 40'ı, 100'ü, 1.000'i", "2077'den, 40'ı, 100'ü, 1.000'i")]
        [InlineData("House'ın", "House'un")]
        [InlineData("Gomorrah'de", "Gomorrah'ta")]
        public void SuffixFollowsPronunciation(string before, string after) => Assert.Equal(after, NameSuffixFixer.Fix(before));

        [Theory]
        [InlineData("Whiterun'nin")]
        [InlineData("Saat 9.00'de")]
        [InlineData("Caesar'cığım")]
        [InlineData("I'll be there, Benny's here")]
        [InlineData("5'inci, 1800'lü")]
        public void UnknownNamesAndSuffixesStay(string text) => Assert.Equal(text, NameSuffixFixer.Fix(text));

        [Theory]
        [InlineData("<Say nothing.>", "<Hiçbir şey söyleme.>")]
        [InlineData("<Attack>", "<Saldır>")]
        public void PlayerChoicesInAngleBracketsAreTranslated(string english, string turkish)
        {
            Assert.True(ModUiLabels.TryGetName(english, out string tr));
            Assert.Equal(turkish, tr);
            Assert.True(TagProtector.IsEngineSafe(english, tr));
        }

        [Theory]
        [InlineData("<Alias=Vampire>", "<Alias=vampir>")]
        [InlineData("<mag>", "<büyü>")]
        [InlineData("<Global=Foo Bar>", "<Küresel=Foo Bar>")]
        public void EngineTagsStayProtected(string english, string turkish) => Assert.False(TagProtector.IsEngineSafe(english, turkish));

        [Theory]
        [InlineData("Our former Elder, Elijah", "Eski Mürverimiz Elijah", "Eski Kıdemlimiz Elijah")]
        [InlineData("the Elder's hands", "Mürver'in eline", "Kıdemlinin eline")]
        [InlineData("talk with the other Elders", "diğer Mürverlerle konuş", "diğer Kıdemlilerle konuş")]
        [InlineData("The Followers of the Apocalypse asked", "Kıyametin Followers'i istedi", "Kıyametin Takipçileri istedi")]
        [InlineData("the White Glove Society", "White Eldiven Topluluğuna katıl", "Beyaz Eldiven Topluluğuna katıl")]
        [InlineData("the assistance of the Followers", "Followers'in yardımı", "Takipçilerin yardımı")]
        [InlineData("Talk to Major Knight", "Major Knight ile konuş", "Binbaşı Knight ile konuş")]
        [InlineData("Private Jake", "Er Private Jake", "Er Jake")]
        [InlineData("at Camp Forlorn Hope", "Camp Umutsuz Umut'ta", "Forlorn Hope Kampında")]
        [InlineData("near Searchlight", "Projektör'ün yakınında", "Searchlight'ın yakınında")]
        [InlineData("some of the other Followers", "Diğer Followers'lerden bazıları", "Diğer Takipçilerden bazıları")]
        [InlineData("this ghoul's story", "Bu Gulyabani'un hikayesi", "Bu Hortlağın hikayesi")]
        [InlineData("your caps", "bütün keplerinizi verin", "bütün kapaklarınızı verin")]
        [InlineData("some of your caps", "keplerinden birkaçı", "kapaklarından birkaçı")]
        [InlineData("[Attack] You're next!", "[Attack] Sıra sende!", "[Saldır] Sıra sende!")]
        [InlineData("in Goodsprings", "Güzelbaharlar'da", "Güzelpınar'da")]
        [InlineData("Theater Projector", "Tiyatro Projektörü", "Tiyatro Projektörü")]
        public void FalloutNamesUseOneTurkishForm(string english, string before, string after) =>
            Assert.Equal(after, FalloutTermUnifier.Fix(english, before));

        [Theory]
        [InlineData("<Sigh.> Fine.", "<Sigh.> Peki.", "<İç çeker.> Peki.")]
        [InlineData("<ACCESS DENIED>", "<ACCESS DENIED>", "<ERİŞİM ENGELLENDİ>")]
        [InlineData("<User \"Bosco\" signed in>", "<User \"Bosco\" signed in>", "<Kullanıcı \"Bosco\" oturum açtı>")]
        [InlineData("<200 caps needed> Ok.", "<200 caps needed> Olur.", "<200 kapak gerekli> Olur.")]
        [InlineData("<mag> points", "<mag> puan", "<mag> puan")]
        public void SoundAndStatusNotesAreTranslated(string english, string before, string after)
        {
            Assert.Equal(after, ScreenTextCleaner.Clean(english, before));
            Assert.True(TagProtector.IsEngineSafe(english, after));
        }
    }
}