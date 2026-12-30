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
    /// Kışın alt kenarda gezen kardan adam. Tıklanınca kaçar. Oyuncuya cin gibi tahminler sorar.
    /// Başlığı oyuna göre değişir. İlkbahar, yaz ve sonbaharda yerini oyunun küçük kahramanı alır (Snowman.Heroes.cs).
    /// </summary>
    internal sealed partial class Snowman : FrameworkElement
    {
        internal enum Mood { Walk, Rest, Flee, Wave, Fight }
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
        private double _x = -1, _target, _time, _moodTime, _until = 3;
        private int _facing = 1;
        private bool _drawn, _warm;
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
            if (_warm != Warm) { _warm = SnowmanTalk.Hero = Warm; _script.Clear(); _guess = null; _sayUntil = _time; _nextTalk = _time + 2; _hat = game; PickHero(); }
            if (_x < 0) { _x = MinX + (MaxX - MinX) * 0.82; _hat = game; PickHero(); _divine = game != AppVisualMode.Bethesda; Say(game == AppVisualMode.Bethesda ? SnowmanTalk.Greeting(NewYear, _said) : SnowmanTalk.Game(game, _said), 8); }
            else if (game != _hat) { _hat = game; PickHero(); _script.Clear(); _divine = game != AppVisualMode.Bethesda; if (_divine) Say(SnowmanTalk.Game(game, _said), 6); }
            else if (_next is { } n && !Talking && State != Mood.Flee) { _next = null; Say(n.Text, n.Seconds, n.Link); }
            else if (!Talking && State != Mood.Flee && _guess != null) { _guess = null; _script.Clear(); if (Rng.Next(2) == 0) Say(SnowmanTalk.Quiet(_said), 5); } // cevap gelmedi
            else if (!Talking && State != Mood.Flee && _script.Count > 0) { var s = _script.Dequeue(); Say(s.Text, s.Seconds, null, s.Guess); }
            else if (!Talking && State != Mood.Flee && _divine) { _divine = false; Divine(); }
            else if (_time > _nextTalk && State is Mood.Walk or Mood.Rest && (Rng.Next(2) == 0 || !Divine())) Say(SnowmanTalk.For(_hat, NewYear, _said), 8);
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
                default:
                    if (_moodTime <= _until) break;
                    if (State == Mood.Fight && Rng.Next(2) == 0) PickHero();
                    _target = MinX + Rng.NextDouble() * (MaxX - MinX);
                    Go(Mood.Walk, 0);
                    break;
            }
            _x = Math.Clamp(_x, MinX, MaxX);
        }

        private void Go(Mood mood, double seconds) => (State, _moodTime, _until) = (mood, 0, seconds);

        private string _said = string.Empty;
        private double _sayFrom, _sayUntil, _nextTalk;
        private readonly Queue<(string Text, double Seconds, SnowmanTalk.Guess? Guess)> _script = new();
        private SnowmanTalk.Guess? _guess;
        private bool _divine;
        private int _chain;
        private Rect _yes, _no;
        private FormattedText? _words;
        private Action? _link;
        private (string Text, double Seconds, Action? Link)? _next;
        /// <summary>Şimdiki söz bitince söylenir.</summary>
        internal void Next(string text, double seconds, Action? link) => _next = (text, seconds, link);
        private Rect _bubble;
        /// <param name="link">Doluysa balona tıklanınca çalışır.</param>
        internal void Say(string text, double seconds, Action? link = null, SnowmanTalk.Guess? guess = null)
        {
            _guess = guess;
            _link = link;
            double wide = Math.Max(_x - HalfWidth - _span.Left, _span.Right - _x - HalfWidth) - 40; // yandaki boşluk
            (_said, _sayFrom, _sayUntil, _nextTalk) = (text, _time, _time + seconds, _time + seconds + 40 + Rng.NextDouble() * 25);
            _words = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12, Ink, VisualTreeHelper.GetDpi(this).PixelsPerDip) { MaxTextWidth = Math.Clamp(wide, 90, 330), LineHeight = 15.5, MaxLineCount = 4, Trimming = TextTrimming.WordEllipsis };
        }

        /// <summary>Tıklanınca kaçar; kaçarken yakalanırsa durup güler.</summary>
        internal void Poke(double from)
        {
            _script.Clear();
            if (State == Mood.Flee) { Say(SnowmanTalk.Stop(_said), 4); Go(Mood.Wave, 3); return; }
            Say(SnowmanTalk.Chase(_said), 2.6);
            _facing = from <= _x ? 1 : -1;
            if (_facing > 0 && MaxX - _x < 80) _facing = -1; else if (_facing < 0 && _x - MinX < 80) _facing = 1;
            Go(Mood.Flee, 2.6);
        }

        /// <summary>Tahmine verilen cevap; ardından en çok iki tahmin daha gelir.</summary>
        internal void Answer(bool yes)
        {
            if (_guess is not { } g) return;
            bool more = ++_chain < 3 && SnowmanTalk.Next(_hat) is { } next && Queue(SnowmanTalk.Go(_said), 2.6, null) && Queue(next.Ask, 16, next);
            if (!more) { Queue(SnowmanTalk.Close(_said), 6, null); _chain = 0; }
            Say(yes ? g.Yes : g.No, 5);
            if (yes) Go(Mood.Wave, 2.4);
        }

        private bool Queue(string text, double seconds, SnowmanTalk.Guess? guess) { _script.Enqueue((text, seconds, guess)); return true; }

        /// <summary>Tahmini başlatır; söyleyecek yeni bir şey yoksa false.</summary>
        internal bool Divine()
        {
            if (SnowmanTalk.Working || SnowmanTalk.Next(_hat) is not { } g) return false;
            _chain = 0;
            Queue(SnowmanTalk.Open(_said), 3.4, null);
            return Queue(g.Ask, 16, g);
        }

        // Yalnız gövdesi tıklanır; altındaki düğmeler çalışmaya devam eder.
        protected override HitTestResult? HitTestCore(PointHitTestParameters p) =>
            _drawn && Talking && (_link != null && _bubble.Contains(p.HitPoint) || _guess != null && (_yes.Contains(p.HitPoint) || _no.Contains(p.HitPoint))) ? new PointHitTestResult(this, p.HitPoint) :
            Present && Fits && _allowed() && Math.Abs(p.HitPoint.X - _x) < HalfWidth - 2 && p.HitPoint.Y < Ground && p.HitPoint.Y > Ground - Height0 + 8 ? new PointHitTestResult(this, p.HitPoint) : null;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_link is { } open && Talking && _bubble.Contains(e.GetPosition(this))) { _sayUntil = _time; open(); return; }
            if (_guess != null && Talking && (_yes.Contains(e.GetPosition(this)) || _no.Contains(e.GetPosition(this)))) { Answer(_yes.Contains(e.GetPosition(this))); return; }
            Poke(e.GetPosition(this).X);
        }

        internal Point Center => new(_x, Ground - 38);
        internal Point YesButton => new(_yes.X + _yes.Width / 2, _yes.Y + _yes.Height / 2);
        internal string Said => _said;

        protected override void OnRender(DrawingContext dc)
        {
            _drawn = Present && _x >= 0 && Fits;
            if (!_drawn) return;
            if (Warm)
            {
                // Yaratık boş aralığın dışına, yazıların üstüne taşmaz.
                dc.PushClip(new RectangleGeometry(new Rect(_span.Left, 0, Math.Max(0, _span.Right - _span.Left), ActualHeight)));
                dc.PushTransform(new TranslateTransform(_x, Ground));
                dc.PushTransform(new ScaleTransform(Zoom, Zoom));
                DrawFoe(dc);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            dc.PushTransform(new TranslateTransform(_x, Ground));
            dc.PushTransform(new ScaleTransform(Zoom, Zoom));
            DrawBody(dc);
            dc.Pop();
            dc.Pop();
            if (_words != null && _time < _sayUntil) DrawBubble(dc, _words);
        }

        /// <summary>Konuşma balonu kardan adamın yanında, boş aralığın içinde durur; hiçbir yazının üstüne gelmez.</summary>
        private void DrawBubble(DrawingContext dc, FormattedText words)
        {
            double show = Math.Clamp(Math.Min((_time - _sayFrom) / 0.25, (_sayUntil - _time) / 0.35), 0, 1);
            double w = Math.Max(words.Width + 24, _guess == null ? 0 : 150), h = words.Height + 12 + (_guess == null ? 0 : 22), gap = HalfWidth + 12;
            bool onLeft = _x - _span.Left >= _span.Right - _x;
            double left = onLeft ? _x - gap - w : _x + gap;
            _bubble = _yes = _no = Rect.Empty;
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
            if (_guess != null)
            {
                _yes = new Rect(left + 12, top + h - 25, 58, 19);
                _no = new Rect(left + 76, top + h - 25, 58, 19);
                Choice(dc, _yes, "Evet", Colors.White, Ink);
                Choice(dc, _no, "Hayır", Color.FromRgb(0x1B, 0x2A, 0x3C), BubbleFill);
            }
            dc.Pop();
            dc.Pop();
        }
        private void Choice(DrawingContext dc, Rect box, string text, Color colour, Brush fill)
        {
            var t = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11.5, Solid(colour.R, colour.G, colour.B), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawRoundedRectangle(fill, BubbleEdge, box, 6, 6);
            dc.DrawText(t, new Point(box.X + (box.Width - t.Width) / 2, box.Y + (box.Height - t.Height) / 2));
        }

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
            Socket = Fade(Color.FromArgb(0x70, 0x5E, 0x7F, 0xA8), Color.FromArgb(0, 0x5E, 0x7F, 0xA8)), Glint = Solid(0x9C, 0xC4, 0xF0, 0xB0), Shadow = Fade(Color.FromArgb(0x90, 0, 0, 0), Color.FromArgb(0, 0, 0, 0));
        private static readonly Pen Lid = Line(Solid(0x1D, 0x24, 0x2E), 1.4);
    }
}