using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Programın kendi uyarı ve soru penceresi; Windows'un kutusuyla aynı adla ve aynı biçimde çağrılır, bu ad alanında onun yerine geçer.
    /// Açık olan oyunun renklerini, yazı tipini ve düğmelerini kullanır.
    /// </summary>
    internal static class MessageBox
    {
        public static MessageBoxResult Show(string text, string title = "Arvelion Translator", MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None, MessageBoxResult preferred = MessageBoxResult.None)
            => Show(null, text, title, buttons, image, preferred);

        public static MessageBoxResult Show(Window? owner, string text, string title, MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None, MessageBoxResult preferred = MessageBoxResult.None)
        {
            var app = Application.Current;
            if (app != null && !app.Dispatcher.CheckAccess()) return app.Dispatcher.Invoke(() => Show(owner, text, title, buttons, image, preferred));
            try
            {
                owner ??= app?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w is not FpsOverlay) ?? app?.MainWindow;
                return Open(owner is { IsVisible: true } && owner.WindowState != WindowState.Minimized ? owner : null, text, title, buttons, image, preferred);
            }
            // Pencere kurulamayacak kadar bozuk bir anda bile uyarı kaybolmasın.
            catch (Exception ex) when (ex is InvalidOperationException or ResourceReferenceKeyNotFoundException or System.Windows.Markup.XamlParseException)
            {
                return System.Windows.MessageBox.Show(text, title, buttons, image, preferred);
            }
        }

        private static MessageBoxResult Open(Window? owner, string text, string title, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult preferred)
        {
            var result = Closed(buttons);
            var window = new Window
            {
                Title = title, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
                ShowInTaskbar = owner == null, Topmost = owner == null, UseLayoutRounding = true
            };
            var card = Build(text, title, buttons, image, preferred, r => { result = r; window.Close(); });
            if (owner != null && owner.Content is FrameworkElement area && area.ActualWidth > 0 && PresentationSource.FromVisual(area) is { CompositionTarget: { } target })
            {
                // Pencerenin tam üstüne oturur; arkadaki sayfa kararır.
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                var corner = target.TransformFromDevice.Transform(area.PointToScreen(new Point()));
                (window.Left, window.Top, window.Width, window.Height) = (corner.X, corner.Y, area.ActualWidth, area.ActualHeight);
                window.Content = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xA8, 0, 0, 0)), Children = { card } };
            }
            else
            {
                window.SizeToContent = SizeToContent.WidthAndHeight;
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                window.Content = card;
            }
            window.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; window.Close(); } };
            card.MouseLeftButtonDown += (_, _) => { if (window.Owner == null) window.DragMove(); };
            window.Loaded += (_, _) =>
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
                var slide = new TranslateTransform(0, 14);
                card.RenderTransform = slide;
                slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
                Buttons(card).FirstOrDefault(b => b.IsDefault)?.Focus();
                (image switch { MessageBoxImage.Error => System.Media.SystemSounds.Hand, MessageBoxImage.Warning => System.Media.SystemSounds.Exclamation, _ => null })?.Play();
            };
            window.ShowDialog();
            return result;
        }

        /// <summary>Esc ya da kapatma: soruda her zaman zararsız yanıt.</summary>
        internal static MessageBoxResult Closed(MessageBoxButton buttons) => buttons switch
        {
            MessageBoxButton.YesNo => MessageBoxResult.No,
            MessageBoxButton.OKCancel or MessageBoxButton.YesNoCancel => MessageBoxResult.Cancel,
            _ => MessageBoxResult.OK
        };

        internal static (string Text, MessageBoxResult Result)[] Choices(MessageBoxButton buttons) => buttons switch
        {
            MessageBoxButton.YesNo => new[] { ("Evet", MessageBoxResult.Yes), ("Hayır", MessageBoxResult.No) },
            MessageBoxButton.YesNoCancel => new[] { ("Evet", MessageBoxResult.Yes), ("Hayır", MessageBoxResult.No), ("Vazgeç", MessageBoxResult.Cancel) },
            MessageBoxButton.OKCancel => new[] { ("Tamam", MessageBoxResult.OK), ("Vazgeç", MessageBoxResult.Cancel) },
            _ => new[] { ("Tamam", MessageBoxResult.OK) }
        };

        internal static void Click(Window window, string label) => Buttons(window).First(b => b.Content as string == label).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

        private static IEnumerable<Button> Buttons(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is Button b) yield return b;
                foreach (var inner in Buttons(child)) yield return inner;
            }
        }

        internal static FrameworkElement Build(string text, string title, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult preferred, Action<MessageBoxResult> choose)
        {
            string accent = image switch { MessageBoxImage.Error => "StatusRed", _ => "AccentGold" };
            var heading = new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            heading.SetResourceReference(TextBlock.ForegroundProperty, accent);
            heading.SetResourceReference(TextBlock.FontFamilyProperty, "GameHeadingFont");

            var top = new DockPanel { Margin = new Thickness(26, 20, 26, 0), LastChildFill = true };
            if (Mark(image) is { } mark)
            {
                var icon = new Path { Data = Geometry.Parse(mark), Width = 26, Height = 26, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 13, 0), VerticalAlignment = VerticalAlignment.Center };
                icon.SetResourceReference(Shape.FillProperty, accent);
                DockPanel.SetDock(icon, Dock.Left);
                top.Children.Add(icon);
            }
            top.Children.Add(heading);

            var line = new Rectangle { Height = 1, Margin = new Thickness(26, 13, 26, 0), Opacity = 0.7 };
            line.SetResourceReference(Shape.FillProperty, accent);

            var body = new TextBlock { Text = text, FontSize = 14, LineHeight = 21, TextWrapping = TextWrapping.Wrap };
            body.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            body.SetResourceReference(TextBlock.FontFamilyProperty, "GameBodyFont");
            var scroll = new ScrollViewer { Content = body, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(26, 14, 20, 0), Padding = new Thickness(0, 0, 6, 0), Focusable = false };

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(26, 20, 26, 22) };
            var choices = Choices(buttons);
            var first = choices.Any(c => c.Result == preferred) ? preferred : choices[0].Result;
            foreach (var (label, value) in choices)
            {
                var b = new Button { Content = label, MinWidth = 112, Padding = new Thickness(18, 9, 18, 9), Margin = new Thickness(10, 0, 0, 0), IsDefault = value == first };
                b.SetResourceReference(FrameworkElement.StyleProperty, value == first ? "PrimaryGoldButton" : "SecondaryButton");
                AutomationProperties.SetName(b, label);
                b.Click += (_, _) => choose(value);
                row.Children.Add(b);
            }

            // Köşeleri kesik levha: oyun menülerindeki gibi, Windows kutusuna benzemez.
            var fill = new Path { StrokeThickness = 1.4 };
            fill.SetResourceReference(Shape.StrokeProperty, accent);
            var ground = new Path();
            ground.SetResourceReference(Shape.FillProperty, "BgPrimary");
            fill.SetResourceReference(Shape.FillProperty, "BgCard");
            var stack = new StackPanel { Children = { top, line, scroll, row } };
            var card = new Grid { MinWidth = 420, MaxWidth = 600, Margin = new Thickness(24), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { new Canvas { Children = { ground, fill } }, stack } };
            stack.SizeChanged += (_, e) => ground.Data = fill.Data = Plate(e.NewSize.Width, e.NewSize.Height);
            return card;
        }

        private static Window? _notice;

        /// <summary>Ekranın sağ altında kendiliğinden kapanan kısa haber; öne geçmez, klavyeyi almaz.</summary>
        internal static void Notify(string title, string text, bool error, ImageSource? picture, Action clicked, Color? tint = null)
        {
            _notice?.Close();
            var card = BuildNotice(title, text, error, picture);
            if (tint is { } colour) card.Resources["AccentGold"] = new SolidColorBrush(colour);
            var window = new Window
            {
                Title = title, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
                ShowActivated = false, Focusable = false, Topmost = true, UseLayoutRounding = true, SizeToContent = SizeToContent.WidthAndHeight, Content = card, Cursor = Cursors.Hand, Opacity = 0
            };
            var stay = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
            stay.Tick += (_, _) => { if (!window.IsMouseOver) window.Close(); };
            window.Loaded += (_, _) =>
            {
                var area = SystemParameters.WorkArea;
                (window.Left, window.Top) = (area.Right - window.ActualWidth, area.Bottom - window.ActualHeight);
                window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
                stay.Start();
            };
            window.MouseLeftButtonUp += (_, _) => { window.Close(); clicked(); };
            window.Closed += (_, _) => { stay.Stop(); if (_notice == window) _notice = null; };
            _notice = window;
            window.Show();
        }

        internal static void CloseNotice() => _notice?.Close();

        internal static FrameworkElement BuildNotice(string title, string text, bool error, ImageSource? picture)
        {
            string accent = error ? "StatusRed" : "AccentGold";
            var heading = new TextBlock { Text = title, FontSize = 14.5, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
            heading.SetResourceReference(TextBlock.ForegroundProperty, accent);
            heading.SetResourceReference(TextBlock.FontFamilyProperty, "GameHeadingFont");
            var body = new TextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            body.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            body.SetResourceReference(TextBlock.FontFamilyProperty, "GameBodyFont");
            var row = new DockPanel { Margin = new Thickness(18, 15, 20, 16), Width = 330 };
            if (picture != null)
            {
                var image = new Image { Source = picture, Width = 44, Height = 44, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(image, Dock.Left);
                row.Children.Add(image);
            }
            row.Children.Add(new StackPanel { Children = { heading, body } });
            var ground = new Path();
            ground.SetResourceReference(Shape.FillProperty, "BgPrimary");
            var frame = new Path { StrokeThickness = 1.4 };
            frame.SetResourceReference(Shape.FillProperty, "BgCard");
            frame.SetResourceReference(Shape.StrokeProperty, accent);
            row.SizeChanged += (_, _) => ground.Data = frame.Data = Plate(row.ActualWidth + 38, row.ActualHeight + 31);
            return new Grid { Margin = new Thickness(18), Children = { new Canvas { Children = { ground, frame } }, row } };
        }

        private static Geometry Plate(double w, double h)
        {
            const double c = 16;
            var g = new StreamGeometry();
            using (var p = g.Open())
            {
                p.BeginFigure(new Point(c, 0), true, true);
                p.PolyLineTo(new[] { new Point(w, 0), new Point(w, h - c), new Point(w - c, h), new Point(0, h), new Point(0, c) }, true, false);
            }
            g.Freeze();
            return g;
        }

        private static string? Mark(MessageBoxImage image) => image switch
        {
            MessageBoxImage.Warning => "F0 M12,1 L23.5,22 L0.5,22 Z M10.9,8 L13.1,8 L12.8,15.5 L11.2,15.5 Z M10.9,17.2 L13.1,17.2 L13.1,19.4 L10.9,19.4 Z",
            MessageBoxImage.Error => "F0 M7,1 L17,1 L23,7 L23,17 L17,23 L7,23 L1,17 L1,7 Z M8.2,6.6 L12,10.4 L15.8,6.6 L17.4,8.2 L13.6,12 L17.4,15.8 L15.8,17.4 L12,13.6 L8.2,17.4 L6.6,15.8 L10.4,12 L6.6,8.2 Z",
            MessageBoxImage.Question => "F0 M12,0.5 L23.5,12 L12,23.5 L0.5,12 Z M8.6,9.6 C8.6,7.4 10,6 12.1,6 C14.2,6 15.6,7.3 15.6,9.2 C15.6,11.6 13.1,11.9 13.1,14 L10.9,14 C10.9,11.2 13.3,10.7 13.3,9.3 C13.3,8.5 12.8,8 12.1,8 C11.3,8 10.8,8.6 10.8,9.6 Z M10.9,15.6 L13.1,15.6 L13.1,17.8 L10.9,17.8 Z",
            MessageBoxImage.Information => "F0 M12,0.5 L23.5,12 L12,23.5 L0.5,12 Z M10.9,6 L13.1,6 L13.1,8.2 L10.9,8.2 Z M10.9,10 L13.1,10 L13.1,18 L10.9,18 Z",
            _ => null
        };
    }
}
