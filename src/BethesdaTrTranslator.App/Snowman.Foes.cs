using System;
using System.Windows;
using System.Windows.Media;

namespace BethesdaTrTranslator.App
{
    /// <summary>Kahramanı kovalayan ve dövüşte karşısına çıkan yaratıklar. Hepsi sağa bakar çizilir.</summary>
    internal sealed partial class Snowman
    {
        /// <summary>Kaçışta arkadan kovalar, dövüşte önden çıkar ve sonunda toz bulutuna karışır.</summary>
        private void DrawFoe(DrawingContext dc)
        {
            bool chase = State == Mood.Flee;
            if (!chase && State != Mood.Fight) return;
            double k = _moodTime / Math.Max(0.1, _until), show = Math.Clamp(Math.Min(_moodTime / 0.3, (1 - k) / 0.12), 0, 1);
            double lunge = Math.Sin(_time * 7) * 4, x = chase ? -_facing * (74 + lunge) : _facing * (76 + Math.Max(0, lunge)), way = chase ? _facing : -_facing;
            dc.PushOpacity(show);
            if (_hero.Foe == Foe.Daedra) // geçidin ateşi arkada yanar
            {
                double gx = x - way * 14;
                dc.DrawEllipse(Gate, null, new Point(gx, -44), 34 + Math.Sin(_time * 9) * 2, 52);
                dc.DrawEllipse(null, Line(Solid(0xFF, 0x7A, 0x1E), 3.4), new Point(gx, -44), 20 + Math.Sin(_time * 11), 40);
            }
            else dc.DrawEllipse(Shadow, null, new Point(x, -1), 26, 4.4);
            dc.PushTransform(new TranslateTransform(x, 0));
            dc.PushTransform(new ScaleTransform(way, 1));
            switch (_hero.Foe)
            {
                case Foe.Dragon: Dragon(dc, chase); break;
                case Foe.Daedra: Daedra(dc); break;
                case Foe.Scorpion: Scorpion(dc); break;
                case Foe.Claw: Claw(dc); break;
                case Foe.Synth: SynthFoe(dc); break;
                case Foe.Mutant: Mutant(dc); break;
                case Foe.Moth: Moth(dc); break;
            }
            dc.Pop();
            dc.Pop();
            dc.Pop();
            if (!chase && k > 0.86)
                for (int i = 0; i < 6; i++) dc.DrawEllipse(Puff, null, new Point(x + Math.Cos(i) * 16, -34 + Math.Sin(i * 2) * 18), 20, 18);
        }

        private void Walkers(DrawingContext dc, uint colour, double hip, double w)
        {
            double s = Math.Sin(_time * 12) * 28;
            foreach (int side in new[] { -1, 1 })
                Turn(dc, side * w, hip, side * s, () => { Box(dc, side < 0 ? Dark(colour) : colour, -4.5, -2, 9, -hip - 3, 4); Box(dc, Dark(colour, 0.55), -5, -hip - 7, 14, 7, 3); });
        }

        private void Dragon(DrawingContext dc, bool breathe)
        {
            double flap = Math.Sin(_time * 8) * 26, bob = Math.Sin(_time * 8 + 1) * 4;
            dc.PushTransform(new TranslateTransform(-4, -44 + bob));
            Turn(dc, -6, -8, flap - 6, () => Shape(dc, 0x5F2E27, "M0,4 L-10,-36 L-22,-26 L-30,-34 L-36,-14 L-20,2 Z"));
            Shape(dc, 0x7D4236, "M-20,4 Q-44,2 -54,20 Q-40,12 -18,16 Z");
            Oval(dc, 0x8B4A3B, -4, 4, 20, 12);
            Shape(dc, 0xC79A6B, "M-18,10 Q-2,20 14,8 Q0,12 -18,10 Z", false);
            Shape(dc, 0x8B4A3B, "M8,-2 Q18,-18 24,-16 L26,-6 Q20,-2 14,10 Z");
            Shape(dc, 0xE4D4B4, "M20,-16 L10,-27 L25,-21 Z");
            double jaw = breathe ? 12 : 5;
            Turn(dc, 24, -9, jaw, () => Shape(dc, 0x7D4236, "M0,0 L20,1 L16,6 L0,6 Z"));
            Shape(dc, 0x9C5444, "M17,-17 Q28,-23 34,-15 L48,-11 L46,-5 L22,-5 Z");
            Oval(dc, 0xFFD24A, 31, -13, 2.6, 2.2);
            Turn(dc, 0, -6, -flap - 10, () => Shape(dc, 0x7A3B30, "M2,4 L-4,-38 L-16,-27 L-26,-34 L-30,-14 L-14,4 Z"));
            if (breathe)
                for (int i = 0; i < 6; i++)
                {
                    double t = (_time * 2.6 + i / 6.0) % 1;
                    dc.DrawEllipse(Fire, null, new Point(48 + t * 34, -4 + t * 10 + Math.Sin(i * 7 + _time * 20) * 3), 5 + t * 9, 5 + t * 8);
                }
            dc.Pop();
        }

