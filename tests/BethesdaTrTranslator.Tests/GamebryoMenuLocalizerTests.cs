using System.Buffers.Binary;
using System.Text;
using BethesdaTrTranslator.Core.Automation;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class GamebryoMenuLocalizerTests
    {
        [Fact]
        public void ConfirmBox_IsWidenedOnce_AndForeignMenusStay()
        {
            string xml = "<hotrect name=\"options\"><x> -20 </x></hotrect><hotrect name=\"confirm_container\">\r\n<include src=\"list_box.xml\"/>\r\n" +
                         "<text name=\"confirm_question\"><x> -20 </x></text></hotrect><include src=\"includes_StartMenu.xml\"/>";
            string once = GamebryoMenuLocalizer.WidenConfirmBox(xml);
            Assert.Contains("<_item_offset> -60 </_item_offset>", once);
            Assert.Contains("<clipwindow> &false; </clipwindow>", once);
            Assert.Contains("<x> -80 </x>", once);
            Assert.StartsWith("<hotrect name=\"options\"><x> -20 </x>", once);
            Assert.EndsWith("<include src=\"includes_StartMenu.xml\"/>", once); // modun kendi eklemesi korunur
            Assert.Equal(once, GamebryoMenuLocalizer.WidenConfirmBox(once));
            Assert.Equal("<menu/>", GamebryoMenuLocalizer.WidenConfirmBox("<menu/>"));
        }

        [Fact]
        public void HardCodedMenuWords_AreTranslatedOnlyAsWholeStrings()
        {
            string xml = "<string>Raise</string><string> Raise </string><string>Raise it</string><name>Raise</name>";
            Assert.Equal("<string>Artır</string><string> Artır </string><string>Raise it</string><name>Raise</name>",
                GamebryoMenuLocalizer.LocalizeXml(@"menus\caravan_bet_menu.xml", xml, new[] { ("Raise", "Artır") }));
        }

        // Menü dosyasında yalnız <string> içi değişebilir: ad, kimlik ve tuş kodu bozulursa oyun menüyü açamaz.
        [Theory]
        [InlineData(GameType.FalloutNV)]
        [InlineData(GameType.Fallout3)]
        [InlineData(GameType.OblivionClassic)]
        public void Translation_KeepsElementNamesAndIds(GameType game)
        {
            foreach (var (path, rows) in GamebryoMenuLocalizer.XmlRows(game)!)
            {
                string xml = string.Concat(rows.Select((r, i) =>
                    $"<text name=\"{r.En}\"><id> {i} </id><ref src=\"{r.En}\"/><target> {r.En} </target><string> {r.En} </string></text>"));
                string output = GamebryoMenuLocalizer.LocalizeXml(path, xml, rows);
                static string Skeleton(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<string>.*?</string>", "<string/>");
                Assert.Equal(Skeleton(xml), Skeleton(output));
            }
        }

        [Fact]
        public void LooseFiles_AreEnabledWithBackup()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), dir = Path.Combine(root, "My Games", "FalloutNV");
            Directory.CreateDirectory(dir);
            try
            {
                string ini = Path.Combine(dir, "Fallout.ini");
                File.WriteAllText(ini, "[Archive]\r\nSInvalidationFile=ArchiveInvalidation.txt\r\nbInvalidateOlderFiles=0\r\nx=1\r\n");
                GamebryoMenuLocalizer.EnableLooseFiles(GameType.FalloutNV, root, root);
                Assert.Equal("[Archive]\r\nSInvalidationFile=\r\nbInvalidateOlderFiles=1\r\nx=1\r\n", File.ReadAllText(ini));
                Assert.Contains("bInvalidateOlderFiles=0", File.ReadAllText(ini + ".aether_yedek"));
                File.WriteAllText(ini, "[Archive]\r\nx=1\r\n");
                GamebryoMenuLocalizer.EnableLooseFiles(GameType.FalloutNV, root, root);
                Assert.Equal("[Archive]\r\nbInvalidateOlderFiles=1\r\nx=1\r\n", File.ReadAllText(ini));
            }
            finally { Directory.Delete(root, true); }
        }

        private static byte[] Dds(string four, int size, ushort c0, ushort c1, uint bits)
        {
            int block = four == "DXT1" ? 8 : 16, mips = 1, total = 0;
            for (int s = size; ; s /= 2) { total += Math.Max(1, (s + 3) / 4) * Math.Max(1, (s + 3) / 4) * block; if (s <= 1) break; mips++; }
            var b = new byte[128 + total];
            Encoding.ASCII.GetBytes("DDS ").CopyTo(b, 0);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(12), size); BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(16), size);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(28), mips); Encoding.ASCII.GetBytes(four).CopyTo(b, 84);
            for (int p = 128; p < b.Length; p += block)
            {
                if (block == 16) b.AsSpan(p, 8).Fill(0x5A);
                BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(p + block - 8), c0); BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(p + block - 6), c1);
                BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(p + block - 4), bits);
            }
            return b;
        }

        [Theory]
        [InlineData("DXT1")]
        [InlineData("DXT3")]
        [InlineData("DXT5")]
        public void Dds_KeepsUntouchedBlocksAndAlpha(string four)
        {
            byte[] dds = Dds(four, 64, 0xF800, 0x001F, 0x1B1B1B1B);
            var image = new DdsTextImage(dds);
            Assert.Equal(dds, image.Save());
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) { int o = (y * 64 + x) * 3; image.Rgb[o] = 0; image.Rgb[o + 1] = 255; image.Rgb[o + 2] = 0; }
            byte[] edited = image.Save();
            int block = four == "DXT1" ? 8 : 16;
            Assert.Equal(dds.Length, edited.Length);
            Assert.NotEqual(dds.AsSpan(128, block).ToArray(), edited.AsSpan(128, block).ToArray());
            Assert.Equal(dds.AsSpan(128 + block, 255 * block).ToArray(), edited.AsSpan(128 + block, 255 * block).ToArray());
            if (block == 16) Assert.Equal(dds.AsSpan(128, 8).ToArray(), edited.AsSpan(128, 8).ToArray());
            var again = new DdsTextImage(edited);
            Assert.True(again.Rgb[1] > 240 && again.Rgb[0] < 12);
        }

        [Fact]
        public void TextureRecipes_AllLayersExist_AndMissingTexturesAreSkipped()
        {
            var recipes = GamebryoMenuLocalizer.Recipes();
            Assert.True(recipes.Count >= 20);
            var names = typeof(GamebryoMenuLocalizer).Assembly.GetManifestResourceNames();
            foreach (var step in recipes.SelectMany(r => r.Steps).Where(s => s[0] is "yazi" or "alfa"))
                Assert.Contains($"BethesdaTrTranslator.Core.Resources.resim.{step[1]}.gz", names);
            Assert.Empty(TextureTextLocalizer.Build(recipes, _ => null, _ => Array.Empty<byte>()));
        }
    }
}
