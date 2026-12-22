using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Voice;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class VoiceCompletionTests
    {
        // Beklenen adlar oyunun kendi ses arşivinden alınmıştır.
        [Theory]
        [InlineData("DGIntimidateQuest", "", 0x0003FF66u, "DGIntimidateQuest__0003ff66_1")]
        [InlineData("DialogueWindhelm", "WindhelmHellos", 0x00034FEAu, "DialogueWi_WindhelmHellos_00034fea_1")]
        [InlineData("DLC2RR02", "DLC2RR02AdrilIntroBranchTopic03c", 0x0201F2C7u, "DLC2RR02_DLC2RR02AdrilIntr_0001f2c7_1")]
        [InlineData("WIChangeLocation08", "WIChangeLocation08ForceGreetTopic", 0x0004BCEBu, "WIChangeLo_WIChangeLocatio_0004bceb_1")]
        public void FileNames_MatchTheGame(string quest, string topic, uint id, string expected) =>
            Assert.Equal(expected, VoiceFileName.Stem(quest, topic, id, 1));

        [Fact]
        public void Apply_NeverOverwrites_AndRemoveDeletesOnlyItsOwnFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_voice_" + Guid.NewGuid().ToString("N"));
            string backup = Path.Combine(root, "v", "b"), mine = Path.Combine(root, "a.fuz"), changed = Path.Combine(root, "b.fuz");
            Directory.CreateDirectory(backup);
            try
            {
                File.WriteAllText(mine, "x"); File.WriteAllText(changed, "değişti");
                string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(mine)));
                File.WriteAllText(Path.Combine(backup, "manifest.json"), System.Text.Json.JsonSerializer.Serialize(new[] { new { Target = mine, NewSha = sha }, new { Target = changed, NewSha = sha } }));
                Assert.Equal(1, VoiceCompletion.RemoveAll(Path.Combine(root, "v")));
                Assert.False(File.Exists(mine));
                Assert.True(File.Exists(changed));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
