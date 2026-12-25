using System.Numerics;
using System.IO.Compression;

/// <summary>Uzaklık alanı (SDF) şekilleri, gürültü ve PNG yazımı.</summary>
static class Sdf
{
    public static Vector3 V(float x, float y, float z) => new(x, y, z);
    public static float Ellipsoid(Vector3 p, Vector3 r) { float k0 = (p / r).Length(), k1 = (p / (r * r)).Length(); return k1 < 1e-6f ? -MathF.Min(r.X, MathF.Min(r.Y, r.Z)) : k0 * (k0 - 1) / k1; }
    public static float RoundCone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { var ba = b - a; float h = Math.Clamp(Vector3.Dot(p - a, ba) / ba.LengthSquared(), 0, 1); return (p - a - ba * h).Length() - (ra + (rb - ra) * h); }
    public static float Box(Vector3 p, Vector3 b, float r) { var q = Vector3.Abs(p) - b + new Vector3(r); return Vector3.Max(q, Vector3.Zero).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0) - r; }
    public static float Torus(Vector3 p, float major, float minor) => new Vector2(new Vector2(p.X, p.Z).Length() - major, p.Y).Length() - minor;
    public static float Cylinder(Vector3 p, float r, float half, float round) { var d = new Vector2(new Vector2(p.X, p.Z).Length() - r + round, MathF.Abs(p.Y) - half + round); return MathF.Min(MathF.Max(d.X, d.Y), 0) + Vector2.Max(d, Vector2.Zero).Length() - round; }
    public static float Smooth(float a, float b, float k) { float h = MathF.Max(k - MathF.Abs(a - b), 0) / k; return MathF.Min(a, b) - h * h * k * 0.25f; }
    public static Vector3 RotZ(Vector3 p, float deg) { float a = deg * MathF.PI / 180, c = MathF.Cos(a), s = MathF.Sin(a); return new(c * p.X - s * p.Y, s * p.X + c * p.Y, p.Z); }
    public static Vector3 RotX(Vector3 p, float deg) { float a = deg * MathF.PI / 180, c = MathF.Cos(a), s = MathF.Sin(a); return new(p.X, c * p.Y - s * p.Z, s * p.Y + c * p.Z); }
    public static Vector3 RotY(Vector3 p, float deg) { float a = deg * MathF.PI / 180, c = MathF.Cos(a), s = MathF.Sin(a); return new(c * p.X + s * p.Z, p.Y, -s * p.X + c * p.Z); }

    public static float Hash(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f; } }
    public static float Noise(Vector3 p)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        var f = p - new Vector3(x, y, z); f = f * f * (new Vector3(3) - 2 * f);
        float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(Hash(x, y, z), Hash(x + 1, y, z), f.X), L(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), f.X), f.Y), L(L(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), f.X), L(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), f.X), f.Y), f.Z);
    }
    public static float Fbm(Vector3 p) => Noise(p) * 0.55f + Noise(p * 2.1f) * 0.3f + Noise(p * 4.3f) * 0.15f;

    public static void Png(string path, int w, int h, byte[] rgba)
    {
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string name, byte[] data)
        {
            var body = System.Text.Encoding.ASCII.GetBytes(name).Concat(data).ToArray();
            uint c = 0xFFFFFFFF;
            foreach (byte b in body) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
            file.Write(Big(data.Length)); file.Write(body); file.Write(Big((int)~c));
        }
        static byte[] Big(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        Chunk("IHDR", Big(w).Concat(Big(h)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.SmallestSize, true))
            for (int y = 0; y < h; y++) { z.WriteByte(1); for (int x = 0; x < w * 4; x++) z.WriteByte((byte)(rgba[y * w * 4 + x] - (x >= 4 ? rgba[y * w * 4 + x - 4] : 0))); }
        Chunk("IDAT", ms.ToArray());
        Chunk("IEND", Array.Empty<byte>());
    }
}