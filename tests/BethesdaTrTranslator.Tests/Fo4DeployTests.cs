using System;
using System.IO;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class Fo4DeployTests
    {
        [Theory]
        [InlineData(GameType.Fallout4)]
        [InlineData(GameType.Fallout4VR)]
        public void Fallout4_AlwaysReplacesEnglishFiles(GameType type)
        {
            Assert.Equal(LanguageDeploymentStrategy.ReplaceEnglishFiles,
                PatchInstaller.EffectiveLanguageStrategy(type, LanguageDeploymentStrategy.AddTurkishLanguage));
        }

        [Fact]
        public void Skyrim_KeepsRequestedLanguageStrategy()
        {
            Assert.Equal(LanguageDeploymentStrategy.AddTurkishLanguage,
                PatchInstaller.EffectiveLanguageStrategy(GameType.SkyrimSE, LanguageDeploymentStrategy.AddTurkishLanguage));
        }

        [Theory]
        [InlineData("1.10.163.0", false)]
        [InlineData("1.10.980.0", true)]
        [InlineData("1.10.984.0", true)]
        [InlineData("1.11.137.0", true)]
        public void Fallout4_EditionSplit(string version, bool nextGen) =>
            Assert.Equal(nextGen, PatchInstaller.IsFallout4NextGen(Version.Parse(version)));

        [Fact]
        public void Fallout4_DirectInstallStillRefusesPlugins()
        {
            Assert.Throws<InvalidOperationException>(() =>
                PatchInstaller.ValidateDirectInstallPayload(new[] { "Fallout4.esm" }));
            PatchInstaller.ValidateDirectInstallPayload(new[] { @"Strings\Fallout4_en.STRINGS", @"Interface\Translate_en.txt" });
        }

        [Fact]
        public void F4se_Detection()
        {
            string dir = Path.Combine(Path.GetTempPath(), "aether_f4se_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.False(PatchInstaller.HasF4se(dir));
                File.WriteAllBytes(Path.Combine(dir, "f4se_loader.exe"), new byte[1]);
                Assert.True(PatchInstaller.HasF4se(dir));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
