using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using Path = System.IO.Path;

namespace BethesdaTrTranslator.App
{
    /// <summary>Tek tuşla tarama ve ayar; ayrıca satır satır elle ayar.</summary>
    public partial class PerformancePanel
    {
        private sealed record AllGames(string Label);
        private sealed class GameRow
        {
            public Option Game = null!;
            public TextBlock Status = null!, Badge = null!;
            public Border Card = null!;
        }

        private static readonly Color Good = Color.FromRgb(0x4A, 0xDE, 0x80), Warn = Color.FromRgb(0xFB, 0xBF, 0x24), Calm = Color.FromRgb(0x7D, 0xD3, 0xFC), Idle = Color.FromArgb(0x4C, 0x64, 0x74, 0x8B);
        private readonly RingShape _autoRing = new() { Stroke = Frozen(Calm), Margin = new Thickness(18) };
        private readonly List<GameRow> _rows = new();
        private bool _autoRunning;

        private void SetupAuto()
        {
            AutoFace.Children.Insert(0, new Ellipse { Margin = new Thickness(18), StrokeThickness = 9, Stroke = Frozen(Color.FromArgb(0x30, 0x94, 0xA3, 0xB8)) });
            AutoFace.Children.Insert(1, _autoRing);
            AutoButton.Click += async (_, _) => await RunAutoAsync(apply: true);
            AutoUndoButton.Click += async (_, _) => await UndoAutoAsync();
            AutoCombo.SelectionChanged += (_, _) => { if (!_autoRunning) ShowRows(); };
        }

        private IEnumerable<Option> Targets() => AutoCombo.SelectedItem is Option one ? new[] { one } : AutoCombo.Items.OfType<Option>();

        // ---- Donanım ve oyun kartları ----
        private void ShowParts()
        {
            if (_hardware is not { } h) return;
            PartTiles.Children.Clear();
            var gpu = h.MainGpu;
            string driver = gpu is not { DriverVersion.Length: > 0 } ? "Okunamadı" : gpu.DriverVersion;
            int months = gpu?.DriverDate is { } d ? (int)((DateTime.Today - d).TotalDays / 30.4) : 0;
            Tile("Ekran kartı", gpu?.Name ?? "Bulunamadı", gpu == null ? "" : gpu.IsIntegrated ? "İşlemciye bağlı" : $"{Gb(gpu.VideoMemory)} GB ekran belleği", h.GpuLevel);
            Tile("İşlemci", h.Processor, $"{h.Cores} çekirdek, {h.Threads} iş parçacığı", h.CpuLevel);
            Tile("Bellek", $"{Gb(h.Memory)} GB RAM", $"Ekran {h.ScreenWidth} × {h.ScreenHeight}, {h.RefreshRate} Hz", h.MemoryLevel);
            var tile = Tile("Ekran kartı sürücüsü", driver, gpu?.DriverDate is { } date ? $"{date:dd.MM.yyyy} tarihli{(months >= 12 ? "; yenisi çıkmış olabilir" : "")}" : "", null);
            string? page = gpu?.Vendor switch { "NVIDIA" => "https://www.nvidia.com/Download/index.aspx", "AMD" => "https://www.amd.com/en/support", "Intel" => "https://www.intel.com/content/www/us/en/download-center/home.html", _ => null };
            if (page != null && tile.Child is StackPanel body)
            {
                var open = new Button { Content = "Üreticinin sürücü sayfası", Padding = new Thickness(8, 3, 8, 3), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
                open.SetResourceReference(StyleProperty, "SecondaryButton");
                open.Click += (_, _) => Guard(AutoStatus, () => Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })?.Dispose());
                body.Children.Add(open);
            }
            ShowRows();
        }

