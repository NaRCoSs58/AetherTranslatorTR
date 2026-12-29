using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Tests
{
    public class SpellingAndTermRulesTests
    {
        [Theory]
        [InlineData("Birşey varmı?", "Bir şey var mı?")]
        [InlineData("ÇILGIN birşey", "ÇILGIN bir şey")]
        [InlineData("<Alias=birşey> birşey", "<Alias=birşey> bir şey")]
        [InlineData("Sayıca biraz azız.", "Sayıca biraz azız.")]
        [InlineData("Bizimle iletişim kursunlar.", "Bizimle iletişim kursunlar.")]
        [InlineData("Büyücü asama odun lazım.", "Büyücü asama odun lazım.")]
        public void Spelling_FixesOnlyListedWords(string text, string expected) => Assert.Equal(expected, SpellingFixer.Fix(text));

        [Fact]
        public void Spelling_KeepsNamesFoundInEnglish() => Assert.Equal("Micheal geldi.", SpellingFixer.Fix("Micheal geldi.", "Micheal is here."));

        [Theory]
        [InlineData("Watch out for Mirelurks.", "Bataklık Yengeçlerine dikkat et.", "Mirelurk'lara dikkat et.")]
        [InlineData("Keep the Mirelurks away.", "Bataklık Yengeçlerini uzak tut.", "Mirelurk'ları uzak tut.")]
        [InlineData("Gunners?", "Silahşörler mi?", "Silahşorlar mı?")]
        [InlineData("Elder Maxson?", "Elder Maxson mi?", "Kadim Maxson mu?")]
        [InlineData("Go to Diamond City.", "Diamond City'ye git.", "Elmasşehir'e git.")]
        [InlineData("Talk to the ghoul.", "Gulyabani ile konuş.", "Gulyabani ile konuş.")]
        public void Fallout4Terms_KeepOneNameWithRightSuffix(string en, string tr, string expected)
        {
            string got = FalloutTermUnifier.Fix(en, tr, GameType.Fallout4);
            if (en.Contains("ghoul")) Assert.DoesNotContain("Ghoul", got);
            else Assert.Equal(expected, got);
        }

        [Theory]
        [InlineData("Knuckles", "P.", "Muşta")]
        [InlineData("Rusty Knuckles", "Paslı Eller", "Paslı Muşta")]
        [InlineData(".38 Round", ".38 Yuvarlak", ".38 Mermi")]
        [InlineData(".44 Round", ".44 Kalibre", ".44 Magnum Mermisi")]
        [InlineData("Stimpak", "İyileştir:", "Stimpak")]
        [InlineData("Suppressor", "Bastırıcı", "Susturucu")]
        [InlineData("10mm Light Frame Receiver", "10mm Hafif Gövde Alıcısı", "10mm Hafif Çerçeveli Gövde")]
        [InlineData("Combat Rifle Full Stock", "Savaş Tüfeği Tam Stok", "Piyade Tüfeği Tam Dipçik")]
        [InlineData("Psycho? Is that safe?", "Psikopat mı? Bu güvenli mi?", "Psycho mu? Bu güvenli mi?")]
        [InlineData("Burnt Fashion Magazine", "Yanmış Magazin Dergisi", "Yanmış Magazin Dergisi")]
        [InlineData("Look for a Barrel on the lower floors.", "Alt katlarda bir Varil ara.", "Alt katlarda bir Varil ara.")]
        [InlineData("Round Table", "Yuvarlak Masa", "Yuvarlak Masa")]
        public void Fallout4_ItemNamesUseGameTerms(string en, string tr, string expected) =>
            Assert.Equal(expected, BethesdaTrTranslator.Core.Performance.Fallout4Terms.Fix(en, tr));

        [Theory]
        [InlineData("It is done. I will look.", "İş bitti. inceleyeceğim.", "İş bitti. İnceleyeceğim.")]
        [InlineData("done. i will look.", "İş bitti. inceleyeceğim.", "İş bitti. inceleyeceğim.")]
        [InlineData("Stop! he said. Now go.", "Durun! dedi. Şimdi git.", "Durun! dedi. Şimdi git.")]
        [InlineData("ARCHIVE LOGIN", "ARŞiV GİRİŞİ", "ARŞİV GİRİŞİ")]
        [InlineData("Wait... I know.", "Bekle... biliyorum.", "Bekle... biliyorum.")]
        public void Sentences_StartWithCapital(string en, string tr, string expected) => Assert.Equal(expected, TurkishProofreader.Sentences(tr, en));

        [Fact]
        public void JoinedWordInTitleStaysTitleCase()
        {
            Assert.Equal("Kan Kartalı Yok Edici", TurkishProofreader.KeepTitle("Kan Kartalı Yokedici", TurkishProofreader.Fix("Kan Kartalı Yokedici")));
            Assert.Equal("Hiç bir şey yok.", TurkishProofreader.KeepTitle("Hiç birşey yok.", "Hiç bir şey yok."));
        }

        [Fact]
        public void Fallout4_InstalledNamesSkipTurkishWithTwoMeanings()
        {
            var map = BethesdaTrTranslator.Core.Performance.Fallout4Terms.Installed(new[] { ("Suppressor", "Bastırıcı"), ("Receiver", "Alıcı"), ("Buyer", "Alıcı"), ("Table", "Masa") });
            Assert.Equal("Susturucu", Assert.Single(map).Value);
        }

        [Fact]
        public void Fallout4Terms_DoNotTouchLinesWithoutTheName() =>
            Assert.Equal("Dakikalar geçti.", FalloutTermUnifier.Fix("Minutes passed.", "Dakikalar geçti.", GameType.Fallout4));

        [Theory]
        [InlineData("All right, I'm off.", "Pekâlâ, I'm off.", true)]
        [InlineData("Sorry. Forget it.", "Sorry. Boş ver, unut gitsin.", true)]
        [InlineData("Sing \"What a Day\" for me.", "Bana \"What a Day\" şarkısını söyle.", false)]
        [InlineData("I'm off.", "Ben kaçtım, görüşürüz.", false)]
        public void LeftoverEnglish_IsFound(string en, string tr, bool expected) => Assert.Equal(expected, TurkishTextHeuristics.HasLeftoverEnglish(en, tr));

        [Fact]
        public void TableMarker_RetriesUnfinishedLinesAFewTimes()
        {
            Assert.True(InstalledTableRefresher.Pending(null, "9|a"));
            string? marker = null;
            for (int i = 0; i < 4; i++) { Assert.True(InstalledTableRefresher.Pending(marker, "9|a")); marker = InstalledTableRefresher.NextMarker(marker, "9|a", false); }
            Assert.False(InstalledTableRefresher.Pending(marker, "9|a"));
            Assert.True(InstalledTableRefresher.Pending(marker, "10|a"));
            Assert.False(InstalledTableRefresher.Pending(InstalledTableRefresher.NextMarker("9|a#2", "9|a", true), "9|a"));
        }

        [Fact]
        public void ModCards_HaveShortTurkishTexts()
        {
            Assert.True(ModCardTexts.TryGet("fallout4", 0, "ptrfo4001_t60pistol", out string name, out string summary));
            Assert.Equal("T-60 Tabancası", name);
            Assert.InRange(summary.Length, 10, 150);
            Assert.Equal("RaceMenu Anniversary Edition", ModCardTexts.CleanName("RaceMenu - RaceMenu Anniversary Edition v0-5-0-0"));
            Assert.True(ModCardTexts.Shorten(new string('a', 100) + " " + new string('b', 100)).Length <= 151);
        }

        [Theory]
        [InlineData("Here's the news from the Commonwealth.", "İşte İngiliz Milletler Topluluğu'ndan son haberler.", "İşte Commonwealth'ten son haberler.")]
        [InlineData("Just another day in the Commonwealth.", "Cumhuriyet'te sıradan bir gün daha.", "Commonwealth'te sıradan bir gün daha.")]
        [InlineData("Long live the Republic.", "Yaşasın Cumhuriyet'in askerleri.", "Yaşasın Cumhuriyet'in askerleri.")]
        [InlineData("Hold ([Pipboy]) for the Pip-Boy light", "Işık için ([Pipboy]) tuşunu basılı tut", "Işık için ([Pipboy]) tuşunu basılı tut")]
        public void Fallout4_names_the_Commonwealth_and_keeps_button_tokens(string english, string turkish, string expected) =>
            Assert.Equal(expected, FalloutTermUnifier.Fix(english, turkish, GameType.Fallout4));

        [Theory]
        [InlineData("Train Car", "Eğitim Arabası", "Tren Vagonu")]
        [InlineData("Vault 114", "Kazı 114", "Vault 114")]
        [InlineData("INV", "ENVA.", "EŞYA")]
        [InlineData("HP", "SP", "HP")]
        [InlineData("To: All", "[T]Kime: Herkes", "Kime: Herkes")]
        [InlineData("Uranium Barrels", "Uranyum Fıçıları", "Uranyum Fıçıları")]
        public void Fallout4_place_names_and_pipboy_labels(string english, string turkish, string expected) =>
            Assert.Equal(expected, BethesdaTrTranslator.Core.Performance.Fallout4Terms.Fix(english, turkish));

        // 27.12.2026: Fallout 3 ve 4'te Vault, Deathclaw, Mirelurk özgün; Sentry Bot "Bekçibot".
        [Theory]
        [InlineData(GameType.Fallout4, "Get back to the Vault!", "Sığınağa dön!", "Vault'a dön!")]
        [InlineData(GameType.Fallout4, "Vault 111 is sealed.", "Sığınak 111 mühürlü.", "Vault 111 mühürlü.")]
        [InlineData(GameType.Fallout3, "He left the Vault.", "Sığınaktan ayrıldı.", "Vault'tan ayrıldı.")]
        [InlineData(GameType.Fallout4, "Red Rocket truck stop", "Kızıl Roket mola yeri", "Red Rocket mola yeri")]
        [InlineData(GameType.Fallout4, "Go to Mass Fusion.", "Kütle Füzyonu'na git.", "Mass Fusion'a git.")]
        [InlineData(GameType.Fallout4, "A General Atomics robot", "Bir Genel Atomik robotu", "Bir General Atomics robotu")]
        [InlineData(GameType.Fallout4, "Vault-Tec's plan","Sığınak-Tec'in planı", "Vault-Tec'in planı")]
        [InlineData(GameType.Fallout4, "A Deathclaw!", "Bir Ölümpençesi!", "Bir Deathclaw!")]
        [InlineData(GameType.Fallout3, "Deathclaws ahead.", "İleride Ölümpençeleri var.", "İleride Deathclaw'lar var.")]
        [InlineData(GameType.Fallout4, "Mirelurk meat", "Bataklık Yengeci eti", "Mirelurk eti")]
        [InlineData(GameType.Fallout3, "Destroy the Sentry Bot.", "Nöbetçi Bot'u yok et.", "Bekçibotu yok et.")]
        [InlineData(GameType.FalloutNV, "A Deathclaw!", "Bir Ölümpençesi!", "Bir Ölümcülpençe!")]
        [InlineData(GameType.Fallout4, "Stay in the shelter.", "Sığınakta kal.", "Sığınakta kal.")]
        public void OriginalNames_StayOriginalInFallout3And4(GameType game, string english, string turkish, string expected) =>
            Assert.Equal(expected, FalloutTermUnifier.Fix(english, turkish, game));
    }
}