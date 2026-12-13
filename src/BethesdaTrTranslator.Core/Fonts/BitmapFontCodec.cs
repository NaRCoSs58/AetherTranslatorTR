using System;
using System.IO;
using System.Text;

namespace BethesdaTrTranslator.Core.Fonts
{
    /// <summary>
    /// One of the 256 glyph records of a Gamebryo bitmap font (.fnt, Fallout 3 / New Vegas layout, 14 floats).
    /// Layout: const, x1 y1 (top-left), x2 y2 (top-right), x3 y3 (bottom-left), x4 y4 (bottom-right) as 0..1 texture
    /// coordinates with y growing downwards, view width/height, left/right space, bottom alignment.
    /// </summary>
    public sealed class BitmapGlyph
    {
        public const int FloatCount = 14;
        public const int ByteSize = FloatCount * 4;

        private readonly float[] _v = new float[FloatCount];

        public float Const0 { get => _v[0]; set => _v[0] = value; }
        public float X1 { get => _v[1]; set => _v[1] = value; }
        public float Y1 { get => _v[2]; set => _v[2] = value; }
        public float X2 { get => _v[3]; set => _v[3] = value; }
        public float Y2 { get => _v[4]; set => _v[4] = value; }
        public float X3 { get => _v[5]; set => _v[5] = value; }
        public float Y3 { get => _v[6]; set => _v[6] = value; }
        public float X4 { get => _v[7]; set => _v[7] = value; }
        public float Y4 { get => _v[8]; set => _v[8] = value; }
        public float CharViewWidth { get => _v[9]; set => _v[9] = value; }
        public float CharViewHeight { get => _v[10]; set => _v[10] = value; }
        public float LeftSpace { get => _v[11]; set => _v[11] = value; }
        public float RightSpace { get => _v[12]; set => _v[12] = value; }
        public float BottomAlign { get => _v[13]; set => _v[13] = value; }

        /// <summary>Sets the four corners from the top-left (x1,y1) and bottom-right (x4,y4) texture coordinates.</summary>
        public void SetRect(float left, float top, float right, float bottom)
        {
            X1 = left; Y1 = top;
            X2 = right; Y2 = top;
            X3 = left; Y3 = bottom;
            X4 = right; Y4 = bottom;
        }

        public BitmapGlyph Clone()
        {
            var g = new BitmapGlyph();
            Array.Copy(_v, g._v, FloatCount);
            return g;
        }

        public byte[] ToBytes()
        {
            var b = new byte[ByteSize];
            for (int i = 0; i < FloatCount; i++)
                BitConverter.GetBytes(_v[i]).CopyTo(b, i * 4);
            return b;
        }

        internal static BitmapGlyph FromBytes(byte[] data, int offset)
        {
            var g = new BitmapGlyph();
            for (int i = 0; i < FloatCount; i++)
                g._v[i] = BitConverter.ToSingle(data, offset + i * 4);
            return g;
        }
    }

    /// <summary>Gamebryo bitmap font: 296-byte header + 256 glyphs = 14,632 bytes (little-endian).</summary>
    public sealed class BitmapFont
    {
        public const int GlyphCount = 256;
        public const int TexNameLength = 284;
        public const int HeaderSize = 12 + TexNameLength;
        public const int FileSize = HeaderSize + GlyphCount * BitmapGlyph.ByteSize;

        public float LineHeight { get; set; }
        public int Const0 { get; set; } = 1;
        public int Const1 { get; set; } = 1;
        /// <summary>Raw 284-byte texture name field, preserved exactly so unchanged fonts round-trip byte for byte.</summary>
        public byte[] TexNameBytes { get; private set; } = new byte[TexNameLength];
        public BitmapGlyph[] Glyphs { get; } = CreateGlyphs();

        private static BitmapGlyph[] CreateGlyphs()
        {
            var g = new BitmapGlyph[GlyphCount];
            for (int i = 0; i < g.Length; i++) g[i] = new BitmapGlyph();
            return g;
        }

        /// <summary>Texture file name without extension (the field is zero-terminated Latin-1).</summary>
        public string TexName
        {
            get
            {
                int len = Array.IndexOf(TexNameBytes, (byte)0);
                return Encoding.Latin1.GetString(TexNameBytes, 0, len < 0 ? TexNameLength : len);
            }
            set
            {
                byte[] bytes = Encoding.Latin1.GetBytes(value ?? string.Empty);
                if (bytes.Length >= TexNameLength)
                    throw new ArgumentException("Texture name is too long for the .fnt header.", nameof(value));
                var field = new byte[TexNameLength];
                bytes.CopyTo(field, 0);
                TexNameBytes = field;
            }
        }

