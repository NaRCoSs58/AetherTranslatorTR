using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ProofreaderTests
    {
        [Theory]
        [InlineData("Saldırıyı bastır ve ve sakın durma.", "Saldırıyı bastır ve sakın durma.")]
        [InlineData("Adları listede geçmiyor mı?", "Adları listede geçmiyor mu?")]
        [InlineData("Gerçekten o kadar kötü muydunuz?", "Gerçekten o kadar kötü müydünüz?")]
        [InlineData("Ne düşünüyormusun, yabancı?", "Ne düşünüyor musun, yabancı?")]
        [InlineData("Ne şimdi, ne da başka bir zaman.", "Ne şimdi, ne de başka bir zaman.")]
        [InlineData("Neyse ki prototipde bir şey yok.", "Neyse ki prototipte bir şey yok.")]
        [InlineData("Tolgan ile konuşdum, ağladı.", "Tolgan ile konuştum, ağladı.")]
        [InlineData("Kilidi açtım , fakat kimse yok ?", "Kilidi açtım, fakat kimse yok?")]
        [InlineData("Onu farketmedim, birşey yok.", "Onu fark etmedim, bir şey yok.")]
        [InlineData("Terkedilmiş Ev güneyde", "Terkedilmiş Ev güneyde", "Terk Edilmiş Ev güneyde")]
        [InlineData("Eğer inanmıyorsan yada korkuyorsan git.", "Eğer inanmıyorsan ya da korkuyorsan git.")]
        [InlineData("Ah, bende seni düşünüyordum.", "Ah, bende seni düşünüyordum.", "Ah, ben de seni düşünüyordum.")]
        [InlineData("Efendim, hala buradasınız.", "Efendim, hâlâ buradasınız.")]
        public void Fixes_Certain_Mistakes(string text, string good, string? other = null) => Assert.Equal(other ?? good, TurkishProofreader.Fix(text));

        [Theory]
        [InlineData("Ormanlar için için yanıyor.")]
        [InlineData("Bu bir hayal mi, yoksa gerçek mi?")]
        [InlineData("Sözleşmeyi genel müdür tasdik etti.")]
        [InlineData("Ziyaret için bethesda.net adresini aç.")]
        [InlineData("Bende biraz para var, sende ne var?")]
        [InlineData("Halam geldi, hala evde uyuyor.")]
        [InlineData("Güneş batıyor, saat de geç oldu.")]
        [InlineData("Haklıydın, varoluş sebebimiz bu.")]
        [InlineData("<font face='birşey yada'>Tamam, şimdi oldu.</font>")]
        public void Leaves_Correct_Turkish_Alone(string text) => Assert.Equal(text, TurkishProofreader.Fix(text));

        [Theory]
        [InlineData("Sığınak'da kaldık", "Sığınak'ta kaldık")]
        [InlineData("Akçay'un muhafızları", "Akçay'ın muhafızları")]
        [InlineData("Ayaz Kalesi'u temizle", "Ayaz Kalesi'nu temizle", "Ayaz Kalesi'ni temizle")]
        [InlineData("Sahra Kampı'ta bekle", "Sahra Kampı'nda bekle")]
        [InlineData("Serana'in annesi", "Serana'nın annesi")]
        [InlineData("Kvatch'da savaş var", "Kvatch'ta savaş var")]
        public void Suffix_Follows_The_Name(string text, string good, string? other = null) => Assert.Equal(other ?? good, NameSuffixFixer.Fix(text));

        [Fact]
        public void Rune_Font_Keeps_Plain_Letters() => Assert.Equal("Günlüğüm: <font face='$FalmerFont'>BUYUK BIR GUCLU COK</font> bir şey",
            ScreenTextCleaner.Clean("My journal: <font face='$FalmerFont'>A BIG STRONG LOT</font> something", "Günlüğüm: <font face='$FalmerFont'>BUYUK BIR GUCLU COK</font> birşey"));

        [Theory]
        [InlineData("Vault Elevator Unlocked", "Sığınak Asansörü Kilitlendi", MeaningCheck.Fault.Opposite)]
        [InlineData("Float Up", "Aşağı Yüz", MeaningCheck.Fault.Opposite)]
        [InlineData("Collect 25 caps from Jim", "Jim'den 40 kapak al", MeaningCheck.Fault.Number)]
        [InlineData("Open the door", "Kapıyı aç", MeaningCheck.Fault.None)]
        [InlineData("You need a key for this lock.", "Bu kilidi açmak için anahtar lazım.", MeaningCheck.Fault.None)]
        [InlineData("Never forget the east gate and the west gate, soldier, or we will all be dead.", "Asla unutma.", MeaningCheck.Fault.None)]
        public void Contradicting_Meaning_Is_Found(string english, string turkish, MeaningCheck.Fault fault) => Assert.Equal(fault, MeaningCheck.Find(english, turkish));
    }
}