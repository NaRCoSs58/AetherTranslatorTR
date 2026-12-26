using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Karakter çizim takımı: ışık alan hacimli parçalar, bükülen eklemler, incelen uzuvlar.
    /// Karakter sağa bakar, ayak y = 0'dadır, yukarısı eksidir; ışık önden ve yukarıdan gelir.
    /// </summary>
    internal static class Studio
    {
        internal static Point P(double x, double y) => new(x, y);
        internal static Point Mix(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        internal static double Ease(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        internal static double Lerp(double a, double b, double t) => a + (b - a) * t;
        internal static Point Polar(Point o, double degrees, double r) => new(o.X + Math.Cos(degrees * Math.PI / 180) * r, o.Y + Math.Sin(degrees * Math.PI / 180) * r);

        internal static Color Tone(uint c, double k, byte alpha = 255)
        {
            byte F(uint v) => (byte)Math.Clamp(k <= 1 ? v * k : v + (255 - v) * (k - 1), 0, 255);
            return Color.FromArgb(alpha, F(c >> 16 & 255), F(c >> 8 & 255), F(c & 255));
        }

        private static readonly Dictionary<(uint, int), Brush> Flats = new(), Volumes = new(), Glows = new();
        private static readonly Dictionary<(uint, int), Pen> Edges = new();
        private static readonly Dictionary<string, Geometry> Paths = new();

        internal static Brush Flat(uint c, double k = 1, byte alpha = 255)
        {
            var key = (c, (int)(k * 100) << 8 | alpha);
            if (!Flats.TryGetValue(key, out var b)) { b = new SolidColorBrush(Tone(c, k, alpha)); b.Freeze(); Flats[key] = b; }
            return b;
        }

        /// <summary>Önden yukarıdan ışık alan yüzey. shine büyüdükçe metal gibi parlar.</summary>
        internal static Brush Volume(uint c, double shine = 0.25)
        {
            var key = (c, (int)(shine * 100));
            if (Volumes.TryGetValue(key, out var ready)) return ready;
            var b = new LinearGradientBrush { StartPoint = new Point(0.95, 0), EndPoint = new Point(0.05, 1) };
            b.GradientStops.Add(new GradientStop(Tone(c, 1 + shine), 0));
            if (shine > 0.4) { b.GradientStops.Add(new GradientStop(Tone(c, 0.92), 0.3)); b.GradientStops.Add(new GradientStop(Tone(c, 1 + shine * 0.45), 0.46)); }
            b.GradientStops.Add(new GradientStop(Tone(c, 0.86), 0.62));
            b.GradientStops.Add(new GradientStop(Tone(c, 0.5), 1));
            b.Freeze();
            return Volumes[key] = b;
        }

        internal static Brush Glow(uint c, byte alpha = 200)
        {
            if (Glows.TryGetValue((c, alpha), out var ready)) return ready;
            var b = new RadialGradientBrush(Tone(c, 1.25, alpha), Tone(c, 0.9, 0));
            b.Freeze();
            return Glows[(c, alpha)] = b;
        }

        /// <summary>Siyah kontur yerine yüzeyin kendi koyu tonu.</summary>
        internal static Pen Edge(uint c, double w = 0.8, double k = 0.32)
        {
            var key = (c, (int)(w * 100) << 8 | (int)(k * 100));
            if (!Edges.TryGetValue(key, out var p)) { p = new Pen(Flat(c, k), w) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); Edges[key] = p; }
            return p;
        }

        internal static Geometry Path(string svg)
        {
            if (!Paths.TryGetValue(svg, out var g)) { g = Geometry.Parse(svg); g.Freeze(); Paths[svg] = g; }
            return g;
        }

        internal static void Fill(DrawingContext dc, uint c, string svg, double shine = 0.25, double edge = 0.8) => dc.DrawGeometry(Volume(c, shine), edge > 0 ? Edge(c, edge) : null, Path(svg));
        internal static void Tint(DrawingContext dc, uint c, string svg, double k = 1, byte alpha = 255) => dc.DrawGeometry(Flat(c, k, alpha), null, Path(svg));
        internal static void Stroke(DrawingContext dc, uint c, string svg, double w = 0.8, double k = 0.4) => dc.DrawGeometry(null, Edge(c, w, k), Path(svg));
        internal static void Ball(DrawingContext dc, uint c, Point o, double rx, double ry, double shine = 0.25, double edge = 0.8) => dc.DrawEllipse(Volume(c, shine), edge > 0 ? Edge(c, edge) : null, o, rx, ry);

        internal static void At(DrawingContext dc, Point o, double angle, Action draw, double sx = 1, double sy = 1)
        {
            dc.PushTransform(new TranslateTransform(o.X, o.Y));
            dc.PushTransform(new RotateTransform(angle));
            dc.PushTransform(new ScaleTransform(sx, sy));
            draw();
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        /// <summary>Omuzdan ele ya da kalçadan ayağa: aradaki eklemin yeri. bend = +1 ya da -1 bükülme yönü.</summary>
        internal static Point Joint(Point a, ref Point b, double upper, double lower, int bend)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, d = Math.Sqrt(dx * dx + dy * dy), most = (upper + lower) * 0.995;
            if (d > most) { b = Mix(a, b, most / d); d = most; }
            d = Math.Max(d, Math.Abs(upper - lower) + 0.5);
            double cos = Math.Clamp((upper * upper + d * d - lower * lower) / (2 * upper * d), -1, 1), turn = Math.Atan2(dy, dx) + bend * Math.Acos(cos);
            return new Point(a.X + Math.Cos(turn) * upper, a.Y + Math.Sin(turn) * upper);
        }

        /// <summary>Noktalar boyunca yumuşak akan, kalınlığı değişen gövde (kuyruk, boyun, kol, bacak).</summary>
        internal static Geometry Tube(IReadOnlyList<Point> line, IReadOnlyList<double> radius, double from = -1, double to = 1)
        {
            var left = new List<Point>();
            var right = new List<Point>();
            for (int i = 0; i < line.Count; i++)
            {
                Point a = line[Math.Max(0, i - 1)], b = line[Math.Min(line.Count - 1, i + 1)];
                double dx = b.X - a.X, dy = b.Y - a.Y, n = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
                left.Add(new Point(line[i].X + dy / n * radius[i] * -from, line[i].Y - dx / n * radius[i] * -from));
                right.Add(new Point(line[i].X - dy / n * radius[i] * to, line[i].Y + dx / n * radius[i] * to));
            }
            right.Reverse();
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(left[0], true, true);
                Smooth(c, left);
                double cap = Math.Max(0.1, radius[^1]);
                if (from < 0 && to > 0) c.ArcTo(right[0], new Size(cap, cap), 0, false, SweepDirection.Clockwise, true, true); else c.LineTo(right[0], true, true);
                Smooth(c, right);
                cap = Math.Max(0.1, radius[0]);
                if (from < 0 && to > 0) c.ArcTo(left[0], new Size(cap, cap), 0, false, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            return g;
        }

        private static void Smooth(StreamGeometryContext c, IReadOnlyList<Point> p)
        {
            for (int i = 0; i < p.Count - 1; i++)
            {
                Point a = p[Math.Max(0, i - 1)], b = p[i], d = p[i + 1], e = p[Math.Min(p.Count - 1, i + 2)];
                c.BezierTo(new Point(b.X + (d.X - a.X) / 6, b.Y + (d.Y - a.Y) / 6), new Point(d.X - (e.X - b.X) / 6, d.Y - (e.Y - b.Y) / 6), d, true, true);
            }
        }

        /// <summary>Kumaş: üstü dar, eteği dalgalı ve yırtık uçlu.</summary>
        internal static Geometry Drape(IReadOnlyList<Point> line, IReadOnlyList<double> radius, double t)
        {
            var (left, right) = (new List<Point>(), new List<Point>());
            for (int i = 0; i < line.Count; i++)
            {
                Point a = line[Math.Max(0, i - 1)], b = line[Math.Min(line.Count - 1, i + 1)];
                double dx = b.X - a.X, dy = b.Y - a.Y, n = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
                left.Add(new Point(line[i].X + dy / n * radius[i], line[i].Y - dx / n * radius[i]));
                right.Add(new Point(line[i].X - dy / n * radius[i], line[i].Y + dx / n * radius[i]));
            }
            Point l = left[^1], r = right[^1], end = line[^1], before = line[^2];
            double ex = end.X - before.X, ey = end.Y - before.Y, m = Math.Max(0.001, Math.Sqrt(ex * ex + ey * ey));
            right.Reverse();
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(left[0], true, true);
                Smooth(c, left);
                const int teeth = 5;
                for (int i = 0; i < teeth; i++)
                {
                    double deep = (i % 2 == 0 ? 4.4 : 2.4) + Math.Sin(t * 4 + i * 2) * 0.8;
                    Point mid = Mix(l, r, (i + 0.45) / teeth), to = Mix(l, r, (i + 1.0) / teeth);
                    c.QuadraticBezierTo(new Point(mid.X + ex / m * deep, mid.Y + ey / m * deep), to, true, true);
                }
                Smooth(c, right);
            }
            g.Freeze();
            return g;
        }

        /// <summary>İki eklem arası uzuv parçası: ışık uzunluğuna değil enine düşer.</summary>
        internal static void Limb(DrawingContext dc, uint c, Point a, Point b, double ra, double rb, double shine = 0.25, double edge = 0.8)
        {
            var g = Tube(new[] { a, Mix(a, b, 0.35), b }, new[] { ra, (ra * 1.25 + rb) / 2.1, rb });
            dc.DrawGeometry(Across(c, a, b, Math.Max(ra, rb), shine), edge > 0 ? Edge(c, edge) : null, g);
        }

        internal static Brush Across(uint c, Point a, Point b, double r, double shine)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, n = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy)), nx = -dy / n, ny = dx / n;
            if (nx - ny * 0.8 < 0) (nx, ny) = (-nx, -ny); // aydınlık yan öne ve yukarı bakar
            var m = Mix(a, b, 0.5);
            var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(m.X + nx * r, m.Y + ny * r), EndPoint = new Point(m.X - nx * r, m.Y - ny * r) };
            brush.GradientStops.Add(new GradientStop(Tone(c, 0.95), 0));
            brush.GradientStops.Add(new GradientStop(Tone(c, 1 + shine), 0.24));
            brush.GradientStops.Add(new GradientStop(Tone(c, 0.9), 0.55));
            brush.GradientStops.Add(new GradientStop(Tone(c, 0.48), 1));
            brush.Freeze();
            return brush;
        }

        /// <summary>Yürüyüş ya da koşuda ayağın yeri: yerde geriye kayar, havada öne savrulur.</summary>
        internal static (Point Foot, double Tilt) Stride(double phase, double hip, double reach, double lift)
        {
            phase -= Math.Floor(phase);
            if (phase < 0.55) { double t = phase / 0.55; return (new Point(hip + Lerp(reach, -reach, t), -3), Lerp(-10, 14, Ease((t - 0.55) * 2.2))); }
            double u = (phase - 0.55) / 0.45;
            return (new Point(hip + Lerp(-reach, reach, Ease(u)), -3 - Math.Sin(u * Math.PI) * lift), Lerp(46, -16, Ease(u)));
        }
    }

    internal static class DrawingArcs
    {
        /// <summary>İki nokta arasında aşağı doğru yay (gülümseme).</summary>
        public static void DrawArc(this DrawingContext dc, Pen pen, Point a, Point b, double radius)
        {
            var g = new StreamGeometry();
            using (var c = g.Open()) { c.BeginFigure(a, false, false); c.ArcTo(b, new Size(radius, radius), 0, false, SweepDirection.Counterclockwise, true, true); }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
    }
}
