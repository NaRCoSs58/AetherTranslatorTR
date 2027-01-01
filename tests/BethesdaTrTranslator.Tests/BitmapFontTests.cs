using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BethesdaTrTranslator.Core.Fonts;
using Xunit;

namespace BethesdaTrTranslator.Tests
{
    public class BitmapFontTests
    {
        // ---------- synthetic font: every glyph is a filled block, accents/cedilla have recognisable shapes ----------

        /// <summary>Rows of '#' (opaque) and '.' (transparent) for each synthetic glyph; all others are a 6x9 block.</summary>
        private static string[] Shape(byte code) => code switch
        {
            0x53 => Block(8, 10),                                              // S
            0x73 => Block(7, 7),                                               // s
            0x43 => Block(8, 10),                                              // C
            0x63 => Block(7, 7),                                               // c
            0xC7 => Block(8, 10).Concat(new[] { "...##...", "...##...", "...##..." }).ToArray(), // Ç (+3 cedilla rows)
            0xE7 => Block(7, 7).Concat(new[] { "...#...", "...#..." }).ToArray(),                 // ç (+2)
            0x41 => Block(8, 10),                                              // A
            0xC2 => new[] { "...##...", "..####..", "........", "........" }.Concat(Block(8, 10)).ToArray(), // Â: peak, wide, 2 gap
            0x61 => Block(7, 7),                                               // a
            0xE2 => new[] { "...#...", "..###..", "......." }.Concat(Block(7, 7)).ToArray(),        // â: peak, wide, 1 gap
            0x47 => Block(8, 10),                                              // G
            0x67 => Block(7, 9),                                               // g
            0x49 => Block(4, 10),                                              // I
            0x69 => new[] { "..##", "....", "..##", "..##", "..##", "..##", "..##", "..##", "..##" }.ToArray(), // i: dot, 1 gap, 7-row stem
            _ => Block(6, 9)
        };

        private static string[] Block(int w, int h) => Enumerable.Repeat(new string('#', w), h).ToArray();

        // bottomAlign / view metrics per glyph so the derived metrics are checkable.
        private static (float cvw, float cvh, float left, float right, float bottom) Metrics(byte code)
        {
            var s = Shape(code);
            float baseBottom = 5;
            float bottom = code switch
            {
                0xC7 => baseBottom - 3,   // cedilla hangs below the baseline
                0xE7 => baseBottom - 2,
                _ => baseBottom
            };
            return (s[0].Length, s.Length, 1, 1, bottom);
        }

        private const int TexSize = 256;

        /// <summary>16x16 grid of 16-pixel cells, glyph drawn at the cell's top-left; leaves plenty of free texture.</summary>
        private static (byte[] fnt, byte[] tex) BuildFont(int texSize = TexSize, bool omit = false, int skipCode = -1, Func<byte, string[]?>? shapes = null)
        {
            var pixels = new byte[texSize * texSize * 4];
            var font = new BitmapFont { LineHeight = 14f, TexName = "synthetic_font" };
            for (int code = 0; code < 256; code++)
            {
                var g = font.Glyphs[code];
                if (code == skipCode) continue; // unused glyph (zero size)
                var shape = shapes?.Invoke((byte)code) ?? Shape((byte)code);
                int cx = (code % 16) * 16, cy = (code / 16) * 16;
                for (int y = 0; y < shape.Length; y++)
                    for (int x = 0; x < shape[y].Length; x++)
                        if (shape[y][x] != '.')
                        {
                            int o = ((cy + y) * texSize + cx + x) * 4;
                            pixels[o] = 255; pixels[o + 1] = 255; pixels[o + 2] = 255; pixels[o + 3] = shape[y][x] == '+' ? (byte)40 : (byte)255;
                        }
                int w = shape[0].Length, h = shape.Length;
                g.SetRect((float)cx / texSize, (float)cy / texSize, (float)(cx + w) / texSize, (float)(cy + h) / texSize);
                var m = Metrics((byte)code);
                g.CharViewWidth = m.cvw; g.CharViewHeight = m.cvh; g.LeftSpace = m.left; g.RightSpace = m.right; g.BottomAlign = m.bottom;
            }
            var tex = new BitmapTexture(texSize, texSize, pixels);
            return (font.ToBytes(), tex.ToBytes());
        }

        private static string[] Image(byte[] fnt, byte[] tex, int code)
        {
            var f = BitmapFont.Read(fnt);
            var t = BitmapTexture.Read(tex);
            var img = t.CropGlyph(f.Glyphs[code])!;
            return Enumerable.Range(0, img.Height)
                .Select(y => new string(Enumerable.Range(0, img.Width).Select(x => img.Pixels[(y * img.Width + x) * 4 + 3] > 0 ? '#' : '.').ToArray()))
                .ToArray();
        }

