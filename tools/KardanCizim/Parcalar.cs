using System.Numerics;
using static Sdf;

public enum Mat { Snow, Coal, Carrot, Wood, KnitA, KnitB, Main, Trim, Gold, Horn, Fur, Glass, Cream, Red, Leaf, Lamp }
public delegate (float D, Mat M) Shape(Vector3 p);

/// <summary>Kardan adamın parçaları. Özgün tasarımdır; hiçbir oyunun karakteri ya da simgesi kullanılmaz.</summary>
static class Parts
{
    public static readonly Vector3 HeadAt = V(0, 63, 0);
    static (float, Mat) Min((float D, Mat M) a, (float D, Mat M) b) => a.D < b.D ? a : b;

    public static (float, Mat) Body(Vector3 p)
    {
        float d = Smooth(Ellipsoid(p - V(0, 16, 0), V(20.5f, 16.5f, 18.5f)), Ellipsoid(p - V(0, 38, 0), V(15.5f, 12.8f, 14)), 5);
        var r = (d - Fbm(p * 0.35f) * 0.9f + 0.4f, Mat.Snow);
        r = Min(r, (Ellipsoid(p - V(0.3f, 38, 14), V(1.9f, 1.9f, 1.3f)), Mat.Coal));
        return Min(r, (Ellipsoid(p - V(-0.2f, 29.5f, 15.4f), V(2, 1.9f, 1.4f)), Mat.Coal));
    }

    public static (float, Mat) Head(Vector3 p)
    {
        var r = (Ellipsoid(p - HeadAt, V(16.6f, 16, 15.4f)) - Fbm(p * 0.35f + V(9, 3, 1)) * 0.8f + 0.35f, Mat.Snow);
        float ridge = MathF.Sin((p.X * 0.6f + p.Z) * 2.4f) * 0.12f;
        return Min(r, (RoundCone(p, V(0, 62.6f, 13.6f), V(7.5f, 61.2f, 25), 2.9f, 0.7f) - ridge, Mat.Carrot));
    }

    // Örgü: burgu biçimli ilmekler hem yüzeyi kabartır hem rengi koyultur.
    static float Knit(float u, float v) { float t = MathF.Abs(v - MathF.Floor(v) - 0.5f) * 2; return MathF.Abs(MathF.Sin((u + t * 0.55f) * MathF.PI)) * 0.42f - MathF.Pow(1 - t, 6) * 0.3f; }

    public static (float, Mat) Scarf(Vector3 p)
    {
        var q = RotZ(p - V(0, 46.4f, 0), -4);
        float a = MathF.Atan2(q.X, q.Z), ring = new Vector2(q.X, q.Z).Length() - 13.2f;
        float d = new Vector2(ring * 0.86f, q.Y * 0.78f).Length() - 3.6f, v = MathF.Atan2(q.Y, ring) / MathF.Tau * 9;
        var m = MathF.Sin(a * 7 + 0.6f) > 0.35f ? Mat.KnitB : Mat.KnitA;
        var knot = p - V(8, 45.6f, 13.2f);
        float k = Ellipsoid(knot, V(4.4f, 4.2f, 3.3f)) - Knit(knot.Y * 0.8f, knot.X * 0.4f) * 0.8f;
        return Min((d - Knit(a * 11, v), m), (k, Mat.KnitA));
    }

    /// <summary>Sallanan ucu; dönme noktası (0,0).</summary>
    public static (float, Mat) Tail(Vector3 p)
    {
        float bend = MathF.Sin(-p.Y * 0.16f) * 0.9f;
        var q = p - V(0.6f + bend, -10.5f, 0);
        float d = Box(q, V(3.7f + q.Y * -0.05f, 10.5f, 1.5f), 1.2f) - Knit(p.Y * 0.75f, p.X * 0.42f);
        var r = (d * 0.8f, MathF.Sin(p.Y * 0.72f) > 0.4f ? Mat.KnitB : Mat.KnitA);
        for (int i = -2; i <= 2; i++) r = Min(r, (RoundCone(p, V(1.1f + i * 1.75f, -20, 0), V(1.3f + i * 2, -25, 0.4f), 0.75f, 0.95f), Mat.KnitB));
        return r;
    }

