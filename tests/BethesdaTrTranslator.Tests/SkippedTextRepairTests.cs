using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class SkippedTextRepairTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_skip_" + Guid.NewGuid().ToString("N"));
        public SkippedTextRepairTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        [Fact]
        public void TableInsideTheModsArchive_IsAddedAsLooseFile_AndRemovedForRetranslation()
        {
            string data = Path.Combine(_root, "Data"), output = Path.Combine(_root, "out", "Strings"), backups = Path.Combine(_root, "b");
            Directory.CreateDirectory(data); Directory.CreateDirectory(output);
            string plugin = Path.Combine(data, "Kid.esp"), bsa = Path.Combine(data, "Kid.bsa");
            File.WriteAllBytes(plugin, new byte[] { 1 });
            File.WriteAllBytes(bsa, EngineTests.BuildSyntheticBsaV105("Strings", "Kid_English.STRINGS", new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 }));
            File.WriteAllText(Path.Combine(output, "Kid_English.STRINGS"), "türkçe");
            File.WriteAllText(Path.Combine(output, "Kid_LastName_English.STRINGS"), "başka mod"); // adı aynı başlayan başka eklenti

            var p = new DiscoveredPlugin { FilePath = plugin, FileName = "Kid.esp", Category = PluginCategory.Mod };
            p.LinkedArchivePaths.Add(bsa);
            var plan = ModInPlaceWriter.Plan(new[] { p }, Path.Combine(_root, "out"), data);
            string target = Path.Combine(data, "Strings", "Kid_English.STRINGS");
            Assert.Equal(target, Assert.Single(plan).TargetPath);

            Assert.Equal(1, ModInPlaceWriter.Apply(plan, backups, null).Created);
            Assert.Equal("türkçe", File.ReadAllText(target));
            using (ModOriginalSession.Begin(new[] { p }, data, backups)) Assert.False(File.Exists(target)); // kaynak yine arşivdeki İngilizce
            Assert.True(File.Exists(target)); // yenisi yazılmadıysa eskisi geri gelir
        }

        [Theory]
        [InlineData("İlginç. And you're certain your father's clan weren't Ejderdoğan?", true)]
        [InlineData("Gerçeklerden kaçamazsınız! You cannot escape the True Ejderdoğan!", true)]
        [InlineData("Onu her an it gibi kovalar, he mi?", false)]
        [InlineData("Ulfric Stormcloak ile Tullius savaşıyor.", false)]
        public void EnglishSentenceInsideTurkish_IsDetected(string text, bool expected) =>
            Assert.Equal(expected, TurkishTextHeuristics.HasMixedEnglishClause(text));

        [Theory]
        [InlineData("Your sorunu", true)]
        [InlineData("Sven and Hilde'nin Evi", true)]
        [InlineData("Sırada \"Crawl Out With You\" şarkısı var.", false)]
        public void StrayEnglishWord_IsDetected(string text, bool expected) =>
            Assert.Equal(expected, TurkishTextHeuristics.HasStrayEnglishWord(text));

        [Fact]
        public void ScreenText_HasNoCharacterMissingFromGameFonts()
        {
            Assert.Equal("\"Kaynak\" - o'nun... işi", ScreenTextCleaner.Clean("x", "“Kaynak” — o’nun… işi\u200B"));
            Assert.Equal("Şimdi Enclave geliyor", ScreenTextCleaner.Clean("The Enclave is coming now", "Şimdi The Enclave geliyor"));
            Assert.Equal("Fryssa the Wide'ın dükkânı şu", ScreenTextCleaner.Clean("x", "Fryssa the Wide'ın dükkânı şu"));
            Assert.Equal("<font face='$FalmerFont'>GUNLUK ISIK</font> Günlük", ScreenTextCleaner.Clean("x", "<font face='$FalmerFont'>GÜNLÜK, IŞIK</font> Günlük"));
        }

        [Fact]
        public void InterruptedTranslation_PutsTurkishModFilesBack()
        {
            string data = Path.Combine(_root, "Data"), output = Path.Combine(_root, "out"), backups = Path.Combine(_root, "b"), saved = Path.Combine(_root, "saved");
            Directory.CreateDirectory(Path.Combine(data, "Strings")); Directory.CreateDirectory(Path.Combine(output, "Strings"));
            string plugin = Path.Combine(data, "Kid.esp"), table = Path.Combine(data, "Strings", "Kid_English.STRINGS");
            File.WriteAllBytes(plugin, new byte[] { 1 });
            File.WriteAllText(table, "english");
            File.WriteAllText(Path.Combine(output, "Strings", "Kid_English.STRINGS"), "türkçe");
            var p = new DiscoveredPlugin { FilePath = plugin, FileName = "Kid.esp", Category = PluginCategory.Mod };
            ModInPlaceWriter.Apply(ModInPlaceWriter.Plan(new[] { p }, output, data), backups, null);
            Assert.Equal("türkçe", File.ReadAllText(table));

            string journal = Path.Combine(backups, "_cevrim_surerken");
            using (ModOriginalSession.Begin(new[] { p }, data, backups))
            {
                Assert.Equal("english", File.ReadAllText(table));
                Assert.Equal(0, ModOriginalSession.Recover(backups)); // süren çeviriye karışmaz
                foreach (string f in Directory.GetFiles(Assert.Single(Directory.GetDirectories(journal))))
                { Directory.CreateDirectory(saved); File.Copy(f, Path.Combine(saved, Path.GetFileName(f))); }
            }
            Assert.Equal("türkçe", File.ReadAllText(table));
            Assert.Empty(Directory.GetDirectories(journal));

            // Program çökmüş: dosya İngilizce kalmış, günlük duruyor.
            File.WriteAllText(table, "english");
            Directory.Move(saved, Path.Combine(journal, "2147483646_x"));
            Assert.Equal(1, ModOriginalSession.Recover(backups));
            Assert.Equal("türkçe", File.ReadAllText(table));
            Assert.Empty(Directory.GetDirectories(journal));
        }

        [Fact]
        public void BookCovers_AreRebuiltFromTheEnglishLayout()
        {
            string Cover(string s, string rest) => "[pagebreak]\r\n<p align=\"center\">\r\n\r\n" + s.Replace("/", "\r\n") + "\r\n</p>\r\n[pagebreak]\r\n" + rest;
            Assert.Equal(Cover("İmparatorluğun/Kısa Tarihi/İkinci Bölüm//Yazan:/Stronach k'Thojj III/İmparatorluk Tarihçisi", "Metin ile devam."),
                BookCover.Fix(Cover("A Brief History/of the Empire/Part Two//by/Stronach k'Thojj III/Imperial Historian", "Text"),
                              Cover("Kısa Bir Tarih/İmparatorluğun/İkinci Bölüm//ile/Sert k'Thojj III/İmparatorluk Tarihçisi", "Metin ile devam.")));
            // Listede olmayan mod kitabı: yalnız yazar satırları düzelir.
            Assert.Equal(Cover("Yeni Kitap/Yazan:/Stern Gamboge", "x"),
                BookCover.Fix(Cover("A Brand New Book/by/Stern Gamboge", "x"), Cover("Yeni Kitap/tarafından/Sert Gamboge", "x")));
            Assert.Equal("Bu mektup ile", BookCover.Fix("This letter by", "Bu mektup ile"));
            Assert.All(BookCover.Rows, r => Assert.True(r.Key.Split('/').Length == r.Value.Length, r.Key));
        }

        [Fact]
        public void InstalledPluginRows_FixHalfTranslatedLinesOnly()
        {
            var parts = new[] { ("Tertullian, Sergius, and Cicero...", "Tertullian, Sergius ve Cicero...") };
            var whole = new Dictionary<string, string> { ["Pekâlâ, I'm off."] = "Pekâlâ, ben gidiyorum." };
            var badRows = ModUiLabels.AllScriptTexts.Where(k => k.Key.StartsWith("ad:") && k.Key.Contains('\n')).Select(k => k.Key[3..].Replace("\n", "\r\n"))
                .Where(en => !(ModUiLabels.TryGetName(en, out string tr) && TagProtector.IsEngineSafe(en, tr))).ToList();
            Assert.True(badRows.Count == 0, string.Join("\n---\n", badRows));
            string Fix(string s) => BethesdaTrTranslator.Core.Automation.InstalledPluginTextFixer.Fix(s, whole, parts);
            Assert.Equal("Pekâlâ, ben gidiyorum.", Fix("Pekâlâ, I'm off."));
            Assert.Equal("Tertullian, Sergius ve Cicero...\r\nBen Cicero.", Fix("Tertullian, Sergius, and Cicero...\r\nBen Cicero."));
            Assert.Equal("Dedi ki: Pekâlâ, I'm off.", Fix("Dedi ki: Pekâlâ, I'm off."));
            Assert.False(TurkishTextHeuristics.HasMixedEnglishClause("{Frazzled, about to attack the player}Ne istiyorsun?"));
            Assert.False(TurkishTextHeuristics.HasStrayEnglishWord("{You're so smart}Oh, yardım aldı."));
            // Yarım çeviriler elle yazılmış satırlarla düzelir.
            Assert.Equal("Hafif Zırh derecesi %60 artar.", ScreenTextCleaner.Clean("Increases armor rating by 60%.", "Hafif Zırh derecesi by %60 artar."));
            Assert.Equal("V.A.T.S.'ta %10 daha az Eylem Puanı", ScreenTextCleaner.Clean("10% fewer Action Points in V.A.T.S.", "KDV'de %10 daha az Eylem Puanı"));
            Assert.Equal("KDV dahil", ScreenTextCleaner.Clean("VAT included", "KDV dahil"));
            Assert.Equal("Kapatıldı: Hızlı İşe Alım", ScreenTextCleaner.Clean("Disabled Quick Recruit", "Engelli Hızlı İşe Alım"));
            Assert.True(ModUiLabels.TryGetName("Security System Status", out string status) && status == "Güvenlik Sistemi Durumu");
        }
    }
}