        // ---------- codec ----------

        [Fact]
        public void CodecRoundTripsFntAndTexByteForByte()
        {
            var (fnt, tex) = BuildFont();
            Assert.Equal(14632, fnt.Length);
            Assert.Equal(fnt, BitmapFont.Read(fnt).ToBytes());
            Assert.Equal(tex, BitmapTexture.Read(tex).ToBytes());
            Assert.Equal("synthetic_font", BitmapFont.Read(fnt).TexName);
            Assert.Equal(TexSize, BitmapTexture.Read(tex).Width);
        }

        [Fact]
        public void CodecRejectsWrongSizesAndHeaders()
        {
            var (fnt, tex) = BuildFont();
            Assert.Throws<InvalidDataException>(() => BitmapFont.Read(fnt.Take(fnt.Length - 1).ToArray()));
            Assert.Throws<InvalidDataException>(() => BitmapFont.Read(fnt.Concat(new byte[] { 0 }).ToArray()));
            Assert.Throws<InvalidDataException>(() => BitmapTexture.Read(tex.Take(tex.Length - 4).ToArray()));
            Assert.Throws<InvalidDataException>(() => BitmapTexture.Read(new byte[] { 1, 0, 0, 0 }));
            var bad = (byte[])tex.Clone();
            BitConverter.GetBytes(-5).CopyTo(bad, 0);
            Assert.Throws<InvalidDataException>(() => BitmapTexture.Read(bad));
        }

        // ---------- Turkish patch ----------

        [Fact]
        public void Patch_BuildsTheSixTurkishGlyphsFromExistingOnes()
        {
            var (fnt, tex) = BuildFont();
            var result = BitmapFontTurkishPatcher.Patch(fnt, tex);

            Assert.True(result.Success, result.Message);
            Assert.Equal(6, result.Slots.Count);

            // Ş / ş: base letter + cedilla rows taken from Ç / ç
            Assert.Equal(Block(8, 10).Concat(new[] { "...##...", "...##...", "...##..." }), Image(result.Fnt, result.Tex, 0xDE));
            Assert.Equal(Block(7, 7).Concat(new[] { "...#...", "...#..." }), Image(result.Fnt, result.Tex, 0xFE));

            // İ: dot (1 row) + 1 gap row above I, centred over the 4-wide stem
            Assert.Equal(new[] { "..##", "....", }.Concat(Block(4, 10)), Image(result.Fnt, result.Tex, 0xDD));
            // ı: i without its dot/gap
            Assert.Equal(Enumerable.Repeat("..##", 7), Image(result.Fnt, result.Tex, 0xFD));

            // Ğ / ğ: circumflex turned upside down (wide row first, then peak) + original gap, over G / g
            Assert.Equal(new[] { "..####..", "...##...", "........", "........" }.Concat(Block(8, 10)), Image(result.Fnt, result.Tex, 0xD0));
            Assert.Equal(new[] { "..###..", "...#...", "......." }.Concat(Block(7, 9)), Image(result.Fnt, result.Tex, 0xF0));
        }

        [Fact]
        public void Patch_DerivesMetricsFromTheAccentedReferenceGlyphs_AndKeepsAllOtherGlyphsIntact()
        {
            var (fnt, tex) = BuildFont();
            var result = BitmapFontTurkishPatcher.Patch(fnt, tex);
            Assert.True(result.Success, result.Message);

            var before = BitmapFont.Read(fnt);
            var after = BitmapFont.Read(result.Fnt);
            var texBefore = BitmapTexture.Read(tex);
            var texAfter = BitmapTexture.Read(result.Tex);

            // Ş: 13 rows tall, bottomAlign follows Ç - C (-3)
            var sCed = after.Glyphs[0xDE];
            Assert.Equal(13f, sCed.CharViewHeight);
            Assert.Equal(8f, sCed.CharViewWidth);
            Assert.Equal(5f - 3f, sCed.BottomAlign);
            Assert.Equal(before.Glyphs[0x53].LeftSpace, sCed.LeftSpace);
            Assert.Equal(before.Glyphs[0x53].RightSpace, sCed.RightSpace);

            var slots = new HashSet<int> { 0xD0, 0xDD, 0xDE, 0xF0, 0xFD, 0xFE };
            Assert.Equal(before.TexNameBytes, after.TexNameBytes);
            Assert.Equal(before.LineHeight, after.LineHeight);
            for (int c = 0; c < 256; c++)
            {
                if (slots.Contains(c)) continue;
                Assert.Equal(before.Glyphs[c].ToBytes(), after.Glyphs[c].ToBytes());
                Assert.Equal(texBefore.CropGlyph(before.Glyphs[c])!.Pixels, texAfter.CropGlyph(after.Glyphs[c])!.Pixels);
            }
            // The six new glyphs live fully inside the texture and do not overlap any other glyph.
            var rects = Enumerable.Range(0, 256).Where(c => !slots.Contains(c)).Select(c => Rect(after.Glyphs[c], texAfter)).ToList();
            foreach (int s in slots)
            {
                var r = Rect(after.Glyphs[s], texAfter);
                Assert.True(r.x >= 0 && r.y >= 0 && r.x + r.w <= texAfter.Width && r.y + r.h <= texAfter.Height);
                Assert.DoesNotContain(rects, o => r.x < o.x + o.w && o.x < r.x + r.w && r.y < o.y + o.h && o.y < r.y + r.h);
            }
        }

