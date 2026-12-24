using System.Globalization;
using System.IO.Compression;

namespace BethesdaTrTranslator.Core.Formats
{
    /// <summary>
    /// Üzerinde İngilizce yazı bulunan oyun resimlerini Türkçeleştirir. Oyunun resmi programda taşınmaz: tarif dosyası
    /// ("resim_yazilari.txt") kullanıcının kendi dokusundaki yazıyı siler, sonra yalnız Türkçe harfleri taşıyan katmanı basar.
    /// </summary>
    public static class TextureTextLocalizer
    {
        private static readonly string[] Languages = { "english", "french", "german", "italian", "spanish" };

        public sealed record Recipe(IReadOnlyList<string> Targets, IReadOnlyList<string[]> Steps);

        public static IReadOnlyList<Recipe> Parse(string text)
        {
            var list = new List<Recipe>();
            List<string[]>? steps = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p[0] == "doku") list.Add(new Recipe(p[1..], steps = new List<string[]>()));
                else (steps ?? throw new InvalidDataException("Tarif 'doku' ile başlamalı.")).Add(p);
            }
            return list;
        }

        /// <param name="read">textures\ altındaki özgün dokuyu verir; yoksa null.</param>
        /// <param name="overlay">Türkçe yazı katmanını (gzip RGBA) verir.</param>
        public static Dictionary<string, byte[]> Build(IReadOnlyList<Recipe> recipes, Func<string, byte[]?> read, Func<string, byte[]> overlay)
        {
            var output = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var finishedBackgrounds = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase); // yazısı silinmiş, katman basılmamış
            var decoded = new Dictionary<string, DdsTextImage?>(StringComparer.OrdinalIgnoreCase);
            DdsTextImage? Load(string path)
            {
                if (!decoded.TryGetValue(path, out var img)) decoded[path] = img = read(path) is { } b ? new DdsTextImage(b) : null;
                return img;
            }
            foreach (var recipe in recipes)
                foreach (string target in recipe.Targets)
                {
                    byte[]? source = read(target);
                    if (source == null) continue;
                    DdsTextImage image;
                    try
                    {
                        image = new DdsTextImage(source);
                        foreach (string[] s in recipe.Steps) Apply(s, image, target, Load, finishedBackgrounds, overlay);
                    }
                    catch (InvalidDataException) { continue; } // beklenmeyen biçim ya da eksik kaynak: özgün resim kalsın
                    output[target] = image.Save();
                }
            return output;
        }

        private static void Apply(string[] s, DdsTextImage image, string target, Func<string, DdsTextImage?> load, Dictionary<string, byte[]> backgrounds, Func<string, byte[]> overlay)
        {
            int w = image.Width, h = image.Height;
            byte[] c = image.Rgb;
            int N(int i) => int.Parse(s[i], CultureInfo.InvariantCulture);
            byte[] Source(string name)
            {
                if (backgrounds.TryGetValue(name, out var b)) return b;
                var img = load(name);
                if (img == null || img.Width != w || img.Height != h) throw new InvalidDataException("Kaynak doku yok: " + name);
                return img.Rgb;
            }
            switch (s[0])
            {
                case "koyu": // koyu x y w h : beş dildeki en koyu pikseller (koyu zemindeki açık yazıyı siler)
                {
                    string file = target[(target.LastIndexOf('\\') + 1)..];
                    foreach (string lang in Languages)
                    {
                        byte[] o = Source($@"terminals\{lang}\{file}");
                        Each(N(1), N(2), N(3), N(4), w, h, (x, y) =>
                        {
                            int i = (y * w + x) * 3;
                            if (o[i] + o[i + 1] + o[i + 2] < c[i] + c[i + 1] + c[i + 2]) { c[i] = o[i]; c[i + 1] = o[i + 1]; c[i + 2] = o[i + 2]; }
                        });
                    }
                    break;
                }
                case "kopya": // kopya kaynak|bu sx sy w h dx dy yumuşatma
                {
                    byte[] src = s[1] == "bu" ? (byte[])c.Clone() : Source(s[1]);
                    int sx = N(2), sy = N(3), cw = N(4), ch = N(5), dx = N(6), dy = N(7), f = N(8);
                    for (int y = 0; y < ch; y++)
                        for (int x = 0; x < cw; x++)
                        {
                            double a = f == 0 ? 1 : Math.Min(1, (Math.Min(Math.Min(x, cw - 1 - x), Math.Min(y, ch - 1 - y)) + 1) / (double)(f + 1));
                            int i = ((sy + y) * w + sx + x) * 3, o = ((dy + y) * w + dx + x) * 3;
                            for (int k = 0; k < 3; k++) c[o + k] = (byte)Math.Round(c[o + k] * (1 - a) + src[i + k] * a);
                        }
                    break;
                }
                case "kagit": // kagit kaynak sx x y w h [sy] : kenar tonunu koruyarak temiz kâğıt dokusu serer
                case "renkli": // aynısı; zemin renkliyse renk farkı da korunur
                {
                    byte[] src = Source(s[1]);
                    Coons(c, src, w, N(2), N(3), N(4), N(5), N(6), s.Length > 7 ? N(7) : N(4), s[0] == "renkli");
                    break;
                }
                case "sil": // sil koyu|kara|acik|sari|beyaz eşik x y w h : yazı piksellerini çevresindeki zeminle doldurur
                    Erase(c, w, s[1], N(2), N(3), N(4), N(5), N(6));
                    break;
                case "sakla": backgrounds[s[1]] = (byte[])c.Clone(); break;
                case "yazi": // yazi katman : Türkçe harfleri basar
                {
                    byte[] rgba = Unpack(overlay(s[1]), w * h * 4);
                    for (int i = 0; i < w * h; i++)
                    {
                        int a = rgba[i * 4 + 3];
                        if (a == 0) continue;
                        for (int k = 0; k < 3; k++) c[i * 3 + k] = (byte)((c[i * 3 + k] * (255 - a) + rgba[i * 4 + k] * a + 127) / 255);
                    }
                    break;
                }
                case "alfa": // alfa katman : yalnız saydamlıkta duran yazının tamamını değiştirir
                {
                    byte[] rgba = Unpack(overlay(s[1]), w * h * 4);
                    image.Alpha = Enumerable.Range(0, w * h).Select(i => rgba[i * 4 + 3]).ToArray();
                    for (int i = 0; i < w * h; i++) for (int k = 0; k < 3; k++) c[i * 3 + k] = rgba[i * 4 + k];
                    break;
                }
                default: throw new InvalidDataException("Bilinmeyen tarif adımı: " + s[0]);
            }
        }

        private static byte[] Unpack(byte[] gzip, int length)
        {
            using var gz = new GZipStream(new MemoryStream(gzip), CompressionMode.Decompress);
            using var ms = new MemoryStream(length);
            gz.CopyTo(ms);
            return ms.Length == length ? ms.ToArray() : throw new InvalidDataException("Yazı katmanı boyutu uymuyor.");
        }

        private static void Each(int x0, int y0, int rw, int rh, int w, int h, Action<int, int> action)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(h, y0 + rh); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(w, x0 + rw); x++) action(x, y);
        }

        private static void Coons(byte[] c, byte[] src, int w, int sx, int x0, int y0, int rw, int rh, int sy, bool perChannel)
        {
            // Kenar farkı (özgün - kâğıt), 9 piksellik ortalamayla yumuşatılır.
            double Diff(int x, int y, int k, bool horizontal)
            {
                double sum = 0; int n = 0;
                for (int t = -4; t <= 4; t++)
                {
                    int px = x + (horizontal ? t : 0), py = y + (horizontal ? 0 : t);
                    if (px < x0 - 1 || px > x0 + rw || py < y0 - 1 || py > y0 + rh) continue;
                    int i = (py * w + px) * 3, j = ((py - y0 + sy) * w + px - x0 + sx) * 3;
                    sum += perChannel ? c[i + k] - src[j + k] : (c[i] + c[i + 1] + c[i + 2] - src[j] - src[j + 1] - src[j + 2]) / 3.0; n++;
                }
                return sum / Math.Max(1, n);
            }
            for (int k = 0; k < 3; k++)
            {
                var top = Enumerable.Range(0, rw).Select(i => Diff(x0 + i, y0 - 1, k, true)).ToArray();
                var bottom = Enumerable.Range(0, rw).Select(i => Diff(x0 + i, y0 + rh, k, true)).ToArray();
                var left = Enumerable.Range(0, rh).Select(i => Diff(x0 - 1, y0 + i, k, false)).ToArray();
                var right = Enumerable.Range(0, rh).Select(i => Diff(x0 + rw, y0 + i, k, false)).ToArray();
                for (int y = 0; y < rh; y++)
                    for (int x = 0; x < rw; x++)
                    {
                        double u = (x + 1.0) / (rw + 1), v = (y + 1.0) / (rh + 1);
                        double d = (1 - v) * top[x] + v * bottom[x] + (1 - u) * left[y] + u * right[y]
                                   - ((1 - u) * (1 - v) * top[0] + u * (1 - v) * top[rw - 1] + (1 - u) * v * bottom[0] + u * v * bottom[rw - 1]);
                        c[((y0 + y) * w + x0 + x) * 3 + k] = (byte)Math.Clamp(Math.Round(src[((sy + y) * w + sx + x) * 3 + k] + d), 0, 255);
                    }
            }
        }

        private static void Erase(byte[] c, int w, string kind, int threshold, int x0, int y0, int rw, int rh)
        {
            bool dark = kind is "koyu" or "kara";
            int Luma(int x, int y) { int i = (y * w + x) * 3; return (c[i] * 3 + c[i + 1] * 6 + c[i + 2]) / 10; }
            var luma = new int[rw * rh];
            for (int y = 0; y < rh; y++) for (int x = 0; x < rw; x++) luma[y * rw + x] = Luma(x0 + x, y0 + y);
            // Zemin düzeyi: 21x21 penceredeki üst (ya da alt) çeyrek değer.
            var mask = new bool[rw * rh];
            var hist = new int[256];
            for (int y = 0; y < rh; y++)
                for (int x = 0; x < rw; x++)
                {
                    Array.Clear(hist); int n = 0;
                    for (int yy = Math.Max(0, y - 10); yy <= Math.Min(rh - 1, y + 10); yy += 2)
                        for (int xx = Math.Max(0, x - 10); xx <= Math.Min(rw - 1, x + 10); xx += 2) { hist[luma[yy * rw + xx]]++; n++; }
                    int want = dark ? n * 7 / 10 : n * 3 / 10, acc = 0, level = 0;
                    for (; level < 255; level++) { acc += hist[level]; if (acc > want) break; }
                    int l = luma[y * rw + x];
                    int q = ((y0 + y) * w + x0 + x) * 3;
                    if (kind switch
                        {
                            "koyu" => l < level - threshold,
                            "kara" => l < threshold, // renkli çerçeveye dokunmadan yalnız siyah harfler
                            "acik" => l > level + threshold,
                            "sari" => l > threshold && c[q] - c[q + 2] > 14, // sarımsı yazı; yanındaki mavimsi metal kalır
                            _ => l > threshold && c[q] - c[q + 2] < 16       // beyaz düzeltme şeridi; sarımsı kâğıt kalır
                        })
                        for (int yy = Math.Max(0, y - 2); yy <= Math.Min(rh - 1, y + 2); yy++)
                            for (int xx = Math.Max(0, x - 2); xx <= Math.Min(rw - 1, x + 2); xx++) mask[yy * rw + xx] = true;
                }
            // Kenardan içeri doğru doldur.
            bool left = true;
            var rnd = new Random(7);
            for (int pass = 0; pass < 200 && left; pass++)
            {
                left = false;
                var next = (bool[])mask.Clone();
                for (int y = 0; y < rh; y++)
                    for (int x = 0; x < rw; x++)
                    {
                        if (!mask[y * rw + x]) continue;
                        double r = 0, g = 0, b = 0; int n = 0;
                        for (int yy = y - 2; yy <= y + 2; yy++)
                            for (int xx = x - 2; xx <= x + 2; xx++)
                            {
                                if (xx < 0 || yy < 0 || xx >= rw || yy >= rh || mask[yy * rw + xx]) continue;
                                int i = ((y0 + yy) * w + x0 + xx) * 3; r += c[i]; g += c[i + 1]; b += c[i + 2]; n++;
                            }
                        if (n < 3) { left = true; continue; }
                        double e = rnd.NextDouble() * 8 - 4;
                        int o = ((y0 + y) * w + x0 + x) * 3;
                        c[o] = (byte)Math.Clamp(r / n + e, 0, 255); c[o + 1] = (byte)Math.Clamp(g / n + e, 0, 255); c[o + 2] = (byte)Math.Clamp(b / n + e, 0, 255);
                        next[y * rw + x] = false;
                    }
                mask = next;
            }
        }
    }
}
