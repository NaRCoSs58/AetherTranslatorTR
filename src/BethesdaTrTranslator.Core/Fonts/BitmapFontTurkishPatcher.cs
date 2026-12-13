using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BethesdaTrTranslator.Core.Fonts
{
    public sealed class BitmapFontPatchSlot
    {
        public byte Code { get; init; }
        public char Letter { get; init; }
        public int X { get; init; }
        public int Y { get; init; }
        public int Width { get; init; }
        public int Height { get; init; }
    }

    public sealed class BitmapFontPatchResult
    {
        public bool Success { get; init; }
        public string Message { get; init; } = string.Empty;
        /// <summary>Patched .fnt (or the untouched input when <see cref="Success"/> is false).</summary>
        public byte[] Fnt { get; init; } = Array.Empty<byte>();
        public byte[] Tex { get; init; } = Array.Empty<byte>();
        public IReadOnlyList<BitmapFontPatchSlot> Slots { get; init; } = Array.Empty<BitmapFontPatchSlot>();
    }

    /// <summary>
    /// Adds the six Turkish letters that the single-byte code page 1254 needs to a Gamebryo bitmap font
    /// (Fallout 3 / New Vegas layout). The glyph table is indexed by the raw byte, so CP1254 text lands on
    /// 0xD0 Ğ, 0xDD İ, 0xDE Ş, 0xF0 ğ, 0xFD ı, 0xFE ş, where vanilla fonts draw the Icelandic letters Ð Ý Þ ð ý þ.
    /// The new glyphs are composed from glyphs the font already contains (S + Ç's cedilla, I + the dot of i,
    /// G + a turned circumflex, ...) so they match the font's style; all other 250 glyphs stay untouched.
    /// </summary>
    public static class BitmapFontTurkishPatcher
    {
        private const int Capital = 0, Small = 1;

        private sealed record Slot(byte Code, char Letter);

        private static readonly Slot[] Slots =
        {
            new(0xD0, 'Ğ'), new(0xDD, 'İ'), new(0xDE, 'Ş'), new(0xF0, 'ğ'), new(0xFD, 'ı'), new(0xFE, 'ş')
        };

        /// <summary>Per-row metric change learnt from a reference pair (accented glyph vs. its plain base).</summary>
        private readonly record struct RowFactors(float ViewHeight, float BottomAlign);

        private sealed class Built
        {
            public BitmapImage Image = null!;
            public BitmapGlyph Metrics = null!;
        }

        public static BitmapFontPatchResult Patch(byte[] fntBytes, byte[] texBytes)
        {
            BitmapFont font;
            BitmapTexture tex;
            try
            {
                font = BitmapFont.Read(fntBytes);
                tex = BitmapTexture.Read(texBytes);
            }
            catch (InvalidDataException ex)
            {
                return Fail(fntBytes, texBytes, "Font dosyası okunamadı: " + ex.Message);
            }

            var built = new Dictionary<byte, Built>();
            try
            {
                built[0xDE] = BuildCedilla(font, tex, 0x53, 0xC7, 0x43);   // Ş
                built[0xFE] = BuildCedilla(font, tex, 0x73, 0xE7, 0x63);   // ş
                built[0xDD] = BuildDottedCapitalI(font, tex);              // İ
                built[0xFD] = BuildDotlessI(font, tex);                    // ı
                built[0xD0] = BuildBreve(font, tex, 0x47, 0xC2, 0x41);     // Ğ
                built[0xF0] = BuildBreve(font, tex, 0x67, 0xE2, 0x61);     // ğ
            }
            catch (InvalidOperationException ex)
            {
                return Fail(fntBytes, texBytes, ex.Message);
            }

            // Work on copies; only commit when every glyph found a place.
            var newFont = BitmapFont.Read(fntBytes);
            var newTex = BitmapTexture.Read(texBytes);
            var targetCodes = Slots.Select(s => (int)s.Code).ToHashSet();

            // Free the old (Icelandic) cells, but never pixels a non-target glyph also points at.
            var otherRects = Enumerable.Range(0, 256).Where(c => !targetCodes.Contains(c))
                .Select(c => newTex.GlyphRect(newFont.Glyphs[c])).Where(r => r.W > 0 && r.H > 0).ToList();
            var oldCells = new Dictionary<byte, (int X, int Y)>();
            foreach (var s in Slots)
            {
                var r = newTex.GlyphRect(newFont.Glyphs[s.Code]);
                if (r.W > 0 && r.H > 0) oldCells[s.Code] = (r.X, r.Y);
                ClearRect(newTex, r, otherRects);
            }

            var placed = new List<BitmapFontPatchSlot>();
            var occupied = BuildOccupancy(newTex, otherRects);
            foreach (var s in Slots)
            {
                var b = built[s.Code];
                int w = b.Image.Width, h = b.Image.Height;
                (int X, int Y)? pos = null;
                if (oldCells.TryGetValue(s.Code, out var old) && IsFree(occupied, newTex.Width, newTex.Height, old.X, old.Y, w, h))
                    pos = old;
                pos ??= FindFreeSpot(occupied, newTex.Width, newTex.Height, w, h);
                if (pos == null)
                    return Fail(fntBytes, texBytes, $"Dokuda {s.Letter} (0x{s.Code:X2}) glifi için {w}x{h} boş yer yok; yama uygulanmadı.");

                Blit(newTex, b.Image, pos.Value.X, pos.Value.Y);
                MarkOccupied(occupied, newTex.Width, newTex.Height, pos.Value.X, pos.Value.Y, w, h);

                var g = newFont.Glyphs[s.Code];
                g.SetRect((float)pos.Value.X / newTex.Width, (float)pos.Value.Y / newTex.Height,
                          (float)(pos.Value.X + w) / newTex.Width, (float)(pos.Value.Y + h) / newTex.Height);
                g.CharViewWidth = b.Metrics.CharViewWidth;
                g.CharViewHeight = b.Metrics.CharViewHeight;
                g.LeftSpace = b.Metrics.LeftSpace;
                g.RightSpace = b.Metrics.RightSpace;
                g.BottomAlign = b.Metrics.BottomAlign;
                placed.Add(new BitmapFontPatchSlot { Code = s.Code, Letter = s.Letter, X = pos.Value.X, Y = pos.Value.Y, Width = w, Height = h });
            }

            byte[] outFnt = newFont.ToBytes();
            byte[] outTex = newTex.ToBytes();
            if (!Verify(outFnt, outTex, out string verifyMessage))
                return Fail(fntBytes, texBytes, "Üretilen font doğrulanamadı: " + verifyMessage);

            return new BitmapFontPatchResult
            {
                Success = true,
                Message = "Ğ İ Ş ğ ı ş glifleri eklendi (0xD0 0xDD 0xDE 0xF0 0xFD 0xFE).",
                Fnt = outFnt,
                Tex = outTex,
                Slots = placed
            };
        }

        /// <summary>True when all six Turkish slots hold in-bounds, non-empty glyphs.</summary>
        public static bool Verify(byte[] fntBytes, byte[] texBytes, out string message)
        {
            try
            {
                var font = BitmapFont.Read(fntBytes);
                var tex = BitmapTexture.Read(texBytes);
                foreach (var s in Slots)
                {
                    var img = tex.CropGlyph(font.Glyphs[s.Code]);
                    bool hasInk = img != null && Enumerable.Range(0, img.Height).Any(y => !img.IsRowEmpty(y));
                    if (!hasInk)
                    {
                        message = $"{s.Letter} (0x{s.Code:X2}) yuvasında geçerli glif yok.";
                        return false;
                    }
                }
                message = "Altı Türkçe glif de mevcut.";
                return true;
            }
            catch (InvalidDataException ex)
            {
                message = ex.Message;
                return false;
            }
        }

        // ---------------- glyph recipes ----------------

        /// <summary>Ş / ş: base letter with the cedilla rows that Ç / ç add below C / c.</summary>
        private static Built BuildCedilla(BitmapFont font, BitmapTexture tex, byte baseCode, byte cedillaCode, byte plainCode)
        {
            var baseImg = Need(font, tex, baseCode);
            var withCed = Need(font, tex, cedillaCode);
            var plain = Need(font, tex, plainCode);
            int rows = withCed.Height - plain.Height;
            if (rows <= 0)
                throw new InvalidOperationException($"0x{cedillaCode:X2} glifi 0x{plainCode:X2}'den uzun değil; sedilya bulunamadı.");

            var cedilla = Crop(withCed, plain.Height, rows);
            var image = Compose(baseImg.Width, baseImg, cedilla);
            var factors = Factors(font, tex, cedillaCode, plainCode);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[baseCode], image, factors, rows) };
        }

        /// <summary>İ: capital I with the dot of i (plus i's own dot-to-stem gap) above it.</summary>
        private static Built BuildDottedCapitalI(BitmapFont font, BitmapTexture tex)
        {
            var capital = Need(font, tex, 0x49);
            var small = Need(font, tex, 0x69);
            var (dot, gap, stemStart) = SplitDot(small, 0x69);
            var block = Compose(small.Width, dot, new BitmapImage(small.Width, gap));
            var image = Compose(capital.Width, block, capital);
            int added = block.Height;
            var factors = Factors(font, tex, 0xC2, 0x41);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[0x49], image, factors, added) };
        }

        /// <summary>ı: lower-case i without its dot and gap.</summary>
        private static Built BuildDotlessI(BitmapFont font, BitmapTexture tex)
        {
            var small = Need(font, tex, 0x69);
            var (_, _, stemStart) = SplitDot(small, 0x69);
            var image = Crop(small, stemStart, small.Height - stemStart);
            var factors = Factors(font, tex, 0xE2, 0x61);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[0x69], image, factors, -stemStart) };
        }

        /// <summary>Ğ / ğ: base letter under the accent of Â / â turned upside down (circumflex becomes a breve).</summary>
        private static Built BuildBreve(BitmapFont font, BitmapTexture tex, byte baseCode, byte accentedCode, byte plainCode)
        {
            var baseImg = Need(font, tex, baseCode);
            var accented = Need(font, tex, accentedCode);
            var plain = Need(font, tex, plainCode);
            int rows = accented.Height - plain.Height;
            if (rows <= 0)
                throw new InvalidOperationException($"0x{accentedCode:X2} glifi 0x{plainCode:X2}'den uzun değil; aksan bulunamadı.");

            var accentBlock = Crop(accented, 0, rows);
            int first = -1, last = -1;
            for (int y = 0; y < accentBlock.Height; y++)
                if (!accentBlock.IsRowEmpty(y)) { if (first < 0) first = y; last = y; }
            if (first < 0)
                throw new InvalidOperationException($"0x{accentedCode:X2} glifinde aksan pikseli yok.");

            int gap = accentBlock.Height - 1 - last;
            var shape = Flip(Crop(accentBlock, first, last - first + 1));
            var block = Compose(shape.Width, shape, new BitmapImage(shape.Width, gap));
            var image = Compose(baseImg.Width, block, baseImg);
            var factors = Factors(font, tex, accentedCode, plainCode);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[baseCode], image, factors, block.Height) };
        }

        /// <summary>Splits the lower-case i into dot rows, the gap below the dot and the stem start row.</summary>
        private static (BitmapImage Dot, int Gap, int StemStart) SplitDot(BitmapImage i, byte code)
        {
            int d0 = -1, d1 = -1, stem = -1;
            for (int y = 0; y < i.Height; y++)
            {
                bool empty = i.IsRowEmpty(y);
                if (d0 < 0) { if (!empty) d0 = y; }
                else if (d1 < 0) { if (empty) d1 = y - 1; }
                else if (!empty) { stem = y; break; }
            }
            if (d0 < 0 || d1 < 0 || stem < 0)
                throw new InvalidOperationException($"0x{code:X2} glifinde ayrı bir nokta ve gövde bulunamadı.");
            return (Crop(i, d0, d1 - d0 + 1), stem - 1 - d1, stem);
        }

        // ---------------- metrics ----------------

        private static RowFactors Factors(BitmapFont font, BitmapTexture tex, byte accentedCode, byte plainCode)
        {
            var a = Need(font, tex, accentedCode);
            var p = Need(font, tex, plainCode);
            int dh = a.Height - p.Height;
            if (dh <= 0) return new RowFactors(1f, 0f);
            var ga = font.Glyphs[accentedCode];
            var gp = font.Glyphs[plainCode];
            return new RowFactors((ga.CharViewHeight - gp.CharViewHeight) / dh, (ga.BottomAlign - gp.BottomAlign) / dh);
        }

        private static BitmapGlyph Derive(BitmapGlyph baseGlyph, BitmapImage image, RowFactors f, int addedRows)
        {
            var g = baseGlyph.Clone();
            g.CharViewWidth = image.Width;
            g.CharViewHeight = baseGlyph.CharViewHeight + f.ViewHeight * addedRows;
            g.BottomAlign = baseGlyph.BottomAlign + f.BottomAlign * addedRows;
            return g;
        }

        // ---------------- image helpers ----------------

        private static BitmapImage Need(BitmapFont font, BitmapTexture tex, byte code) =>
            tex.CropGlyph(font.Glyphs[code])
            ?? throw new InvalidOperationException($"Gerekli 0x{code:X2} glifi fontta eksik; yama uygulanmadı.");

        private static BitmapImage Crop(BitmapImage src, int top, int rows)
        {
            var dst = new BitmapImage(src.Width, rows);
            Buffer.BlockCopy(src.Pixels, top * src.Width * 4, dst.Pixels, 0, rows * src.Width * 4);
            return dst;
        }

        private static BitmapImage Flip(BitmapImage src)
        {
            var dst = new BitmapImage(src.Width, src.Height);
            for (int y = 0; y < src.Height; y++)
                Buffer.BlockCopy(src.Pixels, y * src.Width * 4, dst.Pixels, (src.Height - 1 - y) * src.Width * 4, src.Width * 4);
            return dst;
        }

        /// <summary>Stacks blocks top to bottom into an image of the given width, centring (or centre-cropping) each block.</summary>
        private static BitmapImage Compose(int width, params BitmapImage[] blocks)
        {
            int height = blocks.Sum(b => b.Height);
            var dst = new BitmapImage(width, height);
            int y0 = 0;
            foreach (var b in blocks)
            {
                int copy = Math.Min(width, b.Width);
                int dstX = (width - copy) / 2;
                int srcX = (b.Width - copy) / 2;
                for (int y = 0; y < b.Height; y++)
                    Buffer.BlockCopy(b.Pixels, (y * b.Width + srcX) * 4, dst.Pixels, ((y0 + y) * width + dstX) * 4, copy * 4);
                y0 += b.Height;
            }
            return dst;
        }

        // ---------------- texture placement ----------------

        private static void ClearRect(BitmapTexture tex, (int X, int Y, int W, int H) r, List<(int X, int Y, int W, int H)> keep)
        {
            if (r.W <= 0 || r.H <= 0) return;
            for (int y = Math.Max(0, r.Y); y < Math.Min(tex.Height, r.Y + r.H); y++)
                for (int x = Math.Max(0, r.X); x < Math.Min(tex.Width, r.X + r.W); x++)
                {
                    if (keep.Any(k => x >= k.X && x < k.X + k.W && y >= k.Y && y < k.Y + k.H)) continue;
                    Array.Clear(tex.Pixels, (y * tex.Width + x) * 4, 4);
                }
        }

        /// <summary>Pixels that must not be used: every other glyph's rectangle (+1 px margin) and any stray opaque pixel.</summary>
        private static bool[] BuildOccupancy(BitmapTexture tex, List<(int X, int Y, int W, int H)> rects)
        {
            var occ = new bool[tex.Width * tex.Height];
            foreach (var r in rects)
                MarkOccupied(occ, tex.Width, tex.Height, r.X, r.Y, r.W, r.H);
            for (int i = 0; i < occ.Length; i++)
                if (tex.Pixels[i * 4 + 3] != 0) occ[i] = true;
            return occ;
        }

        private static void MarkOccupied(bool[] occ, int tw, int th, int x, int y, int w, int h)
        {
            for (int yy = Math.Max(0, y - 1); yy < Math.Min(th, y + h + 1); yy++)
                for (int xx = Math.Max(0, x - 1); xx < Math.Min(tw, x + w + 1); xx++)
                    occ[yy * tw + xx] = true;
        }

        private static bool IsFree(bool[] occ, int tw, int th, int x, int y, int w, int h)
        {
            if (x < 0 || y < 0 || x + w > tw || y + h > th) return false;
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                    if (occ[yy * tw + xx]) return false;
            return true;
        }

        private static (int X, int Y)? FindFreeSpot(bool[] occ, int tw, int th, int w, int h)
        {
            // Summed-area table keeps the scan O(width x height).
            var sum = new int[(tw + 1) * (th + 1)];
            for (int y = 0; y < th; y++)
            {
                int row = 0;
                for (int x = 0; x < tw; x++)
                {
                    row += occ[y * tw + x] ? 1 : 0;
                    sum[(y + 1) * (tw + 1) + x + 1] = sum[y * (tw + 1) + x + 1] + row;
                }
            }
            for (int y = 0; y + h <= th; y++)
                for (int x = 0; x + w <= tw; x++)
                {
                    int count = sum[(y + h) * (tw + 1) + x + w] - sum[y * (tw + 1) + x + w]
                              - sum[(y + h) * (tw + 1) + x] + sum[y * (tw + 1) + x];
                    if (count == 0) return (x, y);
                }
            return null;
        }

        private static void Blit(BitmapTexture tex, BitmapImage img, int x, int y)
        {
            for (int row = 0; row < img.Height; row++)
                Buffer.BlockCopy(img.Pixels, row * img.Width * 4, tex.Pixels, ((y + row) * tex.Width + x) * 4, img.Width * 4);
        }

        private static BitmapFontPatchResult Fail(byte[] fnt, byte[] tex, string message) =>
            new() { Success = false, Message = message, Fnt = fnt, Tex = tex };
    }
}
