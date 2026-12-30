using System;
using System.Windows;
using System.Windows.Media;
using static BethesdaTrTranslator.App.Studio;

namespace BethesdaTrTranslator.App
{
    /// <summary>Bir karakterin görünüşü: renkler, silah ve kendine özgü gövde ile baş çizimi.</summary>
    internal sealed class Look
    {
        public uint Skin = 0xD79C74, Hair = 0x6A4222, Arm = 0x5B3F2A, Fore = 0x5B3F2A, Hand = 0xD79C74, Pants = 0x43382F, Boot = 0x3B281B, Knee, Cape;
        public double Bulk = 1, Shine = 0.25, Stoop;
        public string Weapon = "", Back = "";
        public uint BackColour = 0x6A5236;
        /// <summary>Kalçaya göre gövde; (0,-31) boyun dibidir. İkinci değer koşu savrulması.</summary>
        public Action<DrawingContext, double, double> Torso = (_, _, _) => { };
        /// <summary>Gövdenin arkasında kalan parça (palto eteği gibi).</summary>
        public Action<DrawingContext, double, double>? Skirt;
        /// <summary>Boyun dibine göre baş; merkezi (0,-12.5).</summary>
        public Action<DrawingContext, Act, double> Head = (_, _, _) => { };
        public Action<DrawingContext>? Shoulder;
        /// <summary>Ön kolun üstüne takılan parça; bilekten dirseğe -x yönü.</summary>
        public Action<DrawingContext>? Wrist;
    }

    /// <summary>İki ayaklı bütün karakterlerin ortak iskeleti ve hareketi.</summary>
    internal static class Figure
    {
        internal static uint Shade(uint c, double k) => (uint)Math.Min(255, (c >> 16 & 255) * k) << 16 | (uint)Math.Min(255, (c >> 8 & 255) * k) << 8 | (uint)Math.Min(255, (c & 255) * k);
        internal static bool Blade(string weapon) => weapon is "kilic" or "daedra" or "balta" or "sopa";
        private const double Shot = 0.62;

        internal static double Hit(Look l, double m) => Blade(l.Weapon) ? Dragonborn.Hit(m) : m % Shot / Shot is var s && s < 0.1 ? 0 : 1 - Ease((s - 0.1) / 0.6);

