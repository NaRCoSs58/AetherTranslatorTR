using System;
using System.Windows;
using System.Windows.Media;
using static BethesdaTrTranslator.App.Studio;

namespace BethesdaTrTranslator.App
{
    internal enum Act { Idle, Walk, Flee, Fight, Wave }

    /// <summary>Ejderdoğan: demir taç, kürk pelerin, deri ve çelik zırh, çelik kılıç.</summary>
    internal static class Dragonborn
    {
        private const uint Skin = 0xD79C74, Hair = 0x6A4222, Leather = 0x5B3F2A, Steel = 0x9AA5B1, Fur = 0x8A7259, Cloth = 0x5E2A26, Pants = 0x43382F, Gold = 0xD8A541, Blade = 0xC3D0DC;

        /// <param name="t">Akan zaman.</param>
        /// <param name="m">Hareketin başından beri geçen süre.</param>
        public static void Draw(DrawingContext dc, Act act, double t, double m)
        {
            bool run = act == Act.Flee, walk = act == Act.Walk, fight = act == Act.Fight;
            double beat = run ? t * 2.3 : t * 1.05, bounce = run ? Math.Abs(Math.Sin(beat * Math.PI * 2)) * 4 : walk ? Math.Abs(Math.Sin(beat * Math.PI * 2)) * 1.4 : 0;
            double breath = Math.Sin(t * 2.1) * (fight ? 0.9 : 0.6);
            // Vuruş: gerilme, savurma, toparlanma.
            double s = fight ? m % 0.95 / 0.95 : 0, wind = Ease(s / 0.34), cut = Ease((s - 0.36) / 0.13), back = Ease((s - 0.62) / 0.36);
            double lunge = fight ? -4 * wind + 13 * cut - 9 * back : 0;
            double lean = run ? 15 : walk ? 3 : fight ? -7 * wind + 19 * cut - 12 * back : 0;

            var hip = P(lunge * 0.8, -41 - bounce + (fight ? 3 + cut * 2 - back * 2 : 0));
            Point Up(double x, double y) // gövdeye bağlı nokta: kalçadan eğilir
            {
                double a = lean * Math.PI / 180;
                return new Point(hip.X + x * Math.Cos(a) - y * Math.Sin(a), hip.Y + x * Math.Sin(a) + y * Math.Cos(a));
            }

            (Point Foot, double Tilt) far, near;
            if (run) { far = Stride(beat + 0.5, hip.X, 23, 19); near = Stride(beat, hip.X, 23, 19); }
            else if (walk) { far = Stride(beat + 0.5, 0, 11, 6); near = Stride(beat, 0, 11, 6); }
            else if (fight) { far = (P(-15, -3), 0); near = (P(12 + cut * 9 - back * 9, -3 - Math.Sin(cut * Math.PI) * 3), 0); }
            else { far = (P(-6, -3), 0); near = (P(6, -3), 0); }

            dc.DrawEllipse(Glow(0x000000, 130), null, P(lunge * 0.5, 0), 25 - bounce, 4.6);
            Cloak(dc, Up, t, run ? 1 : walk ? 0.35 : fight ? 0.25 + cut * 0.5 - back * 0.5 : 0, run || fight ? 15 : 3);

            // Arka kol
            var shoulder = Up(-7, -24 - breath);
            Point hand = run ? Up(-9 - Math.Sin(beat * Math.PI * 2) * 14, -6 - Math.Cos(beat * Math.PI * 2) * 4)
                : walk ? Up(-7 - Math.Sin(beat * Math.PI * 2) * 7, 0) : act == Act.Wave ? Up(-19 + Math.Sin(t * 9) * 5, -47) : fight ? Up(-15 + wind * 6, -12 - cut * 5 + back * 5) : Up(-11, -0.5 + breath);
            Arm(dc, shoulder, hand, act == Act.Wave ? -1 : 1, 0.72);

            Leg(dc, Up(-3.6, 0), far.Foot, far.Tilt, 0.7);
            Leg(dc, Up(3.6, 0), near.Foot, near.Tilt, 1);
            Torso(dc, Up, lean, breath, t, run ? 1 : 0);
            Head(dc, Up(1.5, -32 - breath), lean * 0.45 + (act == Act.Wave ? Math.Sin(t * 3) * 4 : run ? Math.Sin(t * 14) * 2 : breath), act, t, s);

            // Kılıç tutan ön kol
            shoulder = Up(8, -24 - breath);
            double aim;
            if (fight)
            {
                double swing = Lerp(Lerp(Lerp(-35, -165, wind), 38, cut), -35, back);
                hand = Polar(shoulder, swing, Lerp(17, 23, cut));
                aim = Lerp(Lerp(Lerp(-62, -205, wind), 24, cut), -62, back);
                if (cut > 0.05 && back < 0.5) Trail(dc, shoulder, -205 + 60, 24, cut, back);
            }
            else if (run) { hand = Up(11 + Math.Sin(beat * Math.PI * 2) * 13, -7 - Math.Cos(beat * Math.PI * 2) * 4); aim = 150 + Math.Sin(beat * Math.PI * 2) * 12; }
            else { hand = Up(14 + (walk ? Math.Sin(beat * Math.PI * 2) * 6 : 0), -3 + breath); aim = walk ? 40 : 58 + breath * 2; }
            var elbow = Joint(shoulder, ref hand, 13, 12.5, fight && s < 0.45 ? 1 : 1);
            At(dc, hand, aim, () => Sword(dc, t));
            Limb(dc, Cloth, shoulder, elbow, 5, 4.2);
            Limb(dc, Leather, elbow, hand, 4.5, 3.4, 0.3);
            Bracer(dc, elbow, hand);
            Ball(dc, Leather, hand, 3.7, 3.5, 0.35);
            Pauldron(dc, shoulder, lean);
        }

