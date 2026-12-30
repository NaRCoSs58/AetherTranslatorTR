using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static BethesdaTrTranslator.App.Studio;
using static BethesdaTrTranslator.App.Figure;

namespace BethesdaTrTranslator.App
{
    /// <summary>İki ayaklı olmayan yaratıklar. Hepsi sağa bakar; run kovalarken, hit vurulunca 0-1.</summary>
    internal static class Beasts
    {
        // ---- Pençeli dev sürüngen ----------------------------------------------------------------------------------
        public static void Claw(DrawingContext dc, double t, bool run, double hit)
        {
            const uint hide = 0x6F5A3E, belly = 0xB59A6A, horn = 0xD9CBA6;
            double beat = t * 1.9, sway = Math.Sin(beat * Math.PI * 2), slam = run ? 0 : Math.Pow(Math.Max(0, Math.Sin(t * 5.2)), 2), bob = run ? Math.Abs(sway) * 4 : Math.Sin(t * 3) * 1.2;
            dc.DrawEllipse(Glow(0x000000, 130), null, P(-4, 0), 36, 5);
            var hip = P(-7 - hit * 5, -40 - bob);
            var neck = P(hip.X + 17 + slam * 5 - hit * 10, hip.Y - 27 + slam * 5);
            var (far, near) = run ? (Stride(beat + 0.5, hip.X + 2, 20, 14), Stride(beat, hip.X + 2, 20, 14)) : ((P(-17, -3), 0.0), (P(8 + slam * 4, -3), 0.0));
            // Kuyruk
            var tail = Enumerable.Range(0, 7).Select(i => { double k = i / 6.0; return P(hip.X - 4 - k * 44, hip.Y + 2 + Math.Sin(k * 2.4) * 15 + Math.Sin(t * 4 - k * 4) * k * 7); }).ToArray();
            dc.DrawGeometry(Across(hide, tail[0], tail[6], 9, 0.3), Edge(hide), Tube(tail, new[] { 10, 8, 6.2, 4.6, 3.2, 1.9, 0.5 }));
            for (int i = 1; i < 6; i++) At(dc, new Point(tail[i].X, tail[i].Y - 7.4 + i), -12, () => Fill(dc, horn, "M-2,2 L-4,-4 L2.4,1.6 Z", 0.4, 0.5));
            ClawArm(dc, Shade(hide, 0.66), P(neck.X - 5, neck.Y + 8), run ? P(neck.X + 15, neck.Y + 19 - sway * 6) : Mix(P(neck.X + 13, neck.Y - 6), P(neck.X + 22, neck.Y + 24), slam), 0.7);
            ClawLeg(dc, Shade(hide, 0.68), P(hip.X - 3, hip.Y), far.Item1, far.Item2);
            // Gövde
            var trunk = new[] { P(hip.X - 4, hip.Y + 5), P(hip.X, hip.Y - 6), P(Mix(hip, neck, 0.62).X - 2, Mix(hip, neck, 0.62).Y), P(neck.X, neck.Y) };
            dc.DrawGeometry(Across(hide, trunk[0], trunk[3], 15, 0.35), Edge(hide), Tube(trunk, new[] { 9, 13, 14.4, 9 }));
            dc.DrawGeometry(Flat(belly, 0.86), null, Tube(trunk, new[] { 8, 12, 13.2, 7.4 }, 0.25, 0.96));
            for (int i = 0; i < 6; i++) { var o = Mix(trunk[0], trunk[3], 0.14 + i * 0.14); dc.DrawArc(Edge(belly, 0.8, 0.5), new Point(o.X + 5, o.Y + 2), new Point(o.X + 13, o.Y + 5), 9); }
            for (int i = 0; i < 5; i++) { var o = Mix(trunk[1], trunk[3], i / 4.4); At(dc, new Point(o.X - 10 + i * 0.6, o.Y - 8 + i * 0.4), -52, () => Fill(dc, horn, "M-3,2 L-1,-7 L3.4,1.6 Z", 0.4, 0.6)); }
            Stroke(dc, hide, FormattableString.Invariant($"M{hip.X - 6},{hip.Y - 8} l5,-2 M{hip.X - 3},{hip.Y - 15} l5,-2.4 M{hip.X},{hip.Y - 21} l5,-2"), 0.9, 0.55);
            ClawLeg(dc, hide, P(hip.X + 3, hip.Y + 1), near.Item1, near.Item2);
            // Baş
            double roar = run ? 0.5 + Math.Sin(t * 7) * 0.4 : 0.35 + slam * 0.65;
            At(dc, new Point(neck.X + 3, neck.Y - 4), -4 + slam * 10 - hit * 26, () =>
            {
                Fill(dc, Shade(horn, 0.72), "M-3,-9 C-10,-13 -17,-22 -15,-33 C-10,-24 -4,-18 3,-12 Z", 0.4, 0.7);
                At(dc, P(1, 2), 8 + roar * 22, () =>
                {
                    Fill(dc, Shade(hide, 0.85), "M-5,-2 C2,1 11,1.4 19,-1 C20,2 17,5 12,5.6 C5,6.4 -3,6 -6,2 Z", 0.3);
                    Tint(dc, 0x5E1712, "M-2,-0.8 C4,1 11,1.2 18,-0.8 L17,1 C11,3 4,3 -2,1 Z");
                    for (int i = 0; i < 5; i++) Tint(dc, 0xF4EBD6, FormattableString.Invariant($"M{3 + i * 3.2},1 L{4.2 + i * 3.2},-3.4 L{5.4 + i * 3.2},0.8 Z"));
                });
                Fill(dc, hide, "M-9,0 C-11,-9 -4,-14 3,-13 C10,-12 17,-9 22,-5 C24.6,-2.6 24,1 21,1.6 C14,1.4 7,2 1,4.4 C-4,6 -8,4 -9,0 Z", 0.42);
                for (int i = 0; i < 5; i++) Tint(dc, 0xF4EBD6, FormattableString.Invariant($"M{7 + i * 3},1.4 L{8.2 + i * 3},{(i % 2 == 0 ? 6.4 : 4.6)} L{9.4 + i * 3},1.3 Z"));
                Fill(dc, Shade(hide, 0.7), "M2,-10 C6,-12 11,-10 13,-6.4 C9,-7 6,-7 3,-5.6 Z", 0.3, 0.6);
                dc.DrawEllipse(Glow(0xFFB020, 190), null, P(8, -5), 5.4, 4.2);
                Tint(dc, 0xFFD24A, "M4.8,-4.6 C6.6,-7 9.6,-6.8 11.2,-4.6 C9.4,-3.4 6.6,-3.4 4.8,-4.6 Z");
                dc.DrawEllipse(Flat(0x120606), null, P(8.2, -5), 0.6, 1.4);
                Tint(dc, 0x1C120A, "M19,-4.4 C20.4,-4.6 21.4,-4 21.4,-3 C20.2,-2.8 19.4,-3.4 19,-4.4 Z");
                Fill(dc, horn, "M-4,-10 C-9,-17 -13,-26 -8,-37 C-6,-27 0,-19 6,-12 Z", 0.5, 0.7);
                Stroke(dc, horn, "M-5,-13.6 L0.4,-15.6 M-7.6,-19.4 L-3.4,-21 M-9.2,-25.4 L-6,-26.4", 0.8, 0.55);
                Stroke(dc, hide, "M-6,-4 C-4,-1 -1,0 2,-0.4 M13,-7 C16,-6.4 18,-5 19.4,-3.6", 0.8, 0.55);
            });
            ClawArm(dc, hide, P(neck.X - 1, neck.Y + 10), run ? P(neck.X + 17, neck.Y + 22 + sway * 7) : Mix(P(neck.X + 6, neck.Y - 16), P(neck.X + 27, neck.Y + 25), slam), 1);
            if (slam > 0.3) for (int i = 0; i < 3; i++) dc.DrawArc(Edge(0xF2E6D0, 1.4, 1), new Point(neck.X + 24 + i * 4, neck.Y - 12 + i * 2), new Point(neck.X + 28 + i * 4, neck.Y + 22), 26);
            Sparks(dc, P(neck.X + 8, neck.Y + 4), hit);
        }

