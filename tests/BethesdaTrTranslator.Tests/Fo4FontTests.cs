using System;
using System.IO;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Fonts;
using BethesdaTrTranslator.Core.Formats;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public sealed class Fo4FontTests
    {
        private const string Sample =
            "fontlib \"Interface\\fonts_en.swf\"\r\n" +
            "validNameChars \"`1234567890qwerty \u00C7\u00D6\u00DC\"\r\n" +
            "validBookChars \"`1234567890qwerty \u00C7\u00D6\u00DC\"\r\n";

        [Fact]
        public void ExtendFontConfig_AddsTurkishLetters_AndIsIdempotent()
        {
            string once = Fallout4FontBuilder.ExtendFontConfig(Sample);
            var lines = once.Split("\r\n");
            Assert.EndsWith("\u00DC" + Fallout4FontBuilder.TurkishExtraChars + "\"", lines[1]);
            Assert.EndsWith("\u00DC" + Fallout4FontBuilder.TurkishExtraChars + "\"", lines[2]);
            Assert.Equal(lines[0], "fontlib \"Interface\\fonts_en.swf\"");
            Assert.Equal(once, Fallout4FontBuilder.ExtendFontConfig(once));
        }

        [Fact]
        public void ShippedFontConfigAsset_HasTurkishLetters()
        {
            string? dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                string p = Path.Combine(dir, "src", "BethesdaTrTranslator.Core", "Assets", "Fallout4Fonts", "fontconfig.txt");
                if (!File.Exists(p)) continue;
                string text = File.ReadAllText(p, Encoding.UTF8);
                foreach (char c in Fallout4FontBuilder.TurkishExtraChars) Assert.Contains(c, text);
                Assert.Contains("fontlib \"Interface\\fonts_en.swf\"", text);
                return;
            }
        }

        /// <summary>Live check against the installed game (read-only); skipped when FO4 is not installed.</summary>
        [Fact]
        [Trait("Category", "Live")]
        public void Live_BuildsPatchedFonts_FromInstalledGame()
        {
            string ba2 = @"C:\Program Files (x86)\Steam\steamapps\common\Fallout 4\Data\Fallout4 - Interface.ba2";
            if (!File.Exists(ba2)) return;
            using var reader = ArchiveFactory.Open(ba2);
            var files = Fallout4FontBuilder.Build(p => reader.Contains(p) ? reader.ReadFile(p) : null);
            Assert.Contains(files, f => f.RelativePath.EndsWith("fonts_console.swf", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(files, f => f.RelativePath.EndsWith("fontconfig.txt", StringComparison.OrdinalIgnoreCase));
            foreach (var f in files.Where(x => x.RelativePath.EndsWith(".swf", StringComparison.OrdinalIgnoreCase)))
                Assert.True(SwfTurkishFontPatcher.ValidateStructure(f.Bytes), f.RelativePath);
        }
    }
}