        /// <summary>Kılıç hedefe değdiği andan sonra sönen darbe gücü (0-1).</summary>
        internal static double Hit(double m) { double s = m % 0.95 / 0.95; return s < 0.46 ? 0 : 1 - Ease((s - 0.46) / 0.34); }

        private static void Cloak(DrawingContext dc, Func<double, double, Point> up, double t, double speed, double shake)
        {
            var top = up(-5, -28);
            var line = new Point[6];
            var width = new double[6];
            for (int i = 0; i < 6; i++)
            {
                double k = i / 5.0, wave = Math.Sin(t * (speed > 0.5 ? 13 : 3) - k * 4) * k * (speed > 0.5 ? 5 : 1.6);
                line[i] = new Point(top.X - Lerp(3, 7, k) - k * speed * 28 + wave * (1 - speed), top.Y + k * Lerp(45, 24, speed) + wave * speed);
                width[i] = Lerp(9, 14.5 - speed * 3, k);
            }
            dc.DrawGeometry(Across(Cloth, line[0], line[5], 14, 0.12), Edge(Cloth), Drape(line, width, t));
            // Kumaş kıvrımları gövdeyle birlikte akar.
            dc.DrawGeometry(Flat(0x000000, 1, 60), null, Tube(line, Array.ConvertAll(width, w => w * 0.5), -0.5, 0.05));
            dc.DrawGeometry(Flat(0xFFB9A0, 1, 38), null, Tube(line, Array.ConvertAll(width, w => w * 0.8), 0.45, 0.72));
        }

