using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Oyun kutularının çerçevesi: renkleri yana doğru akan gökkuşağı. Yılbaşında üstüne kar, ışık ve top; Cadılar Bayramı'nda
    /// örümcek ağı, ışık ve bal kabağı gelir. Yazının ve düğmenin üstüne çizim gelmez; fareyi engellemez.
    /// </summary>
    internal sealed class GameFrame : FrameworkElement
    {
        /// <summary>Pencere arkadayken ya da oyun açıkken çerçeve durur.</summary>
        public static Func<bool> Moving { get; set; } = () => false;

        private static readonly TranslateTransform Flow = new();
        private static readonly Brush Rainbow = new LinearGradientBrush(new GradientStopCollection(
            new[] { 0xFF4D5E, 0xFF9F40, 0xFFE14D, 0x4DE08A, 0x45C8FF, 0x6E7BFF, 0xD45CFF, 0xFF4D5E }
                .Select((c, i) => new GradientStop(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c), i / 7.0))), new Point(0, 0), new Point(1, 0.35))
        { SpreadMethod = GradientSpreadMethod.Repeat, RelativeTransform = Flow };

        private static readonly List<GameFrame> Live = new();
        private static readonly DispatcherTimer Timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
        private static double _time;
        private static int _tick;

        static GameFrame() => Timer.Tick += (_, _) =>
        {
            if (!Moving()) return;
            _time += 0.04;
            Flow.X = _time * 0.16 % 1;
            // Işıklar saniyede altı kez yenilenir; çerçevenin akışı yeniden çizim istemez.
            if (++_tick % 4 == 0 && SeasonField.Decor != SeasonDecor.None) foreach (var frame in Live) if (frame.IsVisible) frame.InvalidateVisual();
        };

        private double _thickness;
        public double Thickness { get => _thickness; set { if (_thickness != value) { _thickness = value; InvalidateVisual(); } } }

        private readonly bool _rainbow;

        /// <summary>Gökkuşağı yalnız yılbaşı günlerinde akar; diğer günlerde çerçeve oyunun kendi rengindedir.</summary>
        public Color Plain { get; set; }

        /// <param name="rainbow">Ana menüdeki kutular yalnız mevsim süsü alır; akan çerçeve oyun ekranındadır.</param>
        public GameFrame(double thickness, bool rainbow = true)
        {
            _thickness = thickness;
            _rainbow = rainbow;
            IsHitTestVisible = false;
            Loaded += (_, _) => { if (!Live.Contains(this)) Live.Add(this); SeasonField.ThemeChanged += InvalidateVisual; Timer.Start(); };
            Unloaded += (_, _) => { Live.Remove(this); SeasonField.ThemeChanged -= InvalidateVisual; if (Live.Count == 0) Timer.Stop(); };
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight, t = _thickness;
            if (w < 20 || h < 20) return;
            if (_rainbow) dc.DrawRectangle(null, new Pen(SeasonField.Decor == SeasonDecor.NewYear ? Rainbow : new SolidColorBrush(Plain), t), new Rect(t / 2, t / 2, w - t, h - t));
            double k = Math.Clamp(w / 210, 0.62, 1.25);
            switch (SeasonField.Decor)
            {
                case SeasonDecor.NewYear:
                    SeasonArt.Lights(dc, w, t, 60 * k, 9 * k, 3, k, _time, SeasonArt.Festive);
                    SeasonArt.SnowCap(dc, w, t, k);
                    SeasonArt.Holly(dc, new Point(w - 13 * k, t + 11 * k), k);
                    break;
                case SeasonDecor.Halloween:
                    SeasonArt.Web(dc, 34 * k, t);
                    SeasonArt.Lights(dc, w, t, 60 * k, 9 * k, 3, k, _time, SeasonArt.Spooky);
                    SeasonArt.Pumpkin(dc, new Point(w - 15 * k, t + 14 * k), 10 * k, 0.75 + 0.25 * Math.Sin(_time * 3));
                    break;
            }
        }
    }

    /// <summary>Yılbaşı ve Cadılar Bayramı süsleri; bütün çizim koddadır.</summary>
    internal static class SeasonArt
    {
        internal sealed record Palette(Brush[] Bulbs, Brush[] Glows);
        internal static readonly Palette Festive = Make(0xFF4B4B, 0xFFD05A, 0x4FD87A, 0x5AB4FF);
        internal static readonly Palette Spooky = Make(0xFF8A1E, 0xA65CFF, 0xFFB53A, 0x7BE04A);

        private static readonly Pen Wire = Line(0xC0, 0x1E2C26, 1.4), Thread = Line(0xA0, 0xE8ECF2, 0.9), Rib = Line(0x90, 0x8A3A06, 1.1);
        private static readonly Brush Socket = Fill(0xFF, 0x2A3A33), Shine = Fill(0xC8, 0xFFFFFF), Leaf = Fill(0xFF, 0x2E9150), LeafDark = Fill(0xFF, 0x1E6B39), Berry = Fill(0xFF, 0xE23B3B), Stem = Fill(0xFF, 0x5E7A2C), Face = Fill(0xFF, 0x3A1602);
        private static readonly Brush Snow = Frozen(new LinearGradientBrush(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xC4, 0xDA, 0xF0), 90));
        private static readonly Brush Skin = Frozen(new RadialGradientBrush(Color.FromRgb(0xFF, 0xB0, 0x4A), Color.FromRgb(0xD9, 0x5F, 0x0C)) { GradientOrigin = new Point(0.4, 0.3) });
        private static readonly Brush Candle = Frozen(new RadialGradientBrush(Color.FromRgb(0xFF, 0xF2, 0x9A), Color.FromRgb(0xFF, 0xB0, 0x20)));
        private static readonly Brush Halo = Frozen(new RadialGradientBrush(Color.FromArgb(0x90, 0xFF, 0x9A, 0x2A), Color.FromArgb(0, 0xFF, 0x9A, 0x2A)));

        /// <summary>Üst kenara asılı, sırayla yanan ışık dizisi.</summary>
        internal static void Lights(DrawingContext dc, double w, double top, double span, double sag, int perSpan, double k, double time, Palette colours)
        {
            int count = Math.Max(1, (int)Math.Round(w / span)), n = 0;
            span = w / count;
            for (int s = 0; s < count; s++)
            {
                double left = s * span;
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(new Point(left, top), false, false); c.QuadraticBezierTo(new Point(left + span / 2, top + sag * 2), new Point(left + span, top), true, true); }
                g.Freeze();
                dc.DrawGeometry(null, Wire, g);
                for (int i = 1; i <= perSpan; i++, n++)
                {
                    double t = i / (perSpan + 1.0), x = left + span * t, y = top + 4 * sag * t * (1 - t) + 5 * k;
                    dc.PushOpacity(0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(time * 1.8 + n % 4 * 1.57)));
                    dc.DrawEllipse(colours.Glows[n % 4], null, new Point(x, y), 12 * k, 12 * k);
                    dc.Pop();
                    dc.DrawEllipse(colours.Bulbs[n % 4], null, new Point(x, y), 3 * k, 4.4 * k);
                    dc.DrawRectangle(Socket, null, new Rect(x - 1.5 * k, y - 6.4 * k, 3 * k, 3 * k));
                    dc.DrawEllipse(Shine, null, new Point(x - k, y - 1.4 * k), 0.7 * k, 1.2 * k);
                }
            }
        }

        /// <summary>Çerçevenin üstünde birikmiş, aşağı doğru sarkan ince kar.</summary>
        internal static void SnowCap(DrawingContext dc, double w, double top, double k)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0, -3 * k), true, true);
                for (int i = 0; i <= 24; i++) c.LineTo(new Point(w * i / 24, -3 * k - Math.Abs(Math.Sin(w * i / 24 * 0.045)) * 2.4 * k), true, true);
                c.LineTo(new Point(w, top), true, true);
                double step = w / Math.Round(w / (13 * k));
                for (double x = w; x > 0.5; x -= step)
                {
                    double drop = top + (1.2 + 2.6 * Math.Abs(Math.Sin(x * 1.7 + 0.6))) * k;
                    c.BezierTo(new Point(x - step * 0.2, drop + 1.6 * k), new Point(x - step * 0.8, drop + 1.6 * k), new Point(x - step, top), true, true);
                }
            }
            g.Freeze();
            dc.DrawGeometry(Snow, null, g);
        }

        /// <summary>Köşedeki çoban püskülü.</summary>
        internal static void Holly(DrawingContext dc, Point at, double k)
        {
            foreach (var (angle, brush) in new[] { (155.0, LeafDark), (100.0, Leaf), (205.0, Leaf) })
            {
                dc.PushTransform(new MatrixTransform(Turn(angle, k, at)));
                dc.DrawGeometry(brush, null, LeafShape);
                dc.Pop();
            }
            foreach (var (x, y) in new[] { (-2.2, 0.4), (2.0, -0.6), (0.4, 3.0) })
            {
                var p = new Point(at.X + x * k, at.Y + y * k);
                dc.DrawEllipse(Berry, null, p, 2.5 * k, 2.5 * k);
                dc.DrawEllipse(Shine, null, new Point(p.X - 0.8 * k, p.Y - 0.9 * k), 0.7 * k, 0.7 * k);
            }
        }

        private static readonly Geometry LeafShape = Frozen(Geometry.Parse("M0,0 Q3,-5 5,-3.4 Q7,-7 9.6,-4 Q12,-6 13,-2.6 L17,0 L13,2.6 Q12,6 9.6,4 Q7,7 5,3.4 Q3,5 0,0 Z"));

        /// <summary>Sol üst köşede örümcek ağı.</summary>
        internal static void Web(DrawingContext dc, double size, double inset)
        {
            var o = new Point(inset, inset);
            Point At(double angle, double r) => new(o.X + Math.Cos(angle) * r, o.Y + Math.Sin(angle) * r);
            const int spokes = 5;
            for (int i = 0; i < spokes; i++) dc.DrawLine(Thread, o, At(Math.PI / 2 * i / (spokes - 1), size * (i % 2 == 0 ? 1 : 0.92)));
            var g = new StreamGeometry();
            using (var c = g.Open())
                foreach (double r in new[] { 0.32, 0.56, 0.8 })
                    for (int i = 0; i < spokes - 1; i++)
                    {
                        double a = Math.PI / 2 * i / (spokes - 1), b = Math.PI / 2 * (i + 1) / (spokes - 1);
                        c.BeginFigure(At(a, size * r), false, false);
                        c.QuadraticBezierTo(At((a + b) / 2, size * r * 0.8), At(b, size * r), true, true);
                    }
            g.Freeze();
            dc.DrawGeometry(null, Thread, g);
        }

        /// <summary>İçinde mum yanan bal kabağı.</summary>
        internal static void Pumpkin(DrawingContext dc, Point c, double r, double glow)
        {
            dc.PushOpacity(glow);
            dc.DrawEllipse(Halo, null, c, r * 2, r * 1.8);
            dc.Pop();
            dc.DrawRectangle(Stem, null, new Rect(c.X - r * 0.14, c.Y - r * 1.12, r * 0.3, r * 0.42));
            foreach (double x in new[] { -0.52, 0.52, -0.24, 0.24, 0 }) dc.DrawEllipse(Skin, Rib, new Point(c.X + x * r, c.Y), r * 0.5, r * 0.82);
            dc.PushTransform(new MatrixTransform(r, 0, 0, r, c.X, c.Y));
            dc.DrawGeometry(Face, null, FaceShape);
            dc.PushOpacity(glow);
            dc.DrawGeometry(Candle, null, FaceShape);
            dc.Pop();
            dc.Pop();
        }

        private static readonly Geometry FaceShape = Frozen(Geometry.Parse("M-0.55,-0.1 L-0.34,-0.44 L-0.12,-0.1 Z M0.55,-0.1 L0.34,-0.44 L0.12,-0.1 Z M-0.08,0.1 L0,-0.06 L0.08,0.1 Z M-0.6,0.18 L-0.34,0.28 L-0.24,0.2 L-0.12,0.32 L0.12,0.32 L0.24,0.2 L0.34,0.28 L0.6,0.18 Q0.42,0.62 0,0.62 Q-0.42,0.62 -0.6,0.18 Z"));

        /// <summary>İpte sallanan yılbaşı topu.</summary>
        internal static void Bauble(DrawingContext dc, Point hook, double rope, double r, Brush colour, double swing)
        {
            dc.PushTransform(new RotateTransform(swing, hook.X, hook.Y));
            dc.DrawLine(Thread, hook, new Point(hook.X, hook.Y + rope));
            var c = new Point(hook.X, hook.Y + rope + r);
            dc.DrawEllipse(colour, null, c, r, r);
            dc.DrawEllipse(Gloss, null, c, r, r);
            dc.DrawRectangle(Cap, null, new Rect(c.X - r * 0.28, c.Y - r * 1.16, r * 0.56, r * 0.28));
            dc.DrawEllipse(Shine, null, new Point(c.X - r * 0.36, c.Y - r * 0.4), r * 0.16, r * 0.24);
            dc.Pop();
        }

        private static readonly Brush Cap = Fill(0xFF, 0xE3C46A);
        private static readonly Brush Gloss = Frozen(new RadialGradientBrush(new GradientStopCollection { new(Color.FromArgb(0x70, 255, 255, 255), 0), new(Color.FromArgb(0, 255, 255, 255), 0.45), new(Color.FromArgb(0x80, 0, 0, 0), 1) }) { Center = new Point(0.4, 0.36), GradientOrigin = new Point(0.34, 0.3), RadiusX = 0.68, RadiusY = 0.68 });

        private static Matrix Turn(double angle, double k, Point at) { var m = Matrix.Identity; m.Scale(k, k); m.Rotate(angle); m.Translate(at.X, at.Y); return m; }
        private static Palette Make(params int[] rgb) => new(rgb.Select(c => Fill(0xFF, c)).ToArray(), rgb.Select(c => (Brush)Frozen(new RadialGradientBrush(Rgb(0xB0, c), Rgb(0, c)))).ToArray());
        private static Color Rgb(byte a, int c) => Color.FromArgb(a, (byte)(c >> 16), (byte)(c >> 8), (byte)c);
        private static Brush Fill(byte a, int c) => Frozen(new SolidColorBrush(Rgb(a, c)));
        private static Pen Line(byte a, int c, double width) => Frozen(new Pen(Fill(a, c), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
    }
}