        private Border Tile(string title, string value, string detail, int? level)
        {
            var body = new StackPanel { Children = { Text(title, 11.5, "TextSecondary"), Text(value, 14, "TextPrimary", bold: true), Text(detail, 12, "TextSecondary") } };
            if (level is { } l)
            {
                var bars = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
                var on = Frozen(l >= 2 ? Good : l == 1 ? Calm : Warn);
                for (int i = 0; i < 4; i++) bars.Children.Add(new Rectangle { Width = 26, Height = 5, Margin = new Thickness(0, 0, 4, 0), Fill = i <= l ? on : GridBrush });
                var name = Text(l switch { 0 => "Başlangıç", 1 => "Orta", 2 => "İyi", _ => "Üst düzey" }, 11.5, "TextSecondary");
                name.Margin = new Thickness(4, -5, 0, 0);
                bars.Children.Add(name);
                body.Children.Add(bars);
            }
            var tile = new Border { Style = (Style)Resources["PerfCard"], Margin = new Thickness(4), Child = body };
            PartTiles.Children.Add(tile);
            return tile;
        }

        private static TextBlock Text(string text, double size, string brush, bool bold = false)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        private void ShowRows()
        {
            AutoGames.Children.Clear();
            _rows.Clear();
            foreach (var o in Targets())
            {
                var row = new GameRow { Game = o, Status = Text(Describe(o), 12, "TextSecondary"), Badge = Text(_hardware != null && GraphicsTuner.Supports(o.Profile.GameType) ? PresetName(GraphicsTuner.Recommend(o.Profile.GameType, _hardware)) : "Destek", 12.5, "TextPrimary", bold: true) };
                row.Badge.VerticalAlignment = VerticalAlignment.Center;
                var panel = new DockPanel();
                var cover = new Border { Width = 38, Height = 54, Margin = new Thickness(0, 0, 12, 0) };
                if (Cover(o.Profile.GameType) is { } image) cover.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                DockPanel.SetDock(row.Badge, Dock.Right);
                panel.Children.Add(cover);
                panel.Children.Add(row.Badge);
                panel.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Text(o.Label, 13.5, "TextPrimary", bold: true), row.Status } });
                row.Card = new Border { Style = (Style)Resources["PerfCard"], Padding = new Thickness(10, 7, 14, 7), Margin = new Thickness(0, 0, 4, 6), BorderBrush = new SolidColorBrush(Idle), Child = panel };
                AutoGames.Children.Add(row.Card);
                _rows.Add(row);
            }
            AutoUndoButton.IsEnabled = CanUndo();
        }

        private bool CanUndo() => new GameBooster(_root).WindowsApplied || AutoCombo.Items.OfType<Option>().Any(o => GraphicsTuner.Supports(o.Profile.GameType) && GraphicsTuner.HasBackup(o.Profile.GameType, _root));

        private string Describe(Option o)
        {
            var game = o.Profile.GameType;
            if (game == GameType.Fallout76) return "Dosyalarına dokunulmaz; oyun açıkken destek verilir";
            if (!GraphicsTuner.Supports(game)) return "Oyun açıkken destek verilir";
            if (GraphicsTuner.FileFor(game) is not { } f || !File.Exists(f)) return "Ayar dosyası henüz yok; oyunu bir kez açıp kapat";
            return "Taranmaya hazır";
        }

        private static string PresetName(GraphicsPreset p) => p switch { GraphicsPreset.Smooth => "Akıcı", GraphicsPreset.Quality => "Kaliteli", _ => "Dengeli" };

        private static ImageSource? Cover(GameType game)
        {
            string file = game switch
            {
                GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR => "portal_skyrim_se.jpg", GameType.Fallout4 or GameType.Fallout4VR => "portal_fallout4.jpg", GameType.Fallout3 => "portal_fallout3.jpg",
                GameType.FalloutNV => "portal_fallout_nv.jpg", GameType.Fallout76 => "portal_fallout76.jpg", GameType.OblivionClassic => "oblivion_classic_cover.jpg", _ => "oblivion_remastered_cover.jpg"
            };
            try
            {
                var b = new BitmapImage();
                b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/AetherTranslatorTR;component/Assets/" + file); b.DecodePixelWidth = 90; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit();
                b.Freeze();
                return b;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException) { return null; }
        }

        // ---- Tek tuş ----
        private void Progress(double percent, string text)
        {
            AutoBig.Text = $"%{percent:0}";
            AutoSmall.Text = text;
            _autoRing.BeginAnimation(RingShape.ValueProperty, new DoubleAnimation(percent, TimeSpan.FromMilliseconds(350)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        private static void Mark(GameRow row, string text, Color colour)
        {
            row.Status.Text = text;
            row.Card.BorderBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(colour, TimeSpan.FromMilliseconds(300)));
        }

        internal async Task RunAutoAsync(bool apply)
        {
            if (_autoRunning || _root.Length == 0) return;
            _autoRunning = true;
            AutoCombo.IsEnabled = AutoUndoButton.IsEnabled = AutoButton.IsHitTestVisible = false;
            int settings = 0, problems = 0;
            _autoRing.Stroke = Frozen(Calm);
            AutoStatus.Text = string.Empty;
            try
            {
                Progress(5, "Donanım taranıyor");
                var hardware = await Task.Run(HardwareInfo.Detect);
                _hardware = hardware;
                ShowParts();
                Progress(20, "Sürücü ve kart okundu");
                var booster = new GameBooster(_root);
                for (int i = 0; i < _rows.Count; i++)
                {
                    var row = _rows[i];
                    var game = row.Game.Profile.GameType;
                    Progress(20 + 60.0 * i / _rows.Count, row.Game.Label);
                    Mark(row, "Taranıyor…", Calm);
                    await Task.Delay(220); // sıradaki oyun gözle izlenebilsin
                    if (!GraphicsTuner.Supports(game) || GraphicsTuner.FileFor(game) is not { } file || !File.Exists(file)) { Mark(row, Describe(row.Game), Idle); continue; }
                    try
                    {
                        var preset = GraphicsTuner.Recommend(game, hardware);
                        if (await Task.Run(() => Core.Automation.ModAutoTranslator.IsGameRunning(row.Game.Profile))) { problems++; Mark(row, "Oyun açık; kapatınca yeniden dene", Warn); continue; }
                        int n = await Task.Run(() => apply ? GraphicsTuner.Apply(game, preset, _root) : GraphicsTuner.Plan(game, preset).Count);
                        settings += n;
                        Mark(row, n == 0 ? "Zaten en uygun ayarda" : apply ? $"{n} ayar yapıldı" : $"{n} ayar yapılacak", Good);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { problems++; Mark(row, "Ayar dosyası yazılamadı: " + ex.Message, Warn); }
                }
                Progress(85, "Windows oyun ayarları");
                if (apply)
                {
                    var exes = _rows.SelectMany(r => r.Game.Profile.ExecutableNames.Select(e => Path.Combine(r.Game.Path, e))).Where(File.Exists).ToList();
                    settings += (await Task.Run(() => booster.ApplyWindows(exes, hardware.HasTwoGpus))).Count;
                    _settings.Boost = true;
                    BoostCheck.IsChecked = true;
                    _settings.Save(_root);
                    SettingsChanged?.Invoke();
                }
                await Task.Delay(250);
                Progress(100, settings == 0 ? "her şey uygun" : apply ? $"{settings} ayar yapıldı" : $"{settings} ayar bulundu");
                AutoBig.Text = problems == 0 ? "Hazır" : "Bitti";
                _autoRing.Stroke = Frozen(problems == 0 ? Good : Warn);
                AutoStatus.Text = problems > 0 ? $"{problems} oyun atlandı; nedeni yanında yazıyor." : "Oyun açılınca destek kendiliğinden başlar. Eski ayarların saklandı.";
                SelectRecommended();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                AutoBig.Text = "Durdu";
                AutoSmall.Text = "yeniden dene";
                _autoRing.Stroke = Frozen(Warn);
                AutoStatus.Text = "Tamamlanamadı: " + ex.Message;
            }
            finally
            {
                _autoRunning = false;
                AutoCombo.IsEnabled = AutoButton.IsHitTestVisible = true;
                AutoUndoButton.IsEnabled = CanUndo();
            }
        }

        private async Task UndoAutoAsync()
        {
            if (_autoRunning) return;
            _autoRunning = true;
            AutoUndoButton.IsEnabled = false;
            try
            {
                int count = 0, open = 0;
                foreach (var row in _rows)
                {
                    var game = row.Game.Profile.GameType;
                    if (!GraphicsTuner.Supports(game) || !GraphicsTuner.HasBackup(game, _root)) continue;
                    if (await Task.Run(() => Core.Automation.ModAutoTranslator.IsGameRunning(row.Game.Profile))) { open++; Mark(row, "Oyun açık; kapatınca yeniden dene", Warn); continue; }
                    int n = await Task.Run(() => GraphicsTuner.Restore(game, _root));
                    count += n;
                    Mark(row, $"{n} ayar eski değerine döndü", Idle);
                }
                if (AutoCombo.SelectedItem is AllGames) count += await Task.Run(() => new GameBooster(_root).RestoreWindows());
                AutoStatus.Text = open > 0 ? "Açık olan oyunun ayarı geri alınmadı." : $"{count} ayar eski hâline döndü.";
                AutoBig.Text = "Otomatik\nAyarla";
                AutoSmall.Text = "tara ve uygula";
                _autoRing.BeginAnimation(RingShape.ValueProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(400)));
                RefreshPlan();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { AutoStatus.Text = "Geri alınamadı: " + ex.Message; }
            finally { _autoRunning = false; AutoUndoButton.IsEnabled = CanUndo(); }
        }

        // ---- Elle ayar ----
        private readonly List<(string[] Keys, ComboBox Box)> _custom = new();
        private sealed record Level(string Label, string? Value);

        private void ShowCustom(Option o)
        {
            CustomList.Children.Clear();
            _custom.Clear();
            var options = GraphicsTuner.Options(o.Profile.GameType);
            PresetNote.Text = options.Count == 0 ? "Oyunun ayar dosyası henüz yok; oyunu bir kez açıp kapat." : "Her satırı kendin seç, sonra uygula.";
            foreach (var group in options.GroupBy(x => SettingName(x.Key)))
            {
                var first = group.First();
                bool toggle = first.Low is "0" or "1" && first.High is "0" or "1" && first.Key.StartsWith('b');
                var levels = toggle ? new List<Level> { new("Kapalı", "0"), new("Açık", "1") }.Where(l => l.Value == first.Low || l.Value == first.Medium || l.Value == first.High).ToList()
                    : new[] { ("Düşük", first.Low), ("Orta", first.Medium), ("Yüksek", first.High) }.GroupBy(x => x.Item2).Select(x => new Level($"{x.Last().Item1} ({Short(x.Key)})", x.Key)).ToList();
                int now = levels.FindIndex(l => GraphicsTuner.IsSame(first.Now, l.Value!));
                if (now < 0) { levels.Insert(0, new Level($"Şimdiki ({(toggle ? first.Now == "1" ? "Açık" : "Kapalı" : Short(first.Now))})", null)); now = 0; }
                var box = new ComboBox { ItemsSource = levels, DisplayMemberPath = nameof(Level.Label), SelectedIndex = now, Width = 190, Height = 30 };
                System.Windows.Automation.AutomationProperties.SetName(box, group.Key);
                var name = Text(group.Key, 13, "TextPrimary");
                name.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(box, Dock.Right);
                CustomList.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 6), Children = { box, name } });
                _custom.Add((group.Select(x => x.Key).ToArray(), box));
            }
            ApplyButton.IsEnabled = options.Count > 0;
            UndoButton.IsEnabled = GraphicsTuner.HasBackup(o.Profile.GameType, _root);
        }

        private Dictionary<string, string> CustomChoices() => _custom.Where(c => c.Box.SelectedItem is Level { Value: not null })
            .SelectMany(c => c.Keys.Select(k => (Key: k, ((Level)c.Box.SelectedItem).Value!))).ToDictionary(x => x.Key, x => x.Item2);
    }

    /// <summary>Tepeden başlayıp saat yönünde dolan halka.</summary>
    internal sealed class RingShape : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(RingShape), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(RingShape), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
        public double Thickness { get; init; } = 9;

        protected override void OnRender(DrawingContext drawing)
        {
            double r = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2, cx = ActualWidth / 2, cy = ActualHeight / 2;
            if (r <= 0 || Value <= 0) return;
            double sweep = 359.9 * Math.Clamp(Value, 0, 100) / 100, end = (sweep - 90) * Math.PI / 180;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new System.Windows.Point(cx, cy - r), false, false);
                c.ArcTo(new System.Windows.Point(cx + r * Math.Cos(end), cy + r * Math.Sin(end)), new Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            drawing.DrawGeometry(null, new Pen(Stroke, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
        }
    }
}