using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static BethesdaTrTranslator.App.Studio;
using static BethesdaTrTranslator.App.Figure;

namespace BethesdaTrTranslator.App
{
    /// <summary>Kahramanların görünüşleri. Çizimlerin hepsi bu program için yapılmıştır.</summary>
    internal static class Looks
    {
        internal static readonly Dictionary<string, Look> All = new()
        {
            ["Boynuzlu savaşçı"] = new()
            {
                Hair = 0xB9803E, Arm = 0xCF9670, Fore = 0x5B3F2A, Pants = 0x4B4036, Boot = 0x4A3423, Knee = 0x8A7259, Weapon = "kilic", Cape = 0x4F5A44, Bulk = 1.06,
                Torso = (dc, t, run) =>
                {
                    Tunic(dc, 0x6D5138, t, run);
                    Fill(dc, 0x7C5C3E, "M-9.4,-28 C-4,-31 6,-31 10,-27 C12.4,-21 11.6,-13 9.4,-5 L-9.4,-5 C-11.4,-14 -11.6,-22 -9.4,-28 Z", 0.3);
                    foreach (double y in new[] { -22.0, -16, -10 }) for (int i = 0; i < 4; i++) Ball(dc, 0xA9B2BC, P(-6 + i * 4.8, y + i % 2), 1.3, 1.3, 0.8, 0.4);
                    Stroke(dc, 0x7C5C3E, "M-10,-19 C-3,-17 5,-17 11,-19 M-10,-13 C-3,-11 5,-11 10.6,-13", 0.8, 0.5);
                    Belt(dc, 0x3B281B, 0xA9B2BC);
                    Fill(dc, 0x8A7259, "M-14,-22 L-13,-28.6 L-9,-31.8 L-3,-33.6 L4,-33.4 L9,-31.4 L12.6,-26 L9.6,-26.6 L8.6,-22.6 L5.6,-25.6 L3,-21.6 L0,-25 L-3,-20.8 L-6,-24.4 L-8.6,-18.6 L-10,-22.6 Z", 0.35, 0.7);
                    Stroke(dc, 0x8A7259, "M-10,-29 L-11,-24 M-6,-31 L-6.4,-26 M-1,-32 L-1.6,-27 M4,-31.6 L4.4,-27 M8.4,-30 L9,-26.4", 0.7, 0.55);
                },
                Head = (dc, act, t) =>
                {
                    At(dc, P(-5, -13), Blow(act, t), () => Fill(dc, 0x94652F, "M-2,-4 C-8,-2 -9,5 -8,11 C-6,16 0,15 1.6,10 L3,-2 Z", 0.25));
                    Face(dc, 0xD79C74, 0xB9803E, act, t);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Beard(dc, 0xB9803E, act);
                        Fill(dc, 0xE3D4B4, "M-6,-9 C-15,-9 -20,-16 -18,-26 C-15,-19 -10,-16 -3,-15 Z", 0.5, 0.7);
                        Stroke(dc, 0xE3D4B4, "M-11,-11.4 L-9.4,-15 M-15,-14.6 L-12.6,-17.2 M-17.4,-19 L-15.4,-20.4", 0.7, 0.55);
                        Fill(dc, 0x9AA5B1, "M-9.8,-1 C-11.4,-10 -7,-16.4 1,-16.4 C8.6,-16.4 12,-10.6 11.4,-4.6 L8.4,-5 L8.6,-1 L6.8,-1.4 L6.4,-5.4 L-3.4,-4.2 L-4.6,4 L-8.6,3 Z", 0.8);
                        Stroke(dc, 0x9AA5B1, "M-10,-6 C-4,-8 5,-8.4 11.4,-7 M1.4,-16.2 C3.4,-13 4,-10 4,-8", 1, 0.45);
                        foreach (double x in new[] { -7.0, -2, 7.6 }) Ball(dc, 0xD8A541, P(x, -7 + Math.Abs(x) * 0.08), 0.9, 0.9, 0.7, 0.3);
                        Fill(dc, 0xE3D4B4, "M6,-12 C13,-14 16,-20 13,-29 C11.6,-22 8,-19 2.6,-16 Z", 0.55, 0.7);
                        Stroke(dc, 0xE3D4B4, "M9.6,-14.4 L7,-17 M12.8,-18 L10.2,-19.8 M13.8,-22.6 L12,-23.4", 0.7, 0.55);
                    });
                },
                Wrist = dc => Bracer(dc, 0x8A7259), Shoulder = dc => Fill(dc, 0x8A7259, "M-7,5 L-7.6,-1 C-6,-7 4,-8 7.4,-2 L7,4 L4,2.4 L2,6 L0,3 L-2.4,6.4 L-4,3 Z", 0.35),
            },
            ["NCR askeri"] = new()
            {
                Hair = 0x4A3322, Arm = 0xB5986A, Fore = 0xB5986A, Hand = 0x5B432E, Pants = 0x9B8259, Boot = 0x4A3423, Knee = 0x6E5638, Weapon = "tufek", Back = "canta", BackColour = 0x7B6A47,
                Torso = (dc, t, run) =>
                {
                    Jacket(dc, 0xB5986A);
                    Fill(dc, 0x7D6240, "M-7.4,-26 C-2,-24 5,-24 9.4,-25.4 C11,-19 10.4,-13 8.6,-8 C4,-6.6 -3,-6.8 -7.4,-9 C-9,-15 -9,-21 -7.4,-26 Z", 0.35);
                    Stroke(dc, 0x7D6240, "M-8.4,-18 C-2,-16 5,-16 10.6,-18.4 M2.4,-24.4 L2,-7", 0.8, 0.5);
                    foreach (double x in new[] { -6.0, -0.6, 4.8 }) { Fill(dc, 0x94784E, FormattableString.Invariant($"M{x},-14.4 L{x + 4.4},-14 L{x + 4.2},-8.4 L{x},-8.8 Z"), 0.3, 0.6); Tint(dc, 0xD2B25A, FormattableString.Invariant($"M{x + 1.6},-12.4 L{x + 2.8},-12.3 L{x + 2.8},-11 L{x + 1.6},-11.1 Z")); }
                    Fill(dc, 0x4F3B27, "M-9,-29 L-5.6,-30.4 L9.4,-7.6 L6.6,-6.6 Z", 0.3, 0.6);
                    Belt(dc, 0x4F3B27, 0xB9924A);
                    Scarf(dc, 0x8C3B2C);
                },
                Head = (dc, act, t) =>
                {
                    Face(dc, 0xD39A72, 0x4A3322, act, t);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Fill(dc, 0x4A3322, "M-8,3.4 C-9.6,-1 -9,-5 -7,-7 L-3.6,-6 L-4.6,0 Z", 0.2, 0.6);
                        Stroke(dc, 0x5B432E, "M-5.6,-4 C-6,3 -2,9 3,11.4", 1.3, 0.8);
                        Fill(dc, 0xA98C5C, "M-11.4,-4.6 C-12.6,-13 -6,-17 1,-17 C8.6,-17 12.6,-12 12.8,-6.4 L14.4,-4.8 C8,-7.6 -4,-7.4 -11.4,-4.6 Z", 0.4);
                        Stroke(dc, 0xA98C5C, "M-11.4,-7.4 C-4,-10.4 7,-10.6 12.6,-8.4", 0.8, 0.55);
                        Goggles(dc, 0x3A2B1E, 0xE08A3A, -11.6);
                    });
                },
                Wrist = dc => Strap(dc, 0x5B432E), Shoulder = dc => { Fill(dc, 0x94784E, "M-6,4 C-7,-4 -3,-7 1.6,-6.4 C6,-5.6 7.4,-1 6.4,4.4 C2,2.4 -2,2.4 -6,4 Z", 0.35); Tint(dc, 0x8C3B2C, "M-2,-3 L3,-3 L3,0.6 L-2,0.6 Z"); },
            },
            ["Sığınak sakini"] = new()
            {
                Skin = 0xF0BF98, Hair = 0xEFC040, Arm = 0x2F67B8, Fore = 0x2F67B8, Hand = 0xF0BF98, Pants = 0x2F67B8, Boot = 0x3A2C22, Weapon = "tabanca", Shine = 0.38,
                Torso = (dc, t, run) => VaultSuit(dc, 0x2F67B8, 0xF2C53D),
                Head = (dc, act, t) =>
                {
                    Face(dc, 0xF0BF98, 0xC98F22, act, t, 0x3F7FC0, true);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Fill(dc, 0xEFC040, "M-7.8,3 C-11.6,-4 -10.6,-12 -4,-15 C-2,-18.6 5,-19 7,-15.4 C11.4,-16.6 14,-12 10.6,-8.4 C9.4,-6.6 7,-6.4 6.4,-8.6 C3,-6.4 -1,-6.6 -3,-8 C-5,-5.6 -4,-2 -4.8,0.4 Z", 0.42);
                        Stroke(dc, 0xEFC040, "M-8,-5 C-7,-10 -3,-13 1,-13.6 M-3,-8 C0,-11 4,-13 7,-15 M6.4,-8.6 C6.6,-11 8.6,-12.4 10.4,-12", 0.8, 0.6);
                        Tint(dc, 0xFFF2BE, "M-3.6,-14 C-1,-17 4,-17.4 6,-15 C2,-15.8 -1,-14.8 -3.6,-14 Z", 1, 150);
                    });
                },
                Wrist = PipBoy,
            },
            ["Fedai"] = new()
            {
                Hair = 0x4B3220, Arm = 0x3E5B87, Fore = 0x3E5B87, Hand = 0x5B432E, Pants = 0x8B7857, Boot = 0x35281E, Weapon = "lazer",
                Skirt = (dc, t, run) => Tails(dc, 0x31496E, t, run),
                Torso = (dc, t, run) =>
                {
                    Jacket(dc, 0x3E5B87);
                    Fill(dc, 0xD9C9A2, "M0,-29 L7.4,-28.6 L8.8,-5 L2,-4.6 Z", 0.25, 0.6);
                    foreach (double y in new[] { -23.0, -17.6, -12 }) { Ball(dc, 0xD2A648, P(-1.6, y), 1, 1, 0.7, 0.4); Ball(dc, 0xD2A648, P(9.2, y), 1, 1, 0.7, 0.4); }
                    Stroke(dc, 0xD9C9A2, "M4.4,-28 L5.2,-5", 0.7, 0.55);
                    Fill(dc, 0x5B3F2A, "M-9,-28.6 L-5.6,-30.4 L9.2,-7.4 L6.2,-6 Z", 0.35, 0.6);
                    Belt(dc, 0x5B3F2A, 0xD2A648);
                    Fill(dc, 0xEEE6D2, "M-2,-32.4 C2,-33.4 6,-33 8,-31 C8,-27.6 6,-25.4 4.6,-24.6 C1.6,-26 -1,-29 -2,-32.4 Z", 0.2, 0.6);
                },
                Head = (dc, act, t) =>
                {
                    At(dc, P(-5, -13), Blow(act, t), () => Fill(dc, 0x3B2719, "M-2,-2 C-7,0 -8,5 -7.4,9 C-6,12 -1,11 1,7 L2,-1 Z", 0.25));
                    Face(dc, 0xD79F78, 0x4B3220, act, t);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Stubble(dc, 0x4B3220);
                        Fill(dc, 0x4B3220, "M-8,3 C-9.6,-2 -9,-6 -7,-8 L-3.4,-7 L-4.6,0.6 Z", 0.25, 0.6);
                        Fill(dc, 0x4C3A29, "M-10,-7 C-9.6,-16 -4,-18.6 0,-16.6 C4,-19.4 10,-16.4 10.4,-7.6 Z", 0.3);
                        Fill(dc, 0x5D4833, "M-19,-9.6 C-12,-4.4 -4,-5.4 1,-6 C8,-6.8 15,-6 20,-9.4 C16,-1.6 8,-3 1,-3.2 C-7,-3 -15,-2.6 -19,-9.6 Z", 0.35);
                        Stroke(dc, 0xD2A648, "M-9.8,-8 C-3,-9.4 4,-9.6 10.2,-8.4", 1.5, 0.95);
                    });
                },
                Wrist = dc => Fill(dc, 0xD9C9A2, "M1,-4.8 L6,-4.4 L6,3 L1,3.4 Z", 0.25, 0.6),
            },
            ["Çelik Kardeşliği"] = new()
            {
                Arm = 0x646D77, Fore = 0x7D8791, Hand = 0x3E444B, Pants = 0x646D77, Boot = 0x565E67, Knee = 0x8C959F, Weapon = "lazer", Bulk = 1.26, Shine = 0.6,
                Torso = (dc, t, run) => PowerArmor(dc),
                Head = (dc, act, t) =>
                {
                    Fill(dc, 0x3E444B, "M-7,3 L-6.6,-4 L7,-4 L7.6,3 Z", 0.4, 0.6);
                    At(dc, P(1, -11), 0, () =>
                    {
                        Fill(dc, 0x7D8791, "M-11,-3 C-11.4,-13 -4,-16.6 2,-16.4 C10,-16 13.4,-10 13,-3.4 L14.4,3 L11,9.6 L1,10.6 L-7.4,8 C-10,4 -11,1 -11,-3 Z", 0.75);
                        Fill(dc, 0x5A636C, "M3,2.6 L13.4,2 L11,9.4 L3,10.2 Z", 0.5, 0.6);
                        Stroke(dc, 0x5A636C, "M5.4,4 L5.2,9 M7.8,3.8 L7.4,8.8 M10.2,3.6 L9.6,8.6", 1, 0.35);
                        Fill(dc, 0x15191D, "M-1,-6.6 L13.6,-6.8 L13.8,-0.6 L1,0.4 Z", 0.2);
                        Tint(dc, act == Act.Fight ? 0xFF6A3Du : 0xFFC04Du, "M1.4,-4.8 L12.8,-5 L12.9,-2.4 L2.2,-1.6 Z");
                        dc.DrawEllipse(Glow(0xFFB23E, 170), null, P(8, -3.4), 12, 6);
                        Limb(dc, 0x4A5159, P(-6, 8), P(3, 9), 2.2, 2, 0.5);
                        Ball(dc, 0x5A636C, P(-6, -1), 4, 4.4, 0.6);
                        Ball(dc, 0xE2752B, P(-6, -1), 1.6, 1.8, 0.4, 0.4);
                        Stroke(dc, 0xFFFFFF, "M0,-15 C5,-15.2 9,-13 10.8,-9", 1, 0.95);
                    });
                },
                Wrist = dc => { Fill(dc, 0x8C959F, "M-6.4,-6.4 L6,-5.4 L6.4,2.6 L-6.4,3.6 Z", 0.75, 0.7); Tint(dc, 0xE2752B, "M-3,-5.6 L0,-5.4 L0,2.6 L-3,2.8 Z"); },
                Shoulder = dc => { Fill(dc, 0x7D8791, "M-10,6 C-12,-5 -5,-11 2,-10.4 C9,-9.4 12,-3 10,6.4 C4,3.4 -4,3.4 -10,6 Z", 0.8); Stroke(dc, 0x7D8791, "M-10,1.4 C-4,-1.4 5,-1.2 10.8,2", 1, 0.45); Fill(dc, 0xE2752B, "M-2.6,-7 L3.4,-7 L3.4,-2.4 L0.4,0 L-2.6,-2.4 Z", 0.35, 0.5); Stroke(dc, 0xFFFFFF, "M-1,-9.4 C4,-9.2 7.6,-6.6 8.8,-3", 1, 0.95); },
            },
        };

        internal static double Blow(Act act, double t) => act == Act.Flee ? 14 + Math.Sin(t * 13) * 7 : Math.Sin(t * 2.2) * 2.5;

        /// <summary>Boyun ve yüz: göz, kaş ve ağız duyguya göre değişir.</summary>
        internal static void Face(DrawingContext dc, uint skin, uint brow, Act act, double t, uint eye = 0x5B4630, bool young = false)
        {
            bool scared = act == Act.Flee, fierce = act == Act.Fight, blink = !scared && t % 4.1 < 0.12;
            Fill(dc, Shade(skin, 0.75), "M-4,3 L-3.6,-6 L4.4,-5 L4.6,3 Z", 0.1, 0);
            At(dc, P(0, -12.5), 0, () =>
            {
                Fill(dc, skin, young ? "M-7.6,-6 C-7,-12.6 6,-13.4 9,-7 C9.6,-4 9.4,-2.4 9.6,-1.4 C10.4,0 11.6,1.4 11.6,2.4 C11.6,3.5 10.4,3.6 9.8,3.8 C10,7.4 8,10.6 4.4,11.2 C-1,11.6 -6.4,8 -7.4,2 Z"
                    : "M-7.6,-6 C-7,-12.6 6,-13.4 9.2,-7 C9.8,-5 9.8,-3.4 9.8,-2 C10.6,-0.4 12.4,1.4 12.4,2.6 C12.4,3.8 10.8,3.9 10.2,4 L10.2,8.6 C9.4,11.6 5.6,12.4 3,11.8 C-2.4,10.8 -6.4,7 -7.4,2 Z", 0.24);
                Tint(dc, Shade(skin, 0.55), "M9.2,2 C10.4,2.2 11.4,2.6 11.8,3 C11.2,3.8 10.2,3.8 9.2,3.5 Z", 1, 150);
                Tint(dc, 0xE07A5C, "M4.4,2.8 C6,1.8 7.8,2.2 8,3.6 C7,5 4.8,4.8 4.4,2.8 Z", 1, 90);
                Tint(dc, 0x000000, "M-7.4,2 C-6.4,7 -2.4,10.8 3,11.8 C0,8 -4,4 -4.6,-1 Z", 1, 34);
                Ball(dc, Shade(skin, 0.94), P(-4.2, 0.4), 2, 2.9, 0.1, 0.7);
                Stroke(dc, skin, "M-4.8,-0.8 C-3.4,-0.8 -3.2,1 -4.2,1.8", 0.6, 0.5);
                if (blink) Stroke(dc, 0x2A1810, "M4,-1.4 C5.4,-0.6 7,-0.6 8.4,-1.4", 1, 1);
                else At(dc, P(6.2, -1.6), 0, () =>
                {
                    dc.DrawGeometry(Flat(0xF6F1E8), Edge(0x2A1810, 0.6, 1), Path("M-2.8,0.5 C-1.8,-2 1.8,-2.2 2.8,-0.1 C1.6,1.7 -1.4,1.9 -2.8,0.5 Z"));
                    double look = scared ? -0.6 : 0.7;
                    dc.DrawEllipse(Flat(eye), null, P(look, -0.1), 1.35, 1.5);
                    dc.DrawEllipse(Flat(0x0E1216), null, P(look + 0.1, -0.1), 0.7, 0.8);
                    dc.DrawEllipse(Brushes.White, null, P(look + 0.5, -0.7), 0.4, 0.4);
                }, young ? 1.12 : 1, scared ? 1.5 : fierce ? 0.8 : young ? 1.2 : 1);
                Stroke(dc, brow, scared ? "M3.2,-6.6 C5.2,-8 7.4,-7.4 9,-5.8" : fierce ? "M3,-5.8 C5,-5.2 7.4,-4.2 9.4,-3" : "M3,-4.8 C5,-5.9 7.4,-5.6 9.2,-4.4", 1.5, 0.7);
                if (scared) { dc.DrawEllipse(Flat(0x4A1512), Edge(0x2A1008, 0.6, 1), P(7.6, 7.4), 2, 2.7); Tint(dc, 0xC4574C, "M6.2,8.6 C7,7.8 8.4,7.8 9,8.6 C8.6,10 6.8,10 6.2,8.6 Z"); }
                else if (fierce) { dc.DrawGeometry(Flat(0xF2EADC), Edge(0x3A1610, 0.7, 1), Path("M5,6.4 L10,6 L9.8,8.2 L5.6,8.6 Z")); Stroke(dc, 0x3A1610, "M6.6,6.4 L6.8,8.4 M8.4,6.2 L8.4,8.2", 0.4, 1); }
                else if (act == Act.Wave || young) { dc.DrawGeometry(Flat(0x7A2E22), Edge(0x4A1A12, 0.5, 1), Path("M4.6,6.4 C6.4,7.4 8.6,7.2 10,6 C9.8,8.6 6.4,9.6 4.6,6.4 Z")); Tint(dc, 0xFFFFFF, "M5.4,6.8 C7,7.4 8.6,7.2 9.6,6.4 L9.2,7.4 C8,8 6.4,7.8 5.4,6.8 Z"); }
                else Stroke(dc, 0x7A2E22, "M5.6,7.4 C7.2,8 8.8,7.7 10,6.8", 0.9, 1);
            });
            if (scared) for (int i = 0; i < 2; i++) { double k = (t * 1.8 + i * 0.5) % 1; dc.DrawEllipse(Flat(0x9ADCF5, 1, (byte)(220 * (1 - k))), null, P(-12 - k * 13, -20 - i * 5 + k * 6), 1.3, 1.9); }
        }

        internal static void Beard(DrawingContext dc, uint c, Act act)
        {
            Fill(dc, c, "M-5.6,1 C-3.6,2 -2.6,4.4 0.6,5 C3,5.4 5,4.4 7,4.4 C9,4.2 10.6,5 10.8,6.2 C11.6,10 9.6,14.6 6.6,18.6 C5,17 4,17.6 2.4,17.4 C-3,15 -6.6,9 -5.6,1 Z", 0.32);
            Stroke(dc, c, "M-2.6,6 C-1.6,10 0.6,13 2,15 M2,7.4 C2.6,10.6 4,13 5.6,16.4 M8.6,8.6 C8.6,11 7.8,13.4 6.8,16", 0.7, 0.55);
            if (act == Act.Flee) dc.DrawEllipse(Flat(0x4A1512), Edge(0x2A1008, 0.6, 1), P(8, 8), 2.2, 2.9);
            else if (act == Act.Fight) dc.DrawGeometry(Flat(0xF2EADC), Edge(0x3A1610, 0.7, 1), Path("M5,6.6 L10,6 L9.8,8 L5.6,8.6 Z"));
            else Stroke(dc, 0x7A2E22, "M5.4,7.2 C7,8.2 9,7.8 10.2,6.6", 1, 1);
        }

        internal static void Stubble(DrawingContext dc, uint c) => Tint(dc, c, "M-5.4,2 C-3,4.4 1,5.4 4.6,5.4 C7,4.6 9.6,4.8 10.4,5.6 L10.2,8.6 C9.4,11.6 5.6,12.4 3,11.8 C-2.4,10.8 -5,7 -5.4,2 Z", 1, 70);

        internal static void Jacket(DrawingContext dc, uint c)
        {
            Fill(dc, c, "M-9.4,-28 C-4,-31.4 6,-31.4 10,-27 C12,-20 11.4,-10 10,2 C4,4 -5,4 -10,2 C-11.4,-10 -11.6,-21 -9.4,-28 Z", 0.28);
            Tint(dc, 0x000000, "M-9.4,-28 C-11.6,-21 -11.4,-10 -10,2 C-8,2.8 -6,3.2 -4,3.3 C-7,-8 -7,-20 -5,-29.6 Z", 1, 60);
            Stroke(dc, c, "M-6,-6 C-3,-8 0,-8 3,-6 M-8,-12 C-6,-14 -4,-14 -2,-13", 0.7, 0.6);
        }

        internal static void Belt(DrawingContext dc, uint c, uint buckle)
        {
            Fill(dc, c, "M-10,-4.6 C-4,-3 4,-3 10,-4.6 L10,0.4 C4,2 -4,2 -10,0.4 Z", 0.35, 0.6);
            Fill(dc, buckle, "M2,-4.4 L7,-4.6 L7.2,1 L2,1.4 Z", 0.7, 0.6);
            Tint(dc, c, "M3.4,-2.8 L5.8,-2.9 L5.8,-0.5 L3.4,-0.4 Z");
            Fill(dc, Shade(c, 1.4), "M-9,-1 L-4,-0.4 L-4,5.6 L-8.8,5 Z", 0.3, 0.6);
        }

        internal static void Tunic(DrawingContext dc, uint c, double t, double run)
        {
            for (int i = 0; i < 5; i++) { int n = i; At(dc, P(-8.4 + i * 4.2, -1), run * (12 + Math.Sin(t * 13 + i) * 7) + Math.Sin(t * 2 + i) * 1.5, () => { Fill(dc, n % 2 == 0 ? c : Shade(c, 1.2), "M-2.8,-1 L2.8,-1 L3.4,10 L0,13 L-3.4,10 Z", 0.28, 0.6); Ball(dc, 0xA9B2BC, P(0, 8.6), 0.9, 0.9, 0.8, 0.3); }); }
        }

        internal static void Tails(DrawingContext dc, uint c, double t, double run)
        {
            var line = new Point[5];
            var width = new double[5];
            for (int i = 0; i < 5; i++) { double k = i / 4.0; line[i] = P(-2 - k * (3 + run * 20) + Math.Sin(t * (run > 0 ? 13 : 2.4) - k * 3) * k * (run > 0 ? 2 : 1), -9 + k * (32 - run * 7)); width[i] = Lerp(9.4, 13, k); }
            dc.DrawGeometry(Across(c, line[0], line[4], 13, 0.2), Edge(c), Drape(line, width, t));
            dc.DrawGeometry(Flat(0x000000, 1, 70), null, Tube(line, Array.ConvertAll(width, w => w * 0.3), -0.4, 0.4));
        }

        internal static void Scarf(DrawingContext dc, uint c) { Fill(dc, c, "M-8,-29 C-4,-33 6,-34 10,-30 C9,-26 5,-24.4 1,-24.6 C-4,-24.8 -7,-26 -8,-29 Z", 0.3, 0.7); Stroke(dc, c, "M-6,-28.6 C-2,-26.6 5,-27 9,-30 M-3,-30.6 C1,-29.4 5,-30 7.6,-31.4", 0.7, 0.55); }
        internal static void Goggles(DrawingContext dc, uint band, uint glass, double y) => At(dc, P(0, y), 0, () =>
        {
            Fill(dc, band, "M-10.6,-1 C-4,-3.6 6,-3.6 12,-1.6 L12,2.4 C6,0.4 -4,0.4 -10.6,3 Z", 0.35, 0.6);
            foreach (double x in new[] { 1.4, 8.4 }) { Ball(dc, 0x8C7A5A, P(x, -0.4), 3.6, 3.3, 0.7, 0.6); Ball(dc, glass, P(x, -0.4), 2.5, 2.2, 0.7, 0.4); dc.DrawEllipse(Flat(0xFFFFFF, 1, 200), null, P(x + 0.8, -1.2), 0.8, 0.5); }
        });
        internal static void Bracer(DrawingContext dc, uint c) { Fill(dc, c, "M-4.6,-4.6 L4,-3.8 L4.4,2 L-4.6,2.6 Z", 0.5, 0.6); Stroke(dc, c, "M-2,-4.2 L-2,2.2 M1,-4 L1,2", 0.7, 0.5); }
        internal static void Strap(DrawingContext dc, uint c) => Fill(dc, c, "M1,-4.2 L4.4,-3.8 L4.4,2.8 L1,3.2 Z", 0.35, 0.5);
        internal static void PipBoy(DrawingContext dc)
        {
            Fill(dc, 0x5E6A58, "M-5,-5.6 L5,-5 L5.4,1.6 L-5,2.2 Z", 0.5, 0.7);
            Fill(dc, 0x12301C, "M-3,-4.4 L2.6,-4 L2.8,0 L-3,0.4 Z", 0.2, 0.5);
            Tint(dc, 0x5CFF8C, "M-2.2,-3.4 L1.6,-3.1 L1.6,-2.4 L-2.2,-2.7 Z M-2.2,-1.8 L0.4,-1.6 L0.4,-0.9 L-2.2,-1.1 Z");
            dc.DrawEllipse(Glow(0x5CFF8C, 120), null, P(0, -2), 6, 4);
        }

        internal static void VaultSuit(DrawingContext dc, uint blue, uint gold)
        {
            Jacket(dc, blue);
            Fill(dc, gold, "M1.6,-29 L5.4,-29 L6.2,-4 L2.6,-3.6 Z", 0.35, 0.6);
            Fill(dc, gold, "M-6,-29.6 C-2,-33.4 6,-33.6 9,-29.6 C7,-27.4 5,-26.8 3.6,-26.4 C0,-26.4 -4,-27.4 -6,-29.6 Z", 0.35, 0.6);
            Tint(dc, gold, "M-9.8,-17 C-8,-16.4 -6,-16 -4,-15.8 L-4,-13.6 C-6,-13.8 -8,-14.2 -9.9,-14.8 Z", 0.9);
            Stroke(dc, blue, "M-3,-26 C-4,-18 -4,-10 -3,-5 M8.6,-25 C9.4,-18 9.4,-11 8.6,-6", 0.8, 0.55);
            Belt(dc, 0x6B4A2E, 0xC9CED4);
        }

        internal static void PowerArmor(DrawingContext dc)
        {
            Fill(dc, 0x4A5159, "M-8,-10 L9,-10 L10,4 L4,8 L-4,8 L-9,4 Z", 0.5);
            Stroke(dc, 0x4A5159, "M-8,-6 L9,-6 M-8,-2 L9.4,-2 M-7,2.4 L9,2.4", 1, 0.45);
            Fill(dc, 0x7D8791, "M-11,-29 C-5,-34 8,-34 12,-28 C14.6,-21 13,-13 8.4,-8.4 C3,-6.4 -4,-6.6 -8.6,-9 C-13,-15 -13.6,-23 -11,-29 Z", 0.8);
            Fill(dc, 0x929BA5, "M1.4,-28.6 L10,-27 C12,-21 10.6,-14.6 7.6,-11 L1.6,-10.6 Z", 0.8, 0.7);
            Tint(dc, 0x000000, "M-11,-29 C-13.6,-23 -13,-15 -8.6,-9 C-7,-8.2 -5.4,-7.7 -4,-7.4 C-8,-15 -8,-24 -5,-32 Z", 1, 70);
            Tint(dc, 0xE2752B, "M3,-24.6 L8.6,-23.8 L8.8,-19 L6,-15.4 L3,-18.6 Z");
            Stroke(dc, 0xFFFFFF, "M4.4,-22 L7.4,-21.6 M5.9,-23 L5.9,-17.6", 0.9, 0.95);
            foreach (var (x, y) in new[] { (-6.0, -26.0), (-7.0, -13.0), (-1.0, -28.6), (-1.0, -11.0) }) Ball(dc, 0xB9C2CB, P(x, y), 1.1, 1.1, 0.8, 0.4);
            Stroke(dc, 0xFFFFFF, "M0,-31.6 C5,-31.8 9.6,-30 11,-26.4", 1, 0.95);
        }
    }
}
