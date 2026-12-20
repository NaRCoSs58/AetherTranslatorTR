using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BethesdaTrTranslator.App
{
    /// <summary>Hızlı, yumuşak sayfa geçişi (sağdan kayarak + belirerek) ve tıklama gecikmesi ölçümü.</summary>
    internal static class PageTransition
    {
        private static readonly Duration Dur = new(TimeSpan.FromMilliseconds(180));

        public static void SlideIn(FrameworkElement? element, double fromX = 24)
        {
            if (element == null) return;
            if (element.RenderTransform is not TranslateTransform tt || tt.IsFrozen)
            {
                tt = new TranslateTransform();
                element.RenderTransform = tt;
            }
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var slide = new DoubleAnimation(fromX, 0, Dur) { EasingFunction = ease };
            var fade = new DoubleAnimation(0, 1, Dur) { EasingFunction = ease };
            Timeline.SetDesiredFrameRate(slide, 60);
            Timeline.SetDesiredFrameRate(fade, 60);
            tt.BeginAnimation(TranslateTransform.XProperty, slide);
            element.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        /// <summary>İşlem 300 ms'yi aşarsa günlüğe yazar (ileride kanıt için).</summary>
        public static void Measure(string name, Action action, Action<string> log)
        {
            var sw = Stopwatch.StartNew();
            try { action(); }
            finally
            {
                sw.Stop();
                if (sw.ElapsedMilliseconds > 300)
                    log($"[Yavaş tıklama] {name}: {sw.ElapsedMilliseconds} ms");
            }
        }
    }
}
