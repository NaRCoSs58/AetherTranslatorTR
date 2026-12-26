using System;
using System.Windows;
using System.Windows.Media;
using static BethesdaTrTranslator.App.Studio;

namespace BethesdaTrTranslator.App
{
    /// <summary>Uçan ejderha: pullu gövde, parmaklı kanatlar, ateş nefesi. Sağa bakar.</summary>
    internal static class DragonArt
    {
        private const uint Scale = 0x7E3327, Belly = 0xC98F5C, Web = 0x8E3A28, Bone = 0xDCC9A4, Dark = 0x4C1E1A;

        public static void Draw(DrawingContext dc, double t, bool fire, double hit = 0)
        {
            double beat = t * 1.5 * Math.PI * 2, flap = Math.Sin(beat), bob = -Math.Cos(beat) * 3.4, snap = Math.Sin(t * 5);
            dc.DrawEllipse(Glow(0x000000, 110), null, P(-6, 0), 40 + flap * 3, 5);
            dc.PushTransform(new TranslateTransform(-8, -40 + bob));
            Wing(dc, P(10, -8), Math.Sin(beat - 0.35), 0.58, 26);
            HindLeg(dc, P(-9, 5), 0.66, flap);

            // Kuyruktan başa tek parça omurga; dalga arkaya doğru akar.
            var spine = new Point[13];
            var thick = new double[13];
            for (int i = 0; i < 13; i++)
            {
                double k = i / 12.0;
                double x = Lerp(-62, 31, k), y = k < 0.62 ? Lerp(13, 0, Ease(k / 0.62)) : Lerp(0, -19, Ease((k - 0.62) / 0.38));
                double wave = Math.Sin(beat * 0.5 - (1 - k) * 5) * Math.Pow(1 - k, 1.3) * 11 + Math.Sin(t * 5) * Math.Max(0, k - 0.7) * 6;
                spine[i] = new Point(x, y + wave);
                thick[i] = k < 0.6 ? Lerp(0.7, 11.4, Math.Pow(k / 0.6, 1.5)) : Lerp(11.4, 5.2, Ease((k - 0.6) / 0.33));
            }
            Tail(dc, spine[0], spine[1]);
            Spikes(dc, spine, thick);
            dc.DrawGeometry(Across(Scale, P(-30, 0), P(30, 0), 14, 0.35), Edge(Scale), Tube(spine, thick));
            dc.DrawGeometry(Flat(Belly, 0.85), null, Tube(spine, Array.ConvertAll(thick, r => r * 0.94), 0.38, 1));
            for (int i = 2; i < 12; i++) // karın plakaları ve pullar
                for (int j = 0; j < 2; j++)
                {
                    var a = Mix(spine[i], spine[i + 1], j * 0.5);
                    double r = Lerp(thick[i], thick[i + 1], j * 0.5);
                    dc.DrawLine(Edge(Belly, 0.6, 0.52), new Point(a.X, a.Y + r * 0.4), new Point(a.X - 1.6, a.Y + r * 0.9));
                    if (r > 4) foreach (double h in new[] { -0.62, -0.2 }) dc.DrawArc(Edge(Scale, 0.6, 0.6), new Point(a.X - 1.8, a.Y + r * h), new Point(a.X + 1.8, a.Y + r * h), 2);
                }
            HindLeg(dc, P(-5, 6), 1, flap);
            Head(dc, spine[12], (fire ? 6 : 0) + snap * 4 - hit * 24, t, fire);
            Wing(dc, P(1, -6), flap, 1);
            for (int i = 0; hit > 0.02 && i < 9; i++) // çeliğin pulda çıkardığı kıvılcım
            {
                double a = -200 + i * 43, r = (1 - hit) * (22 + i % 3 * 9);
                var o = P(spine[12].X + 8, spine[12].Y + 4);
                dc.DrawLine(Edge(0xFFD98A, 1.3, 1), Polar(o, a, r * 0.55), Polar(o, a, r));
            }
            if (hit > 0.5) dc.DrawEllipse(Glow(0xFFF3CF, 230), null, P(spine[12].X + 8, spine[12].Y + 4), 13 * hit, 13 * hit);
            dc.Pop();
        }

        private static uint Shade(uint c, double k) => (uint)((c >> 16 & 255) * k) << 16 | (uint)((c >> 8 & 255) * k) << 8 | (uint)((c & 255) * k);

        private static void Tail(DrawingContext dc, Point tip, Point next) => At(dc, tip, Math.Atan2(next.Y - tip.Y, next.X - tip.X) * 180 / Math.PI, () => Fill(dc, Dark, "M3,0 L-3,-5.4 L-13,0 L-3,5 Z", 0.4, 0.6));