        private void Daedra(DrawingContext dc)
        {
            Walkers(dc, 0x2A1A1E, -24, 6);
            Shape(dc, 0x211519, "M-16,-52 L16,-52 L11,-20 L-11,-20 Z");
            Shape(dc, 0xB3262A, "M-9,-48 L0,-34 L9,-48 L5,-26 L0,-22 L-5,-26 Z");
            foreach (int s in new[] { -1, 1 }) Shape(dc, 0x3A2228, s < 0 ? "M-12,-54 L-30,-62 L-22,-44 Z" : "M12,-54 L30,-62 L22,-44 Z");
            Oval(dc, 0x7A2A2E, 1, -66, 13, 13);
            Shape(dc, 0x1B1114, "M-10,-74 L-20,-92 L-4,-79 L1,-90 L6,-79 L20,-92 L12,-73 Q0,-80 -10,-74 Z");
            Oval(dc, 0xFFC23A, 3, -67, 2.4, 1.8, false); Oval(dc, 0xFFC23A, 10, -67, 2.2, 1.8, false);
            dc.DrawLine(Lid, new Point(2, -59), new Point(11, -60));
            Turn(dc, 13, -46, -60 + Math.Sin(_time * 8) * 34, () =>
            {
                dc.DrawLine(SteelEdge, new Point(0, 15), new Point(34, 8));
                dc.DrawLine(Line(Solid(0xC8, 0x2E, 0x2A), 3), new Point(6, 14), new Point(34, 8));
                Box(dc, 0x2A1A1E, -4, -3, 8, 19, 4);
            });
        }

        private void Scorpion(DrawingContext dc)
        {
            for (int i = 0; i < 4; i++)
            {
                double s = Math.Sin(_time * 16 + i * 1.6) * 5;
                dc.DrawLine(Line(C(0x3B2A1C), 3), new Point(-14 + i * 9, -14), new Point(-20 + i * 12 + s, -1));
            }
            double sting = Math.Sin(_time * 6) * 9;
            Turn(dc, -18, -18, sting, () =>
            {
                Oval(dc, 0x5E4126, -9, -6, 8, 7); Oval(dc, 0x6B4A2B, -13, -18, 7, 7); Oval(dc, 0x5E4126, -9, -30, 6.5, 6.5); Oval(dc, 0x6B4A2B, 1, -38, 6, 6);
                Shape(dc, 0xD8B25A, "M4,-42 Q18,-42 17,-28 Q13,-35 4,-34 Z");
            });
            Oval(dc, 0x6B4A2B, 0, -18, 23, 11);
            foreach (double x in new[] { -10.0, 0, 9 }) dc.DrawLine(Edge, new Point(x, -27), new Point(x + 2, -10));
            Oval(dc, 0xE2432F, 17, -22, 2, 2, false);
            double pinch = 12 + Math.Sin(_time * 12) * 10;
            Oval(dc, 0x7A5531, 27, -14, 7, 6);
            Turn(dc, 31, -15, -pinch, () => Shape(dc, 0x7A5531, "M0,0 Q8,-10 20,-3 Q10,-4 4,3 Z"));
            Turn(dc, 31, -13, pinch, () => Shape(dc, 0x7A5531, "M0,0 Q8,10 20,3 Q10,4 4,-3 Z"));
        }

        private void Claw(DrawingContext dc)
        {
            Turn(dc, -14, -26, Math.Sin(_time * 5) * 8, () => Shape(dc, 0x5E4A34, "M4,-8 Q-20,-4 -34,14 Q-16,10 4,8 Z"));
            Walkers(dc, 0x6E5840, -26, 7);
            Shape(dc, 0x6E5840, "M-18,-26 Q-20,-58 4,-60 Q20,-54 14,-24 Q0,-16 -18,-26 Z");
            Shape(dc, 0xB99E73, "M0,-52 Q14,-46 10,-26 Q2,-22 0,-28 Z", false);
            Shape(dc, 0xD9C8A2, "M4,-74 Q-14,-80 -16,-92 Q-2,-88 12,-78 Z");
            Shape(dc, 0xD9C8A2, "M14,-76 Q12,-92 22,-96 Q22,-84 24,-74 Z");
            Shape(dc, 0x7B6448, "M0,-60 Q-2,-80 14,-80 Q30,-78 36,-66 L32,-58 L12,-54 Z");
            Shape(dc, 0xF5EFD8, "M16,-58 L19,-52 L22,-59 L25,-53 L28,-60 Z");
            Oval(dc, 0xF4C430, 19, -71, 2.8, 2.4);
            foreach (int i in new[] { 0, 1 })
                Turn(dc, 6 + i * 6, -48, -72 + Math.Sin(_time * 10 + i * 2) * 30, () =>
                {
                    Box(dc, i == 0 ? 0x5E4A34u : 0x7B6448u, -4, -2, 8, 22, 4);
                    foreach (int f in new[] { -4, 0, 4 }) Shape(dc, 0xF0E4C4, $"M{f - 2},19 L{f + 2},19 L{f + 3},32 Z");
                });
        }

