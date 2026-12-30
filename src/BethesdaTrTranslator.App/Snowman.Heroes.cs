using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// İlkbahar, yaz ve sonbaharda kardan adamın yerini alan küçük kahramanlar: her oyunun kendi giysisi, silahı ve düşmanı vardır.
    /// Çizimlerin hepsi bu program için yapılmıştır; oyun dosyasından resim alınmaz. Kışın yalnız kardan adam gezer.
    /// </summary>
    internal sealed partial class Snowman
    {
        internal enum Foe { Dragon, Daedra, Scorpion, Claw, Synth, Mutant, Moth }
        internal sealed record Hero(string Name, AppVisualMode Game, uint Skin, uint Hair, uint Top, uint Trim, uint Legs, uint Boots, string Head, string Weapon, string Back, Foe Foe);

        internal static readonly Hero[] Heroes =
        {
            new("Ejderdoğan", AppVisualMode.Skyrim, 0xE8B48C, 0x6B4526, 0x6F6A66, 0xA9A49C, 0x5A4634, 0x3B2A1E, "tac", "kilic", "kurk", Foe.Dragon),
            new("Boynuzlu savaşçı", AppVisualMode.Skyrim, 0xE8B48C, 0x8A5A2C, 0x7A5A3A, 0xB9B4AB, 0x54402E, 0x33251B, "boynuz", "kilic", "kurk", Foe.Dragon),
            new("NCR askeri", AppVisualMode.FalloutNV, 0xD9A57C, 0x4A3322, 0xB08D5B, 0x7C5F39, 0x9C7B4D, 0x4A3423, "ncr", "tufek", "canta", Foe.Scorpion),
            new("Sığınak sakini", AppVisualMode.Fallout4, 0xF3C39B, 0xF2C230, 0x2F6FC4, 0xF4CB3C, 0x2F6FC4, 0x3A2C22, "sari", "tabanca", "", Foe.Claw),
            new("Fedai", AppVisualMode.Fallout4, 0xE0AC84, 0x4B3220, 0x3F5C86, 0xC9A86A, 0x6B5A46, 0x35281E, "fedai", "lazer", "palto", Foe.Synth),
            new("Çelik Kardeşliği", AppVisualMode.Fallout4, 0xE0AC84, 0x333333, 0x747C86, 0xE2752B, 0x5B626B, 0x3E444B, "zirh", "lazer", "", Foe.Claw),
            new("Demiryolu ajanı", AppVisualMode.Fallout4, 0xD9A57C, 0x2A211C, 0x6E4F33, 0xD8CDB8, 0x3B3A40, 0x221C18, "ajan", "tabanca", "palto", Foe.Synth),
            new("Enstitü bilgini", AppVisualMode.Fallout4, 0xF0C7A4, 0x5B4636, 0xEEF2F5, 0x4AA3C7, 0x8FA2AE, 0x46535C, "bilgin", "lazer", "palto", Foe.Claw),
            new("Sentetik", AppVisualMode.Fallout4, 0xDDE3E6, 0xDDE3E6, 0xC9D0D5, 0xF2D34B, 0x9AA5AD, 0x5F6A72, "sentetik", "lazer", "", Foe.Claw),
            new("Appalachia gezgini", AppVisualMode.Fallout76, 0xE8B48C, 0x7A3E1E, 0x2A5DA8, 0xF0C53A, 0x2A5DA8, 0x4A3423, "korucu", "balta", "canta", Foe.Moth),
            new("Yalnız gezgin", AppVisualMode.Fallout3, 0xDCA983, 0x3A2A20, 0x6A5138, 0x9B8A6E, 0x4D4B45, 0x2B231D, "gozluk", "tufek", "canta", Foe.Mutant),
            new("Kvatch kahramanı", AppVisualMode.OblivionClassic, 0xEBBB95, 0x7B5430, 0xBFC7CF, 0xB02A2A, 0x7D868F, 0x4C545C, "sorguc", "kilic", "pelerin", Foe.Daedra),
            new("Altın zırhlı şövalye", AppVisualMode.OblivionRemastered, 0xEBBB95, 0xC08A3C, 0xD9A93F, 0x7A1F2B, 0x8E7440, 0x5A4524, "sorguc", "kilic", "pelerin", Foe.Daedra),
        };

        private Hero _hero = Heroes[0];
        private void PickHero()
        {
            var fit = Heroes.Where(h => _hat == AppVisualMode.Bethesda || h.Game == _hat).ToArray();
            var fresh = fit.Where(h => h != _hero).ToArray();
            if (fresh.Length == 0) fresh = fit;
            if (fresh.Length > 0) _hero = fresh[Rng.Next(fresh.Length)];
        }

        /// <summary>Ekran görüntüsü için: verilen kahramanı verilen hareketin ortasında gösterir.</summary>
        internal void Pose(string name, Mood mood)
        {
            _hero = Heroes.First(h => h.Name == name);
            (_x, _facing, _sayUntil) = ((MinX + MaxX) / 2, 1, _time);
            Go(mood, 3.6);
            _moodTime = 1.1;
            InvalidateVisual();
        }

        private static readonly System.Collections.Generic.Dictionary<uint, Brush> Paints = new();
        private static Brush C(uint rgb)
        {
            if (!Paints.TryGetValue(rgb, out var b)) Paints[rgb] = b = Solid((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return b;
        }
        private static uint Dark(uint c, double k = 0.72) => (uint)((c >> 16 & 255) * k) << 16 | (uint)((c >> 8 & 255) * k) << 8 | (uint)((c & 255) * k);
        private static readonly Pen Edge = Line(Solid(0x1C, 0x18, 0x18), 1.5), Steel = Line(Solid(0xD9, 0xE1, 0xE8), 4), SteelEdge = Line(Solid(0x3A, 0x42, 0x4A), 6), Wood = Line(Solid(0x7A, 0x4B, 0x28), 4.4),
            Gun = Line(Solid(0x2E, 0x31, 0x36), 4.6), Beam = Line(Solid(0xFF, 0x4A, 0x3D), 2.4), Flashy = Line(Solid(0xFF, 0xE0, 0x7A), 2.2);
        private static readonly Brush Fire = Fade(Color.FromArgb(0xF0, 0xFF, 0xE0, 0x70), Color.FromArgb(0, 0xFF, 0x4A, 0x10)), Gate = Fade(Color.FromArgb(0xF0, 0xFF, 0x9A, 0x30), Color.FromArgb(0, 0xC0, 0x18, 0x08)), Puff = Fade(Color.FromArgb(0xD0, 0xF2, 0xE6, 0xD0), Color.FromArgb(0, 0xC8, 0xB4, 0x98));

        private static void Box(DrawingContext dc, uint c, double x, double y, double w, double h, double r = 4) => dc.DrawRoundedRectangle(C(c), Edge, new Rect(x, y, w, h), r, r);
        private static void Oval(DrawingContext dc, uint c, double x, double y, double rx, double ry, bool edge = true) => dc.DrawEllipse(C(c), edge ? Edge : null, new Point(x, y), rx, ry);
        /// <summary>SVG yolu; bir kez çözülür.</summary>
        private static void Shape(DrawingContext dc, uint c, string path, bool edge = true)
        {
            if (!Shapes.TryGetValue(path, out var g)) { g = Geometry.Parse(path); g.Freeze(); Shapes[path] = g; }
            dc.DrawGeometry(C(c), edge ? Edge : null, g);
        }
        private static readonly System.Collections.Generic.Dictionary<string, Geometry> Shapes = new();

        private static void Turn(DrawingContext dc, double x, double y, double angle, Action draw)
        {
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new RotateTransform(angle));
            draw();
            dc.Pop();
            dc.Pop();
        }

        // ---- Kahraman --------------------------------------------------------------------------------------------

        private void DrawHero(DrawingContext dc)
        {
            var h = _hero;
            var look = MoreLooks.Find(h.Name);
            if (h.Head == "tac" || look != null)
            {
                var act = State switch { Mood.Flee => Act.Flee, Mood.Fight => Act.Fight, Mood.Wave => Act.Wave, Mood.Walk when !Talking => Act.Walk, _ => Act.Idle };
                dc.PushTransform(new ScaleTransform(_facing, 1));
                if (look == null) Dragonborn.Draw(dc, act, _time, _moodTime); else Figure.Draw(dc, look, act, _time, _moodTime);
                dc.Pop();
                return;
            }
            bool flee = State == Mood.Flee, fight = State == Mood.Fight, moving = flee || State == Mood.Walk && !Talking;
            double pace = flee ? 15 : 6.5, step = moving ? Math.Sin(_time * pace) * (flee ? 38 : 24) : 0, hop = moving ? Math.Abs(Math.Cos(_time * pace)) * (flee ? 5 : 2) : 0;
            double breath = moving ? 0 : Math.Sin(_time * 2.4) * 0.7;
            // Kaçarken bütün gövde öne eğilir; dövüşürken her vuruşta hamle yapar.
            double swing = fight ? Math.Max(0, Math.Sin(_moodTime * 7)) : 0;
            dc.DrawEllipse(Shadow, null, new Point(0, -1), 21, 4.2);
            dc.PushTransform(new ScaleTransform(_facing, 1));
            dc.PushTransform(new TranslateTransform(swing * 5, -hop));
            dc.PushTransform(new RotateTransform(flee ? 9 : swing * 5));

            double flap = Math.Sin(_time * (moving ? 9 : 2)) * (moving ? 9 : 3) + (flee ? 24 : 6);
            if (h.Back == "pelerin") Turn(dc, -6, -44, flap, () => Shape(dc, h.Trim, "M-4,0 L12,0 L8,38 L-3,35 L-14,38 Z"));
            if (h.Back == "canta") { Box(dc, 0x6A5236, -22, -45, 13, 23, 4); Box(dc, 0x8F6F48, -21, -50, 12, 7, 3); }
            bool slash = h.Weapon is "kilic" or "balta";
            double rear = moving ? step : State == Mood.Wave ? -150 + Math.Sin(_time * 10) * 18 : 8;
            Turn(dc, -10, -41, rear, () => { Box(dc, Dark(h.Top), -4, -2, 8, 17, 4); Oval(dc, h.Skin, 0, 17, 4, 4); });
            foreach (int side in new[] { -1, 1 })
                Turn(dc, side * 6, -21, side * step, () => { Box(dc, side < 0 ? Dark(h.Legs) : h.Legs, -5, -2, 10, 17, 3); Box(dc, h.Boots, -5, 12, 14, 9, 4); });

            if (h.Back == "palto") Shape(dc, Dark(h.Top, 0.85), flee ? "M-13,-40 L13,-40 L14,-12 L-22,-9 Z" : "M-13,-40 L13,-40 L17,-9 L-17,-9 Z");
            double top = -46 - breath;
            Box(dc, h.Top, -13, top, 26, 28 + breath, 7);
            DrawChest(dc, h, top);
            DrawHead(dc, h, flee, fight);

            double aim = fight ? slash ? -150 + swing * 165 : -88 - swing * 8 : flee ? -20 - step : moving ? -step * 0.7 - 10 : -14 + breath * 3;
            Turn(dc, 11, -41 - breath, aim, () =>
            {
                DrawWeapon(dc, h.Weapon, fight && !slash && Math.Sin(_moodTime * 7) > 0.75);
                Box(dc, h.Top, -4.5, -3, 9, 18, 4.5);
                if (h.Head == "zirh") Oval(dc, h.Trim, 0, 0, 7.5, 6.5);
                Oval(dc, h.Head is "zirh" ? 0x4B5159u : h.Skin, 0, 17, 4.4, 4.4);
            });
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static void DrawChest(DrawingContext dc, Hero h, double top)
        {
            switch (h.Head)
            {
                case "tac" or "boynuz":
                    Shape(dc, 0x9A8468, $"M-16,{I(top + 1)} Q0,{I(top - 6)} 16,{I(top + 1)} L13,{I(top + 9)} L7,{I(top + 6)} L0,{I(top + 11)} L-7,{I(top + 6)} L-13,{I(top + 9)} Z");
                    Oval(dc, h.Trim, 0, top + 16, 4, 4);
                    break;
                case "sorguc":
                    Shape(dc, Dark(h.Top, 1.0), $"M-9,{I(top + 5)} L9,{I(top + 5)} L7,{I(top + 18)} L0,{I(top + 22)} L-7,{I(top + 18)} Z");
                    Oval(dc, h.Trim, 0, top + 12, 3.6, 3.6);
                    foreach (int s in new[] { -1, 1 }) Oval(dc, h.Top, s * 13, top + 5, 6, 5);
                    break;
                case "zirh":
                    Shape(dc, 0x8C949D, $"M-12,{I(top + 3)} L12,{I(top + 3)} L9,{I(top + 16)} L-9,{I(top + 16)} Z");
                    Oval(dc, h.Trim, 0, top + 10, 3.4, 3.4);
                    break;
                case "sari" or "korucu":
                    dc.DrawRectangle(C(h.Trim), null, new Rect(-2, top + 2, 4, 25)); // sığınak tulumunun sarı şeridi
                    break;
                case "sentetik":
                    for (int i = 0; i < 3; i++) dc.DrawLine(Edge, new Point(-7, top + 8 + i * 5), new Point(7, top + 8 + i * 5));
                    break;
                default:
                    dc.DrawLine(Edge, new Point(0, top + 3), new Point(0, top + 24));
                    Shape(dc, h.Trim, $"M-6,{I(top)} L0,{I(top + 8)} L6,{I(top)} Z");
                    break;
            }
            Box(dc, h.Head == "sari" ? 0x8A5A2Cu : 0x4A3423u, -13, -23, 26, 5, 2);
            dc.DrawRectangle(C(0xE3C15A), null, new Rect(-3, -22, 6, 3.4));
        }

        private static string I(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private void DrawHead(DrawingContext dc, Hero h, bool flee, bool fight)
        {
            double nod = State == Mood.Wave ? Math.Sin(_time * 3) * 5 : flee ? Math.Sin(_time * 15) * 3 : 0;
            Turn(dc, 1, -45, nod, () =>
            {
                Oval(dc, h.Skin, 0, -17, 17.5, 17);
                bool blink = !flee && _time % 4.2 < 0.13;
                if (h.Head == "zirh")
                {
                    Shape(dc, 0x7F8892, "M-18,-15 Q-18,-36 0,-36 Q18,-36 18,-15 L15,-3 L5,1 L-6,1 L-15,-3 Z");
                    Box(dc, 0x15191D, -6, -22, 22, 7, 3);
                    dc.DrawRectangle(C(0xFFB23E), null, new Rect(-3, -20, 17, 2.6));
                    for (int i = 0; i < 3; i++) dc.DrawLine(Edge, new Point(1 + i * 4, -9), new Point(1 + i * 4, -4));
                    return;
                }
                // Yüz: bakılan yöne kayık iki göz, kaş ve ağız.
                foreach (double x in new[] { -2.5, 9.5 })
                {
                    if (blink) { dc.DrawLine(Lid, new Point(x - 2.4, -17), new Point(x + 2.4, -17)); continue; }
                    dc.DrawEllipse(Brushes.White, Edge, new Point(x, -17), 3.8, flee ? 5.4 : 4.6);
                    dc.DrawEllipse(h.Head == "sentetik" ? C(0xF2C230) : Coal, null, new Point(x + (flee ? -1.4 : 1), -17), 2, 2.6);
                }
                if (fight) { dc.DrawLine(Lid, new Point(-6, -24.5), new Point(0.5, -22)); dc.DrawLine(Lid, new Point(13, -24.5), new Point(7, -22)); }
                if (flee) dc.DrawEllipse(C(0x6B1F1F), Edge, new Point(4, -7), 3.6, 4.4);
                else dc.DrawArc(Lid, new Point(-1, -8), new Point(9, -8), fight ? 12 : 6.5);

                switch (h.Head)
                {
                    case "tac":
                        Shape(dc, h.Hair, "M-18,-14 Q-21,-37 0,-36 Q20,-37 17.5,-19 Q8,-28 -9,-25 L-12,-6 L-17,-4 Z");
                        Shape(dc, h.Hair, "M-6,-3 Q4,3 13,-4 Q12,6 4,7 Q-4,6 -6,-3 Z"); // sakal
                        Shape(dc, 0xE7BE4B, "M-17,-25 L-17,-37 L-10,-30 L-5,-41 L1,-31 L7,-41 L11,-30 L17,-37 L17,-25 Q0,-31 -17,-25 Z");
                        Oval(dc, 0xC93A3A, 1, -30, 2, 2.2, false);
                        break;
                    case "boynuz":
                        Shape(dc, 0xE9DDC3, "M-14,-28 Q-31,-30 -28,-46 Q-22,-38 -10,-36 Z");
                        Shape(dc, 0xE9DDC3, "M14,-28 Q31,-30 28,-46 Q22,-38 10,-36 Z");
                        Shape(dc, 0x8B9198, "M-18,-18 Q-19,-39 0,-39 Q19,-39 18,-18 L14,-22 L6,-23 L4,-13 L1,-23 L-14,-22 Z");
                        break;
                    case "sorguc":
                        Shape(dc, h.Trim, "M-2,-36 Q-10,-54 -26,-44 Q-14,-44 -12,-32 Z");
                        Shape(dc, h.Top, "M-18,-10 Q-20,-38 0,-38 Q19,-38 18,-22 L-6,-24 L-8,-3 L-15,-3 Z");
                        break;
                    case "ncr":
                        Shape(dc, Dark(h.Top), "M-19,-23 Q-17,-40 0,-40 Q17,-40 20,-23 Q0,-29 -19,-23 Z");
                        Box(dc, 0x3A2B1E, -13, -33, 13, 7, 3); Box(dc, 0x3A2B1E, 2, -33, 13, 7, 3);
                        dc.DrawEllipse(C(0xE08A3A), null, new Point(-6.5, -29.5), 4, 2.2); dc.DrawEllipse(C(0xE08A3A), null, new Point(8.5, -29.5), 4, 2.2);
                        break;
                    case "sari":
                        Shape(dc, h.Hair, "M-18,-15 Q-22,-34 -6,-37 Q0,-44 8,-38 Q21,-37 17,-22 Q12,-30 4,-28 Q-8,-25 -13,-26 L-14,-14 Z");
                        break;
                    case "fedai":
                        Shape(dc, h.Hair, "M-18,-13 Q-19,-28 -10,-28 L-13,-9 Z");
                        Shape(dc, 0x5A4632, "M-27,-25 Q0,-34 27,-27 Q20,-34 14,-34 Q13,-46 2,-42 Q-11,-47 -13,-33 Q-22,-32 -27,-25 Z");
                        break;
                    case "korucu":
                        Shape(dc, h.Hair, "M-18,-13 Q-19,-28 -10,-28 L-13,-9 Z");
                        Shape(dc, 0xB08A54, "M-25,-26 L25,-26 Q22,-31 15,-31 L11,-44 Q0,-40 -9,-44 L-14,-31 Q-22,-31 -25,-26 Z");
                        dc.DrawRectangle(C(0x5A3A20), null, new Rect(-13.5, -33.5, 28, 3.4));
                        break;
                    case "ajan":
                        Shape(dc, h.Hair, "M-18,-14 Q-20,-37 0,-37 Q20,-37 17,-23 Q4,-29 -11,-24 L-13,-12 Z");
                        Box(dc, 0x14161A, -8, -21, 11, 8, 3); Box(dc, 0x14161A, 5, -21, 11, 8, 3);
                        break;
                    case "bilgin":
                        Shape(dc, h.Hair, "M-18,-14 Q-20,-37 2,-37 Q19,-36 17,-24 Q2,-31 -12,-24 L-13,-12 Z");
                        dc.DrawEllipse(null, Edge, new Point(-2.5, -17), 5.6, 5.6); dc.DrawEllipse(null, Edge, new Point(9.5, -17), 5.6, 5.6);
                        break;
                    case "gozluk":
                        Shape(dc, h.Hair, "M-18,-14 Q-21,-37 -2,-38 Q20,-38 17,-23 Q4,-30 -11,-25 L-13,-12 Z");
                        Box(dc, 0x4A3423, -17, -33, 34, 4, 2); Oval(dc, 0x7FC0C8, -4, -31, 5.4, 4.6); Oval(dc, 0x7FC0C8, 9, -31, 5.4, 4.6);
                        break;
                    case "sentetik":
                        dc.DrawLine(Edge, new Point(-12, -30), new Point(12, -30)); dc.DrawLine(Edge, new Point(-15, -12), new Point(-9, -4)); dc.DrawLine(Edge, new Point(3, -34), new Point(3, -24));
                        break;
                }
            });
        }

        /// <summary>Kol aşağı bakarken el (0,17) noktasındadır; silah kolun yönünde uzar.</summary>
        private static void DrawWeapon(DrawingContext dc, string weapon, bool shot)
        {
            switch (weapon)
            {
                case "kilic":
                    dc.DrawLine(SteelEdge, new Point(4, 17), new Point(34, 6)); dc.DrawLine(Steel, new Point(4, 17), new Point(34, 6));
                    dc.DrawLine(Wood, new Point(5, 10), new Point(9, 21)); dc.DrawLine(Wood, new Point(-5, 20), new Point(4, 17));
                    break;
                case "balta":
                    dc.DrawLine(Wood, new Point(-6, 20), new Point(27, 9));
                    Shape(dc, 0xC43B32, "M20,2 L31,-2 Q37,8 33,19 L25,15 Z");
                    break;
                case "tabanca":
                    dc.DrawLine(Gun, new Point(0, 19), new Point(0, 30)); dc.DrawLine(Gun, new Point(0, 19), new Point(-6, 20));
                    if (shot) { dc.DrawLine(Flashy, new Point(0, 34), new Point(0, 52)); dc.DrawEllipse(Fire, null, new Point(0, 35), 8, 8); }
                    break;
                default:
                    dc.DrawLine(Wood, new Point(-2, 3), new Point(0, 18)); dc.DrawLine(Gun, new Point(0, 16), new Point(0, 40));
                    if (shot) { dc.DrawLine(weapon == "lazer" ? Beam : Flashy, new Point(0, 43), new Point(0, 74)); dc.DrawEllipse(Fire, null, new Point(0, 43), 9, 9); }
                    break;
            }
        }
    }
}
