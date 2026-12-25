using System.Numerics;
using static Sdf;

// Kullanım: KardanCizim <çıktı klasörü>. Bütün parçaları saydam PNG olarak çizer; Snowman.cs bunları birleştirip oynatır.
string folder = args[0];
Directory.CreateDirectory(folder);
const float Scale = 4;        // birim başına piksel
const int Ss = 3;             // kenar yumuşatma
var up = Vector3.Normalize(V(0, 1, -0.12f));
var eye = Vector3.Normalize(V(0, 0.12f, 1));
var key = Vector3.Normalize(V(-0.55f, 0.8f, 0.62f));
var back = Vector3.Normalize(V(0.85f, 0.35f, -0.35f));

var styles = new (string Hat, uint Main, uint Trim, uint A, uint B)[]
{
    ("silindir", 0x2B3350, 0xB3262E, 0xC4303A, 0xF1E6D2), ("noel", 0xC4212B, 0xC4212B, 0x2C8A57, 0xF1E6D2), ("boynuz", 0x8D9AA8, 0xA87A35, 0x4F6E93, 0xC9D6E2),
    ("atom", 0x2A9C98, 0xE9DFC4, 0x2A8E93, 0xF0C65A), ("kumarbaz", 0x8A5A30, 0xA3222A, 0xB02A30, 0x26222A), ("pilot", 0x7A4A28, 0x2B2622, 0x77803F, 0xD8C9A0),
    ("buyucu", 0x59379C, 0xD9A53C, 0x6A46AE, 0xE4BE5C), ("kizil", 0x9E2A1C, 0x4A2A1A, 0xA8351F, 0xD98A3A), ("cadi", 0x2A2433, 0xE57A1F, 0xE0761E, 0x2C2636), ("madenci", 0xE8AE2C, 0xE8AE2C, 0xD99A2A, 0x3D4652)
};
Shape none = _ => (1e9f, Mat.Snow);
Shape Join(params Shape[] s) => p => { var r = s[0](p); for (int i = 1; i < s.Length; i++) { var t = s[i](p); if (t.D < r.D) r = t; } return r; };
var idle = styles[0];
Render("govde", Parts.Body, none, Join(Parts.Body, Parts.Scarf), idle, -23, 23, -2, 52);
Render("kar", Parts.Clump, none, Parts.Clump, idle, -10, 10, -10, 10);
Render("buz", Parts.Crystal, none, Parts.Crystal, idle, -7, 7, -11, 11);
foreach (var s in styles)
{
    var tilted = Parts.Hat(s.Hat);
    float tilt = s.Hat == "pilot" ? 0 : -6;
    Shape hat = p => tilted(RotZ(p - V(0, 76.2f, 0), -tilt)), loose = p => tilted(p), headHat = Join(Parts.Head, hat);
    Render("bas_" + s.Hat, headHat, none, Join(headHat, Parts.Scarf), s, -29, 29, 44, 107);
    Render("sapka_" + s.Hat, loose, none, loose, s, -29, 29, -16, 30);
    Render("atki_" + s.Hat, Parts.Scarf, Join(Parts.Body, Parts.Head), Join(Parts.Body, Parts.Head, Parts.Scarf), s, -20, 20, 38, 56);
    Render("uc_" + s.Hat, Parts.Tail, none, Parts.Tail, s, -7, 9, -28, 2);
    Render("kol_" + s.Hat, Parts.Arm, none, Parts.Arm, s, -5, 29, -7, 10);
}