        private static void ClawLeg(DrawingContext dc, uint c, Point hip, Point foot, double tilt)
        {
            var ankle = new Point(foot.X - 5, foot.Y - 10);
            var knee = Joint(hip, ref ankle, 17, 17, -1);
            dc.DrawGeometry(Across(c, hip, ankle, 9, 0.35), Edge(c), Tube(new[] { hip, Mix(hip, knee, 0.5), knee, Mix(knee, ankle, 0.5), ankle }, new[] { 9.4, 9, 5.6, 4.6, 3.2 }));
            Limb(dc, c, ankle, new Point(foot.X, foot.Y), 3.3, 3.6, 0.3);
            At(dc, foot, tilt, () => { Fill(dc, c, "M-4,-3 C1,-4.6 6,-2.6 9,1 L8,3 L-4.6,3 Z", 0.3); foreach (double x in new[] { 1.0, 5, 8.4 }) Fill(dc, 0xE6DABC, FormattableString.Invariant($"M{x - 1.4},-0.4 C{x + 2},-0.6 {x + 4},1 {x + 4.6},3.2 L{x - 1},3 Z"), 0.5, 0.5); });
        }

        private static void ClawArm(DrawingContext dc, uint c, Point shoulder, Point hand, double light)
        {
            var elbow = Joint(shoulder, ref hand, 15, 16, 1);
            dc.DrawGeometry(Across(c, shoulder, hand, 6, 0.35), Edge(c), Tube(new[] { shoulder, Mix(shoulder, elbow, 0.5), elbow, Mix(elbow, hand, 0.4), hand }, new[] { 6.2, 6, 4.2, 4.6, 3.2 }));
            double a = Math.Atan2(hand.Y - elbow.Y, hand.X - elbow.X) * 180 / Math.PI;
            foreach (double turn in new[] { -34.0, -8, 18, 46 }) At(dc, hand, a + turn, () => Fill(dc, Shade(0xE6DABC, light), "M-1,-1.9 C6,-2.6 12,-1 16,3.4 C10,1.8 5,2 -1,1.9 Z", 0.55, 0.6));
            Ball(dc, c, hand, 3.8, 3.6, 0.3);
        }

