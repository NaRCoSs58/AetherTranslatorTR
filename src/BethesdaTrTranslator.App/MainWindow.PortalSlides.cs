using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Oyun seçme ekranı: fare bir oyun kartındayken kapak yerinde durur, kartın arka planı o oyunun
    /// görselleri arasında yumuşak geçişle dolaşır. Oblivion kartında Classic ve Remastered ayrı ayrı çalışır.
    /// </summary>
    public partial class MainWindow
    {
        private readonly Dictionary<AppVisualMode, IReadOnlyList<Uri>> _portalSlideLists = new();
        private readonly HashSet<AppVisualMode> _portalSlideSynced = new();

        private sealed class PortalCardSlides
        {
            private const double SlideOpacity = 0.62;
            private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(850);
            private readonly MainWindow _owner;
            private readonly Border _card;
            private readonly Border[] _layers = new Border[2];
            private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
            private int _front, _index, _run;
            private AppVisualMode? _mode;

            public PortalCardSlides(MainWindow owner, Border card, Grid art)
            {
                _owner = owner;
                _card = card;
                art.ClipToBounds = true;
                for (int i = 0; i < 2; i++)
                {
                    _layers[i] = new Border { Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) };
                    art.Children.Insert(1 + i, _layers[i]); // sabit resmin üstü, karartma katmanlarının altı
                }
                _timer.Tick += (_, _) => { if (_card.IsVisible) _ = ShowNextAsync(_run); else Stop(); };
            }

            public void Start(AppVisualMode mode)
            {
                if (_mode == mode) return;
                _mode = mode;
                _index = 0;
                int run = ++_run;
                _timer.Stop();
                _timer.Start();
                _ = ShowNextAsync(run);
            }

            public void Stop()
            {
                _mode = null;
                _run++;
                _timer.Stop();
                foreach (var layer in _layers)
                    layer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(450)));
            }

            private async Task ShowNextAsync(int run)
            {
                if (_mode is not { } mode) return;
                var slides = await _owner.PortalSlidesAsync(mode);
                for (int tries = 0; tries < slides.Count && run == _run; tries++)
                {
                    Uri uri = slides[_index++ % slides.Count];
                    var image = await Task.Run(() => DecodeCardSlide(uri));
                    if (image == null) continue;
                    if (run != _run) return;
                    _front = 1 - _front;
                    Border incoming = _layers[_front], outgoing = _layers[1 - _front];
                    incoming.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                    var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
                    incoming.BeginAnimation(OpacityProperty, new DoubleAnimation(SlideOpacity, Fade) { EasingFunction = ease });
                    outgoing.BeginAnimation(OpacityProperty, new DoubleAnimation(0, Fade) { EasingFunction = ease });
                    var zoom = (ScaleTransform)incoming.RenderTransform;
                    var drift = new DoubleAnimation(1.0, 1.07, TimeSpan.FromSeconds(4.2));
                    zoom.BeginAnimation(ScaleTransform.ScaleXProperty, drift);
                    zoom.BeginAnimation(ScaleTransform.ScaleYProperty, drift);
                    return;
                }
            }
        }

        private async Task<IReadOnlyList<Uri>> PortalSlidesAsync(AppVisualMode mode)
        {
            if (!_portalSlideLists.TryGetValue(mode, out var list))
            {
                list = await Task.Run(() => (IReadOnlyList<Uri>)_artworkService.GetCardSlides(mode));
                _portalSlideLists[mode] = list;
            }
            if (_portalSlideSynced.Add(mode)) _ = SyncPortalSlidesAsync(mode);
            return list;
        }

        private async Task SyncPortalSlidesAsync(AppVisualMode mode)
        {
            try
            {
                await _artworkService.SyncLatestFromSteamAsync(mode, forceRefresh: false, CancellationToken.None);
                _portalSlideLists[mode] = await Task.Run(() => (IReadOnlyList<Uri>)_artworkService.GetCardSlides(mode));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or System.Net.Http.HttpRequestException) { /* çevrimdışı: eldeki görseller yeter */ }
        }

        private static BitmapImage? DecodeCardSlide(Uri uri, int width = 800)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = uri;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                if (uri.IsFile) bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bmp.DecodePixelWidth = width;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        private void AttachPortalCardSlides(Border card, AppVisualMode mode)
        {
            if ((card.Child as Grid)?.Children.OfType<Grid>().FirstOrDefault() is not { } art) return;
            var slides = new PortalCardSlides(this, card, art);
            card.MouseEnter += (_, _) => slides.Start(mode);
            card.MouseLeave += (_, _) => slides.Stop();
            if (mode != AppVisualMode.OblivionClassic) return;

            // Aynı karttaki iki sürüm: hangi kapağın ya da düğmenin üstündeyse onun görselleri ve rengi.
            void Bind(string buttonName, AppVisualMode edition)
            {
                void Enter(object s, MouseEventArgs e)
                {
                    slides.Start(edition);
                    ApplyPortalTheme(edition, isHover: true, TimeSpan.FromMilliseconds(240));
                    if (card.BorderBrush is SolidColorBrush { IsFrozen: false } border && _portalPalettes.TryGetValue(edition, out var palette))
                        border.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(palette.Hover, TimeSpan.FromMilliseconds(240)));
                }
                if (FindName(buttonName) is Button button) button.MouseEnter += Enter;
                if (FindPortalCover(card, buttonName) is { } cover) cover.MouseEnter += Enter;
            }
            Bind("BtnPortalOblivionClassic", AppVisualMode.OblivionClassic);
            Bind("BtnPortalOblivionRemastered", AppVisualMode.OblivionRemastered);
        }

        private static Border? FindPortalCover(DependencyObject root, string tag)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is Border { Tag: string t } b && t == tag) return b;
                if (FindPortalCover(child, tag) is { } found) return found;
            }
            return null;
        }
    }
}
