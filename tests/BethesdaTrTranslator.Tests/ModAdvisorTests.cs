using System;
using System.IO;
using System.Text;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModAdvisorTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "aether_advisor_" + Guid.NewGuid().ToString("N"));
        public ModAdvisorTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        // Minimal Skyrim plugin: only an empty TES4 header record (no visible text).
        private string TextlessPlugin(string name)
        {
            string p = Path.Combine(_root, name);
            var b = new byte[24];
            Encoding.ASCII.GetBytes("TES4").CopyTo(b, 0);
            File.WriteAllBytes(p, b);
            return p;
        }

        [Fact]
        public void ForeignTranslationPack_IsSkipped()
        {
            string p = TextlessPlugin("Mod_DE.esp");
            var d = ModTranslationAdvisor.Decide(new ModMetadata { IsTranslationMod = true, Reason = "german" }, new[] { p });
            Assert.False(d.ShouldTranslate);
            Assert.Contains("ATLANDI", d.Verdict);
        }

        [Fact]
        public void SameNamedBsa_WithoutText_DoesNotMarkTextlessPlugin()
        {
            string p = TextlessPlugin("Mod.esp");
            File.WriteAllBytes(Path.Combine(_root, "Mod.bsa"),
                EngineTests.BuildSyntheticBsaV105("textures\\mod", "a.dds", new byte[64]));
            var d = ModTranslationAdvisor.Decide(new ModMetadata(), new[] { p });
            Assert.False(d.ShouldTranslate);
        }

        [Fact]
        public void SameNamedBsa_WithStrings_MarksTextlessPlugin()
        {
            string p = TextlessPlugin("Mod.esp");
            File.WriteAllBytes(Path.Combine(_root, "Mod.bsa"),
                EngineTests.BuildSyntheticBsaV105("strings", "mod_english.strings", new byte[64]));
            Assert.True(ModTranslationAdvisor.BsaHasTextFiles(Path.Combine(_root, "Mod.bsa")));
            var d = ModTranslationAdvisor.Decide(new ModMetadata(), new[] { p });
            Assert.True(d.ShouldTranslate);
        }
    }
}