    /// <summary>Dal kol ve eldiven; omuz (0,0), sağa uzanır.</summary>
    public static (float, Mat) Arm(Vector3 p)
    {
        float bark = Noise(p * V(0.5f, 2.2f, 2.2f)) * 0.35f;
        float d = MathF.Min(RoundCone(p, V(-3, -0.6f, 0), V(7, 0.6f, 0), 1.6f, 1.35f), RoundCone(p, V(7, 0.6f, 0), V(15, 0, 0), 1.35f, 1.2f));
        var r = (MathF.Min(d, RoundCone(p, V(6, 0.6f, 0), V(9.5f, 4.4f, 0.8f), 0.9f, 0.55f)) - bark, Mat.Wood);
        var c = p - V(14.4f, 0, 0);
        r = Min(r, ((Box(c, V(1.9f, 3.5f, 3), 1.4f) - MathF.Abs(MathF.Sin(p.Y * 2.6f)) * 0.3f) * 0.85f, Mat.KnitB));
        float hand = Smooth(Ellipsoid(p - V(21, 0.3f, 0), V(5.6f, 4.5f, 3.4f)), RoundCone(p, V(18.5f, 2, 0.6f), V(20.6f, 6.6f, 1), 1.7f, 1.6f), 1.6f);
        return Min(r, (hand - Knit(p.X * 0.62f, p.Y * 0.42f) * 0.8f, Mat.KnitA));
    }

    public static (float, Mat) Clump(Vector3 p) => ((p.Length() - 8 - Fbm(p * 0.35f + V(4, 7, 2)) * 3.4f + 1.5f) * 0.8f, Mat.Snow);
    public static (float, Mat) Crystal(Vector3 p)
    {
        var q = RotY(RotZ(p, 12), 25);
        float side = MathF.Max(MathF.Abs(q.X), MathF.Abs(q.X) * 0.5f + MathF.Abs(q.Z) * 0.866f) - 3.4f;
        return (MathF.Max(side, (MathF.Abs(q.Y) + side * 2.2f + 3.4f) - 9.5f) * 0.4f, Mat.Glass);
    }

    static float Dome(Vector3 p, float rx, float ry) => MathF.Max(Ellipsoid(p, V(rx, ry, rx * 0.97f)), -p.Y - 1);
    static (float, Mat) Berry(Vector3 p, (float, Mat) r, Vector3 at)
    {
        for (int i = 0; i < 2; i++) { var q = RotZ(p - at, i == 0 ? 28 : 152) - V(4.2f, 0, 0); r = Min(r, (Ellipsoid(q, V(4.4f, 1.9f + 0.35f * MathF.Cos(q.X * 2.8f), 0.8f)) * 0.8f, Mat.Leaf)); }
        foreach (var o in new[] { V(-1.4f, -0.6f, 1), V(1.4f, -0.4f, 1), V(0, 1.5f, 1.1f) }) r = Min(r, ((p - at - o).Length() - 1.45f, Mat.Red));
        return r;
    }