        // ---- Dev akrep ---------------------------------------------------------------------------------------------
        public static void Scorpion(DrawingContext dc, double t, bool run, double hit)
        {
            const uint shell = 0x6A4326, pale = 0xA8743E, sting = 0xE8C24A;
            double strike = run ? 0 : Math.Pow(Math.Max(0, Math.Sin(t * 5)), 3), speed = run ? 16 : 5, bob = Math.Sin(t * speed) * 1.2;
            dc.DrawEllipse(Glow(0x000000, 130), null, P(-2, 0), 44, 5.4);
            dc.PushTransform(new TranslateTransform(-4 - hit * 6, -17 + bob));
            void Legs(double light, double shift)
            {
                for (int i = 0; i < 4; i++)
                {
                    double x = -15 + i * 9, step = Math.Sin(t * speed + i * 1.7 + shift) * 5, lift = Math.Max(0, Math.Cos(t * speed + i * 1.7 + shift)) * 4;
                    Point a = P(x, 2), knee = P(x - 7 + i * 4.4 + step * 0.5, -13 + i % 2 - lift), foot = P(x - 13 + i * 9 + step, 16.4 - bob - lift);
                    uint c = Shade(pale, light);
                    Limb(dc, c, a, knee, 2.8, 2.2, 0.4);
                    Limb(dc, c, knee, foot, 2.3, 0.7, 0.4);
                }
            }
            Legs(0.6, 2.4);
            Pincer(dc, P(17, 0), P(37 + strike * 5, -7 + Math.Sin(t * 4) * 3), Shade(shell, 0.72), t + 1);
            // Kuyruk: boğumlu, başın üstünden uzanır
            var tail = new Point[8];
            for (int i = 0; i < 8; i++) { double k = i / 7.0, a = 200 + k * (150 + strike * 28); tail[i] = P(-16 + Math.Cos(a * Math.PI / 180) * (24 + k * 5) + 14 * k + strike * k * 12, -21 + Math.Sin(a * Math.PI / 180) * 26 * (0.6 + k * 0.55) + (1 - k) * 14 + strike * k * 8); }
            for (int i = 0; i < 7; i++) { Limb(dc, i % 2 == 0 ? shell : Shade(shell, 1.18), tail[i], tail[i + 1], 6.4 - i * 0.5, 5.6 - i * 0.5, 0.45); }
            double end = Math.Atan2(tail[7].Y - tail[6].Y, tail[7].X - tail[6].X) * 180 / Math.PI;
            At(dc, tail[7], end, () => { Fill(dc, Shade(sting, 0.8), "M-4,-4 C2,-7 8,-4 9,1 C6,5 -1,5.4 -4,3 Z", 0.5); Fill(dc, sting, "M7,-2 C13,-1 17,5 15.6,12 C13,7 9,5 5.6,4 Z", 0.6, 0.7); });
            dc.DrawEllipse(Glow(0xB6F03A, 150), null, Polar(tail[7], end + 40, 16), 5, 5);
            // Gövde zırhı
            for (int i = 0; i < 5; i++) { double x = -20 + i * 8; Fill(dc, i % 2 == 0 ? shell : Shade(shell, 1.12), FormattableString.Invariant($"M{x - 5},4 C{x - 6},-{5 + i} {x + 1},-{10 + i * 0.8} {x + 6},-{8 + i * 0.6} C{x + 9},-3 {x + 8},4 {x + 5},7 C{x},8 {x - 4},7 {x - 5},4 Z"), 0.5); }
            Stroke(dc, pale, "M-20,6.6 C-8,9.6 10,9.4 20,6", 1.6, 0.85);
            At(dc, P(20, -2), strike * 6 - hit * 10, () =>
            {
                Fill(dc, Shade(shell, 1.1), "M-7,-8 C0,-11 9,-8 12,-1 C12,5 6,8 -2,8 C-8,6 -9,-3 -7,-8 Z", 0.55);
                foreach (var (x, y, r) in new[] { (6.4, -4.4, 1.9), (3.0, -6.2, 1.4), (9.2, -1.6, 1.3) }) { dc.DrawEllipse(Glow(0xFF4A2E, 170), null, P(x, y), r * 2.4, r * 2.2); Ball(dc, 0xC42A1C, P(x, y), r, r, 0.8, 0.5); dc.DrawEllipse(Brushes.White, null, P(x + 0.4, y - 0.6), 0.4, 0.4); }
                double bite = Math.Sin(t * 9) * 12;
                At(dc, P(10, 3), bite, () => Fill(dc, pale, "M-2,-2 C4,-2 7,1 6,5 C4,2.6 1,2 -2,2 Z", 0.5, 0.6));
                At(dc, P(8, 6), -bite, () => Fill(dc, pale, "M-2,-1 C3,-1 6,2 4,5.6 C2.6,3.6 0,3 -2,2 Z", 0.5, 0.6));
            });
            Legs(1, 0);
            Pincer(dc, P(15, 4), P(36 + strike * 9 + Math.Sin(t * 5) * 2, 3 + Math.Cos(t * 4) * 3), shell, t);
            Sparks(dc, P(26, -4), hit);
            dc.Pop();
        }

