using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Kışın alt kenarda gezen kardan adam. Tıklanınca kaçar, kaçarken yakalanırsa dağılır, yeniden toplanıp el sallar.
    /// Başlığı oyuna göre değişir; bütün çizim bu dosyadadır, hiçbir oyunun karakteri ya da simgesi kullanılmaz.
    /// </summary>
    internal sealed class Snowman : FrameworkElement
    {
        internal enum Mood { Walk, Rest, Flee, Burst, Gather, Wave }
        private struct Shard { public double X, Y, Vx, Vy, Size, Spin; public bool Ice; }

        private const double Height0 = 78, HalfWidth = 24;
        private static readonly Random Rng = new();
        private readonly Func<bool> _allowed;
        private readonly Func<AppVisualMode> _game;
        private readonly double _floor, _left;
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        private readonly Shard[] _shards = new Shard[54];
        private double _x = -1, _target, _time, _moodTime, _until = 3;
        private int _facing = 1;
        private bool _drawn;
        private AppVisualMode _hat;

        internal Mood State { get; private set; } = Mood.Wave;

        /// <param name="floor">Ayakların alt kenardan yüksekliği.</param>
        /// <param name="left">Gezebileceği alanın sol sınırı.</param>
        public Snowman(Func<bool> allowed, Func<AppVisualMode> game, double floor, double left)
        {
            (_allowed, _game, _floor, _left) = (allowed, game, floor, left);
            Cursor = Cursors.Hand;
            _timer.Tick += (_, _) => Tick();
            Loaded += (_, _) => _timer.Start();
            Unloaded += (_, _) => _timer.Stop();
        }

        private static bool Winter => SeasonField.Resolve(SeasonField.Theme, DateTime.Now) is SeasonTheme.Winter or SeasonTheme.NewYear;
        private double Ground => ActualHeight - _floor;
        private double MinX => _left + HalfWidth + 6;
        private double MaxX => Math.Max(MinX + 1, ActualWidth - HalfWidth - 6);

        private void Tick()
        {
            if (!Winter) { if (_drawn) InvalidateVisual(); return; }
            if (!_allowed() || ActualWidth < 200) return;
            Step(0.033);
            InvalidateVisual();
        }

        internal void Step(double dt)
        {
            _time += dt;
            _moodTime += dt;
            _hat = _game();
            if (_x < 0) _x = MinX + (MaxX - MinX) * 0.82;
            switch (State)
            {
                case Mood.Walk:
                    _facing = _target > _x ? 1 : -1;
                    _x += _facing * 30 * dt;
                    if (Math.Abs(_target - _x) < 2) Go(Rng.Next(3) == 0 ? Mood.Wave : Mood.Rest, 1.6 + Rng.NextDouble() * 3);
                    break;
                case Mood.Flee:
                    _x += _facing * 330 * dt;
                    if (_x <= MinX) _facing = 1; else if (_x >= MaxX) _facing = -1;
                    if (_moodTime > _until) Go(Mood.Rest, 1.5);
                    break;
                case Mood.Burst:
                    for (int i = 0; i < _shards.Length; i++)
                    {
                        ref var s = ref _shards[i];
                        s.X += s.Vx * dt; s.Y += s.Vy * dt; s.Vy += 520 * dt;
                        if (s.Y > 0) { s.Y = 0; s.Vy *= -0.3; s.Vx *= 0.7; }
                    }
                    if (_moodTime > _until) Go(Mood.Gather, 0.9);
                    break;
                default:
                    if (_moodTime <= _until) break;
                    if (State == Mood.Gather) { Go(Mood.Wave, 3.2); break; }
                    _target = MinX + Rng.NextDouble() * (MaxX - MinX);
                    Go(Mood.Walk, 0);
                    break;
            }
            _x = Math.Clamp(_x, MinX, MaxX);
        }

        private void Go(Mood mood, double seconds) => (State, _moodTime, _until) = (mood, 0, seconds);

        /// <summary>İlk tıklama kaçırır, kaçarken tıklamak yakalar.</summary>
        internal void Poke(double from)
        {
            if (State is Mood.Burst or Mood.Gather) return;
            if (State != Mood.Flee)
            {
                _facing = from <= _x ? 1 : -1;
                if (_facing > 0 && MaxX - _x < 80) _facing = -1; else if (_facing < 0 && _x - MinX < 80) _facing = 1;
                Go(Mood.Flee, 3.2);
                return;
            }
            for (int i = 0; i < _shards.Length; i++)
            {
                double angle = Rng.NextDouble() * Math.PI * 2, speed = 70 + Rng.NextDouble() * 210;
                _shards[i] = new Shard { X = (Rng.NextDouble() - 0.5) * 24, Y = -8 - Rng.NextDouble() * 48, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed - 130, Size = 2 + Rng.NextDouble() * 5, Spin = Rng.NextDouble() * 360, Ice = i % 3 == 0 };
            }
            Go(Mood.Burst, 1.25);
        }

        // Yalnız gövdesi tıklanır; altındaki düğmeler çalışmaya devam eder.
        protected override HitTestResult? HitTestCore(PointHitTestParameters p) =>
            Winter && _allowed() && State is not (Mood.Burst or Mood.Gather) && Math.Abs(p.HitPoint.X - _x) < HalfWidth - 2 && p.HitPoint.Y < Ground && p.HitPoint.Y > Ground - Height0 + 8 ? new PointHitTestResult(this, p.HitPoint) : null;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Poke(e.GetPosition(this).X); e.Handled = true; }

        internal Point Center => new(_x, Ground - 30);

        protected override void OnRender(DrawingContext dc)
        {
            _drawn = Winter && _x >= 0;
            if (!_drawn) return;
            dc.PushTransform(new TranslateTransform(_x, Ground));
            if (State == Mood.Burst) DrawBurst(dc);
            else if (State == Mood.Gather) DrawGather(dc);
            else DrawBody(dc);
            dc.Pop();
        }

        private void DrawBody(DrawingContext dc)
        {
            bool flee = State == Mood.Flee, moving = flee || State == Mood.Walk;
            double hop = moving ? Math.Abs(Math.Sin(_time * (flee ? 13 : 5))) * (flee ? 9 : 3) : 0;
            double lean = flee ? _facing * 11 : moving ? Math.Sin(_time * 5) * 3 : State == Mood.Wave ? Math.Sin(_time * 4) * 2 : 0;
            dc.DrawEllipse(Shadow, null, new Point(0, -1), 19 - hop * 0.6, 3.6);
            dc.PushTransform(new TranslateTransform(0, -hop));
            dc.PushTransform(new RotateTransform(lean));

            double wave = State == Mood.Wave ? -48 + Math.Sin(_time * 11) * 20 : flee ? -28 + Math.Sin(_time * 22) * 24 : 14;
            Arm(dc, -1, flee ? -28 - Math.Sin(_time * 22) * 24 : 14);
            dc.DrawEllipse(Snow, Edge, new Point(0, -13), 17, 13.5);
            dc.DrawEllipse(Snow, Edge, new Point(0, -31), 12.5, 10.5);
            Arm(dc, 1, wave);
            foreach (double y in new[] { -34.0, -28 }) dc.DrawEllipse(Coal, null, new Point(0, y), 1.5, 1.5);
            dc.DrawEllipse(Snow, Edge, new Point(0, -48), 10.5, 9.8);

            var scarf = ScarfOf(_hat);
            dc.DrawRoundedRectangle(scarf, null, new Rect(-10, -41.5, 20, 4.6), 2.3, 2.3);
            dc.PushTransform(new RotateTransform(flee ? _facing * 40 : Math.Sin(_time * 2) * 5, 6, -39));
            dc.DrawRoundedRectangle(scarf, null, new Rect(4, -39, 4.8, 12), 1.6, 1.6);
            dc.Pop();

            DrawFace(dc, flee);
            DrawHat(dc, _hat);
            dc.Pop();
            dc.Pop();
        }

        private static void Arm(DrawingContext dc, int side, double angle)
        {
            dc.PushTransform(new RotateTransform(side * angle, side * 11, -33));
            dc.DrawLine(Twig, new Point(side * 11, -33), new Point(side * 25, -34));
            dc.DrawLine(Twig, new Point(side * 21, -33.8), new Point(side * 25, -38));
            dc.DrawLine(Twig, new Point(side * 21, -33.8), new Point(side * 25, -30));
            dc.Pop();
        }

        /// <summary>Gözleri fareyi izler, ara sıra kırpar.</summary>
        private void DrawFace(DrawingContext dc, bool flee)
        {
            var mouse = IsLoaded ? Mouse.GetPosition(this) : new Point(_x, Ground);
            Vector look = mouse - new Point(_x, Ground - 49);
            if (look.Length > 1) look.Normalize();
            bool blink = !flee && _time % 4.2 < 0.13;
            foreach (int side in new[] { -1, 1 })
            {
                var eye = new Point(side * 3.9 + look.X * 1.3, -50 + look.Y * 1.1);
                if (blink) { dc.DrawLine(Mouth, new Point(eye.X - 1.6, eye.Y), new Point(eye.X + 1.6, eye.Y)); continue; }
                dc.DrawEllipse(Coal, null, eye, flee ? 2.3 : 1.8, flee ? 2.6 : 2.1);
                dc.DrawEllipse(Brushes.White, null, new Point(eye.X + 0.6, eye.Y - 0.8), 0.6, 0.6);
            }
            foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Cheek, null, new Point(side * 6.6, -45.6), 1.9, 1.2);
            if (flee) dc.DrawEllipse(Coal, null, new Point(0, -42.8), 1.6, 1.9);
            else dc.DrawGeometry(null, Mouth, Smile);
            dc.PushTransform(new TranslateTransform(look.X, 0));
            dc.DrawGeometry(Carrot, null, Nose);
            dc.Pop();
        }

        /// <summary>Buz mavisi halka, kar ve buz parçaları; başlık havaya fırlar.</summary>
        private void DrawBurst(DrawingContext dc)
        {
            double t = _moodTime, k = Math.Min(1, t / 0.45), fade = Math.Clamp(1 - (t - 0.85) / 0.4, 0.25, 1);
            if (k < 1)
            {
                dc.PushOpacity(1 - k);
                dc.DrawEllipse(Flash, null, new Point(0, -30), 20 + k * 55, 20 + k * 55);
                dc.DrawEllipse(null, Ring, new Point(0, -26), 14 + k * 70, 8 + k * 34);
                dc.Pop();
            }
            DrawShards(dc, 0, fade);
            dc.PushTransform(new TranslateTransform(0, Math.Min(0, -150 * t + 190 * t * t) + Math.Min(52, 60 * t)));
            dc.PushTransform(new RotateTransform(t * 420 * _facing, 0, -60));
            DrawHat(dc, _hat);
            dc.Pop();
            dc.Pop();
        }

        /// <summary>Parçalar toplanır, gövde aşağıdan yukarı büyür.</summary>
        private void DrawGather(DrawingContext dc)
        {
            double k = Math.Clamp(_moodTime / 0.9, 0, 1), ease = 1 - Math.Pow(1 - k, 3);
            DrawShards(dc, ease, 1 - k);
            double grow = Math.Max(0.02, ease * (1 + 0.12 * Math.Sin(k * Math.PI)));
            dc.PushTransform(new ScaleTransform(grow, grow));
            DrawBody(dc);
            dc.Pop();
        }

        private void DrawShards(DrawingContext dc, double home, double opacity)
        {
            dc.PushOpacity(opacity);
            foreach (var s in _shards)
            {
                double x = s.X * (1 - home), y = s.Y * (1 - home) - 24 * home;
                if (!s.Ice) { dc.DrawEllipse(Snow, null, new Point(x, y), s.Size, s.Size); continue; }
                dc.PushTransform(new TranslateTransform(x, y));
                dc.PushTransform(new RotateTransform(s.Spin + _moodTime * 300));
                dc.PushTransform(new ScaleTransform(s.Size / 5, s.Size / 5));
                dc.DrawGeometry(Ice, null, Splinter);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            dc.Pop();
        }

        /// <summary>Fallout 76 çevrim içidir; başlığı takvimdeki etkinliğe göre değişir.</summary>
        internal static string HatOf(AppVisualMode game, DateTime day) => game switch
        {
            AppVisualMode.Skyrim => "boynuz",
            AppVisualMode.Fallout4 => "atom",
            AppVisualMode.FalloutNV => "kumarbaz",
            AppVisualMode.Fallout3 => "pilot",
            AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => "buyucu",
            AppVisualMode.Fallout76 when day.Month == 10 => "cadi",
            AppVisualMode.Fallout76 when day.Month != 12 && !(day.Month == 1 && day.Day <= 7) => "madenci",
            _ => "noel"
        };

        private static Brush ScarfOf(AppVisualMode game) => game switch
        {
            AppVisualMode.Skyrim => Steel, AppVisualMode.Fallout4 => Teal, AppVisualMode.FalloutNV => Red, AppVisualMode.Fallout3 => Olive,
            AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => Violet, AppVisualMode.Fallout76 => Gold, _ => Green
        };

        private static void DrawHat(DrawingContext dc, AppVisualMode game)
        {
            switch (HatOf(game, DateTime.Now))
            {
                case "boynuz":
                    dc.DrawGeometry(Horn, HornEdge, HornLeft);
                    dc.DrawGeometry(Horn, HornEdge, HornRight);
                    dc.DrawGeometry(Steel, Dark, Dome);
                    dc.DrawRoundedRectangle(Gold, null, new Rect(-11, -56.5, 22, 3.4), 1.4, 1.4);
                    dc.DrawRectangle(Gold, null, new Rect(-1.3, -67, 2.6, 11));
                    break;
                case "atom":
                    dc.DrawLine(Thin, new Point(0, -67), new Point(0, -73));
                    dc.DrawEllipse(Red, null, new Point(0, -74), 2.2, 2.2);
                    dc.DrawGeometry(Teal, Dark, Dome);
                    dc.DrawRoundedRectangle(Cream, null, new Rect(-11.5, -56.5, 23, 3.2), 1.6, 1.6);
                    for (int i = 0; i < 3; i++) { dc.PushTransform(new RotateTransform(i * 60, 0, -61.5)); dc.DrawEllipse(null, Orbit, new Point(0, -61.5), 5.4, 1.9); dc.Pop(); }
                    dc.DrawEllipse(Gold, null, new Point(0, -61.5), 1.3, 1.3);
                    break;
                case "kumarbaz":
                    dc.DrawEllipse(Leather, Dark, new Point(0, -56), 18, 3.6);
                    dc.DrawGeometry(Leather, Dark, Crown);
                    dc.DrawRectangle(Red, null, new Rect(-9.4, -60, 18.8, 2.8));
                    dc.PushTransform(new RotateTransform(16, 7, -63));
                    dc.DrawRoundedRectangle(Cream, null, new Rect(4, -69, 6.4, 9), 0.9, 0.9);
                    dc.DrawGeometry(Red, null, Diamond);
                    dc.Pop();
                    break;
                case "pilot":
                    dc.DrawGeometry(Leather, Dark, Dome);
                    dc.DrawRoundedRectangle(Leather, Dark, new Rect(-12, -57, 4.6, 10), 2, 2);
                    dc.DrawRoundedRectangle(Leather, Dark, new Rect(7.4, -57, 4.6, 10), 2, 2);
                    dc.DrawRectangle(Coal, null, new Rect(-10.5, -61, 21, 2.2));
                    foreach (int side in new[] { -1, 1 }) dc.DrawEllipse(Glass, Brass, new Point(side * 4.7, -60), 3.7, 3.2);
                    break;
                case "buyucu":
                case "cadi":
                {
                    bool witch = HatOf(game, DateTime.Now) == "cadi";
                    dc.DrawEllipse(witch ? Coal : Violet, Dark, new Point(0, -56), 16, 3.2);
                    dc.DrawGeometry(witch ? Coal : Violet, Dark, Cone);
                    dc.DrawRectangle(witch ? Carrot : Gold, null, new Rect(-8.6, -60, 17.2, 2.8));
                    foreach (var p in new[] { new Point(-2.5, -65), new Point(2.6, -69.5) }) dc.DrawEllipse(Gold, null, p, 1.1, 1.1);
                    break;
                }
                case "madenci":
                    dc.DrawGeometry(Gold, Dark, Dome);
                    dc.DrawEllipse(Gold, Dark, new Point(0, -55.5), 14, 2.4);
                    dc.DrawEllipse(Lamp, null, new Point(0, -61.5), 8, 8);
                    dc.DrawEllipse(Cream, Brass, new Point(0, -61.5), 3, 3);
                    break;
                default:
                    dc.DrawGeometry(Red, null, Cap);
                    dc.DrawRoundedRectangle(Brushes.White, null, new Rect(-11.5, -58, 23, 5), 2.5, 2.5);
                    dc.DrawEllipse(Brushes.White, null, new Point(12.5, -61.5), 3.2, 3.2);
                    break;
            }
        }

        private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
        private static Brush Solid(byte r, byte g, byte b, byte a = 255) => Frozen(new SolidColorBrush(Color.FromArgb(a, r, g, b)));
        private static Pen Line(Brush b, double width) => Frozen(new Pen(b, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        private static Geometry Shape(string path) => Frozen(Geometry.Parse(path).Clone());
        private static Brush Ball(Color inner, Color outer) => Frozen(new RadialGradientBrush(inner, outer) { GradientOrigin = new Point(0.35, 0.28), Center = new Point(0.45, 0.4), RadiusX = 0.68, RadiusY = 0.72 });

        private static readonly Brush Snow = Ball(Colors.White, Color.FromRgb(0xBC, 0xD2, 0xE8)), Steel = Ball(Color.FromRgb(0xB9, 0xC4, 0xCF), Color.FromRgb(0x4E, 0x5B, 0x69)),
            Teal = Ball(Color.FromRgb(0x5F, 0xC7, 0xC0), Color.FromRgb(0x1D, 0x6C, 0x74)), Violet = Ball(Color.FromRgb(0x8E, 0x6B, 0xC9), Color.FromRgb(0x3E, 0x27, 0x6E)),
            Leather = Ball(Color.FromRgb(0xA8, 0x74, 0x45), Color.FromRgb(0x55, 0x33, 0x1C)), Glass = Ball(Color.FromRgb(0xDD, 0xF6, 0xFF), Color.FromRgb(0x4A, 0x8F, 0xA8)),
            Red = Solid(0xCF, 0x32, 0x36), Green = Solid(0x2E, 0x8B, 0x57), Olive = Solid(0x7C, 0x84, 0x4A), Gold = Solid(0xE0, 0xAE, 0x45), Cream = Solid(0xF7, 0xEE, 0xD8), Horn = Solid(0xE9, 0xDD, 0xC2),
            Coal = Solid(0x1D, 0x24, 0x2E), Carrot = Solid(0xF0, 0x86, 0x2D), Cheek = Solid(0xF2, 0x9C, 0xA8, 0x90), Ice = Solid(0x9F, 0xDC, 0xFF, 0xE0), Shadow = Solid(0, 0, 0, 0x50),
            Flash = Frozen(new RadialGradientBrush(Color.FromArgb(0xE0, 0xD8, 0xF2, 0xFF), Color.FromArgb(0, 0x7F, 0xC8, 0xFF))), Lamp = Frozen(new RadialGradientBrush(Color.FromArgb(0xC0, 0xFF, 0xF2, 0xB0), Color.FromArgb(0, 0xFF, 0xE0, 0x80)));
        private static readonly Pen Edge = Line(Solid(0x7F, 0x9C, 0xBA, 0xA0), 0.7), Twig = Line(Solid(0x6B, 0x45, 0x28), 2), Mouth = Line(Coal, 1.1), Dark = Line(Solid(0x18, 0x1C, 0x24, 0xA0), 0.8),
            HornEdge = Line(Solid(0x8D, 0x79, 0x58), 0.8), Thin = Line(Cream, 1.2), Orbit = Line(Cream, 0.9), Brass = Line(Gold, 1.2), Ring = Line(Solid(0xB8, 0xE8, 0xFF), 3);
        private static readonly Geometry Smile = Shape("M-3.4,-43.6 Q0,-40.6 3.4,-43.6"), Nose = Shape("M-1.6,-48 L6.5,-46.2 L-1.2,-45 Z"), Dome = Shape("M-10.6,-54.5 C-10.6,-71 10.6,-71 10.6,-54.5 Z"),
            HornLeft = Shape("M-9,-57 C-18,-57 -21,-65 -18,-73 C-16,-66 -13,-63.5 -8,-63 Z"), HornRight = Shape("M9,-57 C18,-57 21,-65 18,-73 C16,-66 13,-63.5 8,-63 Z"),
            Crown = Shape("M-9.6,-56.5 L-8,-68 Q-4,-71 0,-67.5 Q4,-71 8,-68 L9.6,-56.5 Z"), Diamond = Shape("M7.2,-67.4 L9.2,-64.5 L7.2,-61.6 L5.2,-64.5 Z"),
            Cone = Shape("M-9,-56.5 L-1,-76 Q3,-77 5,-74 L3.5,-72 L9,-56.5 Z"), Cap = Shape("M-10.5,-55.5 C-9,-71 3,-74 9,-67 Q13,-65 12.6,-61.5 Q9.5,-63.5 8.5,-62 L10.5,-55.5 Z"), Splinter = Shape("M0,-7 L2.4,0 L0,7 L-2.4,0 Z");
    }
}