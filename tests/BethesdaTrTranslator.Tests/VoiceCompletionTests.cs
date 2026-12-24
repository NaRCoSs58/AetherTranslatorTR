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

        [Theory]
        [InlineData("(She nods)", "")]
        [InlineData("*Stares intently*", "")]
        [InlineData("(sighs) I\u2019m <Alias=Player>  ready\u2026", "I'm ready...")]
        public void Speakable_DropsStageNotes(string text, string expected) => Assert.Equal(expected, VoiceSynthesizer.Speakable(text));

        [Fact]
        public void Speakers_MatchTheSexOfTheVoice()
        {
            Assert.All(VoiceSynthesizer.GeneralVoices, v => Assert.Equal(VoiceSynthesizer.SpeakerFor(v, VoiceSynthesizer.IsFemale(v)), VoiceSynthesizer.SpeakerFor(v.ToLowerInvariant(), !VoiceSynthesizer.IsFemale(v))));
            Assert.NotEqual(VoiceSynthesizer.SpeakerFor("ModVoiceX", true), VoiceSynthesizer.SpeakerFor("ModVoiceX", false));
        }

        [Fact]
        public void Master_DoublesTheRate_AndLevelsTheVoice()
        {
            var quiet = Enumerable.Range(0, 22050).Select(i => (short)(500 * Math.Sin(i * 0.05))).ToArray();
            var o = VoiceSynthesizer.Master(quiet);
            Assert.Equal(22050 * 2 + XwmaCodec.Rate / 4, o.Length);
            Assert.InRange(o.Max(), 5500, 6500);
        }

        [Fact]
        public void Fuz_KeepsLipAndSound()
        {
            var (lip, sound) = XwmaCodec.SplitFuz(XwmaCodec.Fuz(new byte[] { 1, 2, 3 }, new byte[] { 4, 5 }));
            Assert.Equal(new byte[] { 1, 2, 3 }, lip);
            Assert.Equal(new byte[] { 4, 5 }, sound);
        }

        [Fact]
        public void StoryMod_IsWellFormed_AndLightPlugin()
        {
            byte[] tr = StoryMod.Build(false);
            Assert.Equal(0x200u, BitConverter.ToUInt32(tr, 8) & 0x200u);
            var p = VoicePlugin.Read(tr); var en = VoicePlugin.Read(StoryMod.Build(true));
            Assert.Equal(new[] { "Skyrim.esm" }, p.Masters);
            Assert.Equal(12, p.Lines.Count);
            Assert.Equal(p.Lines.Select(l => (l.InfoId, l.Response, l.Quest, l.Topic)), en.Lines.Select(l => (l.InfoId, l.Response, l.Quest, l.Topic)));
            Assert.All(p.Lines, l => { Assert.Equal("AetherHikaye", l.Quest); Assert.InRange(l.InfoId & 0xFFFFFF, 0x800u, 0xFFFu); Assert.True(l.RawText.Length <= 200); });
        }

        [Fact]
        public void MadeVoices_AreWrittenOnce_AndRemovable()
        {
            string root = Path.Combine(Path.GetTempPath(), "aether_yapay_" + Guid.NewGuid().ToString("N")), data = Path.Combine(root, "Data"), backups = Path.Combine(root, "v");
            Directory.CreateDirectory(data);
            try
            {
                string clip = Path.Combine(root, "hazir.fuz"), esp = Path.Combine(data, StoryMod.FileName);
                File.WriteAllBytes(clip, new byte[100]);
                File.WriteAllBytes(esp, StoryMod.Build(false));
                var voices = new VoiceCompletion(data);
                var plugin = new DiscoveredPlugin { FilePath = esp, FileName = StoryMod.FileName };
                var gap = voices.Inspect(plugin, StoryMod.Build(true));
                var plan = voices.PlanSynthesis(gap, StoryMod.Build(true));
                Assert.Equal(12 * VoiceSynthesizer.GeneralVoices.Count(), plan.Count);
                var made = plan.Select(l => (l.Relative, clip)).ToList();
                Assert.Equal(plan.Count, voices.Apply(gap, backups, made));
                Assert.Equal(0, voices.Apply(gap, backups, made));
                Assert.Empty(voices.Inspect(plugin, StoryMod.Build(true)).Silent); // oyunun arayacağı adla yazıldı
                Assert.Equal(plan.Count, VoiceCompletion.RemoveAll(backups));
                Assert.True(File.Exists(clip));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}