using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>İlk üçü Ayarlar'daki listenin sırasıdır. Mevsimler yalnız tarihi söyler, ekrana çizilmez.</summary>
    internal enum SeasonTheme { Off, Auto, NewYear, Winter, Spring, Summer, Autumn, Halloween }

    internal enum SeasonDecor { None, NewYear, Halloween }

    /// <summary>Özel gün süsleri: yılbaşında kar, ışık ve top; Cadılar Bayramı'nda yarasa, ağ ve bal kabağı. Başka gün boştur. Pencere arkadayken ve oyun açıkken durur.</summary>
    internal sealed class SeasonField : FrameworkElement
    {
        private struct Flake { public double X, Y, Speed, Sway, Size, Phase, Spin, Alpha; public int Shape; }

        private static readonly Random Rng = new();
        internal static event Action? ThemeChanged;
        private static SeasonTheme _theme = SeasonTheme.Auto;
        public static SeasonTheme Theme { get => _theme; set { if (_theme != value) { _theme = value; ThemeChanged?.Invoke(); } } }

        private readonly Func<bool> _allowed;
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        private Flake[] _flakes = Array.Empty<Flake>();
        private ImageSource[] _shapes = Array.Empty<ImageSource>();
        private SeasonDecor _shown;
        private double _time;

        public SeasonField(Func<bool> allowed)
        {
            _allowed = allowed;
            IsHitTestVisible = false;
            _timer.Tick += (_, _) => { if (_shown != SeasonDecor.None && _allowed()) { Step(0.033); InvalidateVisual(); } };
            Loaded += (_, _) => { ThemeChanged += Build; Build(); _timer.Start(); };
            Unloaded += (_, _) => { ThemeChanged -= Build; _timer.Stop(); };
        }

        internal static SeasonTheme Resolve(SeasonTheme theme, DateTime day) => theme == SeasonTheme.Halloween ? SeasonTheme.Autumn : theme != SeasonTheme.Auto ? theme
            : day is { Month: 12, Day: >= 15 } or { Month: 1, Day: 1 } ? SeasonTheme.NewYear
            : day.Month switch { 12 or 1 or 2 => SeasonTheme.Winter, <= 5 => SeasonTheme.Spring, <= 8 => SeasonTheme.Summer, _ => SeasonTheme.Autumn };

        /// <summary>Yalnız iki özel günün süsü vardır: yılbaşı (15 Aralık - 1 Ocak) ve Cadılar Bayramı (24 - 31 Ekim).</summary>
        internal static SeasonDecor DecorOn(SeasonTheme theme, DateTime day) =>
            theme == SeasonTheme.Halloween || theme == SeasonTheme.Auto && day is { Month: 10, Day: >= 24 } ? SeasonDecor.Halloween
            : Resolve(theme, day) == SeasonTheme.NewYear ? SeasonDecor.NewYear : SeasonDecor.None;
        internal static SeasonDecor Decor => DecorOn(Theme, DateTime.Now);

        private void Build()
        {
            _shown = Decor;
            bool snow = _shown == SeasonDecor.NewYear;
            _shapes = snow ? new[] { SoftSnow(), Crystal(false), Crystal(true) } : _shown == SeasonDecor.Halloween ? new[] { Bat(0), Bat(1) } : Array.Empty<ImageSource>();
            _flakes = new Flake[snow ? 110 : _shapes.Length > 0 ? 14 : 0];
            for (int i = 0; i < _flakes.Length; i++)
            {
                // Uzaktaki taneler küçük, soluk ve yavaştır; derinlik böyle oluşur.
                double depth = Rng.NextDouble();
                bool crystal = snow && i % 5 == 0;
                _flakes[i] = new Flake
                {
                    X = Rng.NextDouble(), Y = snow ? Rng.NextDouble() : 0.05 + Rng.NextDouble() * 0.75, Phase = Rng.NextDouble() * 6.3,
                    Speed = 0.03 + depth * 0.06, Sway = 0.012 + depth * 0.014,
                    Size = crystal ? 11 + depth * 11 : snow ? 3 + depth * 6 : 22 + depth * 30,
                    Spin = (Rng.NextDouble() - 0.5) * 30, Alpha = 0.35 + depth * 0.55,
                    Shape = crystal ? 1 + i / 5 % 2 : 0
                };
            }
            InvalidateVisual();
        }

        private void Step(double dt)
        {
            _time += dt;
            bool snow = _shown == SeasonDecor.NewYear;
            for (int i = 0; i < _flakes.Length; i++)
            {
                ref var f = ref _flakes[i];
                if (snow)
                {
                    f.Y += f.Speed * dt;
                    f.X += Math.Sin(_time * 0.8 + f.Phase) * f.Sway * dt + 0.004 * dt;
                    if (f.Y > 1.03) { f.Y = -0.04; f.X = Rng.NextDouble(); }
                }
                else { f.X += f.Speed * 0.8 * dt; f.Y += Math.Sin(_time * 1.1 + f.Phase) * 0.02 * dt; }
                if (f.X > 1.04) { f.X = -0.04; if (!snow) f.Y = 0.05 + Rng.NextDouble() * 0.75; }
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (_shown == SeasonDecor.None || w < 1 || h < 1) return;
            bool snow = _shown == SeasonDecor.NewYear;
            foreach (var f in _flakes)
            {
                double x = f.X * w, y = f.Y * h;
                dc.PushOpacity(f.Alpha);
                dc.PushTransform(new RotateTransform(snow ? f.Phase * 57 + _time * f.Spin : Math.Sin(_time * 1.3 + f.Phase) * 10, x, y));
                // Yarasa iki kareyle kanat çırpar.
                dc.DrawImage(_shapes[snow ? f.Shape : Math.Sin(_time * 11 + f.Phase) > 0 ? 0 : 1], new Rect(x - f.Size / 2, y - f.Size / 2, f.Size, f.Size));
                dc.Pop();
                dc.Pop();
            }
            if (snow) DrawDrift(dc, w, h);
            SeasonArt.Lights(dc, w, 0, 150, 20, 4, 1.15, _time, snow ? SeasonArt.Festive : SeasonArt.Spooky);
            if (snow)
            {
                int count = Math.Max(1, (int)Math.Round(w / 150));
                for (int i = 1; i < count; i++)
                    SeasonArt.Bauble(dc, new Point(w / count * i, 0), 9 + i % 3 * 7, 8.5, SeasonArt.Festive.Bulbs[i % 4], Math.Sin(_time * 0.9 + i * 1.3) * 5);
            }
            else
            {
                SeasonArt.Web(dc, 130, 0);
                dc.PushTransform(new ScaleTransform(-1, 1, w / 2, 0));
                SeasonArt.Web(dc, 130, 0);
                dc.Pop();
                double glow = 0.75 + 0.2 * Math.Sin(_time * 3) + 0.05 * Math.Sin(_time * 7.3);
                foreach (var (x, r) in new[] { (30.0, 24.0), (74.0, 16.0), (w - 32, 22.0), (w - 74, 15.0) }) SeasonArt.Pumpkin(dc, new Point(x, h - r * 0.84), r, glow);
            }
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

        /// <summary>Kanadı açık (0) ve inik (1) yarasa.</summary>
        private static ImageSource Bat(int wing) => Sprite(dc => dc.DrawGeometry(new SolidColorBrush(Argb(0xFF1A1024)), FrozenPen(Color.FromArgb(0x70, 0xC9, 0x9A, 0xFF), 1.2), Geometry.Parse(wing == 0
            ? "M32,26 L29,20 L28,26 C20,14 10,12 1,16 C7,20 7,26 7,31 C12,27 17,30 19,36 C23,32 28,35 32,44 C36,35 41,32 45,36 C47,30 52,27 57,31 C57,26 57,20 63,16 C54,12 44,14 36,26 L35,20 Z"
            : "M32,24 L29,18 L28,24 C21,20 13,24 6,42 C11,39 15,40 17,45 C20,39 24,38 26,41 C28,39 30,40 32,46 C34,40 36,39 38,41 C40,38 44,39 47,45 C49,40 53,39 58,42 C51,24 43,20 36,24 L35,18 Z")));
    }
}