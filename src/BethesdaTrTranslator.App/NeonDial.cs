using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Neon tarama çarkı: dişli halka, ilerleme halkası, dönen kuyruklu ışık ve ters dönen iç halka. Her katman bir kez çizilir,
    /// yalnız döndürülür; böylece tarama sırasında bile işlemciyi yormaz.
    /// </summary>
    internal sealed class NeonDial : Grid
    {
        private const double Side = 300, Centre = Side / 2;
        private readonly Layer _gear, _track, _progress, _comet, _inner;
        private Color _colour = Color.FromRgb(0xE2, 0xE8, 0xF0);
        private bool _spinning;

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(NeonDial), new PropertyMetadata(0.0, (d, _) => ((NeonDial)d)._progress.InvalidateVisual()));
        /// <summary>0-100 arası ilerleme.</summary>
        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

        public NeonDial()
        {
            Width = Height = Side;
            IsHitTestVisible = false;
            _gear = new Layer(DrawGear);
            _track = new Layer(DrawTrack);
            _progress = new Layer(DrawProgress);
            _comet = new Layer(DrawComet) { Opacity = 0 };
            _inner = new Layer(DrawInner);
            foreach (var layer in new[] { _gear, _track, _progress, _comet, _inner })
            {
                if (layer != _progress) layer.CacheMode = new BitmapCache(1.5);
                Children.Add(layer);
            }
            IsVisibleChanged += (_, _) => Animate();
        }

        public void SetColour(Color colour)
        {
            _colour = colour;
            foreach (Layer layer in Children) layer.InvalidateVisual();
        }

        public void To(double percent) => BeginAnimation(ValueProperty, new DoubleAnimation(percent, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        /// <summary>Tarama sırasında hızlı döner; beklerken dişli çok yavaş döner.</summary>
        public void Spin(bool on)
        {
            _spinning = on;
            _comet.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(350)));
            Animate();
        }

        private void Animate()
        {
            Turn(_gear, _spinning ? 7 : 60, true);
            Turn(_comet, 1.3, _spinning);
            Turn(_inner, _spinning ? -4 : -45, true);
        }

        private void Turn(Layer layer, double seconds, bool on)
        {
            double from = layer.Turn.Angle;
            if (!on || !IsVisible) { layer.Turn.BeginAnimation(RotateTransform.AngleProperty, null); layer.Turn.Angle = from % 360; return; }
            var spin = new DoubleAnimation(from, from + (seconds > 0 ? 360 : -360), TimeSpan.FromSeconds(Math.Abs(seconds))) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(spin, _spinning ? 60 : 20);
            layer.Turn.BeginAnimation(RotateTransform.AngleProperty, spin);
        }

        // ---- Çizim ----
        private static Point At(double angle, double radius) => new(Centre + radius * Math.Sin(angle * Math.PI / 180), Centre - radius * Math.Cos(angle * Math.PI / 180));
        private Pen Line(double width, byte alpha, bool round = false)
        {
            var brush = new SolidColorBrush(Color.FromArgb(alpha, _colour.R, _colour.G, _colour.B));
            var cap = round ? PenLineCap.Round : PenLineCap.Flat;
            var pen = new Pen(brush, width) { StartLineCap = cap, EndLineCap = cap };
            pen.Freeze();
            return pen;
        }

        private static Geometry Arc(double from, double sweep, double radius)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(At(from, radius), false, false);
                c.ArcTo(At(from + sweep, radius), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            return g;
        }

        private void DrawGear(DrawingContext d)
        {
            const int teeth = 24;
            var g = new StreamGeometry();
            using (var c = g.Open())
                for (int i = 0; i < teeth; i++)
                {
                    double a = i * 360.0 / teeth, w = 360.0 / teeth;
                    if (i == 0) c.BeginFigure(At(a, 132), true, true); else c.LineTo(At(a, 132), true, true);
                    c.LineTo(At(a + w * 0.12, 143), true, true);
                    c.LineTo(At(a + w * 0.44, 143), true, true);
                    c.LineTo(At(a + w * 0.56, 132), true, true);
                }
            g.Freeze();
            var body = new CombinedGeometry(GeometryCombineMode.Exclude, g, new EllipseGeometry(new Point(Centre, Centre), 126, 126));
            d.DrawGeometry(null, Line(7, 0x22), body);
            d.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x38, _colour.R, _colour.G, _colour.B)), Line(1.4, 0xC0), body);
        }

        private void DrawTrack(DrawingContext d)
        {
            var glow = new RadialGradientBrush();
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0x50, _colour.R, _colour.G, _colour.B), 0));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0x16, _colour.R, _colour.G, _colour.B), 0.62));
            glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, _colour.R, _colour.G, _colour.B), 1));
            d.DrawEllipse(glow, null, new Point(Centre, Centre), 148, 148);
            d.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xE6, 0x08, 0x0B, 0x12)), null, new Point(Centre, Centre), 118, 118);
            var off = Line(11, 0x2C);
            for (int i = 0; i < 60; i++) d.DrawGeometry(null, off, Arc(i * 6 + 1, 4, 110));
        }

        private void DrawProgress(DrawingContext d)
        {
            int lit = (int)Math.Round(Math.Clamp(Value, 0, 100) * 0.6);
            if (lit == 0) return;
            double sweep = lit == 60 ? 359.9 : lit * 6 - 2;
            foreach (var (width, alpha) in new[] { (26.0, (byte)0x16), (19.0, (byte)0x30) }) d.DrawGeometry(null, Line(width, alpha), Arc(1, sweep, 110));
            var on = Line(11, 0xFF);
            for (int i = 0; i < lit; i++) d.DrawGeometry(null, on, Arc(i * 6 + 1, 4, 110));
        }

        private void DrawComet(DrawingContext d)
        {
            const int steps = 36;
            for (int i = 0; i < steps; i++)
            {
                double part = (i + 1) / (double)steps, from = -130 + i * 130.0 / steps;
                d.DrawGeometry(null, Line(16 * part + 2, (byte)(0x34 * part)), Arc(from, 130.0 / steps + 0.3, 122));
                byte Lift(byte c) => (byte)(c + (255 - c) * 0.75 * part); // kuyruk başa doğru beyazlaşır, dişliden ayrılır
                var light = new Pen(new SolidColorBrush(Color.FromArgb((byte)(0xFF * part), Lift(_colour.R), Lift(_colour.G), Lift(_colour.B))), 2 + 3 * part);
                d.DrawGeometry(null, light, Arc(from, 130.0 / steps + 0.3, 122));
            }
            var head = At(0, 122);
            d.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x55, _colour.R, _colour.G, _colour.B)), null, head, 11, 11);
            d.DrawEllipse(Brushes.White, null, head, 4, 4);
        }

        private void DrawInner(DrawingContext d)
        {
            for (int i = 0; i < 3; i++)
            {
                d.DrawGeometry(null, Line(7, 0x24), Arc(i * 120, 62, 94));
                d.DrawGeometry(null, Line(2, 0xD0, round: true), Arc(i * 120, 62, 94));
            }
        }

        private sealed class Layer : FrameworkElement
        {
            private readonly Action<DrawingContext> _draw;
            public readonly RotateTransform Turn = new();
            public Layer(Action<DrawingContext> draw)
            {
                _draw = draw;
                Width = Height = Side;
                RenderTransformOrigin = new Point(0.5, 0.5);
                RenderTransform = Turn;
            }
            protected override void OnRender(DrawingContext drawingContext) => _draw(drawingContext);
        }
    }
}