        private static void Spikes(DrawingContext dc, Point[] spine, double[] thick)
        {
            for (int i = 1; i < 12; i++)
            {
                double a = Math.Atan2(spine[i + 1].Y - spine[i].Y, spine[i + 1].X - spine[i].X) * 180 / Math.PI, r = thick[i], size = 0.55 + r / 13;
                At(dc, spine[i], a, () => { dc.PushTransform(new TranslateTransform(0, -r + 0.8)); At(dc, P(0, 0), 0, () => Fill(dc, Bone, "M-3,1 L-4.6,-6 L3,1 Z", 0.35, 0.6), size, size); dc.Pop(); });
            }
        }

        /// <summary>Omuz, dirsek, bilek ve dört parmak; inerken açılır, kalkarken toplanır.</summary>
        private static void Wing(DrawingContext dc, Point root, double flap, double light, double turn = 0)
        {
            double up = -flap; // +1 yukarıda
            var elbow = Polar(root, turn + Lerp(-196, -128, (up + 1) / 2), 20);
            var wrist = Polar(elbow, turn + Lerp(-128, -78, (up + 1) / 2), 23);
            double fold = Lerp(1, 0.86, (up + 1) / 2);
            var tips = new Point[4];
            double lead = turn + Lerp(-172, -112, (up + 1) / 2);
            for (int i = 0; i < 4; i++) tips[i] = Polar(wrist, lead - i * 27 * fold, new[] { 40.0, 44, 40, 31 }[i]);
            var hem = new Point(root.X - 15, root.Y + 6);

            var web = new StreamGeometry();
            using (var c = web.Open())
            {
                c.BeginFigure(wrist, true, true);
                c.LineTo(tips[0], true, true);
                for (int i = 0; i < 4; i++)
                {
                    Point b = i < 3 ? tips[i + 1] : hem, mid = Mix(tips[i], b, 0.5), pull = Mix(mid, wrist, 0.26);
                    c.QuadraticBezierTo(pull, b, true, true);
                }
                c.LineTo(root, true, true);
                c.LineTo(elbow, true, true);
            }
            web.Freeze();
            uint skin = Shade(Web, light);
            var b2 = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = wrist, GradientOrigin = wrist, RadiusX = 46, RadiusY = 46 };
            b2.GradientStops.Add(new GradientStop(Tone(skin, 0.62), 0));
            b2.GradientStops.Add(new GradientStop(Tone(skin, 1.0), 0.45));
            b2.GradientStops.Add(new GradientStop(Tone(skin, 1.32), 0.85));
            b2.GradientStops.Add(new GradientStop(Tone(skin, 0.8), 1));
            b2.Freeze();
            dc.DrawGeometry(b2, Edge(skin, 0.8), web);
            uint bone = Shade(Scale, light * 0.95);
            for (int i = 0; i < 4; i++)
            {
                var bend = Mix(wrist, tips[i], 0.5);
                bend = new Point(bend.X + 1.5, bend.Y - 2.4);
                dc.DrawGeometry(Across(bone, wrist, tips[i], 2, 0.4), Edge(bone, 0.5), Tube(new[] { wrist, bend, tips[i] }, new[] { 1.9, 1.3, 0.3 }));
                // zar damarları
                dc.DrawLine(Edge(skin, 0.5, 0.62), Mix(wrist, tips[i], 0.45), Mix(Mix(wrist, tips[i], 0.8), i < 3 ? tips[i + 1] : hem, 0.24));
            }
            dc.DrawGeometry(Across(bone, root, wrist, 7, 0.4), Edge(bone), Tube(new[] { root, Mix(root, elbow, 0.45), elbow, Mix(elbow, wrist, 0.45), wrist }, new[] { 5.6, 5, 3, 3.3, 2 }));
            At(dc, wrist, lead + 60, () => Fill(dc, Bone, "M-1.4,-1.4 C3,-3 6,-2 7.6,1 C4.6,0 2,0.6 -1,1.4 Z", 0.4, 0.5));
        }

        private static void HindLeg(DrawingContext dc, Point hip, double light, double flap)
        {
            uint c = Shade(Scale, light);
            var foot = new Point(hip.X - 9, hip.Y + 19 + flap * 1.5);
            var knee = new Point(hip.X + 5, hip.Y + 9 + flap);
            dc.DrawGeometry(Across(c, hip, foot, 8, 0.35), Edge(c), Tube(new[] { hip, Mix(hip, knee, 0.55), knee, Mix(knee, foot, 0.5), foot }, new[] { 6.2, 6.6, 3.8, 2.8, 2 }));
            foreach (double a in new[] { 20.0, 60, 105 }) At(dc, foot, a, () => Fill(dc, Shade(Bone, light), "M-1.4,-1.5 C3,-2 6,-0.6 7.4,2 C4,1 1.6,1.6 -1,1.6 Z", 0.4, 0.5));
        }

