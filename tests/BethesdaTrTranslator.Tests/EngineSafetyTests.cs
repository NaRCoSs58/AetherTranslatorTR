using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Gerçek Skyrim çökmesinin (yükleme ekranı) kök nedeni: etiket içi adların çevrilmesi ve % kaybı.</summary>
    public sealed class EngineSafetyTests
    {
        [Fact]
        public void Glossary_DoesNotRewriteAliasNamesInsideTags()
        {
            var glossary = new TurkishGlossary();
            glossary.AddOrUpdate("Vampire", "Vampir");
            glossary.RebuildPhraseRules();
            const string src = "<Alias=QuestGiver> sent me to destroy the <Alias=Vampire>.";
            const string tr = "<Alias=QuestGiver> beni <Alias=Vampire>'i yok etmem için gönderdi.";

            string result = glossary.ApplyPostTranslationConsistency(src, tr, GameFamily.Skyrim);

            Assert.Contains("<Alias=Vampire>", result);
            Assert.DoesNotContain("<Alias=Vampir>", result);
        }

        [Theory]
        [InlineData("<Alias=Vampire> fled.", "<Alias=Vampir> kaçtı.")]
        [InlineData("<Alias=Vampire> fled.", "<Alias=vampire> kaçtı.")]
        [InlineData("Deals <mag>% more damage.", "Yüzde <mag> daha fazla hasar verir.")]
        [InlineData("You have %d gold.", "% d altının var.")]
        [InlineData("<font face=\"$HandwrittenFont\">Note</font>", "<font face=\"$El Yazısı\">Not</font>")]
        [InlineData("[pagebreak]Text", "Metin")]
        [InlineData(@"Actors\Character\_1stPerson\Skeleton.NIF", @"Aktörler\Karakter\_1stPerson\İskelet.NIF")]
        [InlineData("AllyKilled", "AllyÖldürüldü")]
        [InlineData("<font color='#FF0000'>Steal</font>", "<font color='#FF0000'> </font>'i çaldı")]
        [InlineData("sHairColor1", "sSaçRengi1")]
        [InlineData("REF_ATTACH_NODE", "REF_EK_DÜĞÜM")]
        [InlineData("Interface/Books/Map.dds", "Arayüz/Kitaplar/Harita.dds")]
        public void IsEngineSafe_RejectsBrokenEngineText(string en, string tr) =>
            Assert.False(TagProtector.IsEngineSafe(en, tr));

        [Theory]
        [InlineData("<Alias=Vampire> fled.", "<Alias=Vampire> kaçtı.")]
        [InlineData("Fires <30>% faster.", "<30>% daha hızlı ateş eder.")]
        [InlineData("Iron Sword", "Demir Kılıç")]
        [InlineData("Same", "")]
        [InlineData("Health and/or Magicka", "Sağlık ve/veya Büyü")]
        [InlineData("Quicksave", "Hızlı Kayıt")]
        [InlineData("WEAPONS", "SİLAHLAR")]
        [InlineData("Ebony Sword", "Abanoz Kılıç")]
        public void IsEngineSafe_AcceptsIntactEngineText(string en, string tr) =>
            Assert.True(TagProtector.IsEngineSafe(en, tr));

        [Fact]
        public void Repair_RestoresTranslatedAliasName()
        {
            const string en = "<Alias=QuestGiver> sent me to <Alias=Dungeon> to destroy the <Alias=Vampire>.";
            const string tr = "<Alias=QuestGiver> beni <Alias=Vampir>'i yok etmem için <Alias=Dungeon>'e gönderdi.";
            Assert.True(TagProtector.TryRepairEngineText(en, tr, out string fixedText));
            Assert.Equal("<Alias=QuestGiver> beni <Alias=Vampire>'i yok etmem için <Alias=Dungeon>'e gönderdi.", fixedText);
        }

        [Fact]
        public void Repair_RefusesAmbiguousTags()
        {
            const string en = "<Alias=A> met <Alias=B>.";
            const string tr = "<Alias=X>, <Alias=Y> ile tanıştı.";
            Assert.False(TagProtector.TryRepairEngineText(en, tr, out _));
        }

        [Fact]
        public void Repair_RefusesBrokenPercent()
        {
            Assert.False(TagProtector.TryRepairEngineText("You have %d gold.", "% d altının var.", out _));
        }
    }
}
