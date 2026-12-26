using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class ModPictureNameTests
    {
        [Theory]
        [InlineData("ADoorsBGoneV14", "DoorsBeGone")]
        [InlineData("A_GleamingDepthsComplete", "Gleaming Depths ESP")]
        [InlineData("A_EasyHackingLockpicking", "Easy Terminal Hacking and Lockpicking Bar")]
        [InlineData("RevengeWhileWanted", "Always Seek Revenge (Seek Revenge While Wanted)")]
        [InlineData("STM_TreasureHunterMarker", "Treasure Hunter Marker")]
        [InlineData("Bountystash", "BountyStash - Add a Stash at The Trading Post")]
        public void FindsTheSameMod(string folder, string nexus) => Assert.True(ModCardTexts.SameMod(ModCardTexts.SearchWords(folder), nexus));

        [Theory]
        [InlineData("A_GuardianIsMotBased", "Silent EN06 Guardian Bot Intro Music")]
        [InlineData("STM_Scorchbeast", "ChickenBeast Scream - Scorchbeast Audio Replacer")]
        [InlineData("fez", "Red Fez")]
        [InlineData("SVstash", "Raider-Aid Stash - Aid Box Replacement")]
        public void RefusesAnotherMod(string folder, string nexus) => Assert.False(ModCardTexts.SameMod(ModCardTexts.SearchWords(folder), nexus));

        [Fact]
        public void ForeignFilesAreNotAsked() => Assert.Empty(ModCardTexts.SearchWords("ff2_[unknowncheats.me]_"));
    }
}
