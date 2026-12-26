using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static BethesdaTrTranslator.App.Studio;
using static BethesdaTrTranslator.App.Figure;
using static BethesdaTrTranslator.App.Looks;

namespace BethesdaTrTranslator.App
{
    internal static class MoreLooks
    {
        internal static Look? Find(string name) => Looks.All.TryGetValue(name, out var a) ? a : All.TryGetValue(name, out var b) ? b : null;

        internal static readonly Dictionary<string, Look> All = new()
        {
            ["Demiryolu ajanı"] = new()
            {
                Skin = 0xC98F66, Hair = 0x2A211C, Arm = 0x6E4F33, Fore = 0x6E4F33, Hand = 0x2C2623, Pants = 0x3B3A40, Boot = 0x221C18, Weapon = "tabanca",
                Skirt = (dc, t, run) => Tails(dc, 0x5A402A, t, run),
                Torso = (dc, t, run) =>
                {
                    Jacket(dc, 0x6E4F33);
                    Fill(dc, 0xE4DCCB, "M0,-29 L7,-29 L6.4,-12 L4,-6 L2,-12 Z", 0.2, 0.5);
                    Fill(dc, 0x7E2A2A, "M3,-28 L5.4,-28 L6,-13 L4.2,-9.6 L2.6,-13 Z", 0.35, 0.5);
                    Fill(dc, 0x7F5D3D, "M-3,-31 L1.6,-28.6 L3.4,-13 L-1,-18 L-5,-19 Z", 0.35, 0.7);
                    Fill(dc, 0x7F5D3D, "M9,-30 L6.6,-28.4 L5.6,-13 L10,-19 L11.4,-23 Z", 0.35, 0.7);
                    Belt(dc, 0x4B3422, 0xB9924A);
                    foreach (double y in new[] { -10.0, -6 }) Ball(dc, 0x2C2017, P(-2, y), 0.9, 0.9, 0.5, 0.3);
                },
                Head = (dc, act, t) =>
                {
                    Face(dc, 0xC98F66, 0x2A211C, act, t);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Stubble(dc, 0x2A211C);
                        Fill(dc, 0x2A211C, "M-8.2,3 C-11.4,-4 -10,-13 -2,-15 C5,-16.8 11.4,-13 10.4,-6.6 C8,-10 4,-10.6 0,-9.4 C-3,-8 -3.4,-3 -4.8,0.4 Z", 0.5);
                        Stroke(dc, 0x2A211C, "M-7,-6 C-5,-11 0,-13.4 6,-13.4 M-5,-4 C-4,-8 0,-11 4,-11.6", 0.7, 1.7);
                        Fill(dc, 0x14161A, "M2.4,-4 L10.6,-3.6 C11,-0.6 9.4,1.2 7.2,1 C4.6,1 2.6,-0.6 2.4,-4 Z", 0.6, 0.6);
                        Stroke(dc, 0x14161A, "M2.6,-3.4 L-4,-2", 1, 1);
                        Tint(dc, 0xFFFFFF, "M4,-3 L6.4,-2.9 L4.8,-0.6 Z", 1, 130);
                    });
                },
            },
            ["Enstitü bilgini"] = new()
            {
                Skin = 0xE8BE9A, Hair = 0x5B4636, Arm = 0xE6ECF0, Fore = 0xE6ECF0, Hand = 0xE8BE9A, Pants = 0x74858F, Boot = 0x3F4A52, Weapon = "plazma", Shine = 0.12,
                Skirt = (dc, t, run) => Tails(dc, 0xCAD5DB, t, run),
                Torso = (dc, t, run) =>
                {
                    Jacket(dc, 0xE6ECF0);
                    Fill(dc, 0x3C95BC, "M0.6,-29 L8,-28.6 L8.6,-3 L2.6,-3 Z", 0.35, 0.6);
                    Fill(dc, 0xF4F8FA, "M-3,-31 L1.4,-29 L3.6,-10 L-0.6,-16 L-4.6,-17 Z", 0.1, 0.6);
                    Fill(dc, 0xF4F8FA, "M9.4,-30 L7.4,-28.6 L6.8,-12 L10.4,-18 L11.6,-23 Z", 0.1, 0.6);
                    Stroke(dc, 0xFFFFFF, "M4.6,-24 L4.8,-6", 0.8, 0.8);
                    Fill(dc, 0xD4DEE4, "M-7.6,-14 L-2.6,-13.4 L-2.8,-7.4 L-7.4,-8 Z", 0.1, 0.6);
                    Stroke(dc, 0x2F6FC4, "M-6.4,-16.4 L-6.2,-11 M-4.8,-16 L-4.6,-11", 1, 1);
                    Tint(dc, 0x3C95BC, "M-9.8,1 C-4,3 4,3 10,1 L10,-0.6 C4,1.4 -4,1.4 -9.9,-0.6 Z");
                },
                Head = (dc, act, t) =>
                {
                    Face(dc, 0xE8BE9A, 0x5B4636, act, t, 0x4A8C6A);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Fill(dc, 0x5B4636, "M-8.2,3 C-11.6,-4 -10,-13.4 -2,-15 C6,-16.6 12,-12 10,-6.4 C7,-7.6 4.6,-9.6 2,-10.6 C0,-8 -3.4,-6 -4,-3 L-4.8,0.4 Z", 0.4);
                        Stroke(dc, 0x5B4636, "M2,-10.6 C0,-13 -4,-13 -7,-9 M3,-11 C6,-12.6 8,-11 9.4,-8.4 M-7.4,-3 C-6.6,-7 -4,-9 -1,-10", 0.7, 0.55);
                        dc.DrawEllipse(Flat(0xBFE6F5, 1, 70), Edge(0x2C3A44, 1, 1), P(6.2, -1.6), 3.7, 3.5);
                        Stroke(dc, 0x2C3A44, "M2.6,-2 L-3.8,-1.4 M9.8,-2 L11,-1.8", 0.9, 1);
                        Tint(dc, 0xFFFFFF, "M4.4,-3.8 L6.4,-4.2 L4.6,-1.6 Z", 1, 170);
                    });
                },
                Wrist = dc => { Fill(dc, 0x3C95BC, "M2,-4 L5,-3.8 L5,2.8 L2,3 Z", 0.4, 0.5); },
            },
            ["Sentetik"] = Synth(0xD5DCE0, 0xF2C53D, "lazer"),
            ["Appalachia gezgini"] = new()
            {
                Hair = 0x8A4622, Arm = 0x2B5FAE, Fore = 0x2B5FAE, Hand = 0x6A4A2E, Pants = 0x2B5FAE, Boot = 0x5B3F2A, Knee = 0x6A5236, Weapon = "balta", Back = "canta", BackColour = 0x5C6B42, Shine = 0.35,
                Torso = (dc, t, run) =>
                {
                    VaultSuit(dc, 0x2B5FAE, 0xF0C53A);
                    Fill(dc, 0x6A4A2E, "M-9.2,-28.4 L-6,-30.4 L-2,-6 L-5.4,-6 Z", 0.35, 0.6);
                    Fill(dc, 0x6A4A2E, "M-9.6,-13 L10.6,-15 L10.6,-11.6 L-9.8,-9.4 Z", 0.35, 0.6);
                    Fill(dc, 0x8E7A4E, "M5,-16.6 L10.4,-17 L10.2,-9.6 L5.2,-9 Z", 0.3, 0.6);
                    Scarf(dc, 0xB23A2C);
                },
                Head = (dc, act, t) =>
                {
                    At(dc, P(-5, -13), Blow(act, t), () => { Fill(dc, 0x6E381B, "M-1,0 C-7,1 -9,8 -7,14 C-6,17 -3,18 -4,21 C0,18 1.6,12 0.6,7 L2,0 Z", 0.3); Fill(dc, 0xF0C53A, "M-7.4,11 L-1,11.4 L-1.2,13.6 L-7,13.4 Z", 0.4, 0.5); });
                    Face(dc, 0xDDA27A, 0x6E381B, act, t, 0x4C8C4A, true);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        foreach (var (x, y) in new[] { (5.0, 2.4), (6.6, 3.2), (7.6, 2.0) }) dc.DrawEllipse(Flat(0xA5623C, 1, 170), null, P(x, y), 0.4, 0.4);
                        Fill(dc, 0x8A4622, "M-8,3 C-10.4,-2 -9.4,-6 -7,-8 L3,-8 C-1,-5 -3,-3 -4.8,0.6 Z", 0.35, 0.6);
                        Fill(dc, 0xA67E4A, "M-9,-7 C-9.4,-15 -5,-19.6 -1,-16.6 C2,-20.4 9.4,-18 9.6,-7.6 Z", 0.32);
                        Fill(dc, 0xB98F58, "M-17,-7.4 C-10,-4 -4,-5.6 1,-6.2 C8,-7 13,-6 19,-7 C14,-1.8 7,-3.4 1,-3.2 C-6,-3 -13,-1.8 -17,-7.4 Z", 0.4);
                        Fill(dc, 0x5A3A20, "M-9.2,-9.4 C-3,-11 4,-11.2 9.6,-10 L9.8,-7.2 C4,-8.4 -3,-8.2 -9.2,-6.4 Z", 0.35, 0.5);
                        Ball(dc, 0xF0C53A, P(5, -9.2), 1.8, 1.8, 0.6, 0.4);
                    });
                },
                Wrist = PipBoy,
            },
            ["Yalnız gezgin"] = new()
            {
                Skin = 0xC98F68, Hair = 0x3A2A20, Arm = 0x4C5560, Fore = 0x6A5138, Hand = 0x3B2D22, Pants = 0x4D4B45, Boot = 0x2B231D, Knee = 0x7D7A70, Weapon = "tufek", Back = "canta", BackColour = 0x5D553F,
                Torso = (dc, t, run) =>
                {
                    Jacket(dc, 0x6A5138);
                    Fill(dc, 0x2F67B8, "M0,-29.4 L7,-29 L8,-5 L2,-4.6 Z", 0.3, 0.6);
                    Fill(dc, 0xF2C53D, "M3.4,-29 L5,-29 L6,-5 L4.4,-4.8 Z", 0.3, 0.3);
                    Fill(dc, 0x7D7A70, "M-8.6,-25 L-1.4,-24 L-1.8,-13 L-7.6,-14 Z", 0.6, 0.6);
                    foreach (var (x, y) in new[] { (-7.4, -23.4), (-2.8, -22.8), (-7.0, -15.4), (-3.2, -14.8) }) Ball(dc, 0xB9B4A6, P(x, y), 0.8, 0.8, 0.7, 0.3);
                    Stroke(dc, 0x6A5138, "M-9.6,-10 C-5,-8.4 -2,-8.4 1,-9", 1, 0.5);
                    Belt(dc, 0x3B2D22, 0x9AA5B1);
                    Scarf(dc, 0x8B8264);
                },
                Head = (dc, act, t) =>
                {
                    Face(dc, 0xC98F68, 0x3A2A20, act, t);
                    At(dc, P(0, -12.5), 0, () =>
                    {
                        Stubble(dc, 0x3A2A20);
                        Fill(dc, 0x3A2A20, "M-8.2,3 C-12,-3 -11,-9 -9.4,-11 L-11,-14 L-6,-13.6 L-6,-17 L-1,-15 L2,-18.4 L4.6,-14.8 L9,-15.6 L8.6,-12 C11,-10 11,-8 10,-6.4 C6,-9.4 1,-9.6 -2,-7.6 C-3.6,-6 -3.6,-2 -4.8,0.4 Z", 0.4);
                        Goggles(dc, 0x4A3423, 0x7FC0C8, -9.6);
                    });
                },
                Wrist = PipBoy, Shoulder = dc => { Fill(dc, 0x7D7A70, "M-7,4 C-8,-4 -3,-7.6 2,-6.6 C6.6,-5.6 8,-1 7,4.4 C2,2.4 -3,2.4 -7,4 Z", 0.6); Stroke(dc, 0x7D7A70, "M-6.4,0 L6.8,1 M0,-6.6 L-0.4,2.6", 0.9, 0.5); },
            },
            ["Kvatch kahramanı"] = Knight(0xAAB5C0, 0xA82828, 0x6E7883, 0xD8A541),
            ["Altın zırhlı şövalye"] = Knight(0xD9A53A, 0x74202B, 0x9A7430, 0xF4E6B8),
            ["dremora"] = new()
            {
                Arm = 0x3B242B, Fore = 0x2A181D, Hand = 0x7A2A2E, Pants = 0x2A181D, Boot = 0x1D1013, Knee = 0x5A2A30, Weapon = "daedra", Bulk = 1.14, Shine = 0.5, Cape = 0x3A0E12,
                Torso = (dc, t, run) =>
                {
                    Tunic(dc, 0x331A20, t, run);
                    Fill(dc, 0x3B242B, "M-10,-28 C-4,-32 6,-32 11,-27 C14,-20 12,-12 9,-5 L-9,-5 C-12,-13 -13,-21 -10,-28 Z", 0.6);
                    Fill(dc, 0x57303A, "M-1,-27 L10,-26 C12,-20 10,-14 5,-9 C0,-13 -3,-20 -1,-27 Z", 0.7, 0.7);
                    double pulse = 0.75 + Math.Sin(t * 4) * 0.25;
                    dc.DrawEllipse(Glow(0xFF4A22, 170), null, P(5, -18), 9 * pulse, 10 * pulse);
                    Tint(dc, 0xFF7A3A, "M4,-25 L7,-20 L5.4,-18.6 L8,-14 L4.4,-10.6 L3,-15 L4.6,-17 L2,-21 Z");
                    Stroke(dc, 0xC8321E, "M-8,-20 C-6,-17 -7,-13 -5,-9 M-5.6,-25 L-4,-21", 1, 0.9);
                    Belt(dc, 0x1D1013, 0xC8321E);
                },
                Head = (dc, act, t) => At(dc, P(0, -12.5), 0, () =>
                {
                    Fill(dc, 0x5E1F24, "M-4,15 L-4,5 L5,6 L5,15 Z", 0.2, 0);
                    Fill(dc, 0x1B0F12, "M-3,-9 C-13,-7 -19,-14 -17,-24 C-13,-17 -8,-14 0,-14 Z", 0.55, 0.7);
                    Fill(dc, 0x8E2F31, "M-8,-6 C-7,-12.6 6,-13.4 9.2,-7 L10,-2 L13,2.8 L10.4,4 L10.4,8.4 L5,13 C-2,11.6 -6.6,7 -7.6,2 Z", 0.35);
                    Fill(dc, 0x8E2F31, "M-4,-1 L-12,-5 L-6,3.6 Z", 0.3, 0.6);
                    Tint(dc, 0x1B0F12, "M4,2 L6,8 L3,12 C2,8 2.4,5 4,2 Z M7.6,-9 L9,-5 L6.6,-6 Z M-3,-6 L0,1 L-3.6,5 Z", 1, 210);
                    dc.DrawEllipse(Glow(0xFFB020, 220), null, P(6.4, -2), 6, 4.6);
                    Tint(dc, 0xFFD24A, "M3.4,-1.4 L9.6,-3.4 L8.6,-0.6 C7,0.2 5,0 3.4,-1.4 Z");
                    Stroke(dc, 0x1B0F12, "M2.4,-3.6 L10,-5.4", 2, 1);
                    Tint(dc, 0x2A0608, "M4.6,6 L10.6,5 L10,8.6 L5.4,9 Z");
                    Tint(dc, 0xF4EBD6, "M5.4,6 L6.4,8 L7,5.8 Z M8.4,5.5 L9.2,7.8 L10,5.2 Z M6.6,8.9 L7.4,7 L8,8.8 Z");
                    Fill(dc, 0x1B0F12, "M-9,1 C-11,-9 -6,-15 1,-15 C8,-15 11,-11 10.4,-7 C5,-10.4 -1,-9 -4,-4 Z", 0.5, 0.7);
                    Fill(dc, 0x2C171B, "M4,-12 C13,-14 17,-21 14,-30 C12,-23 7,-20 0,-15 Z", 0.6, 0.7);
                    Stroke(dc, 0x6E3A40, "M8.6,-14.6 L6,-17.4 M12.4,-18.4 L9.6,-20.4 M13.8,-23 L11.8,-24", 0.8, 0.9);
                }),
                Wrist = dc => { Bracer(dc, 0x57303A); Fill(dc, 0x1B0F12, "M-3,-4 L-6,-10 L1,-4 Z", 0.5, 0.5); },
                Shoulder = dc => { Fill(dc, 0x3B242B, "M-8,5 C-10,-4 -4,-9 2,-8 L10,-16 L8.4,-5 C9.4,-1 9,3 8,5.4 C3,2.6 -3,2.6 -8,5 Z", 0.7); Stroke(dc, 0xC8321E, "M-7,1 C-2,-1.4 4,-1 8,1.4", 1, 0.9); },
            },
            ["sentetik düşman"] = Synth(0x8D969C, 0xFF5A3A, "plazma"),
            ["mutant"] = new()
            {
                Skin = 0x86944C, Arm = 0x86944C, Fore = 0x86944C, Hand = 0x7A8844, Pants = 0x4C4234, Boot = 0x2E2620, Knee = 0x7D7A70, Weapon = "sopa", Bulk = 1.42, Shine = 0.35, Stoop = 7,
                Torso = (dc, t, run) =>
                {
                    Tunic(dc, 0x4C4234, t, run);
                    Fill(dc, 0x86944C, "M-10,-27 C-5,-33 7,-33 11,-26 C13.4,-19 11.6,-11 8.6,-4 L-8.6,-4 C-12,-12 -13,-20 -10,-27 Z", 0.35);
                    Stroke(dc, 0x86944C, "M-2,-22 C2,-19 7,-19.6 11,-22 M4.6,-20 L4.4,-6 M0,-14 C3,-13 7,-13 9.6,-14 M0.4,-9.4 C3,-8.6 6,-8.6 8.6,-9.4", 0.9, 0.55);
                    Fill(dc, 0x6B5A3C, "M-9.4,-28 L-5.4,-31 L9.6,-8 L6.4,-5.4 Z", 0.3, 0.6);
                    Fill(dc, 0x7D7A70, "M-3.6,-26 L3.4,-23.6 L2,-16.4 L-3.4,-18.4 Z", 0.6, 0.6);
                    foreach (var (x, y) in new[] { (-2.6, -24.6), (1.8, -23.0), (0.8, -17.8) }) Ball(dc, 0xB9B4A6, P(x, y), 0.8, 0.8, 0.7, 0.3);
                    Belt(dc, 0x3B2D22, 0x9AA5B1);
                },
                Head = (dc, act, t) => At(dc, P(1, -10), 0, () =>
                {
                    Fill(dc, 0x6E7B3C, "M-9,12 L-8,1 L8,2 L10,12 Z", 0.2, 0);
                    Fill(dc, 0x86944C, "M-9,-4 C-9,-12 6,-13 10,-6 L10.6,-2 L13,1.4 L11,3 L13.4,6.6 C13,11.6 7,13.4 2,12.4 C-5,11 -9.4,6 -9,-4 Z", 0.38);
                    Ball(dc, 0x7A8844, P(-4.6, 1), 2.2, 3, 0.2, 0.7);
                    Stroke(dc, 0x86944C, "M-6,-8 C-3,-10 1,-10.4 5,-9.6 M-1,6 C1,8 1.4,10 1,11.6", 0.8, 0.55);
                    dc.DrawEllipse(Flat(0xF4E9B0), Edge(0x2A2E12, 0.6, 1), P(7, -1.4), 2.2, 1.6);
                    dc.DrawEllipse(Flat(0x14160A), null, P(7.7, -1.4), 0.9, 1);
                    Fill(dc, 0x74823F, "M2.6,-5 C5,-6.4 9,-5.6 11,-2.6 L10,-2 C8,-3.4 5,-3.6 3,-2.6 Z", 0.3, 0.6);
                    double open = act == Act.Fight ? 2.4 : 1 + Math.Max(0, Math.Sin(t * 5)) * 2;
                    At(dc, P(8, 7), 0, () => { dc.DrawEllipse(Flat(0x3A120E), Edge(0x1E0A08, 0.7, 1), P(0, 0), 4.2, 1.6 + open * 0.5); Tint(dc, 0xEFE3B8, "M-3,-1.6 L-2.2,0.6 L-1.4,-1.8 Z M0,-2 L0.8,0.4 L1.6,-1.8 Z M-2,1.8 L-1.2,-0.4 L-0.4,2 Z M1.4,1.8 L2.2,-0.4 L3,1.4 Z"); });
                    Fill(dc, 0x7D7A70, "M-9.4,-3 C-10,-12 -4,-14.4 1,-14.2 C7,-14 10.6,-10 10.6,-6 C4,-8.4 -4,-7 -9.4,-3 Z", 0.6);
                    Stroke(dc, 0x7D7A70, "M-8.6,-6 C-3,-9.6 5,-10.4 10,-8 M1,-14 L2.6,-8.8", 0.9, 0.5);
                }),
                Wrist = dc => { Fill(dc, 0x5B3F2A, "M-3,-5 L4,-4.4 L4.4,3 L-3,3.6 Z", 0.35, 0.6); foreach (double x in new[] { -1.0, 2 }) Fill(dc, 0xB9B4A6, FormattableString.Invariant($"M{x - 1},-4.6 L{x},-8 L{x + 1},-4.5 Z"), 0.7, 0.4); },
                Shoulder = dc => { Fill(dc, 0x7D7A70, "M-8,5 C-9.4,-5 -3,-9 2,-8 C7.6,-7 9.4,-1 8,5.4 C3,2.6 -3,2.6 -8,5 Z", 0.6); foreach (double x in new[] { -4.0, 0.6, 5 }) Fill(dc, 0xB9B4A6, FormattableString.Invariant($"M{x - 1.6},{-6.4 + Math.Abs(x) * 0.3} L{x},{-12 + Math.Abs(x) * 0.5} L{x + 1.6},{-6 + Math.Abs(x) * 0.3} Z"), 0.7, 0.5); },
            },
        };

        private static Look Synth(uint shell, uint eye, string weapon) => new()
        {
            Arm = Shade(shell, 0.62), Fore = shell, Hand = Shade(shell, 0.5), Pants = Shade(shell, 0.66), Boot = Shade(shell, 0.5), Knee = shell, Weapon = weapon, Shine = 0.55, Bulk = 0.94,
            Torso = (dc, t, run) =>
            {
                Limb(dc, 0x4A5159, P(0, -14), P(0, 1), 5.6, 6.4, 0.5);
                Stroke(dc, 0x9AA5B1, "M-5,-11 C-2,-9.6 2,-9.6 5.6,-11 M-5.4,-7.4 C-2,-6 2,-6 6,-7.4 M-5.8,-3.6 C-2,-2.4 2,-2.4 6.2,-3.6", 1, 0.8);
                Fill(dc, shell, "M-9,-28 C-4,-32 6,-32 10,-27 C12,-22 11,-15 7.4,-11 C3,-9.4 -4,-9.6 -7.6,-12 C-11,-17 -11,-23 -9,-28 Z", 0.6);
                Fill(dc, 0x343A40, "M1,-23 L8.4,-22.4 C9,-19 8,-15.6 6,-13.6 L1.6,-14 Z", 0.4, 0.6);
                Tint(dc, eye, "M3,-20.4 L6.6,-20 L6.4,-18.6 L3,-19 Z M3,-17.4 L5.6,-17.2 L5.2,-15.8 L3,-16 Z");
                dc.DrawEllipse(Glow(eye, (byte)(90 + (int)((Math.Sin(t * 3) + 1) * 2) * 20)), null, P(5, -18), 7, 6);
                Stroke(dc, shell, "M-2,-31 C-3.4,-24 -3.4,-17 -2,-10.4 M-9.8,-20 L-3,-19", 0.8, 0.45);
                Fill(dc, shell, "M-9,-1 C-4,1 5,1 9.4,-1 L7.6,6 L2,8.4 L-3,8 L-7.6,5 Z", 0.55);
                Limb(dc, 0xC4572E, P(-6, -12), P(-5, -2), 0.8, 0.8, 0.4, 0.4);
            },
            Head = (dc, act, t) =>
            {
                Limb(dc, 0x4A5159, P(0, 3), P(0, -5), 2.8, 2.6, 0.5);
                Stroke(dc, 0xC4572E, "M-2.8,3 C-4.6,0 -4,-3 -2.6,-5", 1, 0.9);
                At(dc, P(0, -12.5), 0, () =>
                {
                    Fill(dc, 0x343A40, "M-6,-3 C-6,-10 7,-11 9.4,-5 L10,3 L8.6,10.4 L2,11.4 C-4,9 -6.4,4 -6,-3 Z", 0.4);
                    Fill(dc, shell, "M-8.4,0 C-9.6,-10 -3,-14.6 2,-14.2 C8.4,-13.8 11,-9 10,-4.6 L6,-5.4 L3,-4.2 L2.4,0.4 L4,3.4 L2.6,6 C-3,7.4 -7.4,5 -8.4,0 Z", 0.6);
                    Fill(dc, shell, "M9,-1 L11.6,2.6 L10,4 L10,8.6 L8,11.6 L3.6,12 L3.4,8.6 L7.4,7 L7,2 Z", 0.55, 0.7);
                    Stroke(dc, shell, "M2,-14 C0.6,-10 0.4,-6 1,-3 M-8,-4 C-5,-5 -2,-5 1,-4", 0.7, 0.45);
                    Stroke(dc, 0x9AA5B1, "M4.6,8.6 L4.8,11 M6.2,8.2 L6.4,10.8 M7.8,7.6 L8,10", 0.7, 0.9);
                    double r = act == Act.Flee ? 2.4 : act == Act.Fight ? 1.6 : 1.9;
                    dc.DrawEllipse(Glow(eye, 220), null, P(6.2, -1.6), 6, 5);
                    dc.DrawEllipse(Flat(0x14181C), Edge(0x9AA5B1, 0.7, 0.8), P(6.2, -1.6), 2.9, 2.7);
                    dc.DrawEllipse(Flat(eye), null, P(act == Act.Flee ? 5.6 : 6.7, -1.6), r, r);
                    dc.DrawEllipse(Brushes.White, null, P(7.2, -2.3), 0.6, 0.6);
                    Ball(dc, 0x5A636C, P(-3.6, 0.4), 2.2, 2.6, 0.6, 0.6);
                });
            },
            Shoulder = dc => { Ball(dc, shell, P(0, -0.6), 5.8, 5.8, 0.6); Stroke(dc, shell, "M-5,1 C-1,-0.6 3,-0.4 5.4,1.4", 0.8, 0.45); },
        };

        private static Look Knight(uint plate, uint plume, uint mail, uint trim) => new()
        {
            Skin = 0xE2AE86, Arm = mail, Fore = plate, Hand = plate, Pants = mail, Boot = plate, Knee = plate, Weapon = "kilic", Cape = plume, Shine = 0.65, Bulk = 1.05,
            Torso = (dc, t, run) =>
            {
                Tunic(dc, plume, t, run);
                for (int i = 0; i < 3; i++) Fill(dc, Shade(plate, 0.95 - i * 0.06), i == 0 ? "M-9.6,-6 C-4,-4 4,-4 9.8,-6 L10.2,-1.6 C4,0.4 -4,0.4 -10,-1.6 Z" : i == 1 ? "M-10,-2.4 C-4,-0.4 4,-0.4 10.2,-2.4 L10.6,2 C4,4 -4,4 -10.4,2 Z" : "M-9.4,-9.6 C-4,-7.6 4,-7.6 9.4,-9.6 L9.8,-5.4 C4,-3.4 -4,-3.4 -9.6,-5.4 Z", 0.75, 0.7);
                Fill(dc, plate, "M-9.6,-28 C-4,-31.6 6,-31.6 10,-27 C13.4,-21 12,-13 7.4,-8.6 C3,-7 -4,-7.2 -8,-9.6 C-12,-15 -12,-22 -9.6,-28 Z", 0.85);
                Tint(dc, 0x000000, "M-9.6,-28 C-12,-22 -12,-15 -8,-9.6 C-6.6,-8.8 -5,-8.3 -3.4,-8 C-7,-14 -7,-23 -4.6,-30 Z", 1, 60);
                Stroke(dc, plate, "M4,-30.4 C6.6,-23 6.6,-15 4.4,-8", 0.8, 0.42);
                Tint(dc, plume, "M2.4,-25 L9.4,-24.4 C9.6,-18.6 8.4,-15.4 5.6,-13 C3,-15.6 2,-19.6 2.4,-25 Z");
                Tint(dc, trim, "M5.8,-23.4 L6.8,-20.6 L9,-20.4 L7.2,-18.6 L7.6,-15.8 L5.7,-17.4 L3.8,-16 L4.4,-18.8 L2.8,-20.6 L4.9,-20.7 Z");
                Stroke(dc, 0xFFFFFF, "M0,-30 C5,-30 9.4,-27.6 10.8,-22", 0.9, 0.95);
                Fill(dc, trim, "M-8,-29 C-3,-33 6,-33 9,-29.4 C5,-27 -3,-27 -8,-29 Z", 0.6, 0.6);
            },
            Head = (dc, act, t) =>
            {
                At(dc, P(-2, -27), Blow(act, t) * 0.8, () =>
                {
                    Fill(dc, plume, "M4,2 C4,-7 -5,-11 -12,-8 C-20,-5 -21,5 -17,14 C-15,8 -11,5 -6,5 C-2,5 2,5 4,2 Z", 0.4);
                    Stroke(dc, plume, "M1,-1 C-5,-6 -13,-4 -16,6 M-1,2 C-6,-1 -11,1 -14,6", 0.8, 0.55);
                });
                Face(dc, 0xE2AE86, 0x7B5430, act, t);
                At(dc, P(0, -12.5), 0, () =>
                {
                    Fill(dc, plate, "M-10,1 C-12,-10 -7,-16 1,-16 C9,-16 12.4,-11 11.8,-6 L3.4,-6.4 C1.6,-3 1.6,2 3,6.6 L4,12.6 C-3,13.6 -8.6,9 -10,1 Z", 0.85);
                    Stroke(dc, plate, "M-9.8,-4 C-6,-6 -1,-7 3,-6.6 M1,-16 C-1,-11 -1.4,-8 -1,-6.6", 0.9, 0.42);
                    Fill(dc, trim, "M-10.4,-7.4 C-4,-10.4 6,-10.8 12,-8.4 L11.8,-5.8 C6,-8 -4,-7.6 -10.4,-4.6 Z", 0.7, 0.6);
                    foreach (var (x, y) in new[] { (-6.0, 4.0), (-3.0, 8.4), (0.0, 2.0) }) Ball(dc, trim, P(x, y), 0.9, 0.9, 0.7, 0.3);
                    Stroke(dc, 0xFFFFFF, "M2,-14.8 C6,-14.4 9,-12.6 10.4,-10", 1, 0.95);
                });
            },
            Wrist = dc => { Fill(dc, plate, "M-5,-5 L4,-4 L6.4,-5 L6.4,3.4 L4,2.4 L-5,3 Z", 0.8, 0.6); Stroke(dc, plate, "M4,-4 L4,2.4", 0.8, 0.45); },
            Shoulder = dc => { Fill(dc, plate, "M-8,5 C-9.4,-4 -4,-8.6 2,-7.6 C7.6,-6.4 9.4,-1 8,5.4 C3,2.6 -3,2.6 -8,5 Z", 0.85); Stroke(dc, plate, "M-7.6,1.4 C-3,-1 4,-0.8 8.2,1.8 M-6.4,-2.4 C-3,-4.6 3,-4.6 7,-2.4", 0.8, 0.42); Stroke(dc, trim, "M-7.6,4.4 C-3,2.4 3,2.4 7.8,4.8", 1.2, 0.95); },
        };
    }
}