    /// <summary>Başlıklar; (0,0,0) başın tepesine oturan kenardır.</summary>
    public static Shape Hat(string name) => name switch
    {
        "silindir" => p =>
        {
            float dent = Noise(p * 0.22f) * 0.9f, r = 11.4f + p.Y * 0.1f;
            var h = (MathF.Min(Cylinder(p - V(0, 0.2f + 0.007f * p.X * p.X, 0), 18.6f, 1, 0.9f), Cylinder(p - V(0, 10.6f, 0), r, 10.6f, 1.1f) - dent * 0.6f) * 0.85f, Mat.Main);
            h = Min(h, (Cylinder(p - V(0, 3.6f, 0), 12.3f, 2.3f, 0.5f) * 0.9f, Mat.Trim));
            return Berry(p, h, V(7.4f, 4.4f, 10.4f));
        },
        "noel" => p =>
        {
            float cone = Smooth(RoundCone(p, V(0, 1, 0), V(3.5f, 12, 0), 12.4f, 7.6f), RoundCone(p, V(3.5f, 12, 0), V(14.5f, 13.6f, 2), 7.6f, 2.9f), 3);
            var h = (MathF.Max(cone - Noise(p * 0.3f) * 1.1f, -p.Y - 1) * 0.85f, Mat.Main);
            h = Min(h, ((Torus(p - V(0, 0.4f, 0), 13, 3.1f) - Fbm(p * 1.1f) * 1.5f + 0.5f) * 0.7f, Mat.Fur));
            return Min(h, (((p - V(18.2f, 11, 3)).Length() - 3.6f - Fbm(p * 1.1f) * 1.7f + 0.6f) * 0.7f, Mat.Fur));
        },
        "boynuz" => p =>
        {
            var q = V(MathF.Abs(p.X), p.Y, p.Z);
            var h = (Dome(p, 14.8f, 14) - Noise(p * 0.8f) * 0.25f, Mat.Main);
            h = Min(h, (Cylinder(p - V(0, 0.9f, 0), 15.5f, 1.9f, 0.6f), Mat.Trim));
            h = Min(h, (MathF.Max(MathF.Abs(Ellipsoid(p, V(14.8f, 14, 14.4f)) - 0.4f) - 0.7f, MathF.Max(MathF.Abs(p.X) - 1.6f, -p.Y)), Mat.Trim));
            for (int i = 0; i < 5; i++) { float a = (i - 2) * 0.62f + (i == 2 ? 0.0f : 0); h = Min(h, ((p - V(MathF.Sin(a) * 15.4f, 0.9f, MathF.Cos(a) * 15.4f)).Length() - 0.95f, Mat.Gold)); }
            float horn = Smooth(Smooth(RoundCone(q, V(12, 4.5f, 0), V(20, 5.5f, 0), 4, 3.5f), RoundCone(q, V(20, 5.5f, 0), V(25, 12.5f, 0.5f), 3.5f, 2.2f), 1.5f), RoundCone(q, V(25, 12.5f, 0.5f), V(23.4f, 21, 1.5f), 2.2f, 0.5f), 1.2f);
            h = Min(h, (horn - MathF.Sin((q.X + q.Y) * 1.9f) * 0.13f, Mat.Horn));
            return Min(h, (RoundCone(q, V(13.2f, 4.6f, 0), V(15, 4.8f, 0), 4.6f, 4.5f), Mat.Trim));
        },
        "atom" => p =>
        {
            float dome = Dome(p, 15, 14.4f);
            var h = (dome, Mat.Main);
            h = Min(h, (Cylinder(p - V(0, 0.5f, 0), 15.9f, 1.9f, 1.1f), Mat.Cream));
            h = Min(h, (RoundCone(p, V(0, 14, 0), V(0, 21, 0), 0.8f, 0.5f), Mat.Gold));
            h = Min(h, ((p - V(0, 22.4f, 0)).Length() - 2, Mat.Red));
            var e = p - V(0, 7.4f, 0);
            for (int i = 0; i < 3 && p.Z > 0; i++)
            {
                var q = RotZ(e, i * 60 + 90); float ring = (new Vector2(q.X / 6.2f, q.Y / 2.3f).Length() - 1) * 2.3f / MathF.Max(0.45f, 1);
                float edge = MathF.Abs(ring) / MathF.Max(1, new Vector2(q.X / 6.2f * 0.37f, q.Y / 2.3f).Length() / MathF.Max(0.2f, new Vector2(q.X / 6.2f, q.Y / 2.3f).Length())) - 0.42f;
                h = Min(h, (MathF.Max(edge, MathF.Abs(dome) - 0.55f) * 0.6f, Mat.Cream));
            }
            return Min(h, ((p - V(0, 7.4f, 12.6f)).Length() - 1.5f, Mat.Gold));
        },
        "kumarbaz" => p =>
        {
            float curl = 0.021f * p.X * p.X - 0.006f * p.Z * p.Z, pinch = MathF.Exp(-p.X * p.X * 0.07f) * MathF.Max(0, p.Y - 8) * 0.34f;
            var h = (Ellipsoid(p - V(0, curl + 0.2f, 0), V(24, 1.5f, 19)) * 0.6f, Mat.Main);
            h = Min(h, (MathF.Max(Smooth(Ellipsoid(p - V(0, 3, 0), V(13, 15 - pinch, 12.2f)), Cylinder(p - V(0, 4, 0), 12, 4, 2), 2), -p.Y) * 0.6f, Mat.Main));
            h = Min(h, (Cylinder(p - V(0, 3.2f, 0), 13.1f, 1.9f, 0.5f), Mat.Trim));
            var c = RotZ(RotY(p - V(9, 9.6f, 9.6f), -38), 16);
            h = Min(h, (Box(c, V(4, 5.6f, 0.35f), 0.3f), MathF.Abs(c.X) / 1.9f + MathF.Abs(c.Y) / 2.8f < 1 ? Mat.Red : Mat.Cream));
            return h;
        },
        "pilot" => p =>
        {
            var c = p + V(0, 13.3f, 0);
            float cap = MathF.Max(Ellipsoid(c, V(17.9f, 17.4f, 16.7f)), -Ellipsoid(c - V(0, -4, 15), V(13.4f, 13.4f, 15)));
            cap = MathF.Max(cap, -(c.Y + 13)) - MathF.Exp(-c.X * c.X * 6) * 0.25f;
            var h = (cap * 0.85f, Mat.Main);
            h = Min(h, (MathF.Max(MathF.Abs(Ellipsoid(c, V(18, 17.5f, 16.8f)) - 0.3f) - 0.5f, MathF.Abs(p.Y - 1.2f) - 1.3f), Mat.Coal));
            var g = V(MathF.Abs(p.X) - 6.3f, p.Y - 1.6f, p.Z - 13.6f); g = RotY(RotX(g, 12), 16);
            h = Min(h, (new Vector2(new Vector2(g.X, g.Y).Length() - 4.7f, g.Z).Length() - 1.25f, Mat.Gold));
            h = Min(h, (Ellipsoid(g, V(4.5f, 4.5f, 1.5f)), Mat.Glass));
            return Min(h, (RoundCone(p, V(-1.4f, 1.8f, 15.6f), V(1.4f, 1.8f, 15.6f), 0.9f, 0.9f), Mat.Gold));
        },
        "madenci" => p =>
        {
            var h = (Dome(p, 15.2f, 13.4f) - MathF.Exp(-p.X * p.X * 0.5f) * 0.9f, Mat.Main);
            h = Min(h, (Ellipsoid(p - V(0, -0.2f - MathF.Max(0, p.Z) * 0.06f, 3), V(17.6f, 1.5f, 18.4f)) * 0.8f, Mat.Main));
            var l = RotX(p - V(0, 7.2f, 14), 90);
            h = Min(h, (Cylinder(l, 4.9f, 2.4f, 0.7f), Mat.Coal));
            h = Min(h, (Torus(l - V(0, l.Y > 0 ? 2.4f : -2.4f, 0), 4.2f, 0.9f), Mat.Gold));
            return Min(h, (Ellipsoid(p - V(0, 7.2f, 16.2f), V(3.9f, 3.9f, 1.7f)), Mat.Lamp));
        },
        _ => p =>
        {
            float brim = Ellipsoid(p - V(0, 0.2f + MathF.Sin(p.X * 0.22f) * 0.9f, 0), V(23, 1.6f, 19)) * 0.75f;
            float cone = Smooth(RoundCone(p, V(0, 0, 0), V(1, 13, 0), 12, 6.6f), Smooth(RoundCone(p, V(1, 13, 0), V(5, 23, 0), 6.6f, 3.2f), RoundCone(p, V(5, 23, 0), V(11.5f, 25.5f, 1), 3.2f, 0.7f), 2), 2.5f);
            var h = (MathF.Min(brim, MathF.Max(cone - Noise(p * 0.35f) * 0.8f, -p.Y) * 0.85f), Mat.Main);
            h = Min(h, (Cylinder(p - V(0, 2.8f, 0), 13.1f, 1.9f, 0.5f), Mat.Trim));
            if (name == "kizil") return h; // klasik Oblivion: sade kızıl başlık, süssüz
            if (name == "cadi") { var b = p - V(0, 2.9f, 13); return Min(h, (MathF.Max(Box(b, V(3.6f, 3, 0.9f), 0.5f), -Box(b, V(2, 1.5f, 3), 0.2f)), Mat.Gold)); }
            foreach (var (at, size) in new[] { (V(-4.6f, 9, 8.6f), 2.3f), (V(4.2f, 14, 6.6f), 1.8f), (V(5.4f, 8.2f, 8.7f), 1.3f) })
            {
                var q = p - at; float a = MathF.Atan2(q.X, q.Y), r = new Vector2(q.X, q.Y).Length(), s = MathF.Abs((a / MathF.Tau * 5 + 100.5f) % 1 - 0.5f) * 2;
                h = Min(h, (MathF.Max(r - size * (1 - 0.55f * s), MathF.Abs(q.Z) - 1.3f) * 0.55f, Mat.Gold));
            }
            return h;
        }
    };
}