        private static void Pincer(DrawingContext dc, Point from, Point to, uint c, double t)
        {
            var elbow = Joint(from, ref to, 13, 12, -1);
            Limb(dc, c, from, elbow, 3.8, 3.4, 0.45);
            Limb(dc, c, elbow, to, 3.4, 4, 0.45);
            double open = 10 + Math.Max(0, Math.Sin(t * 6)) * 22;
            At(dc, to, -8, () =>
            {
                At(dc, P(2, 1), open, () => Fill(dc, Shade(c, 1.1), "M-2,-2 C5,-1 13,1 17,-3 C17,4 9,8 1,6 Z", 0.5, 0.7));
                Fill(dc, Shade(c, 1.2), "M-4,3 C-6,-5 2,-10 10,-9 C15,-8.4 19,-5 21,-1 C15,-3.6 10,-3 6,0 C4,4 -1,6 -4,3 Z", 0.55);
                Stroke(dc, c, "M8,-2 L9,-3.6 M11,-3.2 L12,-5 M14.4,-3.6 L15.4,-5.2 M-1,-5 C2,-7 6,-7.4 9,-7", 0.8, 0.5);
            });
        }

        // ---- Kızıl gözlü güve --------------------------------------------------------------------------------------
        public static void Moth(DrawingContext dc, double t, bool run, double hit)
        {
            const uint fur = 0x4A3E44, wing = 0x5E4A4C, rim = 0xA37B5C;
            double flap = Math.Sin(t * 9), bob = Math.Sin(t * 9 + 1.2) * 3, open = 0.74 + flap * 0.26;
            dc.DrawEllipse(Glow(0x000000, 110), null, P(0, 0), 34 * open, 4.8);
            dc.PushTransform(new TranslateTransform(-hit * 8, -45 + bob));
            dc.DrawEllipse(Glow(0xFF2A1E, 46), null, P(4, -14), 44, 40);
            foreach (int side in new[] { -1, 1 })
            {
                double light = side < 0 ? 0.8 : 1;
                At(dc, P(side * 3, -4), side * flap * 7, () =>
                {
                    uint c = Shade(wing, light);
                    Fill(dc, Shade(c, 0.9), "M0,2 C10,6 24,8 29,17 C31,26 25,33 19,35 L17,30 L13,36 L10,30 L6,33 C2,24 0,12 0,2 Z", 0.4);
                    Fill(dc, c, "M0,-4 C8,-20 24,-32 42,-31 C46,-24 44,-17 45,-11 L40,-10 L41,-3 L35,-3 L34,4 L28,3 C18,7 8,8 0,5 Z", 0.5);
                    Tint(dc, Shade(rim, light), "M42,-31 C46,-24 44,-17 45,-11 L40,-10 L41,-3 L35,-3 L34,4 L28,3 C36,-4 40,-16 38,-30.6 Z", 0.9, 170);
                    Stroke(dc, c, "M1,-1 C12,-14 24,-24 38,-29 M1,1 C14,-6 28,-11 40,-12 M2,3 C12,1 22,0 33,2 M2,6 C10,14 18,22 22,32 M1,8 C5,16 8,24 9,30", 1.1, 0.55);
                    Ball(dc, 0xD9A45A, P(25, -15), 6, 5.6, 0.5, 0.7); Ball(dc, 0x7A1F1A, P(25, -15), 4, 3.8, 0.4, 0.4); Ball(dc, 0x140A0C, P(25.4, -15), 2, 2, 0.6, 0);
                    dc.DrawEllipse(Flat(0xFFFFFF, 1, 200), null, P(26.4, -16.4), 0.9, 0.7);
                    Ball(dc, 0xD9A45A, P(16, 18), 3.4, 3.2, 0.5, 0.6); Ball(dc, 0x2A1214, P(16, 18), 1.8, 1.7, 0.4, 0);
                }, side * open, 1);
            }
            // Bacaklar ve gövde
            foreach (int side in new[] { -1, 1 })
            {
                var foot = P(side * 6 + (run ? -6 : 3), 38 + Math.Sin(t * 5 + side) * 2);
                Limb(dc, 0x352C31, P(side * 3, 18), P(side * 5 + 3, 28), 3.2, 2.4, 0.3);
                Limb(dc, 0x352C31, P(side * 5 + 3, 28), foot, 2.4, 1.3, 0.3);
                foreach (double a in new[] { 10.0, 55, 100 }) At(dc, foot, a, () => Fill(dc, 0xC9BBA4, "M-1,-1 C3,-1.4 5,0 6,2 C3,1 1,1 -1,1 Z", 0.4, 0.4));
            }
            Fill(dc, fur, "M-7,-12 C-10,0 -8,14 -4,22 L0,26 L4,22 C8,14 10,0 7,-12 C3,-16 -3,-16 -7,-12 Z", 0.35);
            for (int i = 0; i < 4; i++) Stroke(dc, fur, FormattableString.Invariant($"M{-7 + i * 0.6},{4 + i * 5} L-4,{8 + i * 5} L-1.4,{5 + i * 5} L1.4,{8 + i * 5} L4,{5 + i * 5} L{7 - i * 0.6},{7 + i * 5}"), 1, 0.6);
            Fill(dc, 0x8D7A6E, "M-11,-13 L-8,-8 L-10,-4 L-6,-4.6 L-5,1 L-1.6,-2.6 L1,3 L3.4,-2.6 L7,0.6 L7.6,-5 L11,-5 L8.6,-9 L11,-13 C6,-19 -6,-19 -11,-13 Z", 0.4, 0.7);
            // Baş
            At(dc, P(1.6, -20), hit * -14 + Math.Sin(t * 3) * 3, () =>
            {
                foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 7; i++)
                {
                    double k = i / 6.0; var o = P(side * (4 + k * 13), -8 - Math.Sin(k * 2) * 13);
                    if (i < 6) { double n = (i + 1) / 6.0; dc.DrawLine(Edge(rim, 1.4, 0.8), o, P(side * (4 + n * 13), -8 - Math.Sin(n * 2) * 13)); }
                    dc.DrawLine(Edge(rim, 0.9, 1), o, P(o.X - side * 1, o.Y - 4)); dc.DrawLine(Edge(rim, 0.9, 1), o, P(o.X + side * 3.4, o.Y + 2.4));
                }
                Fill(dc, fur, "M-9,-2 C-9,-11 9,-11 9.6,-2 C9.6,5 5,9 0,9 C-5,9 -9,5 -9,-2 Z", 0.4);
                foreach (double x in new[] { -3.4, 5.0 })
                {
                    dc.DrawEllipse(Glow(0xFF2A1E, 235), null, P(x, -1.4), 9, 8.4);
                    Ball(dc, 0xE02418, P(x, -1.4), 3.8, 4.3, 0.8, 0.6);
                    dc.DrawEllipse(Flat(0xFFB09A, 1, 220), null, P(x + 1.2, -3), 1.2, 1);
                }
                Fill(dc, 0x2A2226, "M-1.6,4 L1,8.6 L3.4,4 Z", 0.4, 0.4);
            });
            for (int i = 0; i < 9; i++) { double k = (t * 0.7 + i / 9.0) % 1; dc.DrawEllipse(Flat(0xE8C99A, 1, (byte)(200 * (1 - k))), null, P(Math.Sin(i * 4.1) * 34 + Math.Sin(t * 2 + i) * 3, -6 + k * 44), 0.8, 0.8); }
            Sparks(dc, P(10, -8), hit);
            dc.Pop();
        }

