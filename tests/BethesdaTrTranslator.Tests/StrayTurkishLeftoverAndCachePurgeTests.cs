using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class StrayTurkishLeftoverAndCachePurgeTests
    {
        private static byte[] Utf16(string s) => Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(s)).ToArray();

        [Fact]
        public void LooseTurkishTranslateFile_IsDetected_EnglishIsNot()
        {
            var tr = Utf16("$LEVEL\tSEVİYE:\r\n$Steal\tÇal\r\n$Inventory\tEşyalar\r\n$Map\tHaritayı aç\r\n");
            var en = Utf16("$LEVEL\tLEVEL:\r\n$Steal\tSteal\r\n$Inventory\tInventory\r\n$Map\tMap\r\n");
            Assert.True(PluginScanner.LooksTurkishInterfaceText(tr));
            Assert.False(PluginScanner.LooksTurkishInterfaceText(en));
        }

        [Theory]
        [InlineData("SEVİYE:", "LEVEL:", true)]          // Türkçe kaynak → İngilizce ters çeviri
        [InlineData("Courser", "Daha kaba", true)]       // kara liste
        [InlineData("hip-fire", "kalça ateşi", true)]
        [InlineData("You are the one", "You are the one", true)] // İngilizce yankı
        [InlineData("Steal", "Çal", false)]
        [InlineData("Courser", "Courser", false)]
        public void IsUnsafeRow_Classifies(string src, string dst, bool unsafeRow) =>
            Assert.Equal(unsafeRow, TranslationCacheDb.IsUnsafeRow(src, dst));

        [Fact]
        public void PurgeUnsafe_DeletesBadRows_KeepsGood_WritesBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "purge_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string db = Path.Combine(dir, "translation_cache.db");
            using (var c = new TranslationCacheDb(db))
                c.UpsertBatch(new[] { ("Steal", "Çal", "t"), ("SEVİYE:", "LEVEL:", "t"), ("Courser", "Daha kaba", "t") });
            int deleted = TranslationCacheDb.PurgeUnsafe(db);
            Assert.Equal(2, deleted);
            Assert.Single(Directory.GetFiles(dir, "*.yedek"));
            using var after = new TranslationCacheDb(db);
            var all = after.LoadAllForLanguage();
            Assert.Single(all);
            Assert.Equal("Çal", all["Steal"]);
        }
    }
}