        private void SynthFoe(DrawingContext dc)
        {
            Walkers(dc, 0x9AA5AD, -24, 6);
            Box(dc, 0xC9D0D5, -12, -50, 24, 27, 5);
            for (int i = 0; i < 3; i++) dc.DrawLine(Edge, new Point(-7, -43 + i * 5), new Point(7, -43 + i * 5));
            Oval(dc, 0xDDE3E6, 1, -65, 14, 14.5);
            dc.DrawLine(Edge, new Point(-9, -74), new Point(10, -74)); dc.DrawLine(Edge, new Point(-6, -56), new Point(9, -56));
            Oval(dc, 0xF5D042, 2, -66, 2.8, 2.8); Oval(dc, 0xF5D042, 10, -66, 2.6, 2.8);
            bool shot = Math.Sin(_time * 9) > 0.7;
            Turn(dc, 10, -44, -88, () => { DrawWeapon(dc, "lazer", shot); Box(dc, 0xAAB4BB, -4, -3, 8, 19, 4); });
        }

        private void Mutant(DrawingContext dc)
        {
            Walkers(dc, 0x5B5140, -26, 8);
            Shape(dc, 0x7E9150, "M-21,-56 Q0,-66 21,-56 L14,-22 L-14,-22 Z");
            Shape(dc, 0x5A4632, "M-16,-58 L-9,-60 L15,-24 L7,-22 Z");
            Oval(dc, 0x8DA15B, 3, -69, 13, 13);
            Shape(dc, 0x73864A, "M-7,-74 L17,-72 L16,-68 L-6,-69 Z");
            Oval(dc, 0xFFF2C0, 5, -67, 2.2, 1.8, false); Oval(dc, 0xFFF2C0, 12, -67, 2, 1.8, false);
            Box(dc, 0xEDE6CF, 2, -62, 12, 4.4, 1);
            Turn(dc, 18, -52, -110 + Math.Sin(_time * 8) * 40, () =>
            {
                dc.DrawLine(Line(C(0x6A4A2C), 6.5), new Point(-4, 22), new Point(30, 20));
                Box(dc, 0x7E9150, -5.5, -3, 11, 25, 5.5);
            });
        }

        private void Moth(DrawingContext dc)
        {
            double flap = Math.Sin(_time * 14) * 20;
            dc.PushTransform(new TranslateTransform(0, -12 + Math.Sin(_time * 5) * 5));
            foreach (int s in new[] { -1, 1 })
            {
                dc.PushTransform(new TranslateTransform(s * 4, -40));
                dc.PushTransform(new ScaleTransform(s, 1));
                dc.PushTransform(new RotateTransform(flap));
                Shape(dc, 0x4A3D3A, "M0,-2 Q18,-36 38,-26 Q42,-6 20,2 Q34,14 22,28 Q6,22 0,8 Z");
                Oval(dc, 0xC9A25C, 24, -14, 5, 5); Oval(dc, 0x1F1716, 24, -14, 2.4, 2.4, false);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            Shape(dc, 0x2F2725, "M-9,-50 Q0,-56 9,-50 L6,-14 L0,-6 L-6,-14 Z");
            Oval(dc, 0x3A302D, 0, -58, 11, 10);
            dc.DrawEllipse(Gate, null, new Point(5, -59), 11, 9);
            Oval(dc, 0xFF2D20, 1, -59, 3.6, 3.8); Oval(dc, 0xFF2D20, 9, -59, 3.2, 3.8);
            Shape(dc, 0x5B4B46, "M-4,-66 Q-14,-76 -16,-84 Q-6,-78 0,-67 Z"); Shape(dc, 0x5B4B46, "M4,-66 Q14,-76 18,-84 Q8,-80 1,-67 Z");
            dc.Pop();
        }
    }
}