void Render(string name, Shape part, Shape hold, Shape around, (string Hat, uint Main, uint Trim, uint A, uint B) s, float x0, float x1, float y0, float y1)
{
    int w = (int)((x1 - x0) * Scale), h = (int)((y1 - y0) * Scale);
    var rgba = new byte[w * h * 4];
    Parallel.For(0, h, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, y =>
    {
        for (int x = 0; x < w; x++)
        {
            var sum = Vector3.Zero; int hit = 0;
            for (int k = 0; k < Ss * Ss; k++)
            {
                float px = x0 + (x + (k % Ss + 0.5f) / Ss) / Scale, py = y1 - (y + (k / Ss + 0.5f) / Ss) / Scale;
                if (Trace(part, hold, V(px, 0, 0) + up * py + eye * 60) is not { } p) continue;
                hit++; sum += Shade(p, part, around, s);
            }
            if (hit == 0) continue;
            int i = (y * w + x) * 4; sum /= hit;
            rgba[i] = Tone(sum.X); rgba[i + 1] = Tone(sum.Y); rgba[i + 2] = Tone(sum.Z); rgba[i + 3] = (byte)(255 * hit / (Ss * Ss));
        }
    });
    Png(Path.Combine(folder, name + ".png"), w, h, rgba);
}

Vector3? Trace(Shape part, Shape hold, Vector3 o)
{
    for (float t = 0; t < 130;)
    {
        var p = o - eye * t; float d = part(p).D, b = hold(p).D;
        if (b < 0.02f && b < d) return null;
        if (d < 0.02f) return p;
        t += MathF.Max(0.02f, MathF.Min(d, b) * 0.8f);
    }
    return null;
}

