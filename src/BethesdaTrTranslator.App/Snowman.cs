using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Kışın alt kenarda gezen kardan adam. Tıklanınca kaçar, kaçarken yakalanırsa dağılır, yeniden toplanıp el sallar.
    /// Başlığı oyuna göre değişir. İlkbahar, yaz ve sonbaharda yerini oyunun küçük kahramanı alır (Snowman.Heroes.cs).
    /// </summary>
    internal sealed partial class Snowman : FrameworkElement
    {
        internal enum Mood { Walk, Rest, Flee, Burst, Gather, Wave, Fight }
        private struct Shard { public double X, Y, Vx, Vy, Size, Spin; public bool Ice; }

        private const double HalfWidth = 32;
        private double Zoom => Math.Clamp((ActualHeight - _floor) / 107, 0.4, 1.0);
        private double Height0 => 98 * Zoom;
        private static readonly Random Rng = new();
        private readonly Func<bool> _allowed;
        private readonly Func<AppVisualMode> _game;
        private readonly double _floor;
        private readonly Func<(double Left, double Right)> _room;
        private (double Left, double Right) _span;
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        private readonly Shard[] _shards = new Shard[54];
        private double _x = -1, _target, _time, _moodTime, _until = 3;
        private int _facing = 1;
        private bool _drawn;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private double _last;
        private AppVisualMode _hat;

        internal Mood State { get; private set; } = Mood.Wave;

        /// <param name="floor">Ayakların alt kenardan yüksekliği.</param>
        /// <param name="room">Yazı ve düğme olmayan boş aralık; yalnız burada gezer, sığmıyorsa görünmez.</param>
        public Snowman(Func<bool> allowed, Func<AppVisualMode> game, double floor, Func<(double Left, double Right)> room)
        {
            (_allowed, _game, _floor, _room) = (allowed, game, floor, room);
            Cursor = Cursors.Hand;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            _timer.Tick += (_, _) => Tick();
            Loaded += (_, _) => _timer.Start();
            Unloaded += (_, _) => _timer.Stop();
        }

        private static bool NewYear => SeasonField.Resolve(SeasonField.Theme, DateTime.Now) == SeasonTheme.NewYear;
        // Otomatikte yılbaşından sonra görünmez; Ayarlar'dan Yılbaşı ya da Kış seçilince geri gelir.
        private static bool Winter => SeasonField.Theme == SeasonTheme.Auto ? DateTime.Now.Month == 12 || NewYear : NewYear || SeasonField.Theme == SeasonTheme.Winter;
        private static bool Warm => SeasonField.Resolve(SeasonField.Theme, DateTime.Now) is SeasonTheme.Spring or SeasonTheme.Summer or SeasonTheme.Autumn;
        private static bool Present => Winter || Warm;
        private double Ground => ActualHeight - _floor;
        private double MinX => _span.Left + HalfWidth + 6;
        private double MaxX => Math.Max(MinX + 1, _span.Right - HalfWidth - 6);
        private bool Fits => _span.Right - _span.Left > 2 * HalfWidth + 20;
        private bool Talking => _words != null && _time < _sayUntil;

        private void Tick()
        {
            if (!Present) { if (_drawn) InvalidateVisual(); return; }
            if (!_allowed() || ActualWidth < 200) return;
            _span = _room();
            if (!Fits) { if (_drawn) InvalidateVisual(); return; }
            // Bilgisayar yoğunken kareler seyrekleşse de hareketin hızı aynı kalır.
            double now = _clock.Elapsed.TotalSeconds, dt = Math.Clamp(now - _last, 0.01, 0.12);
            _last = now;
            Step(dt);
            InvalidateVisual();
        }

        internal void Step(double dt)
        {
            _time += dt;
            _moodTime += dt;
            var game = _game();
            if (SnowmanTalk.Hero != Warm) { SnowmanTalk.Hero = Warm; _sayUntil = _time; _nextTalk = _time + 2; PickHero(); }
            if (_x < 0) { _x = MinX + (MaxX - MinX) * 0.82; _hat = game; PickHero(); Say(game == AppVisualMode.Bethesda ? SnowmanTalk.Greeting(NewYear, _said) : SnowmanTalk.Game(game, _said), 8); }
            else if (game != _hat) { _hat = game; PickHero(); if (game != AppVisualMode.Bethesda && State is not (Mood.Burst or Mood.Gather)) Say(SnowmanTalk.Game(game, _said), 6); }
            else if (_next is { } n && !Talking && State is not (Mood.Burst or Mood.Gather or Mood.Flee)) { _next = null; Say(n.Text, n.Seconds, n.Link); }
            else if (_time > _nextTalk && State is Mood.Walk or Mood.Rest) Say(SnowmanTalk.For(_hat, NewYear, _said), 8);
            switch (State)
            {
                case Mood.Walk when Talking: break; // konuşurken durur, balon yanında kalır
                case Mood.Walk:
                    _facing = _target > _x ? 1 : -1;
                    _x += _facing * 30 * dt;
                    if (Math.Abs(_target - _x) < 2 && Warm && Rng.Next(3) == 0) { _facing = MaxX - _x > _x - MinX ? 1 : -1; Go(Mood.Fight, 3.6); }
                    else if (Math.Abs(_target - _x) < 2) Go(Rng.Next(3) == 0 ? Mood.Wave : Mood.Rest, 1.6 + Rng.NextDouble() * 3);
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
                    if (State == Mood.Gather) { PickHero(); Go(Mood.Wave, 3.2); Say(SnowmanTalk.Return(NewYear, _said), 5); break; }
                    _target = MinX + Rng.NextDouble() * (MaxX - MinX);
                    Go(Mood.Walk, 0);
                    break;
            }
            _x = Math.Clamp(_x, MinX, MaxX);
        }

        private void Go(Mood mood, double seconds) => (State, _moodTime, _until) = (mood, 0, seconds);

        private string _said = string.Empty;
        private double _sayFrom, _sayUntil, _nextTalk, _teased = -1;
        private FormattedText? _words;
        private Action? _link;
        private (string Text, double Seconds, Action? Link)? _next;
        /// <summary>Şimdiki söz bitince söylenir.</summary>
        internal void Next(string text, double seconds, Action? link) => _next = (text, seconds, link);
        private Rect _bubble;
        /// <param name="link">Doluysa balona tıklanınca çalışır.</param>
        internal void Say(string text, double seconds, Action? link = null)
        {
            _link = link;
            double wide = Math.Max(_x - HalfWidth - _span.Left, _span.Right - _x - HalfWidth) - 40; // yandaki boşluk
            (_said, _sayFrom, _sayUntil, _nextTalk) = (text, _time, _time + seconds, _time + seconds + 40 + Rng.NextDouble() * 25);
            _words = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, Ink, VisualTreeHelper.GetDpi(this).PixelsPerDip) { MaxTextWidth = Math.Clamp(wide, 90, 330), LineHeight = 15.5, MaxLineCount = 4, Trimming = TextTrimming.WordEllipsis };
        }

        /// <summary>İlk tıklama kaçırır; kaçarken ya da hemen ardından gelen ikinci tıklama dağıtır.</summary>
        internal void Poke(double from)
        {
            if (State is Mood.Burst or Mood.Gather) return;
            if (State != Mood.Flee && _time > _teased)
            {
                _teased = _time + 14;
                Say(SnowmanTalk.Chase(_said), 2.6);
                _facing = from <= _x ? 1 : -1;
                if (_facing > 0 && MaxX - _x < 80) _facing = -1; else if (_facing < 0 && _x - MinX < 80) _facing = 1;
                Go(Mood.Flee, 3.2);
                return;
            }
            for (int i = 0; i < _shards.Length; i++)
            {
                double angle = Rng.NextDouble() * Math.PI * 2, speed = 70 + Rng.NextDouble() * 210;
                _shards[i] = new Shard { X = (Rng.NextDouble() - 0.5) * 24, Y = -8 - Rng.NextDouble() * 66, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed - 130, Size = 2 + Rng.NextDouble() * 5, Spin = Rng.NextDouble() * 360, Ice = i % 3 == 0 };
            }
            _teased = -1;
            _sayUntil = _time;
            _party = NewYear;
            if (_party) LaunchFireworks();
            Go(Mood.Burst, _party ? 2.7 : 1.25);
        }

        // Yalnız gövdesi tıklanır; altındaki düğmeler çalışmaya devam eder.
        protected override HitTestResult? HitTestCore(PointHitTestParameters p) =>
            _drawn && _link != null && Talking && _bubble.Contains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) :
            Present && Fits && _allowed() && State is not (Mood.Burst or Mood.Gather) && Math.Abs(p.HitPoint.X - _x) < HalfWidth - 2 && p.HitPoint.Y < Ground && p.HitPoint.Y > Ground - Height0 + 8 ? new PointHitTestResult(this, p.HitPoint) : null;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_link is { } open && Talking && _bubble.Contains(e.GetPosition(this))) { _sayUntil = _time; open(); return; }
            Poke(e.GetPosition(this).X);
        }

        internal Point Center => new(_x, Ground - 38);

        protected override void OnRender(DrawingContext dc)
        {
            _drawn = Present && _x >= 0 && Fits;
            if (!_drawn) return;
            // Yaratık boş aralığın dışına, yazıların üstüne taşmaz.
            dc.PushClip(new RectangleGeometry(new Rect(_span.Left, 0, Math.Max(0, _span.Right - _span.Left), ActualHeight)));
            dc.PushTransform(new TranslateTransform(_x, Ground));
            dc.PushTransform(new ScaleTransform(Zoom, Zoom));
            if (Warm) DrawFoe(dc);
            dc.Pop();
            dc.Pop();
            dc.Pop();
            dc.PushTransform(new TranslateTransform(_x, Ground));
            dc.PushTransform(new ScaleTransform(Zoom, Zoom));
            if (State == Mood.Burst) DrawBurst(dc);
            else if (State == Mood.Gather) DrawGather(dc);
            else DrawBody(dc);
            dc.Pop();
            dc.Pop();
            if (State == Mood.Burst && _party) DrawFireworks(dc);
            if (_words != null && _time < _sayUntil) DrawBubble(dc, _words);
        }

        /// <summary>Konuşma balonu kardan adamın yanında, boş aralığın içinde durur; hiçbir yazının üstüne gelmez.</summary>
        private void DrawBubble(DrawingContext dc, FormattedText words)
        {
            double show = Math.Clamp(Math.Min((_time - _sayFrom) / 0.25, (_sayUntil - _time) / 0.35), 0, 1);
            double w = words.Width + 24, h = words.Height + 12, gap = HalfWidth + 12;
            bool onLeft = _x - _span.Left >= _span.Right - _x;
            double left = onLeft ? _x - gap - w : _x + gap;
            if (left < _span.Left || left + w > _span.Right) return; // kaçarken yer kalmayabilir
            double top = Math.Clamp(Ground - 58 * Zoom - h / 2, 0, Math.Max(0, ActualHeight - h)), mouth = Ground - 54 * Zoom, edge = onLeft ? left + w : left, way = onLeft ? 1 : -1;
            _bubble = new Rect(left, top, w, h);
            var tail = new StreamGeometry();
            using (var c = tail.Open()) { c.BeginFigure(new Point(edge - way, mouth - 6), true, true); c.LineTo(new Point(edge - way, mouth + 6), true, true); c.LineTo(new Point(edge + way * 9, mouth), true, true); }
            tail.Freeze();
            var bubble = Geometry.Combine(new RectangleGeometry(_bubble, 9, 9), tail, GeometryCombineMode.Union, null);
            dc.PushOpacity(show);
            dc.PushTransform(new TranslateTransform((1 - show) * 8 * way, 0));
            dc.PushTransform(new TranslateTransform(1, 2));
            dc.DrawGeometry(BubbleShadow, null, bubble);
            dc.Pop();
            dc.DrawGeometry(BubbleFill, BubbleEdge, bubble);
            dc.DrawText(words, new Point(left + 12, top + 6));
            dc.Pop();
            dc.Pop();
        }
        private struct Rocket { public double X, Y, Delay, Reach, Turn; public int Colour; }
        private readonly Rocket[] _rockets = new Rocket[6];
        private bool _party;
        private void LaunchFireworks()
        {
            for (int i = 0; i < _rockets.Length; i++)
            {
                double x = Math.Clamp((Rng.NextDouble() - 0.5) * 460, MinX - _x + 60, MaxX - _x - 60);
                _rockets[i] = new Rocket { X = x, Y = -190 - Rng.NextDouble() * Math.Max(60, Math.Min(260, Ground - 330)), Delay = i * 0.17, Reach = 62 + Rng.NextDouble() * 44, Turn = Rng.NextDouble() * 6.3, Colour = (i + Rng.Next(2)) % Sparks.Length };
            }
        }

        /// <summary>Yalnız yılbaşında: yükselen fişekler, çift halkalı ve ışıltılı patlamalar.</summary>
        private void DrawFireworks(DrawingContext dc)
        {
            dc.PushTransform(new TranslateTransform(_x, Ground));
            foreach (var r in _rockets)
            {
                double t = _moodTime - r.Delay;
                if (t < 0) continue;
                if (t < 0.4)
                {
                    double k = 1 - Math.Pow(1 - t / 0.4, 2), y = -40 + (r.Y + 40) * k, x = r.X * k;
                    for (int i = 0; i < 6; i++) { dc.PushOpacity(1 - i / 6.0); dc.DrawEllipse(Sparks[r.Colour], null, new Point(x - r.X * i * 0.012, y + i * 7), 2.4 - i * 0.3, 2.4 - i * 0.3); dc.Pop(); }
                    continue;
                }
                double age = (t - 0.4) / 1.25;
                if (age >= 1) continue;
                double grow = 1 - Math.Exp(-4.2 * age), drop = 46 * age * age, fade = age < 0.55 ? 1 : (1 - age) / 0.45;
                if (age < 0.18) { dc.PushOpacity(1 - age / 0.18); dc.DrawEllipse(Glows[r.Colour], null, new Point(r.X, r.Y), 70, 70); dc.Pop(); }
                for (int i = 0; i < 30; i++)
                {
                    bool inner = i >= 20;
                    double angle = r.Turn + (inner ? (i - 20) * Math.PI / 5 : i * Math.PI / 10), reach = r.Reach * (inner ? 0.52 : 0.92 + 0.08 * Math.Sin(i * 5.1)) * grow;
                    double sin = Math.Sin(angle), cos = Math.Cos(angle), x = r.X + cos * reach, y = r.Y + sin * reach + drop;
                    dc.PushOpacity(fade * (age > 0.4 ? 0.55 + 0.45 * Math.Sin(_time * 34 + i * 2.3) : 1));
                    int colour = inner ? (r.Colour + 1) % Sparks.Length : r.Colour;
                    dc.DrawLine(Trails[colour], new Point(x, y), new Point(x - cos * 11 * (1 - age), y - sin * 11 * (1 - age) - 5 * age));
                    dc.DrawEllipse(Glows[colour], null, new Point(x, y), 7, 7);
                    dc.DrawEllipse(Brushes.White, null, new Point(x, y), 1.3, 1.3);
                    dc.Pop();
                }
            }
            dc.Pop();
        }

        private static readonly Color[] Party = { Color.FromRgb(0xFF, 0x5A, 0x5F), Color.FromRgb(0xFF, 0xD1, 0x5C), Color.FromRgb(0x58, 0xE0, 0x8E), Color.FromRgb(0x5C, 0xBE, 0xFF), Color.FromRgb(0xC9, 0x85, 0xFF) };
        private static readonly Brush[] Sparks = Array.ConvertAll(Party, c => Solid(c.R, c.G, c.B)), Glows = Array.ConvertAll(Party, c => Fade(Color.FromArgb(0xD0, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B)));
        private static readonly Pen[] Trails = Array.ConvertAll(Party, c => Line(Solid(c.R, c.G, c.B, 0xD0), 1.7));
        private static readonly Brush Ink = Solid(0x1B, 0x2A, 0x3C), BubbleFill = Frozen(new LinearGradientBrush(Colors.White, Color.FromRgb(0xDF, 0xEC, 0xF9), 90)), BubbleShadow = Solid(0, 0, 0, 0x48);
        private static readonly Pen BubbleEdge = Line(Solid(0x8F, 0xB4, 0xDB), 1.2);

        private void DrawBody(DrawingContext dc)
        {
            if (Warm) { DrawHero(dc); return; }
            bool flee = State == Mood.Flee, moving = flee || State == Mood.Walk && !Talking;
            double hop = moving ? Math.Abs(Math.Sin(_time * (flee ? 13 : 5))) * (flee ? 11 : 3.5) : 0;
            double lean = flee ? _facing * 10 : moving ? Math.Sin(_time * 5) * 3 : State == Mood.Wave ? Math.Sin(_time * 4) * 2 : 0;
            // Nefes: gövde duruyorken belli belirsiz esner.
            double breath = moving ? 0 : Math.Sin(_time * 2.2) * 0.008;
            string style = HatOf(_hat, DateTime.Now);
            dc.DrawEllipse(Shadow, null, new Point(0, -1), 24 - hop * 0.8, 4.6);
            dc.PushTransform(new TranslateTransform(0, -hop));
            dc.PushTransform(new RotateTransform(lean));
            dc.PushTransform(new ScaleTransform(1 - breath, 1 + breath));

            double wave = State == Mood.Wave ? -52 + Math.Sin(_time * 10) * 18 : flee ? -34 + Math.Sin(_time * 22) * 22 : 24 + Math.Sin(_time * 2.2) * 2;
            Arm(dc, style, -1, flee ? -34 - Math.Sin(_time * 22) * 22 : 24 - Math.Sin(_time * 2.2) * 2);
            Part(dc, "govde", -23, 52, 46, 54);
            Arm(dc, style, 1, wave);
            dc.PushTransform(new RotateTransform(State == Mood.Wave ? Math.Sin(_time * 3) * 4 : 0, 0, -48));
            Part(dc, "bas_" + style, -29, 107, 58, 63);
            DrawFace(dc, flee);
            dc.Pop();
            Part(dc, "atki_" + style, -20, 56, 40, 18);
            dc.PushTransform(new TranslateTransform(8, -44.5));
            dc.PushTransform(new RotateTransform(flee ? _facing * 48 + Math.Sin(_time * 18) * 8 : Math.Sin(_time * 1.7) * 4 - lean));
            Part(dc, "uc_" + style, -7, 2, 16, 30);
            dc.Pop();
            dc.Pop();

            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private static void Arm(DrawingContext dc, string style, int side, double angle)
        {
            dc.PushTransform(new TranslateTransform(side * 12.5, -37));
            dc.PushTransform(new ScaleTransform(side, 1));
            dc.PushTransform(new RotateTransform(angle));
            Part(dc, "kol_" + style, -5, 10, 34, 17);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        /// <summary>Gözleri fareyi izler, ara sıra kırpar.</summary>
        private void DrawFace(DrawingContext dc, bool flee)
        {
            var mouse = IsLoaded ? Mouse.GetPosition(this) : new Point(_x, Ground);
            Vector look = mouse - new Point(_x, Ground - 66 * Zoom);
            if (look.Length > 1) look *= Math.Min(1, look.Length / 90) / look.Length;
            bool blink = !flee && _time % 4.2 < 0.13;
            foreach (int side in new[] { -1, 1 })
            {
                var eye = new Point(side * 6 + look.X * 1.5, -66.5 + look.Y * 1.3);
                if (blink) { dc.DrawLine(Lid, new Point(eye.X - 2.4, eye.Y), new Point(eye.X + 2.4, eye.Y)); continue; }
                double r = flee ? 3.4 : 2.8;
                dc.DrawEllipse(Socket, null, new Point(eye.X, eye.Y + 0.5), r + 1.2, r + 1.5);
                dc.DrawEllipse(Coal, null, eye, r, r * 1.16);
                dc.DrawEllipse(Brushes.White, null, new Point(eye.X - 0.9, eye.Y - 1.2), 0.95, 0.95);
                dc.DrawEllipse(Glint, null, new Point(eye.X + 0.9, eye.Y + 1.3), 0.6, 0.6);
            }
            if (flee) { dc.DrawEllipse(Coal, null, new Point(0, -54.6), 2.2, 2.6); return; }
            for (int i = -2; i <= 2; i++) dc.DrawEllipse(Coal, null, new Point(i * 2.7, -53.6 - i * i * 0.75), 1.15, 1.05);
        }

        /// <summary>Buz mavisi halka, kar ve buz parçaları; başlık havaya fırlar.</summary>
        private void DrawBurst(DrawingContext dc)
        {
            double t = _moodTime, k = Math.Min(1, t / 0.45), fade = Math.Clamp(1 - (t - 0.85) / 0.4, 0.25, 1);
            if (k < 1)
            {
                dc.PushOpacity(1 - k);
                dc.DrawEllipse(Warm ? Puff : Flash, null, new Point(0, -40), 26 + k * 70, 26 + k * 70);
                dc.DrawEllipse(null, Ring, new Point(0, -34), 18 + k * 90, 10 + k * 42);
                dc.Pop();
            }
            DrawShards(dc, 0, fade);
            if (Warm) return;
            dc.PushTransform(new TranslateTransform(0, Math.Min(-6, -76 - 190 * t + 210 * t * t)));
            dc.PushTransform(new RotateTransform(Math.Min(360, t * 380) * _facing, 0, -8));
            Part(dc, "sapka_" + HatOf(_hat, DateTime.Now), -29, 30, 58, 46);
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
                double size = s.Size * (s.Ice ? 0.13 : 0.16);
                dc.PushTransform(new TranslateTransform(s.X * (1 - home), s.Y * (1 - home) - 30 * home));
                dc.PushTransform(new RotateTransform(s.Spin + (s.Y < 0 ? _moodTime * 300 : 0)));
                dc.PushTransform(new ScaleTransform(size, size));
                if (Warm) dc.DrawEllipse(s.Ice ? C(_hero.Trim) : Puff, null, new Point(0, 0), 9, 9); else if (s.Ice) Part(dc, "buz", -7, 11, 14, 22); else Part(dc, "kar", -10, 10, 20, 20);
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
            AppVisualMode.OblivionClassic => "kizil",
            AppVisualMode.OblivionRemastered => "buyucu",
            AppVisualMode.Fallout76 when day.Month == 10 => "cadi",
            AppVisualMode.Fallout76 when day.Month == 12 || day.Month == 1 && day.Day <= 7 => "noel",
            AppVisualMode.Fallout76 => "madenci",
            _ => "silindir"
        };

        // Parçalar tools\KardanCizim ile çizilir; ilk gerektiğinde bir kez açılır.
        private static readonly Dictionary<string, ImageSource> Sprites = new();
        private static void Part(DrawingContext dc, string name, double left, double top, double width, double height)
        {
            if (!Sprites.TryGetValue(name, out var image))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri($"pack://application:,,,/Assets/Snowman/{name}.png");
                bitmap.EndInit();
                Sprites[name] = image = Frozen(bitmap);
            }
            dc.DrawImage(image, new Rect(left, -top, width, height));
        }

        private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
        private static Brush Solid(byte r, byte g, byte b, byte a = 255) => Frozen(new SolidColorBrush(Color.FromArgb(a, r, g, b)));
        private static Pen Line(Brush b, double width) => Frozen(new Pen(b, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });
        private static Brush Fade(Color inner, Color outer) => Frozen(new RadialGradientBrush(inner, outer));

        private static readonly Brush Coal = Frozen(new RadialGradientBrush(Color.FromRgb(0x3A, 0x42, 0x52), Color.FromRgb(0x0C, 0x0F, 0x15)) { GradientOrigin = new Point(0.35, 0.3) }),
            Socket = Fade(Color.FromArgb(0x70, 0x5E, 0x7F, 0xA8), Color.FromArgb(0, 0x5E, 0x7F, 0xA8)), Glint = Solid(0x9C, 0xC4, 0xF0, 0xB0), Shadow = Fade(Color.FromArgb(0x90, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)),
            Flash = Fade(Color.FromArgb(0xE0, 0xD8, 0xF2, 0xFF), Color.FromArgb(0, 0x7F, 0xC8, 0xFF));
        private static readonly Pen Lid = Line(Solid(0x1D, 0x24, 0x2E), 1.4), Ring = Line(Solid(0xB8, 0xE8, 0xFF), 3);
    }
}