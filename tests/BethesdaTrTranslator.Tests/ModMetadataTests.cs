using System.IO;
using BethesdaTrTranslator.Core.Games;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class ModMetadataTests
    {
        private static string Mod(string folder, string? ini = null)
        {
            string dir = Path.Combine(Path.GetTempPath(), "aether_meta_" + Path.GetRandomFileName(), folder);
            Directory.CreateDirectory(dir);
            if (ini != null) File.WriteAllText(Path.Combine(dir, "meta.ini"), ini);
            return dir;
        }

        [Fact]
        public void TurkishTranslationMod_IsDetectedFromName()
        {
            var m = ModMetadata.Read(Mod("SkyUI - Turkish Translation"));
            Assert.True(m.IsTranslationMod);
        }

        [Fact]
        public void NormalMod_IsNotTranslation_AndNexusIdComesFromMetaIni()
        {
            var m = ModMetadata.Read(Mod("SkyUI", "[General]\r\nmodid=12604\r\nnexusDescription=Translations available in many languages\r\n"));
            Assert.False(m.IsTranslationMod);
            Assert.Equal(12604, m.NexusId);
        }

        [Fact]
        public void NexusIdIsParsedFromInstallationFileName()
        {
            var m = ModMetadata.Read(Mod("SkyUI", "[General]\r\ninstallationFile=SkyUI 12604 6.12 2026-12-06T13-45Z Ae46WdHwC.zip\r\n"));
            Assert.Equal(12604, m.NexusId);
        }
    
        [Theory]
        [InlineData("Skyrim Script Extender (SKSE64)")]
        [InlineData("Address Library for SKSE Plugins")]
        [InlineData("F4SE")]
        [InlineData("Address Library for F4SE Plugins")]
        [InlineData("xNVSE")]
        [InlineData("PapyrusUtil SE")]
        public void ScriptExtendersAndFrameworks_AreNeverTranslated(string folder)
        {
            Assert.True(ModMetadata.Read(Mod(folder)).IsFramework);
        }

        [Fact]
        public void FrameworkIsDetectedFromLoaderFilesToo()
        {
            string dir = Mod("Some Mod");
            File.WriteAllText(Path.Combine(dir, "skse64_loader.exe"), "x");
            Assert.True(ModMetadata.Read(dir).IsFramework);
        }

        [Theory]
        [InlineData("SkyUI")]
        [InlineData("Immersive Armors")]
        [InlineData("Unofficial Skyrim Special Edition Patch")]
        [InlineData("Settlement Keywords")]
        public void TextBearingMods_AreNotFrameworks(string folder)
        {
            var m = ModMetadata.Read(Mod(folder));
            Assert.False(m.IsFramework);
            Assert.False(m.IsNonTextCategory);
        }

        [Fact]
        public void NonTextCategory_IsDetected()
        {
            Assert.True(ModMetadata.Read(Mod("Cool Look", "[General]\r\ncategory=ENB Presets\r\n")).IsNonTextCategory);
            Assert.False(ModMetadata.Read(Mod("Cool Armor", "[General]\r\ncategory=Armour\r\n")).IsNonTextCategory);
        }
    }
}