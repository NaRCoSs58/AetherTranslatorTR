using System.Text;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    /// <summary>Oyun içi mod yöneticisi menüleri (MCM Helper, Fallout 4 MCM, SKSE Menu Framework).</summary>
    public sealed class MenuJsonCodecTests
    {
        private const string Mcm = @"MCM\Config\MyMod\config.json";
        private const string Strings = @"SKSE\Plugins\SKSEMenuFrameworkStrings.json";

        [Fact]
        public void Mcm_ReadsOnlyVisibleText_AndKeepsEverythingElse()
        {
            byte[] src = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(@"{
  // yorum
  ""modName"": ""MyMod"", ""displayName"": ""My Mod"",
  ""content"": [
    { ""id"": ""bOn:Main"", ""text"": ""Enable feature"", ""type"": ""toggle"", ""help"": ""$KEY_HELP"",
      ""valueOptions"": { ""options"": [""Low"", ""High""], ""sourceType"": ""ModSettingInt"" } },
  ]
}
")).ToArray();
            var texts = MenuJsonCodec.Read(src, Mcm);
            Assert.Equal(new[] { "My Mod", "Enable feature", "Low", "High" }, texts.Select(t => t.Value));

            byte[] done = MenuJsonCodec.Write(src, Mcm, new Dictionary<int, string> { [1] = "Özelliği \"aç\"", [3] = "Yüksek" });
            Assert.True(MenuJsonCodec.SameShape(src, done));
            Assert.Equal(new[] { "My Mod", "Özelliği \"aç\"", "Low", "Yüksek" }, MenuJsonCodec.Read(done, Mcm).Select(t => t.Value));
            string text = Encoding.UTF8.GetString(done);
            Assert.Contains("// yorum", text);
            Assert.Contains("$KEY_HELP", text);
            Assert.Equal(src, MenuJsonCodec.Write(src, Mcm, new Dictionary<int, string>()));
        }

        [Fact]
        public void Mcm_StringOptions_AreStoredValues_NotTranslated()
        {
            byte[] src = Encoding.UTF8.GetBytes(@"{""text"":""Mode"",""valueOptions"":{""options"":[""Low""],""sourceType"":""ModSettingString""}}");
            Assert.Equal(new[] { "Mode" }, MenuJsonCodec.Read(src, Mcm).Select(t => t.Value));
        }

        [Fact]
        public void Mcm_KeybindsFile_AndDescriptions_AreTranslated()
        {
            const string keybinds = @"MCM\Config\MyMod\keybinds.json";
            Assert.True(MenuJsonCodec.IsMenuJson(keybinds));
            byte[] src = Encoding.UTF8.GetBytes(@"{""modName"":""MyMod"",""keybinds"":[{""id"":""x"",""desc"":""Open the menu""}]}");
            Assert.Equal(new[] { "Open the menu" }, MenuJsonCodec.Read(src, keybinds).Select(t => t.Value));
        }

        [Fact]
        public void FlatStrings_AndBrokenJson()
        {
            Assert.Equal("Mod Control Panel", Assert.Single(MenuJsonCodec.Read(Encoding.UTF8.GetBytes(@"{""a.b"":""Mod Control Panel"",""n"":1}"), Strings)).Value);
            Assert.Empty(MenuJsonCodec.Read(Encoding.UTF8.GetBytes("{ bozuk"), Strings));
            Assert.False(MenuJsonCodec.IsMenuJson(@"SKSE\Plugins\Other.json"));
        }

        [Fact]
        public void TurkishGlyphs_AreSwitchedOn() =>
            Assert.Equal("[Language]\r\nEnableTurkish = true\r\nEnableThai = false\r\n", Encoding.Latin1.GetString(
                MenuJsonCodec.EnableTurkishGlyphs(Encoding.Latin1.GetBytes("[Language]\r\nEnableTurkish = false\r\nEnableThai = false\r\n"))));

        [Fact]
        public void PluginFromAnotherGame_IsRefused()
        {
            const string common = @"C:\Steam\common\";
            Assert.True(ModInPlaceWriter.BelongsToAnotherGame(common + @"Skyrim Special Edition\Data\a.esp", common + @"Fallout 4\Data"));
            Assert.False(ModInPlaceWriter.BelongsToAnotherGame(common + @"Fallout 4\Data\a.esp", common + @"Fallout 4\Data"));
            Assert.False(ModInPlaceWriter.BelongsToAnotherGame(@"D:\MO2\mods\X\a.esp", common + @"Fallout 4\Data"));
        }
    }
}