        public static void Draw(DrawingContext dc, Look l, Act act, double t, double m)
        {
            bool run = act == Act.Flee, walk = act == Act.Walk, fight = act == Act.Fight, slash = Blade(l.Weapon), gun = l.Weapon.Length > 0 && !slash, pistol = l.Weapon is "tabanca" or "plazma";
            double beat = run ? t * 2.3 : t * 1.05, sway = Math.Sin(beat * Math.PI * 2), counter = Math.Cos(beat * Math.PI * 2);
            double bounce = run ? Math.Abs(sway) * 4 : walk ? Math.Abs(sway) * 1.4 : 0, breath = Math.Sin(t * 2.1) * (fight ? 0.9 : 0.6), k = l.Bulk;
            double s = fight ? m % 0.95 / 0.95 : 0, wind = Ease(s / 0.34), cut = Ease((s - 0.36) / 0.13), back = Ease((s - 0.62) / 0.36);
            double kick = fight && gun ? Math.Max(0, 1 - m % Shot / 0.22) : 0;
            double lunge = fight && slash ? -4 * wind + 13 * cut - 9 * back : -kick * 2.4;
            double lean = l.Stoop + (run ? 15 : walk ? 3 : fight ? slash ? -7 * wind + 19 * cut - 12 * back : 6 - kick * 7 : 0);
            var hip = P(lunge * 0.8, -41 - bounce + (fight ? 3 + (slash ? (cut - back) * 2 : 0) : 0));
            Point Up(double x, double y)
            {
                double a = lean * Math.PI / 180;
                return new Point(hip.X + x * Math.Cos(a) - y * Math.Sin(a), hip.Y + x * Math.Sin(a) + y * Math.Cos(a));
            }

            (Point Foot, double Tilt) far, near;
            if (run || walk) { double reach = run ? 23 : 11, lift = run ? 19 : 6; far = Stride(beat + 0.5, hip.X, reach, lift); near = Stride(beat, hip.X, reach, lift); }
            else if (fight) { double step = slash ? (cut - back) * 9 : 0; far = (P(-15, -3), 0); near = (P(12 + step, -3 - Math.Sin(Math.Clamp(cut, 0, 1) * Math.PI) * 3), 0); }
            else { far = (P(-6 * k, -3), 0); near = (P(6 * k, -3), 0); }

            dc.DrawEllipse(Glow(0x000000, 130), null, P(lunge * 0.5, 0), 25 * k - bounce, 4.6);
            if (l.Cape != 0) Cape(dc, l.Cape, Up(-5, -28), t, run ? 1 : walk ? 0.35 : fight ? 0.3 + (cut - back) * 0.4 : 0);

            // Silahın ve ellerin yeri
            Point rear = Up(-7 * k, -24 - breath), front = Up(8 * k, -24 - breath), hand, hold;
            double aim;
            if (gun && fight) { aim = -2 - kick * (pistol ? 26 : 9); hand = Up((pistol ? 25 : 12) - kick * 5, -21 - kick * 2); hold = pistol ? new Point(hand.X - 2, hand.Y + 1.5) : Polar(hand, aim + 5, 15); }
            else if (gun && run) { aim = pistol ? 40 + counter * 14 : -38 + sway * 7; hand = Up(8 + (pistol ? sway * 13 : 0), -8 - (pistol ? counter * 5 : 0)); hold = pistol ? Up(-9 - sway * 14, -6 - counter * 4) : Polar(hand, aim, 15); }
            else if (gun) { aim = pistol ? 78 : 46 + breath * 2; hand = Up(pistol ? 12 + (walk ? sway * 6 : 0) : 5, pistol ? 0 : -9); hold = pistol ? Up(-11 - (walk ? sway * 6 : 0), breath) : Polar(hand, aim, 14); }
            else if (fight)
            {
                hand = Polar(front, Lerp(Lerp(Lerp(-35, -165, wind), 38, cut), -35, back), Lerp(17, 23, cut));
                aim = Lerp(Lerp(Lerp(-62, -205, wind), 24, cut), -62, back);
                hold = Up(-15 + wind * 6, -12 - cut * 5 + back * 5);
            }
            else if (run) { hand = Up(11 + sway * 13, -7 - counter * 4); aim = l.Weapon.Length == 0 ? 0 : 150 + sway * 12; hold = Up(-9 - sway * 14, -6 - counter * 4); }
            else { hand = Up(14 + (walk ? sway * 6 : 0), -3 + breath); aim = walk ? 40 : 58 + breath * 2; hold = Up(-11 - (walk ? sway * 7 : 0), breath); }
            if (act == Act.Wave && (pistol || !gun)) hold = Up(-19 + Math.Sin(t * 9) * 5, -47);

            bool longGun = gun && !pistol;
            if (!longGun) Arm(dc, l, rear, hold, act == Act.Wave ? -1 : 1, 0.68);
            if (l.Back == "canta") At(dc, Up(-10, -17), lean, () => Pack(dc, l.BackColour, t, run));
            l.Skirt?.Invoke(new Placed(dc, Up(0, 0), lean).Open(), t, run ? 1 : 0);
            if (l.Skirt != null) Placed.Close(dc);
            Leg(dc, l, Up(-3.6 * k, 0), far.Foot, far.Tilt, 0.68);
            Leg(dc, l, Up(3.6 * k, 0), near.Foot, near.Tilt, 1);
            At(dc, Up(0, 0), lean, () => l.Torso(dc, t, run ? 1 : 0), k * (1 + breath * 0.01), 1 + breath * 0.01);
            At(dc, Up(1.5, -32 - breath), lean * 0.45 + (act == Act.Wave ? Math.Sin(t * 3) * 4 : run ? Math.Sin(t * 14) * 2 : breath), () => l.Head(dc, act, t));

            if (longGun) Arm(dc, l, Up(-3 * k, -23 - breath), hold, 1, 0.78);
            if (fight && slash && cut > 0.05 && back < 0.5) Dragonborn.Trail(dc, front, -145, 24, cut, back);
            var elbow = Joint(front, ref hand, 13, 12.5, 1);
            At(dc, hand, aim, () => Arms.Draw(dc, l.Weapon, t, fight && m % Shot < 0.1));
            Limb(dc, l.Arm, front, elbow, 5 * k, 4.2 * k, l.Shine);
            Limb(dc, l.Fore, elbow, hand, 4.5 * k, 3.4 * k, l.Shine);
            if (l.Wrist != null) At(dc, Mix(elbow, hand, 0.55), Math.Atan2(hand.Y - elbow.Y, hand.X - elbow.X) * 180 / Math.PI, () => l.Wrist(dc));
            Ball(dc, l.Hand, hand, 3.6 * k, 3.4 * k);
            if (l.Shoulder != null) At(dc, front, lean, () => l.Shoulder(dc));
        }

