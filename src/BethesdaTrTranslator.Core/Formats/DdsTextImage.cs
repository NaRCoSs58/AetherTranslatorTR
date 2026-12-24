using System.Buffers.Binary;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// DXT1/DXT3/DXT5 dokusunda yalnız değişen 4x4 blokları yeniden sıkıştıran küçük düzenleyici.
    /// Dokunulmayan bloklar ve saydamlık bilgisi bayt bayt aynı kalır; böylece resmin geri kalanı bozulmaz.
    /// </summary>
    public sealed class DdsTextImage
    {
        private readonly byte[] _file;
        private readonly int _blockSize, _mips;
        public int Width { get; }
        public int Height { get; }
        /// <summary>RGB, piksel başına 3 bayt.</summary>
        public byte[] Rgb { get; }
        /// <summary>Verilirse saydamlık bütünüyle değişir (yalnız DXT3); verilmezse özgün saydamlık aynen kalır.</summary>
        public byte[]? Alpha { get; set; }

        public DdsTextImage(byte[] dds)
        {
            if (dds.Length < 128 || BinaryPrimitives.ReadUInt32LittleEndian(dds) != 0x20534444) throw new InvalidDataException("DDS değil.");
            _file = dds;
            Height = (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(12));
            Width = (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(16));
            _mips = Math.Max(1, (int)BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(28)));
            string four = System.Text.Encoding.ASCII.GetString(dds, 84, 4);
            _blockSize = four switch { "DXT1" => 8, "DXT3" or "DXT5" => 16, _ => throw new InvalidDataException("Desteklenmeyen doku: " + four) };
            if (Width is < 4 or > 8192 || Height is < 4 or > 8192 || Width % 4 != 0 || Height % 4 != 0 ||
                dds.Length < 128 + Width / 4 * (Height / 4) * _blockSize) throw new InvalidDataException("Bozuk DDS.");
            Rgb = Decode(128, Width, Height);
        }

        private byte[] Decode(int offset, int w, int h)
        {
            var rgb = new byte[w * h * 3];
            Span<int> pal = stackalloc int[12];
            for (int by = 0; by < (h + 3) / 4; by++)
                for (int bx = 0; bx < (w + 3) / 4; bx++)
                {
                    int p = offset + (by * ((w + 3) / 4) + bx) * _blockSize + _blockSize - 8;
                    int c0 = _file[p] | _file[p + 1] << 8, c1 = _file[p + 2] | _file[p + 3] << 8;
                    Palette(c0, c1, _blockSize == 16 || c0 > c1, pal);
                    uint bits = BinaryPrimitives.ReadUInt32LittleEndian(_file.AsSpan(p + 4));
                    for (int i = 0; i < 16; i++)
                    {
                        int x = bx * 4 + i % 4, y = by * 4 + i / 4, k = (int)(bits >> (i * 2) & 3) * 3;
                        if (x >= w || y >= h) continue;
                        int o = (y * w + x) * 3;
                        rgb[o] = (byte)pal[k]; rgb[o + 1] = (byte)pal[k + 1]; rgb[o + 2] = (byte)pal[k + 2];
                    }
                }
            return rgb;
        }

        private static void Palette(int c0, int c1, bool four, Span<int> pal)
        {
            Expand(c0, pal); Expand(c1, pal[3..]);
            for (int k = 0; k < 3; k++)
            {
                pal[6 + k] = four ? (2 * pal[k] + pal[3 + k]) / 3 : (pal[k] + pal[3 + k]) / 2;
                pal[9 + k] = four ? (pal[k] + 2 * pal[3 + k]) / 3 : 0;
            }
        }

        private static void Expand(int c, Span<int> o)
        {
            int r = c >> 11 & 31, g = c >> 5 & 63, b = c & 31;
            o[0] = r << 3 | r >> 2; o[1] = g << 2 | g >> 4; o[2] = b << 3 | b >> 2;
        }

        /// <summary>Düzenlenmiş <see cref="Rgb"/> ile yeni dosyayı üretir; biçim, boyut ve alt çözünürlük sayısı aynı kalır.</summary>
        public byte[] Save()
        {
            byte[] result = (byte[])_file.Clone();
            byte[] before = Decode(128, Width, Height), now = Rgb;
            int w = Width, h = Height, offset = 128;
            byte[]? alpha = Alpha;
            if (alpha != null && result[87] != (byte)'3') throw new InvalidDataException("Saydamlık yalnız DXT3 dokuda değiştirilebilir.");
            var dirty = new bool[w * h];
            for (int i = 0; i < dirty.Length; i++) dirty[i] = before[i * 3] != now[i * 3] || before[i * 3 + 1] != now[i * 3 + 1] || before[i * 3 + 2] != now[i * 3 + 2];
            Span<byte> px = stackalloc byte[48];
            for (int m = 0; m < _mips; m++)
            {
                int bw = (w + 3) / 4, bh = (h + 3) / 4;
                if (offset + bw * bh * _blockSize > result.Length) break;
                for (int by = 0; by < bh; by++)
                    for (int bx = 0; bx < bw; bx++)
                    {
                        bool any = false;
                        int block = offset + (by * bw + bx) * _blockSize;
                        if (alpha != null) result.AsSpan(block, 8).Clear();
                        for (int i = 0; i < 16; i++)
                        {
                            int x = Math.Min(bx * 4 + i % 4, w - 1), y = Math.Min(by * 4 + i / 4, h - 1), o = (y * w + x) * 3;
                            if (alpha != null) result[block + i / 2] |= (byte)((alpha[y * w + x] + 8) / 17 << (i % 2 * 4));
                            any |= dirty[y * w + x];
                            px[i * 3] = now[o]; px[i * 3 + 1] = now[o + 1]; px[i * 3 + 2] = now[o + 2];
                        }
                        if (any) EncodeBlock(px, result.AsSpan(block + _blockSize - 8, 8));
                    }
                offset += bw * bh * _blockSize;
                if (w == 1 && h == 1) break;
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                var next = new byte[nw * nh * 3]; var nd = new bool[nw * nh];
                var na = alpha == null ? null : new byte[nw * nh];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int x0 = Math.Min(x * 2, w - 1), x1 = Math.Min(x0 + 1, w - 1), y0 = Math.Min(y * 2, h - 1), y1 = Math.Min(y0 + 1, h - 1);
                        nd[y * nw + x] = dirty[y0 * w + x0] || dirty[y0 * w + x1] || dirty[y1 * w + x0] || dirty[y1 * w + x1];
                        if (na != null) na[y * nw + x] = (byte)((alpha![y0 * w + x0] + alpha[y0 * w + x1] + alpha[y1 * w + x0] + alpha[y1 * w + x1] + 2) / 4);
                        for (int k = 0; k < 3; k++)
                            next[(y * nw + x) * 3 + k] = (byte)((now[(y0 * w + x0) * 3 + k] + now[(y0 * w + x1) * 3 + k] + now[(y1 * w + x0) * 3 + k] + now[(y1 * w + x1) * 3 + k] + 2) / 4);
                    }
                now = next; dirty = nd; alpha = na; w = nw; h = nh;
            }
            return result;
        }

        private static void EncodeBlock(ReadOnlySpan<byte> px, Span<byte> block)
        {
            Span<double> mean = stackalloc double[3], axis = stackalloc double[3], cov = stackalloc double[6];
            mean.Clear(); cov.Clear();
            for (int i = 0; i < 48; i++) mean[i % 3] += px[i] / 16.0;
            for (int i = 0; i < 16; i++)
            {
                double r = px[i * 3] - mean[0], g = px[i * 3 + 1] - mean[1], b = px[i * 3 + 2] - mean[2];
                cov[0] += r * r; cov[1] += r * g; cov[2] += r * b; cov[3] += g * g; cov[4] += g * b; cov[5] += b * b;
            }
            axis[0] = axis[1] = axis[2] = 1;
            for (int n = 0; n < 6; n++)
            {
                double x = cov[0] * axis[0] + cov[1] * axis[1] + cov[2] * axis[2], y = cov[1] * axis[0] + cov[3] * axis[1] + cov[4] * axis[2],
                       z = cov[2] * axis[0] + cov[4] * axis[1] + cov[5] * axis[2], len = Math.Sqrt(x * x + y * y + z * z);
                if (len < 1e-6) break;
                axis[0] = x / len; axis[1] = y / len; axis[2] = z / len;
            }
            double lo = double.MaxValue, hi = double.MinValue, norm = axis[0] * axis[0] + axis[1] * axis[1] + axis[2] * axis[2];
            for (int i = 0; i < 16; i++)
            {
                double d = ((px[i * 3] - mean[0]) * axis[0] + (px[i * 3 + 1] - mean[1]) * axis[1] + (px[i * 3 + 2] - mean[2]) * axis[2]) / norm;
                lo = Math.Min(lo, d); hi = Math.Max(hi, d);
            }
            int c0 = Pack(mean, axis, hi), c1 = Pack(mean, axis, lo);
            if (c0 < c1) (c0, c1) = (c1, c0);
            if (c0 == c1) { if (c1 > 0) c1--; else c0++; } // dört renkli kip c0 > c1 ister
            Span<int> pal = stackalloc int[12];
            Palette(c0, c1, true, pal);
            uint bits = 0;
            for (int i = 0; i < 16; i++)
            {
                int best = 0, bestD = int.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    int r = px[i * 3] - pal[k * 3], g = px[i * 3 + 1] - pal[k * 3 + 1], b = px[i * 3 + 2] - pal[k * 3 + 2], d = r * r + g * g + b * b;
                    if (d < bestD) { bestD = d; best = k; }
                }
                bits |= (uint)best << (i * 2);
            }
            BinaryPrimitives.WriteUInt16LittleEndian(block, (ushort)c0);
            BinaryPrimitives.WriteUInt16LittleEndian(block[2..], (ushort)c1);
            BinaryPrimitives.WriteUInt32LittleEndian(block[4..], bits);
        }

        private static int Pack(ReadOnlySpan<double> mean, ReadOnlySpan<double> axis, double d)
        {
            static int Q(double v, int max) => (int)Math.Round(Math.Clamp(v, 0, 255) * max / 255);
            return Q(mean[0] + axis[0] * d, 31) << 11 | Q(mean[1] + axis[1] * d, 63) << 5 | Q(mean[2] + axis[2] * d, 31);
        }
    }
}
