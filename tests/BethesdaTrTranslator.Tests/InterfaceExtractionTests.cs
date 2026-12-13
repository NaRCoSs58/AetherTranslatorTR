using System;
using System.IO;
using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests;

public sealed class InterfaceExtractionTests
{
    [Fact]
    public void SkyrimInterfaceText_IsExtractedFromBsaAndWrittenAsTranslatedDataFile()
    {
        string root = Path.Combine(Path.GetTempPath(), "AetherInterfaceBsa_" + Guid.NewGuid().ToString("N"));
        string data = Path.Combine(root, "Data");
        string output = Path.Combine(Path.GetTempPath(), "AetherInterfaceOut_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        try
        {
            File.WriteAllBytes(Path.Combine(root, "SkyrimSE.exe"), Array.Empty<byte>());
            string source = "$KEY_HEALTH\tHealth <b>Current</b>\\nNext\r\n$KEY_STAMINA\tStamina";
            byte[] utf16 = new UnicodeEncoding(false, true).GetPreamble().Concat(new UnicodeEncoding(false, true).GetBytes(source)).ToArray();
            File.WriteAllBytes(Path.Combine(data, "Skyrim - Interface.bsa"), EngineTests.BuildSyntheticBsaV105("Interface", "Translate_ENGLISH.txt", utf16));

            var profile = GameCatalog.SkyrimSE;
            var workspace = PluginScanner.ExtractAllTranslatableText(profile, root, Array.Empty<DiscoveredPlugin>(), forceUtf8: false);
            Assert.Equal(2, workspace.Entries.Count);
            Assert.Equal("$KEY_HEALTH", workspace.Entries[0].InterfaceKey);
            Assert.Equal("Health <b>Current</b>\\nNext", workspace.Entries[0].OriginalText);
            foreach (var entry in workspace.Entries) entry.TranslatedText = entry.OriginalText.Replace("Health", "Can").Replace("Current", "Mevcut").Replace("Next", "Sonraki").Replace("Stamina", "Dayanıklılık");

            var result = PatchInstaller.Deploy(profile, root, workspace, Array.Empty<DiscoveredPlugin>(), new TranslationOptions
            {
                InstallMode = InstallMode.ModExport,
                OutputDirectory = output,
                ModName = "InterfaceTest",
                CreateZipArchive = false,
                ForceUtf8 = false,
                PatchTurkishFontGlyphs = false
            });
            string target = Path.Combine(result.OutputFolder, "Interface", "Translate_ENGLISH.txt");
            byte[] deployedBytes = File.ReadAllBytes(target);
            string deployed = new UnicodeEncoding(false, true, true).GetString(deployedBytes, 2, deployedBytes.Length - 2);
            Assert.Contains("$KEY_HEALTH\tCan <b>Mevcut</b>\\nSonraki", deployed);
            Assert.Contains("$KEY_STAMINA\tDayanıklılık", deployed);
        }
        finally
        {
            if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
            Directory.Delete(root, recursive: true);
        }
    }
}
