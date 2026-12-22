using System;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class SenseAndNarrationTests
    {
        [Theory]
        [InlineData("[Display]\nbBorderless=0\nbFull Screen=1\niSize W=1920\n", "[Display]\nbBorderless=1\nbFull Screen=0\niSize W=1920\n")]
        [InlineData("[Display]\nbBorderless=0\nbFull Screen=0\n", "[Display]\nbBorderless=0\nbFull Screen=0\n")]
        public void Fallout4_leaves_exclusive_fullscreen_so_shaded_backgrounds_line_up(string before, string after) =>
            Assert.Equal(after, BethesdaTrTranslator.Core.Deployment.SubtitleSettings.UseBorderlessWindow(before));

        [Theory]
        [InlineData("Staff of Terror", "Terör Kadrosu", "Terör Asası")]
        [InlineData("Will a ward be enough?", "Bir koğuş yeterli olacak mı?", "Bir himaye yeterli olacak mı?")]
        [InlineData("What does it cost? Besides the magicka.", "Efsun'nın yanı sıra.", "Efsunun yanı sıra.")]
        [InlineData("I love Riften.", "Vadiyurt'a gidelim.", "Vadikent'e gidelim.")]
        [InlineData("A grand soul gem.", "Büyük bir Ruh Taşını aldım.", "Büyük bir Ruh Cevherini aldım.")]
        [InlineData("Hide out in Riften.", "Vadiyurt'de saklan.", "Vadikent'te saklan.")]
        [InlineData("Orcish Quarterstaff", "Ork Çeyrek Asası", "Ork Değneği")]
        [InlineData("Glass Bow of Fear", "Korkunun Cam Yayı", "Korkunun Kristal Yayı")]
        // Yanlış anlam değilse dokunulmaz.
        [InlineData("The kitchen staff members are gone.", "Mutfak personeli gitti.", "Mutfak personeli gitti.")]
        [InlineData("Perks of being undead", "Ölümsüz olmanın avantajları", "Ölümsüz olmanın avantajları")]
        [InlineData("Tumblers and bolts, that's a lock.", "Cıvatalar, işte kilit bu.", "Cıvatalar, işte kilit bu.")]
        public void SkyrimWrongSenseIsRepaired(string en, string bad, string good) =>
            Assert.Equal(good, SenseRepair.Apply(en, bad, GameFamily.Skyrim));

        [Theory]
        [InlineData("We have to get to the Vault!", "Kasaya gitmeliyiz!", "Sığınağa gitmeliyiz!")]
        [InlineData("Skeletal Stock", "İskelet Stoku", "İskelet Dipçiği")]
        [InlineData("Sneak VATS bonus", "Gizli KDV bonusu", "Gizli V.A.T.S. bonusu")]
        [InlineData("Let's see your stock.", "Stoklarını görelim.", "Stoklarını görelim.")]
        [InlineData("Securitron Vault", "Securitron Kasası", "Securitron Kasası")]
        [InlineData("{Companion Reaction}", "{Refakatçi Tepkisi}", "{Refakatçi Tepkisi}")]
        public void FalloutWrongSenseIsRepaired(string en, string bad, string good) =>
            Assert.Equal(good, SenseRepair.Apply(en, bad, GameFamily.Fallout4));

        [Theory]
        [InlineData("personelin", "personel", "asa", "asanın")]
        [InlineData("koğuşların", "koğuş", "himaye", "himayelerin")]
        [InlineData("kasadan", "kasa", "sığınak", "sığınaktan")]
        public void SuffixMovesToTheNewNoun(string word, string from, string to, string expected) =>
            Assert.Equal(expected, TurkishInflector.Transfer(word, from, to, false));

        [Fact]
        public void NarrationChangesOnlyProseAndSkipsNeutral()
        {
            TranslatableEntry Entry(string type, string text) => new() { RecordType = type, OriginalText = "x", TranslatedText = text };
            var line = Entry("INFO:NAM1", "Ama hemen gitmeliyiz.");
            var item = Entry("WEAP:FULL", "Ama Kılıcı");
            Assert.Equal(0, NarrationStyle.Apply(new[] { line, item }, "Neutral"));
            Assert.Equal(1, NarrationStyle.Apply(new[] { line, item }, "Heroic"));
            Assert.Equal("Lakin derhal gitmeliyiz.", line.TranslatedText);
            Assert.Equal("Ama Kılıcı", item.TranslatedText);
        }

        [Fact]
        public void ReferenceMatchesLinesThatDifferOnlyInLetterCase()
        {
            using var dir = new TempDir();
            using var db = new TranslationCacheDb(Path.Combine(dir.Path, "c.db"));
            db.UpsertBatch(new[] { ("Wear your Nightingale Armor.", "Bülbül zırhını giy.", "community-tm") });
            Assert.Equal("Bülbül zırhını giy.", db.LoadReference(new[] { "Wear your Nightingale armor." })["Wear your Nightingale armor."]);
            Assert.Empty(db.LoadReference(new[] { "WEAR YOUR NIGHTINGALE ARMOR." }).Where(x => x.Key.StartsWith("WEAR")));
        }

        [Fact]
        public void RetranslationStartsFromTheOriginalAndFallsBackToOldTurkish()
        {
            using var dir = new TempDir();
            string data = Path.Combine(dir.Path, "Game", "Data"), backups = Path.Combine(dir.Path, "ModBackups");
            Directory.CreateDirectory(data);
            string menu = Path.Combine(data, "A_menu.txt"), output = Path.Combine(dir.Path, "out.txt");
            var plugin = new DiscoveredPlugin { FilePath = menu, FileName = "A_menu.txt" };
            File.WriteAllText(menu, "english");
            foreach (string turkish in new[] { "turkce 1", "turkce 2" }) // iki kez üst üste çevrilmiş
            {
                File.WriteAllText(output, turkish);
                ModInPlaceWriter.Apply(new[] { new ModInPlaceTarget { OutputFile = output, TargetPath = menu } }, backups, GameType.SkyrimSE);
                System.Threading.Thread.Sleep(5);
            }
            Assert.Contains(menu, ModOriginalSession.WrittenByUs(new[] { menu }, backups));

            using (var s = ModOriginalSession.Begin(new[] { plugin }, data, backups))
            {
                Assert.Equal(1, s.Count);
                Assert.Equal("english", File.ReadAllText(menu));
            }
            Assert.Equal("turkce 2", File.ReadAllText(menu)); // çeviri yazılmadı: eski Türkçe geri geldi

            using (ModOriginalSession.Begin(new[] { plugin }, data, backups)) File.WriteAllText(menu, "turkce 3");
            Assert.Equal("turkce 3", File.ReadAllText(menu)); // yeni çeviriye dokunulmaz

            using (var s = ModOriginalSession.Begin(new[] { plugin }, data, backups)) Assert.Equal(0, s.Count); // bizim yazmadığımız içerik
            Assert.Empty(ModOriginalSession.WrittenByUs(new[] { menu }, backups));
        }

        [Fact]
        public void ChangingNarrationMakesModsOutdated()
        {
            using var dir = new TempDir();
            var l = new ModLedger(ModLedger.DefaultPathFor(GameType.SkyrimSE, dir.Path));
            l.Load();
            l.UseNarration("Neutral");
            l.Record(@"C:\Mods\A.esp", "O", "T", "bk");
            l.UseNarration("Neutral");
            Assert.NotNull(l.Get(@"C:\Mods\A.esp"));
            l.UseNarration("Heroic");
            Assert.Null(l.Get(@"C:\Mods\A.esp"));
        }

        private sealed class TempDir : IDisposable
        {
            public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sense_" + Guid.NewGuid().ToString("N"));
            public TempDir() => Directory.CreateDirectory(Path);
            public void Dispose()
            {
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                try { Directory.Delete(Path, true); } catch (IOException) { }
            }
        }
    }
}