        private static void Leg(DrawingContext dc, Point hip, Point foot, double tilt, double light)
        {
            var ankle = new Point(foot.X, foot.Y - 3);
            var knee = Joint(hip, ref ankle, 18.5, 18.5, -1);
            uint pants = Shade(Pants, light), boot = Shade(Leather, light), steel = Shade(Steel, light), fur = Shade(Fur, light);
            Limb(dc, pants, hip, knee, 6.6, 5);
            Limb(dc, boot, Mix(knee, ankle, 0.08), ankle, 5.3, 3.8, 0.3);
            for (int i = 1; i < 4; i++) { var a = Mix(knee, ankle, 0.25 + i * 0.17); dc.DrawLine(Edge(boot, 0.9, 0.4), new Point(a.X - 4, a.Y - 0.8), new Point(a.X + 4, a.Y + 0.8)); }
            At(dc, ankle, tilt, () =>
            {
                Fill(dc, boot, "M-4.4,-3 C-5,2 -5.4,5 -4.6,6 L10,6 C11,3.4 8,1.4 4.4,0 L3.8,-3 Z", 0.35);
                Tint(dc, 0x1B1310, "M-4.8,4.8 L10.3,4.8 L10,6.4 L-4.6,6.4 Z");
                Fill(dc, steel, "M4.6,0.6 C8,1.4 10.6,3 10.2,5 L6,5 C6,3 5.4,1.6 4.6,0.6 Z", 0.7, 0.5);
            });
            double a2 = Math.Atan2(ankle.Y - knee.Y, ankle.X - knee.X) * 180 / Math.PI - 90;
            At(dc, Mix(knee, ankle, 0.14), a2, () => Fill(dc, fur, "M-6.4,-2.6 L-3,-4 L0,-3 L3,-4 L6.4,-2.6 L5.8,2 L3.6,1 L2.2,3.6 L0,1.4 L-2,3.6 L-3.8,1 L-5.8,2.2 Z", 0.2, 0.6));
            At(dc, knee, a2, () => { Fill(dc, steel, "M-3,-5 C1,-6.4 5.4,-4.4 5.8,0 C5,3.4 1,4.6 -2,3.4 C-0.4,0.6 -0.8,-2.4 -3,-5 Z", 0.75, 0.6); });
        }

        private static uint Shade(uint c, double k) => (uint)((c >> 16 & 255) * k) << 16 | (uint)((c >> 8 & 255) * k) << 8 | (uint)((c & 255) * k);

        private static void Arm(DrawingContext dc, Point shoulder, Point hand, int bend, double light)
        {
            var elbow = Joint(shoulder, ref hand, 13, 12.5, bend);
            Limb(dc, Shade(Cloth, light), shoulder, elbow, 4.8, 4);
            Limb(dc, Shade(Leather, light), elbow, hand, 4.3, 3.2);
            Ball(dc, Shade(Skin, light), hand, 3.4, 3.4);
        }

        private static void Bracer(DrawingContext dc, Point elbow, Point hand)
        {
            double a = Math.Atan2(hand.Y - elbow.Y, hand.X - elbow.X) * 180 / Math.PI;
            At(dc, Mix(elbow, hand, 0.52), a, () =>
            {
                Fill(dc, Steel, "M-4.4,-4.4 L4,-3.6 L4.4,1.4 L-4.4,2 Z", 0.75, 0.6);
                Stroke(dc, Steel, "M-1.6,-4 L-1.6,1.8 M1.4,-3.8 L1.4,1.6", 0.6, 0.45);
            });
        }

        private static void Pauldron(DrawingContext dc, Point shoulder, double lean) => At(dc, shoulder, lean, () =>
        {
            Fill(dc, Steel, "M-7,3.6 C-8,-4 -3,-7.6 2,-6.6 C6.6,-5.4 8,-1 7,4 C3,2 -3,2 -7,3.6 Z", 0.8);
            Stroke(dc, Steel, "M-6.8,0.6 C-3,-1.4 3.6,-1.2 7.2,1", 0.9, 0.42);
            Ball(dc, Gold, P(0.6, -3.6), 1.3, 1.3, 0.8, 0.4);
            dc.DrawGeometry(null, Edge(0xFFFFFF, 0.8, 0.95), Path("M-0.6,-5.7 C3,-5.6 5.4,-4 6,-1.4"));
        });