        private readonly record struct Placed(DrawingContext Dc, Point O, double Lean)
        {
            public DrawingContext Open() { Dc.PushTransform(new TranslateTransform(O.X, O.Y)); Dc.PushTransform(new RotateTransform(Lean)); return Dc; }
            public static void Close(DrawingContext dc) { dc.Pop(); dc.Pop(); }
        }

        private static void Arm(DrawingContext dc, Look l, Point shoulder, Point hand, int bend, double light)
        {
            var elbow = Joint(shoulder, ref hand, 13, 12.5, bend);
            Limb(dc, Shade(l.Arm, light), shoulder, elbow, 4.8 * l.Bulk, 4 * l.Bulk, l.Shine);
            Limb(dc, Shade(l.Fore, light), elbow, hand, 4.3 * l.Bulk, 3.2 * l.Bulk, l.Shine);
            Ball(dc, Shade(l.Hand, light), hand, 3.4 * l.Bulk, 3.3 * l.Bulk);
        }

        private static void Leg(DrawingContext dc, Look l, Point hip, Point foot, double tilt, double light)
        {
            double k = l.Bulk;
            var ankle = new Point(foot.X, foot.Y - 3);
            var knee = Joint(hip, ref ankle, 18.5, 18.5, -1);
            uint boot = Shade(l.Boot, light), pants = Shade(l.Pants, light);
            dc.DrawGeometry(Across(pants, hip, ankle, 7 * k, l.Shine), Edge(pants), Tube(new[] { hip, Mix(hip, knee, 0.5), knee, Mix(knee, ankle, 0.4), ankle }, new[] { 6.6 * k, 6.2 * k, 5 * k, 4.8 * k, 3.7 * k }));
            Limb(dc, boot, Mix(knee, ankle, 0.45), ankle, 5 * k, 4.1 * k, 0.3);
            double a = Math.Atan2(ankle.Y - knee.Y, ankle.X - knee.X) * 180 / Math.PI - 90;
            At(dc, Mix(knee, ankle, 0.45), a, () => Fill(dc, boot, "M-5.4,-1.6 L5.4,-1.6 L5.2,1.4 L-5.2,1.4 Z", 0.4, 0.6), k);
            At(dc, ankle, tilt, () =>
            {
                Fill(dc, boot, "M-4.4,-3 C-5,2 -5.4,5 -4.6,6 L10,6 C11,3.4 8,1.4 4.4,0 L3.8,-3 Z", 0.35);
                Tint(dc, 0x14100E, "M-4.8,4.8 L10.3,4.8 L10,6.4 L-4.6,6.4 Z");
                Stroke(dc, boot, "M3.6,-0.4 L6.6,0.6 M2.6,1.2 L6,2.2", 0.7, 0.45);
            }, k, 1);
            if (l.Knee != 0) At(dc, knee, a, () => Fill(dc, Shade(l.Knee, light), "M-3.4,-5 C1,-6.6 5.8,-4.6 6.2,0 C5.4,3.6 1,5 -2.4,3.6 C-0.6,0.6 -1,-2.4 -3.4,-5 Z", 0.7, 0.6), k, k);
        }

        private static void Cape(DrawingContext dc, uint c, Point top, double t, double speed)
        {
            var line = new Point[6];
            var width = new double[6];
            for (int i = 0; i < 6; i++)
            {
                double k = i / 5.0, wave = Math.Sin(t * (speed > 0.5 ? 13 : 3) - k * 4) * k * (speed > 0.5 ? 5 : 1.6);
                line[i] = new Point(top.X - Lerp(3, 7, k) - k * speed * 28 + wave * (1 - speed), top.Y + k * Lerp(45, 24, speed) + wave * speed);
                width[i] = Lerp(9, 14.5 - speed * 3, k);
            }
            dc.DrawGeometry(Across(c, line[0], line[5], 14, 0.15), Edge(c), Drape(line, width, t));
            dc.DrawGeometry(Flat(0x000000, 1, 60), null, Tube(line, Array.ConvertAll(width, w => w * 0.5), -0.5, 0.05));
            dc.DrawGeometry(Flat(0xFFD8C0, 1, 36), null, Tube(line, Array.ConvertAll(width, w => w * 0.8), 0.45, 0.72));
        }

