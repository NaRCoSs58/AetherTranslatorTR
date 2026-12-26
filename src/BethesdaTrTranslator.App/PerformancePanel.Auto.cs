using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        private sealed class GameTile
        {
            public Option? Game; // boş = bütün oyunlar
            public TextBlock Status = null!;
            public Border Card = null!, Glow = null!;
        }
        private sealed class Meter { public UniformGrid Bars = null!; public TextBlock Text = null!; }

        private readonly NeonDial _dial = new();
        private readonly List<GameTile> _tiles = new();
        private readonly System.Windows.Threading.DispatcherTimer _backTimer = new() { Interval = TimeSpan.FromSeconds(9) };
        private Meter? _cpuMeter, _gpuMeter, _ramMeter;
        private Option? _selected;
        private bool _autoRunning, _backFront, _measured, _presetChosen;
        private int _backIndex, _backRun;

        /// <summary>Oyunun arka plan görselini getirir (boş = bütün oyunlar, sırayla).</summary>
        internal Func<GameType?, int, Task<BitmapImage?>>? Backdrop { get; set; }

        private static Color ColourOf(GameType? game) => game switch
        {
            null => Color.FromRgb(0xE2, 0xE8, 0xF0),
            GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR => Color.FromRgb(0x9C, 0xCB, 0xF5),
            GameType.OblivionClassic => Color.FromRgb(0xE8, 0xBE, 0x5A),
            GameType.OblivionRemastered => Color.FromRgb(0xFF, 0x6A, 0x3D),
            GameType.Fallout4 or GameType.Fallout4VR => Color.FromRgb(0x38, 0xBD, 0xF8),
            GameType.Fallout3 => Color.FromRgb(0xA8, 0xD0, 0x8D),
            GameType.FalloutNV => Color.FromRgb(0xFF, 0x9A, 0x3D),
            _ => Color.FromRgb(0x34, 0xD3, 0x99)
        };
        private Color Accent => ColourOf(_selected?.Profile.GameType);

        private void SetupAuto()
        {
            AutoFace.Children.Insert(0, _dial);
            AutoButton.Click += async (_, _) => await RunAutoAsync(apply: true);
            AutoUndoButton.Click += async (_, _) => await UndoAutoAsync();
            foreach (var b in new[] { AutoSmooth, AutoBalanced, AutoQuality }) b.Click += (_, _) => { if (!_autoRunning) { _presetChosen = true; ResetDial(); } };
            AutoManualButton.Click += (_, _) => ShowTab(1);
            GameCombo.SelectionChanged += (_, _) => FollowCombo(GameCombo);
            SafeCombo.SelectionChanged += (_, _) => FollowCombo(SafeCombo);
            _backTimer.Tick += async (_, _) => await ShowBackAsync();
            IsVisibleChanged += async (_, _) =>
            {
                if (!IsVisible) { _backTimer.Stop(); return; }
                _backTimer.Start();
                await ShowBackAsync();
            };
        }

        private GraphicsPreset AutoPreset => AutoSmooth.IsChecked == true ? GraphicsPreset.Smooth : AutoQuality.IsChecked == true ? GraphicsPreset.Quality : GraphicsPreset.Balanced;

        // Kullanıcı elle seçmedikçe her oyun kendi ölçümüne göre en iyi ayarı alır.
        private (GraphicsPreset Preset, string Reason) Best(Option o) => BestSettings.For(o.Profile.GameType, _hardware!, SessionLog.Load(o.Profile.GameType, _root));
        private GraphicsPreset PresetFor(Option o) => _presetChosen ? AutoPreset : Best(o).Preset;

        // Bilgisayara uygun olan kendiliğinden seçilir; kullanıcı değiştirirse onun seçimi kalır.
        private void ShowPresets(HardwareInfo hardware)
        {
            // Bütün oyunlar seçiliyken tek bir öneri yoktur; her oyun kendi ayarını alır.
            GraphicsPreset? best = _selected == null ? null : Best(_selected).Preset;
            var buttons = new[] { (AutoSmooth, GraphicsPreset.Smooth), (AutoBalanced, GraphicsPreset.Balanced), (AutoQuality, GraphicsPreset.Quality) };
            foreach (var (button, preset) in buttons) button.Content = PresetName(preset) + (preset == best ? " (önerilen)" : "");
            if (!_presetChosen) foreach (var (button, preset) in buttons) button.IsChecked = preset == best;
            ShowCards(hardware);
        }

        private void ShowCards(HardwareInfo hardware)
        {
            if (GameCombo.SelectedItem is not Option o) return;
            var game = o.Profile.GameType;
            CardTitle.Text = $"{o.Label}: ekran kartına göre ayar";
            CardNeeds.Text = GameNeeds.For(game)?.Text ?? "";
            CardRows.Children.Clear();
            for (int i = 0; i < GraphicsTuner.CardList.Count; i++)
            {
                var (memory, cards, _) = GraphicsTuner.CardList[i];
                bool mine = i == HardwareInfo.LevelOf(hardware.MainGpu);
                var name = Text(PresetName(GraphicsTuner.ForCard(game, i)), 12.5, mine ? "AccentGold" : "TextPrimary", bold: true);
                name.Width = 84;
                name.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(name, Dock.Right);
                name.TextAlignment = TextAlignment.Right;
                var row = new Border { Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 5), BorderThickness = new Thickness(1), BorderBrush = GridBrush,
                    Child = new DockPanel { Children = { name, new StackPanel { Children = { Text(memory + (mine ? "  •  senin kartın" : ""), 12.5, "TextPrimary", bold: true), Text(cards, 11.5, "TextSecondary") } } } } };
                if (mine) row.SetResourceReference(Border.BorderBrushProperty, "AccentGold");
                CardRows.Children.Add(row);
            }
        }

        private int ApplyPreset(Option o, GraphicsPreset preset, HardwareInfo hardware)
        {
            hardware = hardware.Now();
            int n = GraphicsTuner.Apply(o.Profile.GameType, preset, _root, null, hardware);
            if (FramePacing.Apply(o.Profile.GameType, hardware, _root)) n++;
            _settings.Battery[o.Profile.GameType.ToString()] = hardware.OnBattery;
            _settings.Applied[o.Profile.GameType.ToString()] = preset;
            _settings.Save(_root);
            if (TexturePack.Plan(o.Profile.GameType, o.Path, hardware) is { } on && TexturePack.Set(o.Profile.GameType, o.Path, on)) n++;
            return n;
        }

        private int UndoPreset(Option o)
        {
            if (_settings.Applied.TryRemove(o.Profile.GameType.ToString(), out _)) _settings.Save(_root);
            return RestoreFiles(o);
        }

        private int RestoreFiles(Option o) => GraphicsTuner.Restore(o.Profile.GameType, _root) + (FramePacing.Restore(o.Profile.GameType, _root) ? 1 : 0) + (TexturePack.Set(o.Profile.GameType, o.Path, on: true) ? 1 : 0);

        private bool HasUndo(Option o) => GraphicsTuner.HasBackup(o.Profile.GameType, _root) || FramePacing.IsActive(o.Profile.GameType, _root) || TexturePack.IsOff(o.Profile.GameType, o.Path);

        // Elle ayar ve denetim sayfalarındaki seçim de aynı oyunu gösterir.
        private void FollowCombo(ComboBox combo)
        {
            if (!_loading && combo.IsDropDownOpen | combo.IsKeyboardFocusWithin && combo.SelectedItem is Option o && _selected != o) SelectGame(o);
        }

        internal void SelectGame(GameType game) { if (_tiles.FirstOrDefault(t => t.Game?.Profile.GameType == game)?.Game is { } o) SelectGame(o); }

        private void SelectGame(Option? game)
        {
            if (_autoRunning) return;
            _selected = game;
            _presetChosen = false;
            if (_hardware != null) ShowPresets(_hardware);
            if (PageCompare.IsVisible) ShowCompare();
            if (game != null) { GameCombo.SelectedItem = game; SafeCombo.SelectedItem = game; }
            ApplyColour();
            ResetDial();
            _backIndex = 0;
            _ = ShowBackAsync();
        }

        private void ApplyColour()
        {
            var brush = Frozen(Accent);
            Resources["AccentGold"] = brush;
            Resources["AccentSecondary"] = brush;
            _dial.SetColour(Accent);
            foreach (var tile in _tiles)
            {
                bool on = tile.Game == _selected;
                var colour = ColourOf(tile.Game?.Profile.GameType);
                tile.Card.BorderBrush = Frozen(on ? colour : Color.FromArgb(0x4C, 0x64, 0x74, 0x8B));
                tile.Glow.Background = new LinearGradientBrush(Color.FromArgb(0x10, colour.R, colour.G, colour.B), Color.FromArgb(0x70, colour.R, colour.G, colour.B), 90);
                tile.Glow.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(260)));
            }
            ShowLevels();
        }

        private void ResetDial()
        {
            AutoBig.Text = "OPTİMİZE ET";
            AutoSmall.Text = "tek tuşla tara ve ayarla";
            _dial.To(0);
            AutoHeadline.Text = _selected == null ? "Bütün oyunların için hazır" : $"{_selected.Label} için hazır";
            AutoStatus.Text = _selected == null ? "Donanımın taranır, her oyun kendi sistem gereksinimine göre ayarlanır. Eski ayarların saklanır." : Describe(_selected);
            AutoUndoButton.IsEnabled = CanUndo();
            AutoManualButton.IsEnabled = _selected == null || GraphicsTuner.Supports(_selected.Profile.GameType);
            AutoPlayButton.Visibility = _selected == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task ShowBackAsync()
        {
            if (Backdrop == null || !IsVisible) return;
            int run = ++_backRun;
            var picture = await Backdrop(_selected?.Profile.GameType, _backIndex++);
            if (picture == null || run != _backRun) return;
            _backFront = !_backFront;
            var (incoming, outgoing) = _backFront ? (BackA, BackB) : (BackB, BackA);
            incoming.Source = picture;
            var time = TimeSpan.FromMilliseconds(900);
            incoming.BeginAnimation(OpacityProperty, new DoubleAnimation(0.62, time));
            outgoing.BeginAnimation(OpacityProperty, new DoubleAnimation(0, time));
        }

        private static string CardLine(GpuInfo gpu)
        {
            var model = GpuCatalog.Identify(gpu)!;
            return gpu.IsIntegrated ? "İşlemciye bağlı ekran birimi"
                : $"{Gb(gpu.VideoMemory)} GB ekran belleği{(model.Laptop ? "  •  dizüstü sürümü" : "")}{(model.Known ? $"  •  {model.Year} nesli" : "")}  •  oyun gücü {model.Power}/6 ({model.PowerName})";
        }

        // ---- Donanım kartları ----
        private void ShowParts()
        {
            if (_hardware is not { } h) return;
            ShowPresets(h);
            PartsLeft.Children.Clear();
            PartsRight.Children.Clear();
            var gpu = h.MainGpu;
            _cpuMeter = Part(PartsLeft, "İşlemci", h.Processor, $"{h.Cores} çekirdek, {h.Threads} iş parçacığı  •  {LevelName(h.CpuLevel)}");
            _ramMeter = Part(PartsLeft, "Bellek", $"{Gb(h.Memory)} GB RAM", $"Ekran {h.ScreenWidth} × {h.ScreenHeight}, {h.RefreshRate} Hz  •  {LevelName(h.MemoryLevel)}");
            Part(PartsLeft, h.IsLaptop ? "Dizüstü bilgisayar" : "Masaüstü bilgisayar", !h.IsLaptop ? "Sürekli tam güç" : h.OnBattery ? "Pilde çalışıyor" : "Fişe takılı",
                !h.IsLaptop ? "Masaüstü gücüne göre ayarlanır" : h.OnBattery ? "Hafif ayar, en çok 40 FPS" : "Dizüstüne göre ayar" + (h.GpuWatts > 0 ? $"  •  kart en çok {h.GpuWatts:0} W" : ""), meter: false);
            _gpuMeter = Part(PartsRight, "Ekran kartı", gpu?.Name ?? "Bulunamadı", gpu == null ? "" : CardLine(gpu));
            int months = gpu?.DriverDate is { } d ? (int)((DateTime.Today - d).TotalDays / 30.4) : 0;
            Part(PartsRight, "Ekran kartı sürücüsü", gpu is { DriverVersion.Length: > 0 } ? gpu.DriverVersion : "Okunamadı",
                gpu?.DriverDate is { } date ? $"{date:dd.MM.yyyy} tarihli{(months >= 12 ? "; yenisi çıkmış olabilir" : "")}" : "", meter: false);
            string? page = gpu?.Vendor switch { "NVIDIA" => "https://www.nvidia.com/Download/index.aspx", "AMD" => "https://www.amd.com/en/support", "Intel" => "https://www.intel.com/content/www/us/en/download-center/home.html", _ => null };
            if (page != null && PartsRight.Children[^1] is Border { Child: StackPanel body })
            {
                var open = new Button { Content = "Üreticinin sürücü sayfası", Padding = new Thickness(8, 3, 8, 3), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
                open.SetResourceReference(StyleProperty, "SecondaryButton");
                open.Click += (_, _) => Guard(AutoStatus, () => Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })?.Dispose());
                body.Children.Add(open);
            }
            if (_tiles.Count != GameCombo.Items.Count + 1) BuildStrip();
            ApplyColour();
        }

        private static string LevelName(int level) => level switch { 0 => "başlangıç", 1 => "orta", 2 => "iyi", _ => "üst düzey" };

        private Meter? Part(StackPanel host, string title, string value, string detail, bool meter = true)
        {
            var head = Text(title, 12, "AccentGold", bold: true);
            var body = new StackPanel { Children = { head, Text(value, 14, "TextPrimary", bold: true), Text(detail, 12, "TextSecondary") } };
            Meter? result = null;
            if (meter)
            {
                result = new Meter { Bars = new UniformGrid { Rows = 1, Height = 9, Margin = new Thickness(0, 8, 0, 0) }, Text = Text(" ", 11.5, "TextSecondary") };
                for (int i = 0; i < 24; i++) result.Bars.Children.Add(new Rectangle { Margin = new Thickness(0, 0, 3, 0), Fill = GridBrush });
                result.Text.Margin = new Thickness(0, 3, 0, 0);
                body.Children.Add(result.Bars);
                body.Children.Add(result.Text);
            }
            host.Children.Add(new Border { Style = (Style)Resources["PerfCard"], Background = Frozen(Color.FromArgb(0xD0, 0x0B, 0x0F, 0x16)), Margin = new Thickness(0, 3, 0, 3), Child = body });
            return result;
        }

        private double _cpuNow, _gpuNow, _ramNow;
        private void ShowLevels(double cpu, double gpu, double ram) { _measured = true; _cpuNow = cpu; _gpuNow = gpu; _ramNow = ram; if (PageAuto.IsVisible) ShowLevels(); }
        private void ShowLevels()
        {
            var on = Frozen(Accent);
            foreach (var (meter, value) in new[] { (_cpuMeter, _cpuNow), (_gpuMeter, _gpuNow), (_ramMeter, _ramNow) })
            {
                if (meter == null) continue;
                int lit = (int)Math.Round(Math.Clamp(value, 0, 100) * 0.24);
                for (int i = 0; i < meter.Bars.Children.Count; i++) ((Rectangle)meter.Bars.Children[i]).Fill = i < lit ? on : GridBrush;
                meter.Text.Text = _measured ? $"Şu an %{value:0} {(meter == _ramMeter ? "dolu" : "kullanımda")}" : "Ölçülüyor…";
            }
        }

        private static TextBlock Text(string text, double size, string brush, bool bold = false)
        {
            var t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        // ---- Alttaki oyun şeridi ----
        private void BuildStrip()
        {
            GameStrip.Children.Clear();
            _tiles.Clear();
            foreach (var game in GameCombo.Items.OfType<Option>().Select(o => (Option?)o).Prepend(null))
            {
                var tile = new GameTile { Game = game, Status = Text(" ", 11.5, "TextSecondary"), Glow = new Border { Opacity = 0, IsHitTestVisible = false } };
                tile.Status.TextAlignment = TextAlignment.Center;
                tile.Status.TextWrapping = TextWrapping.NoWrap;
                tile.Status.TextTrimming = TextTrimming.CharacterEllipsis;
                tile.Status.Margin = new Thickness(4, 0, 4, 5);
                FrameworkElement face = game != null && Logo(game.Profile.GameType) is { } logo
                    ? new Image { Source = logo, Stretch = Stretch.Uniform, Margin = new Thickness(10, 8, 10, 4) }
                    : new TextBlock { Text = game?.Label ?? "Bütün oyunlar", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 4, 6, 0) };
                var body = new Grid { RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
                Grid.SetRow(tile.Status, 1);
                Grid.SetRowSpan(tile.Glow, 2);
                body.Children.Add(tile.Glow);
                body.Children.Add(face);
                body.Children.Add(tile.Status);
                tile.Card = new Border { Height = 76, Background = Frozen(Color.FromArgb(0xD0, 0x0B, 0x0F, 0x16)), BorderThickness = new Thickness(1), Child = body };
                var button = new Button { Content = tile.Card, Margin = new Thickness(4, 0, 4, 0), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = game?.Label ?? "Bütün oyunları tek seferde ayarla", Template = (ControlTemplate)Resources["BareButton"] };
                System.Windows.Automation.AutomationProperties.SetName(button, game?.Label ?? "Bütün oyunlar");
                button.Click += (_, _) => SelectGame(game);
                button.MouseEnter += (_, _) => { if (tile.Game != _selected) tile.Glow.BeginAnimation(OpacityProperty, new DoubleAnimation(0.5, TimeSpan.FromMilliseconds(160))); };
                button.MouseLeave += (_, _) => { if (tile.Game != _selected) tile.Glow.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200))); };
                GameStrip.Children.Add(button);
                _tiles.Add(tile);
            }
            foreach (var tile in _tiles) tile.Status.Text = tile.Game is not { } o ? "tek seferde" : ShortState(o);
            ResetDial();
        }

        private string ShortState(Option o) => _hardware != null && GraphicsTuner.Supports(o.Profile.GameType) ? $"Önerilen: {PresetName(Best(o).Preset)}" : "Oyun açıkken destek";

        private bool CanUndo() => new GameBooster(_root).WindowsApplied || GameCombo.Items.OfType<Option>().Any(o => GraphicsTuner.Supports(o.Profile.GameType) && HasUndo(o));

        private string Describe(Option o)
        {
            var game = o.Profile.GameType;
            if (game == GameType.Fallout76) return "Fallout 76'nın dosyalarına ve ayarlarına dokunulmaz; Windows ayarları yapılır, oyun açıkken destek verilir. " + GameNeeds.For(game)?.Text;
            if (!GraphicsTuner.Supports(game)) return "Bu oyunun grafik ayarı kendi menüsündedir; Windows ayarları yapılır, oyun açıkken destek verilir. " + GameNeeds.For(game)?.Text;
            if (GraphicsTuner.FileFor(game) is not { } f || !File.Exists(f)) return "Oyunun ayar dosyası henüz yok; oyunu bir kez açıp kapat.";
            if (_hardware == null) return string.Empty;
            var (best, reason) = Best(o);
            var chosen = PresetFor(o);
            string pace = !FramePacing.SplitsRefresh(game, _hardware) ? "" : _hardware.MainGpu?.Vendor == "NVIDIA" ? $" {_hardware.RefreshRate} Hz kare kilidi açılıp {FramePacing.Target(_hardware)} FPS'e sabitlenir."
                : $" Ekranın {_hardware.RefreshRate} Hz; bu oyun bu hızda takılabilir, Windows görüntü ayarından 60 Hz seçmek düzeltir.";
            string text = chosen > best ? $"{PresetName(chosen)} ayarı bu bilgisayar için ağır; oyun takılabilir. Önerilen: {PresetName(best)}." + pace : $"{PresetName(chosen)} ayarı yapılacak. {(chosen == best ? reason : "Eski ayarın saklanır.")}" + pace;
            return TexturePack.Plan(game, o.Path, _hardware) == false ? text + " 8 GB ekran belleği isteyen HD doku paketi de kapatılacak." : text;
        }

        private static string PresetName(GraphicsPreset p) => p switch { GraphicsPreset.Smooth => "Performans", GraphicsPreset.Quality => "Kaliteli", _ => "Dengeli" };

        private static ImageSource? Logo(GameType game)
        {
            string? file = game switch
            {
                GameType.SkyrimSE or GameType.SkyrimLE => "skyrim_logo.png", GameType.Fallout4 => "fallout4_logo.png", GameType.Fallout3 => "fallout3_logo.png", GameType.FalloutNV => "fallout_nv_logo.png",
                GameType.Fallout76 => "fallout76_logo.png", GameType.OblivionClassic => "oblivion_logo.png", GameType.OblivionRemastered => "oblivion_remastered_logo.png", _ => null
            };
            return file == null ? null : DecodeAsset(file);
        }

        private static ImageSource? DecodeAsset(string file)
        {
            try
            {
                var b = new BitmapImage();
                b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/AetherTranslatorTR;component/Assets/" + file); b.DecodePixelWidth = 260; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit();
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
            _dial.To(percent);
        }

        private static void Mark(GameTile tile, string text, string? detail = null)
        {
            tile.Status.Text = text;
            tile.Status.ToolTip = detail;
            tile.Status.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(300)));
        }

        internal async Task RunAutoAsync(bool apply)
        {
            if (_autoRunning || _root.Length == 0 || _tiles.Count == 0) return;
            _autoRunning = true;
            GameStrip.IsHitTestVisible = AutoButton.IsHitTestVisible = AutoUndoButton.IsEnabled = AutoManualButton.IsEnabled = false;
            int settings = 0;
            var skipped = new List<string>();
            _dial.Spin(true);
            AutoHeadline.Text = "Taranıyor";
            AutoStatus.Text = " ";
            try
            {
                Progress(4, "Donanım taranıyor");
                var hardware = await Task.Run(HardwareInfo.Detect);
                _hardware = hardware;
                ShowParts();
                Progress(18, "Ekran kartı ve sürücü okundu");
                await Task.Delay(300);
                var targets = _tiles.Where(t => t.Game != null && (_selected == null || t.Game == _selected)).ToList();
                for (int i = 0; i < targets.Count; i++)
                {
                    var (tile, o) = (targets[i], targets[i].Game!);
                    var game = o.Profile.GameType;
                    Progress(20 + 62.0 * i / targets.Count, o.Label);
                    Mark(tile, "Taranıyor…");
                    await Task.Delay(320); // sıradaki oyun gözle izlenebilsin
                    if (!GraphicsTuner.Supports(game)) { Mark(tile, "Destek hazır", Describe(o)); continue; }
                    if (GraphicsTuner.FileFor(game) is not { } file || !File.Exists(file)) { Mark(tile, "Oyunu bir kez aç", Describe(o)); skipped.Add($"{o.Label}: ayar dosyası yok, oyunu bir kez açıp kapat"); continue; }
                    try
                    {
                        if (await Task.Run(() => Core.Automation.ModAutoTranslator.IsGameRunning(o.Profile))) { Mark(tile, "Oyun açık"); skipped.Add($"{o.Label} açık; kapatınca yeniden dene"); continue; }
                        var preset = PresetFor(o);
                        int n = await Task.Run(() => apply ? ApplyPreset(o, preset, hardware) : GraphicsTuner.Plan(game, preset, null, hardware).Count + (TexturePack.Plan(game, o.Path, hardware) == null ? 0 : 1));
                        settings += n;
                        Mark(tile, n == 0 ? "✓ Zaten uygun" : apply ? $"✓ {n} ayar yapıldı" : $"{n} ayar bulundu");
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Mark(tile, "Yazılamadı", ex.Message); skipped.Add($"{o.Label}: ayar dosyası yazılamadı"); }
                }
                Progress(86, "Windows oyun ayarları");
                if (apply)
                {
                    var exes = targets.SelectMany(t => t.Game!.Profile.ExecutableNames.Select(e => Path.Combine(t.Game.Path, e))).Where(File.Exists).ToList();
                    settings += (await Task.Run(() => new GameBooster(_root).ApplyWindows(exes, hardware.HasTwoGpus, hardware.IntegratedDrivesScreen))).Count;
                    _settings.Boost = true;
                    BoostCheck.IsChecked = true;
                    _settings.Save(_root);
                    SettingsChanged?.Invoke();
                }
                await Task.Delay(400);
                Progress(100, settings == 0 ? "zaten en uygun ayarda" : apply ? $"{settings} ayar yapıldı" : $"{settings} ayar bulundu");
                AutoBig.Text = skipped.Count == 0 ? "HAZIR" : "BİTTİ";
                AutoHeadline.Text = !apply ? "Tarama bitti" : _selected == null ? "Oyunların optimize edildi" : $"{_selected.Label} optimize edildi";
                AutoStatus.Text = skipped.Count > 0 ? string.Join(". ", skipped) + "." : "Oyun açılınca destek kendiliğinden başlar. Eski ayarlarına istediğin an dönebilirsin.";
                SelectRecommended();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                AutoBig.Text = "DURDU";
                AutoSmall.Text = "yeniden dene";
                AutoHeadline.Text = "Tamamlanamadı";
                AutoStatus.Text = ex.Message;
            }
            finally
            {
                _autoRunning = false;
                _dial.Spin(false);
                GameStrip.IsHitTestVisible = AutoButton.IsHitTestVisible = true;
                AutoUndoButton.IsEnabled = CanUndo();
                AutoManualButton.IsEnabled = _selected == null || GraphicsTuner.Supports(_selected.Profile.GameType);
            }
        }

        private async Task UndoAutoAsync()
        {
            if (_autoRunning) return;
            _autoRunning = true;
            AutoUndoButton.IsEnabled = false;
            string? result = null;
            try
            {
                int count = 0, open = 0;
                foreach (var tile in _tiles.Where(t => t.Game != null && (_selected == null || t.Game == _selected)))
                {
                    var game = tile.Game!.Profile.GameType;
                    if (!GraphicsTuner.Supports(game) || !HasUndo(tile.Game)) continue;
                    if (await Task.Run(() => Core.Automation.ModAutoTranslator.IsGameRunning(tile.Game.Profile))) { open++; Mark(tile, "Oyun açık"); continue; }
                    int n = await Task.Run(() => UndoPreset(tile.Game));
                    count += n;
                    Mark(tile, $"{n} ayar geri alındı");
                }
                if (_selected == null) count += await Task.Run(() => new GameBooster(_root).RestoreWindows());
                result = $"{count} ayar eski hâline döndü." + (open > 0 ? " Açık olan oyunun ayarı geri alınmadı." : "");
                RefreshPlan();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { result = "Geri alınamadı: " + ex.Message; }
            finally { _autoRunning = false; ResetDial(); AutoStatus.Text = result ?? string.Empty; }
        }
        // ---- Önce / sonra ----
        internal void ShowCompare(System.Collections.Generic.List<PlaySession>? sample = null)
        {
            CompareGrid.Children.Clear();
            CompareGrid.ColumnDefinitions.Clear();
            CompareHistory.Children.Clear();
            var o = _selected ?? GameCombo.SelectedItem as Option;
            if (o == null || _hardware == null) return;
            var sessions = sample ?? SessionLog.Load(o.Profile.GameType, _root);
            var (before, after) = SessionLog.Compare(sessions);
            CompareTitle.Text = o.Label + (sample == null ? "" : "  (örnek veri)");
            CompareNote.Text = after == null ? "Henüz kayıt yok. Oyunu buradan başlat, en az 3 dakika dolaş; oyunu kapatınca sonucun burada görünür."
                : before == null ? "İlk ölçüm kaydedildi. Ayarı değiştirip aynı yerde yeniden oynayınca fark yan yana görünür."
                : (before.Measured && after.Measured ? Verdict(before, after) : "FPS iki oturumda da ölçülmediği için yalnız yük karşılaştırılıyor. ") + "En doğru sonuç için oyunun aynı yerinde dolaş.";
            if (after == null) return;
            var columns = new[] { ("Önce", before), ("Sonra", after) }.Where(c => c.Item2 != null).ToList();
            for (int i = 0; i < columns.Count; i++)
            {
                if (i > 0) CompareGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                CompareGrid.ColumnDefinitions.Add(new ColumnDefinition());
                var (title, s) = (columns[i].Item1, columns[i].Item2!);
                var body = new StackPanel { Children = { Text(columns.Count == 1 ? "Şimdiki ayar" : title, 13, "AccentGold", bold: true), Text($"{LabelName(s.Label)}  •  {s.Ended:dd.MM.yyyy HH:mm}  •  {s.Minutes:0} dakika", 12, "TextSecondary") } };
                var big = Text(s.Fps is { } f ? $"{f:0} FPS" : "FPS ölçülmedi", s.Fps == null ? 20 : 36, "TextPrimary", bold: true);
                big.Margin = new Thickness(0, 6, 0, 4);
                body.Children.Add(big);
                double top = Math.Max(60, columns.Max(c => c.Item2!.Fps ?? 0));
                if (s.Fps is { } fps) Bar(body, "Ortalama FPS", fps, top, $"{fps:0}");
                if (s.Low1 is { } low) Bar(body, "En yavaş anlar (FPS)", low, top, $"{low:0}");
                if (s.StuttersPerMinute is { } st) Bar(body, "Dakikada takılma", st, Math.Max(10, columns.Max(c => c.Item2!.StuttersPerMinute ?? 0)), $"{st:0.#}");
                if (s.VideoMemoryPeak is { } v) Bar(body, "Ekran belleği (en çok)", v, 100, $"%{v:0}");
                if (s.Gpu is { } g) Bar(body, "Ekran kartı", g, 100, $"%{g:0}");
                Bar(body, "İşlemci", s.Cpu, 100, $"%{s.Cpu:0}");
                Bar(body, "Bellek (en çok)", s.MemoryPeak, 100, $"%{s.MemoryPeak:0}");
                var card = new Border { Style = (Style)Resources["PerfCard"], Child = body };
                Grid.SetColumn(card, i * 2);
                CompareGrid.Children.Add(card);
            }
            if (sessions.Count > 1) CompareHistory.Children.Add(Text("Son oturumlar", 13, "AccentGold", bold: true));
            if (sessions.Count > 1)
                foreach (var s in sessions.AsEnumerable().Reverse().Take(8))
                    CompareHistory.Children.Add(Text($"{s.Ended:dd.MM HH:mm}   {LabelName(s.Label)}   {(s.Fps is { } f ? $"{f:0} FPS, en yavaş {s.Low1:0}" : "FPS ölçülmedi")}   {s.Minutes:0} dakika", 12.5, "TextPrimary"));
        }

        private static string Verdict(PlaySession before, PlaySession after)
        {
            double fps = after.Fps!.Value - before.Fps!.Value, low = after.Low1!.Value - before.Low1!.Value;
            string Sign(double v) => (v >= 0 ? "+" : "") + v.ToString("0");
            return Math.Abs(fps) < 2 && Math.Abs(low) < 2 ? "Belirgin bir fark yok. " : $"Ortalama {Sign(fps)} FPS, en yavaş anlarda {Sign(low)} FPS. ";
        }

        private static string LabelName(string label) => Enum.TryParse<GraphicsPreset>(label, out var p) ? PresetName(p) : label == "elle" ? "Kendi ayarın" : "Oyunun ayarı";

        private void Bar(StackPanel host, string name, double value, double top, string text)
        {
            var row = new Grid { Margin = new Thickness(0, 5, 0, 0), ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(150) }, new ColumnDefinition(), new ColumnDefinition { Width = new GridLength(52) } } };
            var fill = new Rectangle { Height = 9, HorizontalAlignment = HorizontalAlignment.Stretch, RenderTransformOrigin = new System.Windows.Point(0, 0.5), RenderTransform = new ScaleTransform(0, 1), Fill = Frozen(Accent) };
            fill.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(Math.Clamp(value / Math.Max(1, top), 0, 1), TimeSpan.FromMilliseconds(600)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            var track = new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { new Rectangle { Height = 9, Fill = GridBrush }, fill } };
            var number = Text(text, 12.5, "TextPrimary", bold: true);
            number.TextAlignment = TextAlignment.Right;
            Grid.SetColumn(track, 1);
            Grid.SetColumn(number, 2);
            row.Children.Add(Text(name, 12.5, "TextSecondary"));
            row.Children.Add(track);
            row.Children.Add(number);
            host.Children.Add(row);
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
            UndoButton.IsEnabled = HasUndo(o);
        }

        private Dictionary<string, string> CustomChoices() => _custom.Where(c => c.Box.SelectedItem is Level { Value: not null })
            .SelectMany(c => c.Keys.Select(k => (Key: k, ((Level)c.Box.SelectedItem).Value!))).ToDictionary(x => x.Key, x => x.Item2);
    }
}
