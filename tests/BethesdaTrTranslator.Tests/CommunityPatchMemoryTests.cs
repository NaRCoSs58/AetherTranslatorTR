using System.Collections.Generic;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Translation;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class CommunityPatchMemoryTests
    {
        private static List<StringsEntry> E(params (uint, string)[] rows) => rows.Select(r => new StringsEntry { Id = r.Item1, Text = r.Item2 }).ToList();

        [Fact]
        public void Align_TakesTranslatedPairsById()
        {
            var rep = new CommunityAlignReport();
            var pairs = CommunityPatchMemory.Align(E((1, "Toy Rocketship"), (2, "Iron Sword")), E((1, "Oyuncak Roket"), (2, "Demir Kılıç")), rep);
            Assert.Contains(("Toy Rocketship", "Oyuncak Roket"), pairs);
            Assert.Equal(2, rep.Accepted);
        }

        [Fact]
        public void Align_SkipsUntranslatedTagMismatchEdgeSpaceAndConflicts()
        {
            var rep = new CommunityAlignReport();
            var pairs = CommunityPatchMemory.Align(
                E((1, "Vault 111"), (2, "Press [Activate]"), (3, "Steal"), (4, "Open"), (5, "Open"), (6, "Take 25 caps")),
                E((1, "Vault 111"), (2, "[Etkinleştir] tuşuna bas"), (3, " Çalınabilir"), (4, "Aç"), (5, "Açık"), (6, "25 kapak al")), rep);
            Assert.Equal(new[] { ("Take 25 caps", "25 kapak al") }, pairs.ToArray());
            Assert.Equal(1, rep.SkippedUnchanged);
            Assert.Equal(1, rep.SkippedConflict);
        }

        [Fact]
        public void Redecode_FixesMixedUtf8AndCp1254()
        {
            string utf8 = Encoding.Latin1.GetString(Encoding.UTF8.GetBytes("Kırmızı Tişört"));
            Assert.Equal("Kırmızı Tişört", CommunityPatchMemory.Redecode(utf8, 1254));
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            string cp = Encoding.Latin1.GetString(Encoding.GetEncoding(1254).GetBytes("Şişe ığdır"));
            Assert.Equal("Şişe ığdır", CommunityPatchMemory.Redecode(cp, 1254));
        }
    }
}

namespace BethesdaTrTranslator.Tests
{
    public class QuestNameCasingTests
    {
        [Xunit.Fact]
        public void SkyrimQuestNames_AreUppercasedWithTurkishRules_TagsUntouched()
        {
            var e = new BethesdaTrTranslator.Core.Models.TranslatableEntry { RecordType = "QUST", SubrecordType = "FULL", OriginalText = "Unbound", TranslatedText = "Sınırsız <Alias=Player> evcil" };
            BethesdaTrTranslator.Core.Translation.TranslationPipeline.UppercaseEngineCasedFields(new[] { e }, BethesdaTrTranslator.Core.Models.GameFamily.Skyrim);
            Xunit.Assert.Equal("SINIRSIZ <Alias=Player> EVCİL", e.TranslatedText);
        }
    }
}

namespace BethesdaTrTranslator.Tests
{
    public class MixedNameGuardTests
    {
        [Xunit.Theory]
        [Xunit.InlineData("Vera's Skeleton", true)]
        [Xunit.InlineData("Father Elijah", true)]
        [Xunit.InlineData("Dean Hologram", true)]
        [Xunit.InlineData("Rose of Sharon Cassidy", false)]
        [Xunit.InlineData("Christine", false)]
        public void MixedNames_AreTranslatedWithNameTokensProtected(string name, bool mixed)
        {
            Xunit.Assert.Equal(mixed, BethesdaTrTranslator.Core.Translation.CharacterNameGuard.HasGenericContentWord(name, null));
        }

        [Xunit.Fact]
        public void PossessiveIsStrippedFromProperToken()
        {
            Xunit.Assert.Equal(new[] { "Vera" }, BethesdaTrTranslator.Core.Translation.CharacterNameGuard.ProperTokens("Vera's Skeleton", null));
        }
    }
}