        public static BitmapFont Read(byte[] data)
        {
            if (data == null || data.Length != FileSize)
                throw new InvalidDataException($"Bitmap font must be exactly {FileSize} bytes (got {data?.Length ?? 0}).");
            var font = new BitmapFont
            {
                LineHeight = BitConverter.ToSingle(data, 0),
                Const0 = BitConverter.ToInt32(data, 4),
                Const1 = BitConverter.ToInt32(data, 8),
            };
            font.TexNameBytes = new byte[TexNameLength];
            Buffer.BlockCopy(data, 12, font.TexNameBytes, 0, TexNameLength);
            for (int i = 0; i < GlyphCount; i++)
                font.Glyphs[i] = BitmapGlyph.FromBytes(data, HeaderSize + i * BitmapGlyph.ByteSize);
            return font;
        }

        public byte[] ToBytes()
        {
            var data = new byte[FileSize];
            BitConverter.GetBytes(LineHeight).CopyTo(data, 0);
            BitConverter.GetBytes(Const0).CopyTo(data, 4);
            BitConverter.GetBytes(Const1).CopyTo(data, 8);
            Buffer.BlockCopy(TexNameBytes, 0, data, 12, TexNameLength);
            for (int i = 0; i < GlyphCount; i++)
                Glyphs[i].ToBytes().CopyTo(data, HeaderSize + i * BitmapGlyph.ByteSize);
            return data;
        }
    }

    /// <summary>A rectangular RGBA image (row-major, top row first).</summary>
    public sealed class BitmapImage
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }

        public BitmapImage(int width, int height, byte[]? pixels = null)
        {
            Width = width;
            Height = height;
            Pixels = pixels ?? new byte[checked(width * height * 4)];
        }

        public bool IsRowEmpty(int y)
        {
            for (int x = 0; x < Width; x++)
                if (Pixels[(y * Width + x) * 4 + 3] != 0) return false;
            return true;
        }
    }

    /// <summary>Gamebryo font texture (.tex): int32 width, int32 height, then uncompressed RGBA rows, top row first.</summary>
    public sealed class BitmapTexture
    {
        public const int MaxDimension = 8192;

        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }

        public BitmapTexture(int width, int height, byte[] pixels)
        {
            if (width < 1 || height < 1 || width > MaxDimension || height > MaxDimension)
                throw new InvalidDataException($"Unsupported texture size {width}x{height}.");
            if (pixels.Length != checked(width * height * 4))
                throw new InvalidDataException("Texture pixel data does not match its width and height.");
            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public static BitmapTexture Read(byte[] data)
        {
            if (data == null || data.Length < 8)
                throw new InvalidDataException("Texture file is too small.");
            int w = BitConverter.ToInt32(data, 0);
            int h = BitConverter.ToInt32(data, 4);
            if (w < 1 || h < 1 || w > MaxDimension || h > MaxDimension)
                throw new InvalidDataException($"Unsupported texture size {w}x{h}.");
            if (data.Length != 8L + (long)w * h * 4)
                throw new InvalidDataException("Texture size does not match its width and height.");
            var pixels = new byte[w * h * 4];
            Buffer.BlockCopy(data, 8, pixels, 0, pixels.Length);
            return new BitmapTexture(w, h, pixels);
        }

        public byte[] ToBytes()
        {
            var data = new byte[8 + Pixels.Length];
            BitConverter.GetBytes(Width).CopyTo(data, 0);
            BitConverter.GetBytes(Height).CopyTo(data, 4);
            Buffer.BlockCopy(Pixels, 0, data, 8, Pixels.Length);
            return data;
        }

        /// <summary>Pixel rectangle covered by the glyph's texture coordinates (x1,y1)-(x4,y4).</summary>
        public (int X, int Y, int W, int H) GlyphRect(BitmapGlyph g)
        {
            int x = (int)Math.Round(g.X1 * Width);
            int y = (int)Math.Round(g.Y1 * Height);
            int w = (int)Math.Round(g.X4 * Width) - x;
            int h = (int)Math.Round(g.Y4 * Height) - y;
            return (x, y, w, h);
        }

        /// <summary>Copies the glyph's pixels out of the texture; null when the glyph is unused or out of bounds.</summary>
        public BitmapImage? CropGlyph(BitmapGlyph g)
        {
            var (x, y, w, h) = GlyphRect(g);
            if (w <= 0 || h <= 0 || x < 0 || y < 0 || x + w > Width || y + h > Height)
                return null;
            var img = new BitmapImage(w, h);
            for (int row = 0; row < h; row++)
                Buffer.BlockCopy(Pixels, ((y + row) * Width + x) * 4, img.Pixels, row * w * 4, w * 4);
            return img;
        }
    }
}
