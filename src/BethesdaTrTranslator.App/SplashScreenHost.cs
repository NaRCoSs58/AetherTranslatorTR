using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using BethesdaTrTranslator.Core.Diagnostics;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Açılış: çarklı A dönerek gelir, altında program adı belirir. Kendi iş parçacığında çalışır; ana pencere
    /// hazırlanırken donmaz. Tıklayınca hemen geçilir.
    /// </summary>
    internal sealed class SplashScreenHost
    {
        internal static readonly TimeSpan Shortest = TimeSpan.FromSeconds(2.4);
        private static readonly TimeSpan Longest = TimeSpan.FromSeconds(20);
        private const string Assets = "pack://application:,,,/ArvelionTranslator;component/Assets/";

        private readonly ManualResetEventSlim _mainReady = new();

        /// <summary>Açılış yalnız süsleme; açılamazsa program onsuz başlar.</summary>
        public static SplashScreenHost Start()
        {
            var host = new SplashScreenHost();
            var thread = new Thread(host.Run) { IsBackground = true, Name = "Splash" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return host;
        }

        /// <summary>Ana pencere göründü; en kısa süre dolduysa açılış kapanır.</summary>
        public void MainWindowReady() => _mainReady.Set();

        /// <summary>Kapanma zamanı geldi mi? Tıklama hemen, yoksa en kısa süre + hazır ana pencere; hazır olmazsa en uzun süre.</summary>
        internal static bool ShouldClose(TimeSpan elapsed, bool mainReady, bool clicked) =>
            clicked || elapsed >= Longest || (mainReady && elapsed >= Shortest);

        private void Run()
        {
            try
            {
                var window = new Window
                {
                    WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, ShowActivated = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Width = 560, Height = 420, Title = "Arvelion Translator", Content = BuildContent(SystemParameters.ClientAreaAnimation)
                };
                bool clicked = false, closing = false;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                void Check()
                {
                    if (closing || !ShouldClose(clock.Elapsed, _mainReady.IsSet, clicked)) return;
                    closing = true;
                    timer.Stop();
                    var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(clicked ? 120 : 260));
                    fade.Completed += (_, _) => window.Close();
                    window.BeginAnimation(UIElement.OpacityProperty, fade);
                }
                timer.Tick += (_, _) => Check();
                window.MouseDown += (_, _) => { clicked = true; Check(); };
                window.Closed += (_, _) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                timer.Start();
                window.Show();
                Dispatcher.Run();
            }
            catch (Exception ex) { CrashLogWriter.TryWrite(ex, "Splash"); }
        }

        /// <param name="animate">false: son hâli (hareket kapalı Windows ayarı ve ekran görüntüsü denetimi).</param>
        internal static FrameworkElement BuildContent(bool animate)
        {
            Image Layer(string file, RotateTransform turn)
            {
                var image = new Image { Source = new BitmapImage(new Uri(Assets + file)), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = turn };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                return image;
            }
            var ringTurn = new RotateTransform();
            var coreTurn = new RotateTransform();
            var size = new ScaleTransform(1, 1);
            var gear = new Grid { Width = 210, Height = 210, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = size };
            gear.Children.Add(Layer("aether_gear_ring.png", ringTurn));
            gear.Children.Add(Layer("aether_gear_core.png", coreTurn));

            var gold = new SolidColorBrush(Color.FromRgb(0xD8, 0xB9, 0x72));
            var line = new Rectangle { Width = 260, Height = 1.5, Fill = gold, Margin = new Thickness(0, 14, 0, 10), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) };
            var name = new TextBlock
            {
                Text = "ARVELION TRANSLATOR", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0xF3, 0xF5, 0xF8)),
                FontFamily = new FontFamily(Assets + "Fonts/#Cinzel, Palatino Linotype"), HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9, Color = Colors.Black }
            };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(gear);
            stack.Children.Add(line);
            stack.Children.Add(name);
            var card = new Border
            {
                Margin = new Thickness(20), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(0x70, 0xD8, 0xB9, 0x72)),
                Background = new RadialGradientBrush(Color.FromRgb(0x24, 0x2A, 0x33), Color.FromRgb(0x0B, 0x0D, 0x11)) { RadiusX = 0.75, RadiusY = 0.85 }, Child = stack
            };
            if (!animate) return card;

            var land = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation Move(double from, double to, double start, double seconds) =>
                new(from, to, TimeSpan.FromSeconds(seconds)) { BeginTime = TimeSpan.FromSeconds(start), EasingFunction = land, FillBehavior = FillBehavior.HoldEnd };
            card.Loaded += (_, _) =>
            {
                ringTurn.BeginAnimation(RotateTransform.AngleProperty, Move(-540, 0, 0, 1.9));
                coreTurn.BeginAnimation(RotateTransform.AngleProperty, Move(-360, 0, 0, 1.3));
                size.BeginAnimation(ScaleTransform.ScaleXProperty, Move(0.25, 1, 0, 1.1));
                size.BeginAnimation(ScaleTransform.ScaleYProperty, Move(0.25, 1, 0, 1.1));
                line.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, Move(0, 1, 0.9, 0.7));
                name.BeginAnimation(UIElement.OpacityProperty, Move(0, 1, 1.0, 0.6));
            };
            // Hareket başlamadan önceki hâl: çizgi ve ad görünmez, çark küçük.
            size.ScaleX = size.ScaleY = 0.25;
            ((ScaleTransform)line.RenderTransform).ScaleX = 0;
            name.Opacity = 0;
            return card;
        }
    }
}