        private static (int x, int y, int w, int h) Rect(BitmapGlyph g, BitmapTexture t)
        {
            int x = (int)Math.Round(g.X1 * t.Width), y = (int)Math.Round(g.Y1 * t.Height);
            return (x, y, (int)Math.Round(g.X4 * t.Width) - x, (int)Math.Round(g.Y4 * t.Height) - y);
        }

        // Glow fonts pad every glyph with a faint halo and the cedilla starts inside that padding; cutting at the image
        // height of c kept only the faint tail, so New Vegas drew "ş" as "s".
        [Fact]
        public void Patch_KeepsTheCedilla_WhenTheGlyphHasAHaloBelowTheLetter()
        {
            string[] plain = Enumerable.Repeat("#######", 5).Concat(new[] { "+++++++", "+++++++" }).ToArray();
            var (fnt, tex) = BuildFont(shapes: code => code switch
            {
                0x63 or 0x73 => plain,
                0xE7 => Enumerable.Repeat("#######", 5).Concat(new[] { "...#...", "...#...", "...+..." }).ToArray(),
                _ => null
            });
            var result = BitmapFontTurkishPatcher.Patch(fnt, tex);
            Assert.True(result.Success, result.Message);

            var font = BitmapFont.Read(result.Fnt);
            var img = BitmapTexture.Read(result.Tex).CropGlyph(font.Glyphs[0xFE])!;
            foreach (int row in new[] { 5, 6 })
                Assert.Equal(255, img.Pixels[(row * img.Width + 3) * 4 + 3]);
        }

        [Fact]

        public void Verify_AcceptsPatchedFont_AndRejectsAnEmptyTurkishSlot()
        {
            var (fnt, tex) = BuildFont();
            var result = BitmapFontTurkishPatcher.Patch(fnt, tex);
            Assert.True(BitmapFontTurkishPatcher.Verify(result.Fnt, result.Tex, out string msg), msg);

            // A font whose Ş slot has no glyph at all is not usable for Turkish.
            var (emptyFnt, emptyTex) = BuildFont(skipCode: 0xDE);
            Assert.False(BitmapFontTurkishPatcher.Verify(emptyFnt, emptyTex, out string emptyMsg));
            Assert.Contains("Ş", emptyMsg);
        }

        [Fact]
        public void Patch_FailsClosedWhenTheTextureHasNoRoom_ReturningTheOriginalBytes()
        {
            // Fill every pixel outside the glyph rectangles with opaque ink so no free area remains.
            var (fnt, tex) = BuildFont();
            var t = BitmapTexture.Read(tex);
            var f = BitmapFont.Read(fnt);
            var inside = new bool[t.Width * t.Height];
            foreach (var g in f.Glyphs)
            {
                var (rx, ry, rw, rh) = t.GlyphRect(g);
                for (int y = ry; y < ry + rh; y++)
                    for (int x = rx; x < rx + rw; x++) inside[y * t.Width + x] = true;
            }
            for (int i = 0; i < inside.Length; i++)
                if (!inside[i]) { t.Pixels[i * 4] = 255; t.Pixels[i * 4 + 3] = 255; }
            byte[] full = t.ToBytes();

            var result = BitmapFontTurkishPatcher.Patch(fnt, full);

            Assert.False(result.Success);
            Assert.Contains("yer", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(fnt, result.Fnt);
            Assert.Equal(full, result.Tex);
        }

        [Fact]
        public void Patch_FailsClosedWhenARequiredBaseGlyphIsMissing()
        {
            var (fnt, tex) = BuildFont(skipCode: 0xC7); // no Ç => no cedilla source
            var result = BitmapFontTurkishPatcher.Patch(fnt, tex);
            Assert.False(result.Success);
            Assert.Contains("0xC7", result.Message);
            Assert.Equal(fnt, result.Fnt);
            Assert.Equal(tex, result.Tex);
        }
    }
}