        private static void Head(DrawingContext dc, Point neck, double tilt, double t, bool fire) => At(dc, neck, tilt, () =>
        {
            double jaw = fire ? 24 + Math.Sin(t * 30) * 2 : 9 + Math.Max(0, Math.Sin(t * 5)) * 13;
            Fill(dc, Shade(Bone, 0.7), "M0,-5 C-8,-9 -14,-15 -17,-23 C-9,-19 -2,-15 5,-7 Z", 0.4, 0.7);
            At(dc, P(4, 2), jaw, () =>
            {
                Fill(dc, Shade(Scale, 0.8), "M-3,-1 C5,0 13,0 20,-1.4 C20.6,1.4 18,3.4 14,4 C7,5.4 0,5.4 -4,3 Z", 0.25);
                Tint(dc, 0x5E1712, "M-1,-0.6 C6,0.4 13,0.2 19,-1.2 L18,0.6 C12,2 5,2 -1,1.2 Z");
                for (int i = 0; i < 4; i++) Tint(dc, 0xF4EBD6, FormattableString.Invariant($"M{6 + i * 3.4},0.4 L{7 + i * 3.4},-3 L{8.2 + i * 3.4},0.2 Z"));
            });
            if (fire) dc.DrawEllipse(Glow(0xFFB347, 230), null, P(12, 3), 9, 5);
            Fill(dc, Scale, "M-6,-6 C-2,-11 6,-12 11,-9.6 C16,-8.6 21,-7.6 25,-5 C27.4,-3 27,0.4 24.6,1.4 C16,2 8,2 2,3.4 C-3,4 -7,0 -6,-6 Z", 0.4);
            Tint(dc, 0x000000, "M2,3.4 C8,2 16,2 24.6,1.4 C25.6,0.8 26,0 26.2,-0.8 C18,-0.4 8,-1 -2,1.6 C-0.6,3 0.6,3.6 2,3.4 Z", 1, 70);
            for (int i = 0; i < 5; i++) Tint(dc, 0xF4EBD6, FormattableString.Invariant($"M{8.4 + i * 3.4},1.4 L{9.6 + i * 3.4},{(i == 4 ? 6.4 : 4.6)} L{10.8 + i * 3.4},1.2 Z"));
            Fill(dc, Bone, "M-2,-8 C-9,-13 -14,-20 -15,-29 C-7,-24 0,-18 7,-10 Z", 0.5, 0.7);
            Stroke(dc, Bone, "M-3.4,-11 L0,-13.4 M-7.4,-15.4 L-4,-17.4 M-10.8,-20.4 L-8.2,-22", 0.7, 0.55);
            Fill(dc, Bone, "M-5,-2 C-10,-3 -14,-6 -17,-10 C-10,-9.6 -5,-8 -1.6,-5 Z", 0.4, 0.6);
            Fill(dc, Dark, "M4,-10.6 C8,-12.6 12,-11.4 15,-8.6 C11,-8.8 8,-8.4 5,-6.8 Z", 0.4, 0.6);
            dc.DrawEllipse(Glow(0xFFB020, 200), null, P(9.6, -6), 6, 4.6);
            dc.DrawGeometry(Flat(0xFFD74A), Edge(0x3A0F0A, 0.7, 1), Path("M6,-5.6 C8,-8.2 11.6,-8 13.4,-5.4 C11.4,-4 8,-4 6,-5.6 Z"));
            dc.DrawEllipse(Flat(0x120606), null, P(10.2, -6), 0.65, 1.7);
            Tint(dc, 0x1C0908, "M22,-4.8 C23.4,-5 24.6,-4.2 24.6,-3.2 C23.4,-3 22.4,-3.6 22,-4.8 Z");
            Stroke(dc, Scale, "M14,-6.6 C17,-6 19,-5.4 21,-4 M2,-3 C4,-1 6,-0.6 9,-1", 0.7, 0.55);
            if (fire) Flames(dc, t);
        });

        private static void Flames(DrawingContext dc, double t)
        {
            foreach (var (tint, reach, size) in new[] { (0xE8401Au, 44.0, 9.5), (0xFF9A24u, 38.0, 6.6), (0xFFF0A8u, 26.0, 3.8) })
                for (int i = 0; i < 9; i++)
                {
                    double k = (t * 2.4 + i / 9.0) % 1, r = size * (0.45 + k * 1.1) * (k > 0.8 ? (1 - k) * 5 : 1);
                    dc.DrawEllipse(Glow(tint, 220), null, P(20 + k * reach, 4 + k * 13 + Math.Sin(i * 5 + t * 17) * 4 * k), r * 1.3, r);
                }
            for (int i = 0; i < 7; i++) { double k = (t * 1.7 + i / 7.0) % 1; dc.DrawEllipse(Flat(0xFFD27A, 1, (byte)(255 * (1 - k))), null, P(24 + k * 52, 2 + k * 6 + Math.Sin(i * 9) * 14 * k), 0.9, 0.9); }
        }
    }
}
