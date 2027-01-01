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
            // Caps-only title fonts (FO3/NV Glow_Futura_Caps) have no lower-case letters at all: the game upper-cases text for
            // them. Build Ğ İ Ş and mirror them into the lower-case slots so a stray lower-case Turkish letter still draws.
            bool capsOnly = tex.CropGlyph(font.Glyphs[0x61]) == null && tex.CropGlyph(font.Glyphs[0x73]) == null && tex.CropGlyph(font.Glyphs[0x69]) == null;
            if (capsOnly)
            {
                try
                {
                    built[0xDE] = BuildCedilla(font, tex, 0x53, 0xC7, 0x43);
                    built[0xDD] = BuildDottedCapitalIFromPeriod(font, tex);
                    built[0xD0] = BuildBreve(font, tex, 0x47, 0xC2, 0x41);
                    built[0xFE] = built[0xDE];
                    built[0xF0] = built[0xD0];
                    built[0xFD] = new Built { Image = Need(font, tex, 0x49), Metrics = font.Glyphs[0x49].Clone() };
                }
                catch (InvalidOperationException ex)
                {
                    return Fail(fntBytes, texBytes, ex.Message);
                }
            }
            else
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
                Message = capsOnly ? "Yalnız büyük harfli font: Ğ İ Ş eklendi, küçük harf yuvalarına da kopyalandı." : "Ğ İ Ş ğ ı ş glifleri eklendi (0xD0 0xDD 0xDE 0xF0 0xFD 0xFE).",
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

        /// <summary>Ş / ş: base letter with the cedilla that Ç / ç add below C / c.</summary>
        private static Built BuildCedilla(BitmapFont font, BitmapTexture tex, byte baseCode, byte cedillaCode, byte plainCode)
        {
            var baseImg = Need(font, tex, baseCode);
            var withCed = Need(font, tex, cedillaCode);
            var plain = Need(font, tex, plainCode);
            // Measure on the solid letter, not the image box: glow fonts pad every glyph with a halo, and the cedilla
            // starts inside that padding. Cutting at plain.Height would keep only its faint tail (ş drawn as s).
            var (plainTop, plainBottom) = Core(plain, plainCode);
            var (cedTop, cedBottom) = Core(withCed, cedillaCode);
            int start = cedTop + (plainBottom - plainTop) + 1;
            int end = Math.Min(withCed.Height, cedBottom + plain.Height - plainBottom);
            if (end <= start)
                throw new InvalidOperationException($"0x{cedillaCode:X2} glifi 0x{plainCode:X2}'den uzun değil; sedilya bulunamadı.");

            var cedilla = Crop(withCed, start, end - start);
            int y = Core(baseImg, baseCode).Bottom + 1;
            var image = new BitmapImage(baseImg.Width, Math.Max(baseImg.Height, y + cedilla.Height));
            Overlay(image, baseImg, 0);
            Overlay(image, cedilla, y);
            var factors = Factors(font, tex, cedillaCode, plainCode);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[baseCode], image, factors, image.Height - baseImg.Height) };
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

        /// <summary>İ for caps-only fonts: capital I under the font's own period glyph.</summary>
        private static Built BuildDottedCapitalIFromPeriod(BitmapFont font, BitmapTexture tex)
        {
            var capital = Need(font, tex, 0x49);
            var period = Need(font, tex, 0x2E);
            int first = -1, last = -1;
            for (int y = 0; y < period.Height; y++)
                if (!period.IsRowEmpty(y)) { if (first < 0) first = y; last = y; }
            if (first < 0)
                throw new InvalidOperationException("0x2E glifinde nokta pikseli yok.");
            var dot = Crop(period, first, last - first + 1);
            var block = Compose(dot.Width, dot, new BitmapImage(dot.Width, Math.Max(1, dot.Height / 2)));
            var image = Compose(capital.Width, block, capital);
            var factors = Factors(font, tex, 0xC2, 0x41);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[0x49], image, factors, block.Height) };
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
            var (plainTop, plainBottom) = Core(plain, plainCode);
            var (accentTop, accentedBottom) = Core(accented, accentedCode);
            // Â and A share the baseline, so the letter inside Â starts one letter-height above its bottom.
            int letterTop = accentedBottom - (plainBottom - plainTop);
            int last = letterTop - 1;
            while (last >= accentTop && !IsCoreRow(accented, last, Peak(accented))) last--;
            if (last < accentTop)
                throw new InvalidOperationException($"0x{accentedCode:X2} glifinde aksan pikseli yok.");

            int gap = letterTop - 1 - last;
            int halo = Math.Min(Math.Min(plainTop, 2), accentTop);
            int haloBelow = Math.Min(halo, gap);
            var shape = Flip(Crop(accented, accentTop - halo, last + haloBelow - (accentTop - halo) + 1));
            // After the flip the core starts haloBelow rows down; its last row sits "gap" rows above the letter.
            int y = Core(baseImg, baseCode).Top - 1 - gap - (haloBelow + last - accentTop);
            int added = Math.Max(0, -y);
            var image = new BitmapImage(baseImg.Width, baseImg.Height + added);
            Overlay(image, baseImg, added);
            Overlay(image, shape, y + added);
            var factors = Factors(font, tex, accentedCode, plainCode);
            return new Built { Image = image, Metrics = Derive(font.Glyphs[baseCode], image, factors, added) };
        }

        /// <summary>Brightness x alpha of the most solid pixel.</summary>
        private static int Peak(BitmapImage img)
        {
            int peak = 0;
            for (int p = 0; p < img.Pixels.Length; p += 4) peak = Math.Max(peak, Solidity(img, p));
            return peak;
        }

        private static int Solidity(BitmapImage img, int p) =>
            img.Pixels[p + 3] * Math.Max(img.Pixels[p], Math.Max(img.Pixels[p + 1], img.Pixels[p + 2])) / 255;

        private static bool IsCoreRow(BitmapImage img, int y, int peak)
        {
            for (int x = 0; x < img.Width; x++)
                if (Solidity(img, (y * img.Width + x) * 4) * 2 > peak) return true;
            return false;
        }

        /// <summary>First and last row of the letter itself, ignoring glow/shadow halo.</summary>
        private static (int Top, int Bottom) Core(BitmapImage img, byte code)
        {
            int peak = Peak(img), top = -1, bottom = -1;
            for (int y = 0; y < img.Height; y++)
                if (IsCoreRow(img, y, peak)) { if (top < 0) top = y; bottom = y; }
            if (top < 0)
                throw new InvalidOperationException($"0x{code:X2} glifinde piksel yok.");
            return (top, bottom);
        }

        /// <summary>Draws src centred at row y, keeping the stronger value per channel so halos merge.</summary>
        private static void Overlay(BitmapImage dst, BitmapImage src, int y)
        {
            int copy = Math.Min(dst.Width, src.Width), dx = (dst.Width - copy) / 2, sx = (src.Width - copy) / 2;
            for (int row = Math.Max(0, -y); row < src.Height && y + row < dst.Height; row++)
                for (int b = 0; b < copy * 4; b++)
                {
                    int d = ((y + row) * dst.Width + dx) * 4 + b;
                    dst.Pixels[d] = Math.Max(dst.Pixels[d], src.Pixels[(row * src.Width + sx) * 4 + b]);
                }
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
            if (d0 >= 0 && d1 >= 0 && stem >= 0)
                return (Crop(i, d0, d1 - d0 + 1), stem - 1 - d1, stem);
            return SplitDotThroughGlow(i, code);
        }

        /// <summary>
        /// Glow/outline fonts (FO3/NV "Glow_*", Oblivion "Kingthings_Shadowed") join the dot and the stem with a faint halo,
        /// so no row is fully transparent. Find the dot and stem by their solid core instead, and cut through the faintest
        /// halo row between them; the halo rows stay with the dot so spacing matches the original i.
        /// </summary>
        private static (BitmapImage Dot, int Gap, int StemStart) SplitDotThroughGlow(BitmapImage i, byte code)
        {
            // Pass 1: alpha (glow halo). Pass 2: brightness (shadowed fonts keep the letter in RGB over a solid alpha shadow).
            foreach (bool useBrightness in new[] { false, true })
            {
                var split = TrySplitByChannel(i, useBrightness);
                if (split.HasValue) return split.Value;
            }
            throw new InvalidOperationException($"0x{code:X2} glifinde ayrı bir nokta ve gövde bulunamadı.");
        }

        private static (BitmapImage Dot, int Gap, int StemStart)? TrySplitByChannel(BitmapImage i, bool useBrightness)
        {
            var rowMax = new int[i.Height];
            var rowInk = new long[i.Height];
            for (int y = 0; y < i.Height; y++)
                for (int x = 0; x < i.Width; x++)
                {
                    int p = (y * i.Width + x) * 4;
                    int a = !useBrightness ? i.Pixels[p + 3]
                        : i.Pixels[p + 3] == 0 ? 0 : Math.Max(i.Pixels[p], Math.Max(i.Pixels[p + 1], i.Pixels[p + 2]));
                    rowInk[y] += a;
                    if (a > rowMax[y]) rowMax[y] = a;
                }
            int top = Array.FindIndex(rowMax, a => a > 0);
            int peak = rowMax.Max();
            if (top >= 0 && peak > 0)
                foreach (double frac in new[] { 0.35, 0.5, 0.65, 0.8 })
                {
                    int thr = (int)(peak * frac);
                    int d0 = -1, d1 = -1, stem = -1;
                    for (int y = 0; y < i.Height; y++)
                    {
                        bool solid = rowMax[y] > thr;
                        if (d0 < 0) { if (solid) d0 = y; }
                        else if (d1 < 0) { if (!solid) d1 = y - 1; }
                        else if (solid) { stem = y; break; }
                    }
                    if (d0 < 0 || d1 < 0 || stem < 0 || stem - d1 < 2) continue;
                    // The stem must be clearly taller than the dot, otherwise this is not an i shape.
                    int stemRows = 0;
                    for (int y = stem; y < i.Height && rowMax[y] > thr; y++) stemRows++;
                    if (stemRows <= d1 - d0 + 1) continue;
                    int cut = d1 + 1;
                    for (int y = d1 + 1; y < stem; y++) if (rowInk[y] < rowInk[cut]) cut = y;
                    return (Crop(i, top, cut - top + 1), 0, cut + 1);
                }
            return null;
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