        private static void Pack(DrawingContext dc, uint c, double t, bool run)
        {
            dc.PushTransform(new TranslateTransform(run ? -1 : 0, run ? Math.Sin(t * 14) * 1.5 : 0));
            Limb(dc, 0x8F7B5C, P(-10, -16), P(1, -16), 4, 4, 0.2);
            Stroke(dc, 0x8F7B5C, "M-8,-19.6 L-8,-12.4 M-3,-19.8 L-3,-12.2", 0.8, 0.45);
            Fill(dc, c, "M-11,-13 C-6,-15 0,-15 3,-13 L3,9 C-2,11 -8,11 -11.6,9 C-13,2 -13,-6 -11,-13 Z", 0.25);
            Fill(dc, Shade(c, 1.15), "M-11.6,-12 C-6,-14.4 0,-14 3,-12.4 L3,-4 C-2,-2.6 -8,-2.6 -12.4,-4 Z", 0.25, 0.7);
            Fill(dc, Shade(c, 0.85), "M-12.8,0 L-7,0.6 L-7,8 L-12,7.4 Z", 0.25, 0.6);
            Tint(dc, 0xD2B25A, "M-7,-5 L-4.8,-5 L-4.8,-1.8 L-7,-1.8 Z");
            dc.Pop();
        }
    }