Vector3 Shade(Vector3 p, Shape part, Shape around, (string Hat, uint Main, uint Trim, uint A, uint B) s)
{
    var m = part(p).M;
    const float e = 0.06f;
    var n = Vector3.Normalize(V(part(p + V(e, 0, 0)).D - part(p - V(e, 0, 0)).D, part(p + V(0, e, 0)).D - part(p - V(0, e, 0)).D, part(p + V(0, 0, e)).D - part(p - V(0, 0, e)).D));
    var (colour, gloss, power, soft) = m switch
    {
        Mat.Snow => (V(0.93f, 0.95f, 0.98f), 0.12f, 14f, 0.45f), Mat.Coal => (V(0.022f, 0.025f, 0.032f), 0.55f, 34f, 0f),
        Mat.Carrot => (V(0.80f, 0.17f, 0.015f), 0.22f, 26f, 0.25f), Mat.Wood => (V(0.20f, 0.105f, 0.05f), 0.06f, 10f, 0f),
        Mat.KnitA => (Rgb(s.A), 0.03f, 8f, 0.2f), Mat.KnitB => (Rgb(s.B), 0.03f, 8f, 0.2f),
        Mat.Main => (Rgb(s.Main), s.Hat is "boynuz" ? 0.9f : s.Hat is "atom" or "madenci" ? 0.65f : 0.1f, s.Hat is "boynuz" ? 30f : s.Hat is "atom" or "madenci" ? 60f : 12f, 0.1f),
        Mat.Trim => (Rgb(s.Trim), s.Hat == "boynuz" ? 0.9f : 0.12f, s.Hat == "boynuz" ? 34f : 14f, 0.05f), Mat.Gold => (V(0.80f, 0.48f, 0.10f), 1.0f, 42f, 0f),
        Mat.Horn => (V(0.78f, 0.68f, 0.48f), 0.3f, 24f, 0.25f), Mat.Fur => (V(0.95f, 0.94f, 0.91f), 0.02f, 8f, 0.5f), Mat.Glass => (V(0.30f, 0.62f, 0.80f), 1.4f, 90f, 0.4f),
        Mat.Cream => (V(0.88f, 0.82f, 0.66f), 0.25f, 30f, 0.1f), Mat.Red => (V(0.72f, 0.035f, 0.045f), 0.8f, 60f, 0.1f), Mat.Leaf => (V(0.05f, 0.30f, 0.10f), 0.35f, 30f, 0.1f),
        _ => (V(1.0f, 0.86f, 0.5f), 0.8f, 60f, 0f)
    };
    if (m == Mat.Snow)
    {
        n = Vector3.Normalize(n + (V(Noise(p * 1.6f), Noise(p * 1.6f + V(7, 1, 3)), Noise(p * 1.6f + V(2, 9, 5))) - new Vector3(0.5f)) * 0.22f);
        foreach (int side in new[] { -1, 1 }) { float c = MathF.Exp(-(p - V(side * 10, 58.6f, 11)).LengthSquared() * 0.09f); colour = Vector3.Lerp(colour, V(0.98f, 0.55f, 0.55f), c * 0.75f); }
    }
    if (m is Mat.KnitA or Mat.KnitB or Mat.Main && s.Hat is "silindir" or "noel" or "buyucu" or "kizil" or "cadi") colour *= 0.86f + 0.28f * Noise(p * 3);
    if (s.Hat is "kumarbaz" or "pilot" && m == Mat.Main) colour *= 0.72f + 0.5f * Fbm(p * 0.7f);

    // Yumuşak gölge ve köşe karartması; karın içine giren ışık gölgeyi maviye çevirir.
    float shadow = 1, occlusion = 0;
    for (float t = 0.6f; t < 34;) { float d = around(p + n * 0.25f + key * t).D; shadow = MathF.Min(shadow, 9 * d / t); if (shadow < 0.01f) break; t += Math.Clamp(d, 0.35f, 3); }
    shadow = Math.Clamp(shadow, 0, 1); shadow = shadow * shadow * (3 - 2 * shadow);
    for (int i = 1; i <= 5; i++) occlusion += (i * 1.1f - around(p + n * (i * 1.1f)).D) * MathF.Pow(0.72f, i);
    float ao = Math.Clamp(1 - occlusion * 0.2f, 0.18f, 1);

    float nl = Vector3.Dot(n, key), wrap = MathF.Max(0, (nl + soft) / (1 + soft)), facing = MathF.Max(0, Vector3.Dot(n, eye));
    var light = V(1.62f, 1.46f, 1.24f) * wrap * (0.12f * soft + (1 - 0.12f * soft) * shadow);
    light += V(0.36f, 0.50f, 0.78f) * (0.55f + 0.45f * n.Y) * ao;
    light += V(0.20f, 0.24f, 0.32f) * MathF.Max(0, -n.Y) * ao;
    light += V(0.10f, 0.20f, 0.34f) * soft * (1 - wrap);
    var result = colour * light * (0.45f + 0.55f * ao);
    var half = Vector3.Normalize(key + eye);
    result += (gloss > 0.8f && m != Mat.Glass ? Vector3.Lerp(Vector3.One, colour, 0.6f) : Vector3.One) * gloss * MathF.Pow(MathF.Max(0, Vector3.Dot(n, half)), power) * shadow;
    if (gloss > 0.5f) { var r = Vector3.Reflect(-eye, n); result += Vector3.Lerp(V(0.10f, 0.13f, 0.18f), V(0.75f, 0.88f, 1), Math.Clamp(r.Y * 1.4f + 0.2f, 0, 1)) * colour * gloss * 0.7f * ao + V(0.6f, 0.8f, 1) * MathF.Pow(1 - facing, 4) * 0.25f; }
    result += V(0.42f, 0.70f, 1.0f) * MathF.Pow(1 - facing, 2.2f) * MathF.Max(0, Vector3.Dot(n, back) * 0.7f + 0.3f) * (m is Mat.Coal ? 0.35f : 0.8f) * ao;
    if (m == Mat.Lamp) result = V(1.5f, 1.25f, 0.75f) * (0.6f + 0.5f * facing);
    return result;
}

static Vector3 Rgb(uint c) { static float L(uint v) => MathF.Pow((v & 255) / 255f, 2.2f); return V(L(c >> 16), L(c >> 8), L(c)); }
static byte Tone(float v) { v = MathF.Max(0, v * 0.78f); v = v * (2.51f * v + 0.03f) / (v * (2.43f * v + 0.59f) + 0.14f); return (byte)(255 * MathF.Pow(Math.Clamp(v, 0, 1), 1 / 2.2f)); }