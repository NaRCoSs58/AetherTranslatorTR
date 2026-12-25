using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>Sıra, Ayarlar'daki listenin sırasıdır.</summary>
    internal enum SeasonTheme { Off, Auto, NewYear, Winter, Spring, Summer, Autumn }

    /// <summary>Mevsim teması: kar, yılbaşı ışıkları, çiçek yaprağı, güneş ya da sonbahar yaprağı. Pencere arkadayken ve oyun açıkken durur.</summary>
    internal sealed class SeasonField : FrameworkElement
    {
        private struct Flake { public double X, Y, Speed, Sway, Size, Phase, Spin, Alpha; public int Shape; }

        private static readonly Random Rng = new();
        private static event Action? ThemeChanged;
        private static SeasonTheme _theme = SeasonTheme.Auto;
        public static SeasonTheme Theme { get => _theme; set { if (_theme != value) { _theme = value; ThemeChanged?.Invoke(); } } }

        private readonly Func<bool> _allowed;
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        private Flake[] _flakes = Array.Empty<Flake>();
        private ImageSource[] _shapes = Array.Empty<ImageSource>();
        private SeasonTheme _shown;
        private double _time;

        public SeasonField(Func<bool> allowed)
        {
            _allowed = allowed;
            IsHitTestVisible = false;
            _timer.Tick += (_, _) => { if (_shown != SeasonTheme.Off && _allowed()) { Step(0.033); InvalidateVisual(); } };
            Loaded += (_, _) => { ThemeChanged += Build; Build(); _timer.Start(); };
            Unloaded += (_, _) => { ThemeChanged -= Build; _timer.Stop(); };
        }

        internal static SeasonTheme Resolve(SeasonTheme theme, DateTime day) => theme != SeasonTheme.Auto ? theme
            : day is { Month: 12, Day: >= 15 } or { Month: 1, Day: <= 7 } ? SeasonTheme.NewYear
            : day.Month switch { 12 or 1 or 2 => SeasonTheme.Winter, <= 5 => SeasonTheme.Spring, <= 8 => SeasonTheme.Summer, _ => SeasonTheme.Autumn };

        private void Build()
        {
            _shown = Resolve(Theme, DateTime.Now);
            bool snow = _shown is SeasonTheme.Winter or SeasonTheme.NewYear;
            _shapes = snow ? new[] { SoftSnow(), Crystal(false), Crystal(true) }
                : _shown == SeasonTheme.Spring ? new[] { Petal(0xFFF6BFD0), Petal(0xFFFFE3EA) }
                : _shown == SeasonTheme.Autumn ? new[] { Leaf(0xFFC8641E), Leaf(0xFFD99A2B), Leaf(0xFF9C3B1B) }
                : Array.Empty<ImageSource>();
            _flakes = new Flake[snow ? 110 : _shapes.Length > 0 ? 48 : 0];
            for (int i = 0; i < _flakes.Length; i++)
            {
                // Uzaktaki taneler küçük, soluk ve yavaştır; derinlik böyle oluşur.
                double depth = Rng.NextDouble();
                bool crystal = snow && i % 5 == 0;
                _flakes[i] = new Flake
                {
                    X = Rng.NextDouble(), Y = Rng.NextDouble(), Phase = Rng.NextDouble() * 6.3,
                    Speed = snow ? 0.03 + depth * 0.06 : 0.03 + depth * 0.035, Sway = snow ? 0.012 + depth * 0.014 : 0.04,
                    Size = crystal ? 11 + depth * 11 : snow ? 3 + depth * 6 : 13 + depth * 12,
                    Spin = (Rng.NextDouble() - 0.5) * (snow ? 30 : 90), Alpha = snow ? 0.35 + depth * 0.55 : 0.55 + depth * 0.35,
                    Shape = snow ? crystal ? 1 + i / 5 % 2 : 0 : i % _shapes.Length
                };
            }
            InvalidateVisual();
        }

        private void Step(double dt)
        {
            _time += dt;
            for (int i = 0; i < _flakes.Length; i++)
            {
                ref var f = ref _flakes[i];
                f.Y += f.Speed * dt;
                f.X += Math.Sin(_time * 0.8 + f.Phase) * f.Sway * dt + 0.004 * dt;
                if (f.Y > 1.03) { f.Y = -0.04; f.X = Rng.NextDouble(); }
                if (f.X > 1.02) f.X = -0.02;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (_shown == SeasonTheme.Off || w < 1 || h < 1) return;
            if (_shown == SeasonTheme.Summer) DrawSun(dc, w, h);
            foreach (var f in _flakes)
            {
                double x = f.X * w, y = f.Y * h;
                dc.PushOpacity(f.Alpha);
                dc.PushTransform(new RotateTransform(f.Phase * 57 + _time * f.Spin, x, y));
                dc.DrawImage(_shapes[f.Shape], new Rect(x - f.Size / 2, y - f.Size / 2, f.Size, f.Size));
                dc.Pop();
                dc.Pop();
            }
            if (_shown is SeasonTheme.Winter or SeasonTheme.NewYear) DrawDrift(dc, w, h);
            if (_shown == SeasonTheme.NewYear) DrawLights(dc, w);
        }

        /// <summary>Alt kenarda birikmiş kar.</summary>
        private void DrawDrift(DrawingContext dc, double w, double h)
        {
            if (_driftSize != new Size(w, h)) (_driftSize, _driftBack, _driftFront) = (new Size(w, h), Hill(w, h, 19, 0.0055, 2.1), Hill(w, h, 11, 0.008, 0));
            dc.DrawGeometry(DriftFar, null, _driftBack);
            dc.DrawGeometry(DriftBrush, Crest, _driftFront);
        }

        private Size _driftSize;
        private Geometry? _driftBack, _driftFront;
        private static Geometry Hill(double w, double h, double rise, double step, double shift)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(-4, h + 4), true, true);
                for (double x = -4; x <= w + 24; x += 12) c.LineTo(new Point(x, h - rise - Math.Sin(x * step + shift) * 6 - Math.Sin(x * 0.021 + 1.3 + shift) * 3), true, true);
                c.LineTo(new Point(w + 24, h + 4), true, true);
            }
            return Frozen(g);
        }

        private static readonly Brush DriftBrush = Frozen(new LinearGradientBrush(Color.FromArgb(0xD8, 0xF4, 0xF9, 0xFF), Color.FromArgb(0x90, 0xB9, 0xD2, 0xEA), 90));
        private static readonly Brush DriftFar = Frozen(new LinearGradientBrush(Color.FromArgb(0xB0, 0x9D, 0xB9, 0xDA), Color.FromArgb(0x90, 0x6F, 0x8F, 0xB8), 90));
        private static readonly Pen Crest = FrozenPen(Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF), 1.4);
        private static readonly Brush Socket = Frozen(new SolidColorBrush(Color.FromRgb(0x2A, 0x3A, 0x33))), Shine = Frozen(new SolidColorBrush(Color.FromArgb(0xD0, 255, 255, 255)));
        private static readonly Pen Wire = FrozenPen(Color.FromArgb(0xC0, 0x1E, 0x2C, 0x26), 1.6);
        private static readonly Color[] Bulbs = { Color.FromRgb(0xFF, 0x4B, 0x4B), Color.FromRgb(0xFF, 0xD0, 0x5A), Color.FromRgb(0x4F, 0xD8, 0x7A), Color.FromRgb(0x5A, 0xB4, 0xFF) };
        private static readonly Brush[] BulbBrushes = Array.ConvertAll(Bulbs, c => Frozen(new SolidColorBrush(c)));
        private static readonly Brush[] GlowBrushes = Array.ConvertAll(Bulbs, c => Frozen(new RadialGradientBrush(Color.FromArgb(0xB0, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B))));

        /// <summary>Üst kenara asılı, sırayla yanan yılbaşı ışıkları.</summary>
        private void DrawLights(DrawingContext dc, double w)
        {
            const double span = 150, sag = 20;
            int n = 0;
            for (double left = 0; left < w; left += span)
            {
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(new Point(left, 0), false, false); c.QuadraticBezierTo(new Point(left + span / 2, sag * 2), new Point(left + span, 0), true, true); }
                g.Freeze();
                dc.DrawGeometry(null, Wire, g);
                for (int i = 1; i <= 4; i++, n++)
                {
                    double t = i / 5.0, x = left + span * t, y = 4 * sag * t * (1 - t) + 5;
                    double lit = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(_time * 1.8 + n % 4 * 1.57));
                    dc.PushOpacity(lit);
                    dc.DrawEllipse(GlowBrushes[n % 4], null, new Point(x, y), 15, 15);
                    dc.DrawEllipse(BulbBrushes[n % 4], null, new Point(x, y), 3.4, 5);
                    dc.Pop();
                    dc.DrawRectangle(Socket, null, new Rect(x - 1.7, y - 7, 3.4, 3.2));
                    dc.DrawEllipse(Shine, null, new Point(x - 1.1, y - 1.6), 0.8, 1.4);
                }
            }
        }

        private static readonly Brush SunGlow = Frozen(new RadialGradientBrush(Color.FromArgb(0xD0, 0xFF, 0xD9, 0x7A), Color.FromArgb(0, 0xFF, 0xB3, 0x47)));
        private static readonly Brush Ray = Frozen(new LinearGradientBrush(Color.FromArgb(0x58, 0xFF, 0xE2, 0x9A), Color.FromArgb(0, 0xFF, 0xE2, 0x9A), 90));

        /// <summary>Sağ üstten gelen güneş ve ağır ağır dönen ışınlar.</summary>
        private void DrawSun(DrawingContext dc, double w, double h)
        {
            var sun = new Point(w * 0.86, -h * 0.04);
            double reach = Math.Max(w, h) * 1.2;
            for (int i = 0; i < 7; i++)
            {
                dc.PushTransform(new RotateTransform(12 + i * 16 + Math.Sin(_time * 0.12 + i) * 4, sun.X, sun.Y));
                var g = new StreamGeometry();
                using (var c = g.Open()) { c.BeginFigure(sun, true, true); c.LineTo(new Point(sun.X - reach * 0.045, sun.Y + reach), true, false); c.LineTo(new Point(sun.X + reach * 0.045, sun.Y + reach), true, false); }
                g.Freeze();
                dc.DrawGeometry(Ray, null, g);
                dc.Pop();
            }
            dc.DrawEllipse(SunGlow, null, sun, w * 0.34, w * 0.34);
        }

        private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
        private static Pen FrozenPen(Color c, double width) => Frozen(new Pen(new SolidColorBrush(c), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        private static Color Argb(uint c) => Color.FromArgb((byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c);

        // Şekiller bir kez resme çizilir; her karede yalnız kopyalanır.
        private static ImageSource Sprite(Action<DrawingContext> draw)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) draw(dc);
            var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            return Frozen(bitmap);
        }

        private static ImageSource SoftSnow() => Sprite(dc => dc.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new(Colors.White, 0), new(Color.FromArgb(0xD0, 0xF2, 0xF8, 0xFF), 0.45), new(Color.FromArgb(0, 0xE6, 0xF2, 0xFF), 1) }), null, new Point(32, 32), 31, 31));

        /// <summary>Altı kollu kar kristali.</summary>
        private static ImageSource Crystal(bool dense) => Sprite(dc =>
        {
            var pen = FrozenPen(Color.FromRgb(0xF4, 0xFA, 0xFF), 3.4);
            for (int i = 0; i < 6; i++)
            {
                dc.PushTransform(new RotateTransform(i * 60, 32, 32));
                dc.DrawLine(pen, new Point(32, 32), new Point(32, 4));
                foreach (double y in dense ? new[] { 10.0, 18, 25 } : new[] { 13.0 })
                {
                    double arm = dense ? 6 : 9;
                    dc.DrawLine(pen, new Point(32, y + arm * 0.7), new Point(32 - arm, y));
                    dc.DrawLine(pen, new Point(32, y + arm * 0.7), new Point(32 + arm, y));
                }
                dc.Pop();
            }
        });

        private static ImageSource Petal(uint colour) => Sprite(dc => dc.DrawGeometry(new LinearGradientBrush(Argb(colour), Argb(colour & 0xA0FFFFFF), 90), null, Geometry.Parse("M32,60 C6,42 10,14 26,6 L32,13 L38,6 C54,14 58,42 32,60 Z")));

        private static ImageSource Leaf(uint colour) => Sprite(dc =>
        {
            dc.DrawGeometry(new SolidColorBrush(Argb(colour)), null, Geometry.Parse("M32,2 L38,16 L50,11 L47,25 L61,28 L49,38 L52,47 L36,45 L32,50 L28,45 L12,47 L15,38 L3,28 L17,25 L14,11 L26,16 Z"));
            dc.DrawLine(FrozenPen(Argb(0xFF5E3414), 2.4), new Point(32, 14), new Point(32, 62));
        });
    }
}