        private static void Torso(DrawingContext dc, Func<double, double, Point> up, double lean, double breath, double t, double speed) => At(dc, up(0, 0), lean, () =>
        {
            // Etek: deri şeritler, koşarken geriye savrulur
            for (int i = 0; i < 5; i++)
            {
                double x = -8.4 + i * 4.2, sway = speed * (12 + Math.Sin(t * 13 + i) * 7) + Math.Sin(t * 2 + i) * 1.5;
                At(dc, P(x, -1), sway, () => { Fill(dc, i % 2 == 0 ? Leather : 0x6D4C33, "M-2.8,-1 L2.8,-1 L3.2,11 L0,14 L-3.2,11 Z", 0.28, 0.6); Ball(dc, Steel, P(0, 9), 0.9, 0.9, 0.8, 0.3); });
            }
            dc.PushTransform(new ScaleTransform(1 + breath * 0.012, 1 + breath * 0.012));
            Fill(dc, Leather, "M-9.4,-28 C-4,-31 6,-31 10,-27 C12.4,-21 11.6,-13 9,-7 L9.4,1 L-9.4,1 L-8.6,-8 C-11,-15 -11.6,-22 -9.4,-28 Z", 0.22);
            // Çelik göğüslük
            Fill(dc, Steel, "M-7.6,-27 C-2,-24.6 5,-24.6 9.4,-26 C11.6,-21 11,-15.4 8.4,-11.4 C4,-9 -3,-9.2 -7.6,-12 C-9.6,-17 -9.6,-22 -7.6,-27 Z", 0.8);
            Tint(dc, 0x000000, "M-7.6,-27 C-9.6,-22 -9.6,-17 -7.6,-12 C-5.6,-10.8 -4,-10.2 -2.4,-9.9 C-5,-15 -5,-21 -3.6,-25.4 Z", 1, 60);
            Stroke(dc, Steel, "M3.4,-24.9 C5,-20 4.6,-14.6 2.6,-9.7 M-7.8,-17.6 C-2,-15.4 5,-15.6 10.4,-18", 0.7, 0.42);
            // Ejder işareti
            Tint(dc, Gold, "M4,-22.6 L6.6,-20 L9,-21.4 L7.4,-17.8 L8,-14.8 L5.4,-13 L2.8,-14.6 L3.4,-17.6 L1.4,-20.8 L3.4,-20 Z");
            Tint(dc, 0x7C5417, "M4.8,-19.4 L6.6,-18.6 L6,-15.6 L5.2,-14.4 L4.6,-16.4 Z");
            Stroke(dc, Leather, "M-8.4,-7.6 C-3,-6 4,-6 8.8,-7.4", 0.8, 0.5);
            dc.Pop();
            Fill(dc, 0x3B281B, "M-10,-4.6 C-4,-3 4,-3 10,-4.6 L10,0.4 C4,2 -4,2 -10,0.4 Z", 0.35, 0.6);
            Fill(dc, Gold, "M1.4,-4.6 L7.4,-4.8 L7.6,1.2 L1.4,1.6 Z", 0.7, 0.6);
            Tint(dc, 0x3B281B, "M3,-2.9 L6,-3 L6,-0.4 L3,-0.2 Z");
            Fill(dc, 0x6D4C33, "M-9,-1 L-3.6,-0.4 L-3.6,6 L-8.8,5.4 Z", 0.3, 0.6);
            // Kürk yaka
            Fill(dc, Fur, "M-13.4,-24 L-12.6,-28.6 L-9,-31.4 L-4,-33 L2,-33.2 L7,-32 L10.4,-28.6 L8,-27.4 L6.6,-24.8 L4.4,-27 L2,-23.8 L-0.4,-26.4 L-3,-23 L-5,-25.4 L-7.4,-20.6 L-8.8,-23.6 L-11.6,-20 Z", 0.32, 0.7);
            Stroke(dc, Fur, "M-10,-29 L-10.8,-25 M-6.6,-31 L-6.8,-27 M-2,-31.4 L-2.6,-27.6 M3,-31.4 L3,-28 M6.8,-30.4 L6,-28", 0.7, 0.55);
        });