    /// <summary>Silahlar: kabza elde (0,0), namlu +x yönünde.</summary>
    internal static class Arms
    {
        public static void Draw(DrawingContext dc, string weapon, double t, bool shot)
        {
            switch (weapon)
            {
                case "kilic": Dragonborn.Sword(dc, t); break;
                case "daedra":
                    Fill(dc, 0x3A1E24, "M3,-3 L12,-3.4 L15,-6 L18,-2.6 L30,-2.4 L34,-5 L42,0 L31,3.4 L17,2.6 L13,5 L11,2.6 L3,3 Z", 0.7);
                    Tint(dc, 0xFF4A22, "M6,-0.7 L35,-0.6 L38,0.1 L6,0.9 Z", 1, 230);
                    dc.DrawEllipse(Glow(0xFF4A22, 120), null, P(22, 0), 20, 5);
                    Fill(dc, 0x241317, "M1,-7 L4.6,-4 L4.6,4 L1,7 L0,0 Z", 0.5, 0.6);
                    Limb(dc, 0x241317, P(-7, 0), P(1, 0), 1.6, 1.6, 0.4, 0.6);
                    break;
                case "balta":
                    Limb(dc, 0x8A5A32, P(-9, 0), P(27, 0), 1.6, 1.5, 0.4, 0.6);
                    Fill(dc, 0xB8322A, "M19,-2 L26,-2.6 L28,-8 C32,-6 34,0 32,9 C28,8 24,4 19,2 Z", 0.4);
                    Fill(dc, 0xC3D0DC, "M28,-8 C32,-6 34,0 32,9 C34.8,5 36,-2 32.6,-8.6 Z", 0.8, 0.6);
                    Fill(dc, 0x7D858E, "M18.6,-2.2 L13,-1 L13,1 L18.6,2.2 Z", 0.6, 0.6);
                    break;
                case "sopa":
                    Limb(dc, 0x7A5230, P(-8, 0), P(33, 0), 1.7, 3.6, 0.3);
                    foreach (double x in new[] { 20.0, 25, 30 }) { Stroke(dc, 0x9AA5B1, FormattableString.Invariant($"M{x},-2.8 L{x + 1},-6.6 M{x + 1.4},2.8 L{x + 2},6.4"), 1.2, 0.9); }
                    Stroke(dc, 0x9AA5B1, "M15,-2.4 L16.4,2.6 M17,-2.6 L18.4,2.8", 1, 0.8);
                    break;
                case "tabanca":
                    Fill(dc, 0x3A3F46, "M-1.6,-3.4 L13.6,-3.4 L13.6,-0.4 L4,0.2 L2.2,4.6 L-2.6,4.4 Z", 0.6, 0.6);
                    Fill(dc, 0x5A616A, "M-1.6,-4.6 L12.4,-4.6 L12.4,-2.4 L-1.6,-2.4 Z", 0.7, 0.5);
                    Fill(dc, 0x5B3F2A, "M-1.2,0 L2.8,0 L1.6,5.6 L-2.8,5.2 Z", 0.3, 0.5);
                    if (shot) Flash(dc, 14, -2, 0xFFD27A);
                    break;
                case "plazma":
                    Fill(dc, 0xDCE3E8, "M-2,-4 L10,-4.4 L13,-2 L10,0.6 L3.6,0.8 L2,5 L-3,4.6 Z", 0.6, 0.6);
                    Tint(dc, 0x49C6F0, "M2,-2.8 L10,-3 L10,-1.4 L2,-1.2 Z");
                    dc.DrawEllipse(Glow(0x49C6F0, 180), null, P(12, -2), 4.4, 3.4);
                    if (shot) Ray(dc, 14, -2, 0x49C6F0);
                    break;
                case "lazer":
                    Fill(dc, 0x4A5159, "M-9,-1 L-2,-3.6 L22,-3.8 L22,1.4 L6,2 L3,5.4 L-1,5 L-2,2 L-9,4.6 Z", 0.6, 0.6);
                    Fill(dc, 0x7D858E, "M4,-5.4 L18,-5.4 L18,-3 L4,-3 Z", 0.7, 0.5);
                    Tint(dc, 0xE5342A, "M7,-1.8 L20,-1.8 L20,-0.2 L7,-0.2 Z");
                    dc.DrawEllipse(Glow(0xFF4A3D, 150), null, P(20, -1), 6, 3.6);
                    Limb(dc, 0x9AA5B1, P(21, -1.2), P(29, -1.2), 1.6, 1.2, 0.8, 0.5);
                    if (shot) Ray(dc, 30, -1.2, 0xFF3D2E);
                    break;
                case "tufek":
                    Fill(dc, 0x7A4B28, "M-13,-0.6 C-9,-3 -4,-3 0,-2.6 L16,-2.4 L16,1.2 L3,1.6 L1.4,5 L-2.4,4.6 L-3,2 L-12.4,5 Z", 0.35, 0.7);
                    Fill(dc, 0x3A3F46, "M-2,-3.6 L31,-3.2 L31,-1.4 L-2,-1.6 Z", 0.7, 0.5);
                    Fill(dc, 0x2C3036, "M2,-6.8 L13,-6.8 L13,-4.2 L2,-4.2 Z", 0.6, 0.5);
                    Tint(dc, 0x8FD0E8, "M12.4,-6.4 L13.4,-6.4 L13.4,-4.6 L12.4,-4.6 Z");
                    Fill(dc, 0x3A3F46, "M4,1.4 L8,1.4 L7.4,6.8 L4,6.4 Z", 0.5, 0.5);
                    if (shot) Flash(dc, 32, -2.3, 0xFFD27A);
                    break;
            }
        }

        private static void Flash(DrawingContext dc, double x, double y, uint c)
        {
            dc.DrawEllipse(Glow(c, 240), null, P(x + 5, y), 14, 9);
            At(dc, P(x, y), 0, () => { Tint(dc, 0xFFF4D0, "M0,-1.4 L9,-5.6 L6.4,-1.6 L20,0 L6.4,1.6 L9,5.6 L0,1.4 Z"); });
            dc.DrawLine(Edge(0xFFE9A8, 1.2, 1), P(x + 22, y), P(x + 44, y));
        }

        private static void Ray(DrawingContext dc, double x, double y, uint c)
        {
            dc.DrawLine(Edge(c, 5, 1), P(x, y), P(x + 42, y));
            dc.DrawLine(Edge(0xFFFFFF, 1.6, 1), P(x, y), P(x + 42, y));
            dc.DrawEllipse(Glow(c, 230), null, P(x + 2, y), 9, 7);
            dc.DrawEllipse(Glow(c, 200), null, P(x + 42, y), 9, 9);
        }
    }
}
