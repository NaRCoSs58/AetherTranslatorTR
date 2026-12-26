using System;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace BethesdaTrTranslator.App;

public enum CaptionGlyphKind { Minimize, Maximize, Restore, Close }

/// <summary>
/// Pencere düğmelerinin çizgileri. Yazı tipi harfi yerine ekranın gerçek piksellerine oturan ince çizgi çizilir;
/// bu yüzden %100, %125, %150 ölçeklerin hepsinde net görünür.
/// </summary>
public sealed class CaptionGlyph : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(CaptionGlyphKind), typeof(CaptionGlyph),
        new FrameworkPropertyMetadata(CaptionGlyphKind.Minimize, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(CaptionGlyph),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public CaptionGlyphKind Kind { get => (CaptionGlyphKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    public CaptionGlyph() { UseLayoutRounding = true; SnapsToDevicePixels = true; IsHitTestVisible = false; }

    private double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    protected override Size MeasureOverride(Size available) { double side = Math.Round(10 * Dpi) / Dpi; return new Size(side, side); }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi) { base.OnDpiChanged(oldDpi, newDpi); InvalidateMeasure(); InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        double dpi = Dpi;
        int n = (int)Math.Round(10 * dpi), line = Math.Max(1, (int)Math.Floor(dpi)); // gerçek piksel
        void Fill(int x, int y, int w, int h) => dc.DrawRectangle(Foreground, null, new Rect(x / dpi, y / dpi, w / dpi, h / dpi));
        void Frame(int x, int y, int size)
        {
            Fill(x, y, size, line); Fill(x, y + size - line, size, line);
            Fill(x, y + line, line, size - 2 * line); Fill(x + size - line, y + line, line, size - 2 * line);
        }
        switch (Kind)
        {
            case CaptionGlyphKind.Minimize: Fill(0, n / 2, n, line); break;
            case CaptionGlyphKind.Maximize: Frame(0, 0, n); break;
            case CaptionGlyphKind.Restore:
                int back = Math.Max(2, (int)Math.Round(2 * dpi));
                Frame(0, back, n - back);
                Fill(back, 0, n - back, line); Fill(n - line, line, line, n - back - line); // arkadaki pencerenin görünen iki kenarı
                break;
            default:
                var pen = new Pen(Foreground, 1.15 * line / dpi) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
                double end = n / dpi;
                dc.DrawLine(pen, new Point(0, 0), new Point(end, end));
                dc.DrawLine(pen, new Point(end, 0), new Point(0, end));
                break;
        }
    }
}