        private static void Head(DrawingContext dc, Point neck, double tilt, Act act, double t, double strike) => At(dc, neck, tilt, () =>
        {
            bool scared = act == Act.Flee, fierce = act == Act.Fight, blink = !scared && t % 4.1 < 0.12;
            double blow = scared ? 14 + Math.Sin(t * 13) * 7 : Math.Sin(t * 2.2) * 2.5;
            Fill(dc, Shade(Skin, 0.75), "M-4.4,3 L-4,-6 L5,-5 L5,3 Z", 0.1, 0);
            // Ense saçı rüzgârla savrulur
            At(dc, P(-5, -13), blow, () => { Fill(dc, Shade(Hair, 0.8), "M-2,-8 C-9,-5 -10.4,4 -9,11 C-8,15 -10.6,17 -12,18 C-6,19.4 0,16 1.6,10 L3,-4 Z", 0.2); Stroke(dc, Hair, "M-4.6,-3 C-7.6,3 -6,10 -8,15 M-1.6,-3 C-4,4 -2.6,9 -4,14", 0.7, 0.5); });
            At(dc, P(0, -12.5), 0, () =>
            {
                Fill(dc, Skin, "M-7.6,-6 C-7,-12.6 6,-13.4 9.2,-7 C9.8,-5 9.8,-3.4 9.8,-2 C10.6,-0.4 12.4,1.4 12.4,2.6 C12.4,3.8 10.8,3.9 10.2,4 L10,7.2 C8.6,11.6 3.6,12.6 1,12 C-3.4,11 -6.6,7 -7.4,2 Z", 0.22);
                Tint(dc, 0x8A4B2E, "M9.4,2 C10.6,2.2 11.6,2.6 12.2,3 C11.6,3.9 10.4,3.9 9.4,3.6 Z", 1, 150);          // burun altı gölgesi
                Tint(dc, 0xE07A5C, "M4.6,2.4 C6,1.6 7.6,2 7.8,3.2 C7,4.4 5,4.2 4.6,2.4 Z", 1, 90);                    // yanak
                Ball(dc, Shade(Skin, 0.94), P(-4.2, 0.4), 2, 2.9, 0.1, 0.7);                                           // kulak
                // Göz
                if (blink) Stroke(dc, 0x2A1810, "M4,-1.4 C5.4,-0.6 7,-0.6 8.4,-1.4", 1, 1);
                else
                {
                    double open = scared ? 1.45 : fierce ? 0.8 : 1;
                    At(dc, P(6.2, -1.6), 0, () =>
                    {
                        dc.DrawGeometry(Flat(0xF6F1E8), Edge(0x2A1810, 0.6, 1), Path("M-2.8,0.5 C-1.8,-2 1.8,-2.2 2.8,-0.1 C1.6,1.7 -1.4,1.9 -2.8,0.5 Z"));
                        dc.DrawEllipse(Flat(0x3E6F8E), null, P(scared ? -0.6 : 0.7, -0.1), 1.35, 1.5);
                        dc.DrawEllipse(Flat(0x0E1216), null, P(scared ? -0.6 : 0.8, -0.1), 0.7, 0.8);
                        dc.DrawEllipse(Brushes.White, null, P(scared ? -0.1 : 1.2, -0.7), 0.4, 0.4);
                    }, 1, open);
                }
                Stroke(dc, Hair, scared ? "M3.2,-6.6 C5.2,-8 7.4,-7.4 9,-5.8" : fierce ? "M3,-5.8 C5,-5.2 7.4,-4.2 9.4,-3" : "M3,-4.8 C5,-5.9 7.4,-5.6 9.2,-4.4", 1.7, 0.62);
                // Sakal ve ağız
                Fill(dc, Hair, "M-5.6,1 C-3.6,2 -2.6,4.4 0.6,5 C3,5.4 5,4.4 7,4.4 C9,4.2 10.6,5 10.8,6.2 C11.6,10 9,15.6 5,17.6 C4,16.6 3.4,17 2.4,17.4 C-3,15 -6.6,9 -5.6,1 Z", 0.28);
                Stroke(dc, Hair, "M-2.6,6 C-1.6,10 0.6,13 2,15 M2,7.4 C2.6,10.6 4,13 4.4,15.4 M8.6,8.6 C8.6,11 7.4,13.4 6,15", 0.7, 0.55);
                if (scared) dc.DrawEllipse(Flat(0x4A1512), Edge(0x2A1008, 0.6, 1), P(8, 8), 2.2, 2.9);
                else if (fierce) { dc.DrawGeometry(Flat(0xF2EADC), Edge(0x3A1610, 0.7, 1), Path("M5,6.6 L10,6 L9.8,8 L5.6,8.6 Z")); Stroke(dc, 0x3A1610, "M6.6,6.5 L6.8,8.3 M8.4,6.3 L8.4,8.1", 0.4, 1); }
                else Stroke(dc, 0x7A2E22, "M5.4,7.2 C7,8.2 9,7.8 10.2,6.6", 1, 1);
                // Saç önü
                Fill(dc, Hair, "M-8.4,3 C-11.4,-4 -9.4,-13 -1,-14.4 C5.4,-15.4 10.4,-12 10,-6.4 C6,-9.4 1.6,-9.4 -1,-7.4 C-3.4,-5.6 -2.6,-2 -4.4,0.4 C-5.6,2.2 -6.6,2 -8.4,3 Z", 0.34);
                Stroke(dc, Hair, "M-7.6,-3 C-6.6,-8 -3,-11 2,-12 M-5.8,-0.6 C-5.4,-6 -2.4,-9 3,-10.4", 0.7, 0.58);
                // Taç: önde büyük taş, dövme sivriler
                Fill(dc, Gold, "M-9.8,-6.6 L-10.6,-14 L-6.6,-11.2 L-4.8,-17 L-1.2,-12 L2.6,-19.4 L5.2,-12 L9.4,-15.6 L10.6,-7.6 C5,-10.4 -4,-10 -9.8,-6.6 Z", 0.7);
                Stroke(dc, Gold, "M-9.8,-8.6 C-4,-11.8 5,-12 10.4,-9.4", 0.8, 0.45);
                Tint(dc, 0xFFF3C4, "M2.6,-18.4 L4.4,-12.4 L3.2,-12.4 Z", 1, 200);
                Ball(dc, 0xC22B2B, P(4.6, -10.6), 1.7, 1.9, 0.8, 0.5);
                dc.DrawEllipse(Brushes.White, null, P(5.1, -11.3), 0.5, 0.5);
                Ball(dc, 0x2F7FB5, P(-3.4, -10.2), 1, 1.1, 0.8, 0.4);
            });
            if (scared) // ter damlası
                for (int i = 0; i < 2; i++) { double k = (t * 1.8 + i * 0.5) % 1; dc.DrawEllipse(Flat(0x9ADCF5, 1, (byte)(220 * (1 - k))), null, P(-12 - k * 13, -20 - i * 5 + k * 6), 1.3, 1.9); }
        });