        internal static void Sparks(DrawingContext dc, Point o, double hit)
        {
            if (hit <= 0.02) return;
            for (int i = 0; i < 9; i++) { double a = -200 + i * 43, r = (1 - hit) * (22 + i % 3 * 9); dc.DrawLine(Edge(0xFFD98A, 1.3, 1), Polar(o, a, r * 0.55), Polar(o, a, r)); }
            if (hit > 0.5) dc.DrawEllipse(Glow(0xFFF3CF, 230), null, o, 13 * hit, 13 * hit);
        }

        /// <summary>Oblivion geçidi: dönen alev çemberi, içinde kızıl boşluk, kenarında dikenli taş.</summary>
        internal static void Gate(DrawingContext dc, double t)
        {
            dc.DrawEllipse(Glow(0xFF5A14, 170), null, P(0, -46), 46 + Math.Sin(t * 5) * 3, 60);
            foreach (int side in new[] { -1, 1 }) At(dc, P(0, 0), 0, () =>
            {
                Fill(dc, 0x33262A, "M15,0 C25,-14 28,-40 22,-62 L31,-80 L17,-70 C14,-78 9,-83 5,-86 L6,-80 C15,-70 19,-52 17,-32 C16,-18 12,-8 6,0 Z", 0.5);
                foreach (double y in new[] { -20.0, -36, -52 }) Fill(dc, 0x33262A, FormattableString.Invariant($"M22,{y + 4} L33,{y - 5} L23,{y - 5} Z"), 0.5, 0.6);
                Stroke(dc, 0xFF6A1E, "M12,-8 C19,-24 20,-50 12,-70", 1.2, 1);
            }, side, 1);
            dc.DrawEllipse(Volume(0xB52A0E, 0.6), null, P(0, -42), 16, 39);
            for (int i = 0; i < 3; i++) dc.DrawEllipse(null, Edge(new[] { 0xFFB43Cu, 0xFF7A1Eu, 0xFFE9A0u }[i], 1.8 - i * 0.4, 1), P(Math.Sin(t * 4 + i * 2) * 1.6, -42), 15 - i * 4 + Math.Sin(t * 7 + i) * 0.8, 37 - i * 9 + Math.Cos(t * 6 + i) * 1.4);
            for (int i = 0; i < 12; i++) { double k = (t * 0.9 + i / 12.0) % 1; dc.DrawEllipse(Glow(0xFFA02E, (byte)(k < 0.7 ? 220 : 110)), null, P(Math.Sin(i * 5.3) * 17 + Math.Sin(t * 5 + i) * 3, -6 - k * 86), 4 * (1 - k) + 1, 6 * (1 - k) + 1.4); }
            dc.DrawEllipse(Glow(0xFFF0B0, 170), null, P(0, -42), 9, 24);
        }
    }
}