        /// <summary>Kabza elde, namlu +x yönünde.</summary>
        internal static void Sword(DrawingContext dc, double t)
        {
            Fill(dc, Blade, "M4,-2.3 L33,-1.7 L39,0.2 L33,2 L4,2.3 Z", 0.85, 0.7);
            Tint(dc, 0xFFFFFF, "M5,-1.9 L33,-1.4 L38,0.1 L5,-0.3 Z", 1, 170);
            Stroke(dc, Blade, "M6,0.4 L29,0.3", 0.8, 0.5);
            double glint = t * 0.45 % 1;
            if (glint < 0.25) dc.DrawEllipse(Glow(0xFFFFFF, 240), null, P(6 + glint * 130, -0.4), 4.5, 3);
            Fill(dc, Gold, "M2.4,-6.4 C4,-6.8 5,-5.6 4.8,-4 L4.6,4 C5,5.6 4,6.8 2.4,6.4 L1.8,0 Z", 0.7, 0.6);
            Limb(dc, 0x3B281B, P(-6, 0), P(2, 0), 1.5, 1.6, 0.4, 0.6);
            Ball(dc, Gold, P(-7.4, 0), 2.1, 2.1, 0.8, 0.6);
        }

        /// <summary>Kılıcın havada bıraktığı iz.</summary>
        internal static void Trail(DrawingContext dc, Point o, double from, double to, double cut, double back)
        {
            double end = Lerp(from, to, cut), start = Lerp(from, to, Math.Max(0, cut - 0.7) / 0.7 * 0.6);
            var outer = new Point[9];
            var width = new double[9];
            for (int i = 0; i < 9; i++) { outer[i] = Polar(o, Lerp(start, end, i / 8.0), 50); width[i] = 0.4 + i * 1.25; }
            byte a = (byte)(150 * (1 - back * 2));
            var g = Tube(outer, width, 0, 1);
            dc.DrawGeometry(Flat(0xDFF1FF, 1, a), null, g);
            dc.DrawGeometry(Flat(0xFFFFFF, 1, a), null, Tube(outer, Array.ConvertAll(width, w => w * 0.3), 0, 1));
        }
    }
}
