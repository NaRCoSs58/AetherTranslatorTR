using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using BethesdaTrTranslator.Core.Deployment.Health;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;
using Path = System.IO.Path;

namespace BethesdaTrTranslator.App
{
    internal sealed class PerformanceSettings
    {
        public bool Boost { get; set; } = true;
        public bool Overlay { get; set; } = true;
        public OverlayView OverlayView { get; set; }
        public OverlayCorner OverlayCorner { get; set; }
        /// <summary>Oyun başına elle seçilen başlatma yolu; boşsa en uygunu kullanılır.</summary>
        public Dictionary<string, LaunchKind> Launch { get; set; } = new();
        /// <summary>Programın son uyguladığı ayar; başka bir program topluca değiştirirse geri yazılır.</summary>
        public System.Collections.Concurrent.ConcurrentDictionary<string, GraphicsPreset> Applied { get; set; } = new();
        /// <summary>Ayarın en son hangi durumda yazıldığı: true = pilde.</summary>
        public System.Collections.Concurrent.ConcurrentDictionary<string, bool> Battery { get; set; } = new();

        /// <summary>Başka programın bozduğu ayarı geri yazar, fiş durumu değiştiyse ayarı ona göre yeniler; yapılanları anlatır. Oyun kapalıyken çağrılır.</summary>
        public List<string> KeepApplied(IEnumerable<GameProfile> games, string root)
        {
            var notes = new List<string>();
            HardwareInfo? hardware = null;
            foreach (var g in games)
            {
                string key = g.GameType.ToString();
                bool chosen = Applied.TryGetValue(key, out var preset);
                if (!chosen && !FramePacing.IsActive(g.GameType, root)) continue;
                hardware ??= (_keeper ??= HardwareInfo.Detect()).Now(); // karta göre yazılan satırlar yine aynı karta göre denetlenir
                bool switched = chosen && (Battery.TryGetValue(key, out bool was) && was) != hardware.OnBattery;
                int n = !chosen ? 0 : switched ? GraphicsTuner.Apply(g.GameType, preset, root, null, hardware) : GraphicsTuner.Keep(g.GameType, preset, root, null, hardware);
                bool paced = FramePacing.Apply(g.GameType, hardware, root);
                if (switched) { Battery[key] = hardware.OnBattery; Save(root); }
                if (n == 0 && !paced) continue;
                notes.Add($"{g.DisplayName}: " + string.Join("; ", new[]
                {
                    switched ? (hardware.OnBattery ? "pilde olduğun için hafif ayar yazıldı" : "fişe takılı olduğun için normal ayar geri yazıldı")
                        : n > 0 ? "grafik ayarı seçtiğin ayara göre yenilendi (NVIDIA App ya da program güncellemesi değiştirmiş olabilir)" : null,
                    paced ? $"kare hızı en çok {FramePacing.Target(hardware)} FPS'e sabitlendi" : null
                }.Where(x => x != null)) + ".");
            }
            return notes;
        }

        private static HardwareInfo? _keeper;

        public static PerformanceSettings Load(string root)
        {
            try { return JsonSerializer.Deserialize<PerformanceSettings>(File.ReadAllText(FileIn(root))) ?? new(); }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
        }
        public void Save(string root)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileIn(root))!);
            File.WriteAllText(FileIn(root), JsonSerializer.Serialize(this));
        }
        private static string FileIn(string root) => Path.Combine(root, "Performans", "ayar.json");
    }

    public partial class PerformancePanel : UserControl
    {
        private sealed record Option(string Label, GameProfile Profile, string Path);
        private sealed record Point(string Label, string Folder);

        private readonly Gauge _cpu = new("İşlemci"), _gpu = new("Ekran kartı"), _ram = new("Bellek (RAM)"), _vram = new("Ekran belleği");
        private readonly Queue<(double Cpu, double Gpu)> _history = new();
        private string _root = string.Empty;
        private HardwareInfo? _hardware;
        private IReadOnlyList<(GameProfile Profile, string Path)> _games = Array.Empty<(GameProfile, string)>();
        private PerformanceSettings _settings = new();
        private bool _loading, _busy;

        public event Action? CloseRequested, FpsRequested, SmoothRequested, SettingsChanged;
        internal PerformanceSettings Settings => _settings;

        public PerformancePanel()
        {
            InitializeComponent();
            foreach (var g in new[] { _cpu, _gpu, _ram, _vram }) Gauges.Children.Add(g);
            CloseButton.Click += (_, _) => CloseRequested?.Invoke();
            FpsButton.Click += (_, _) => FpsRequested?.Invoke();
            SmoothButton.Click += (_, _) => SmoothRequested?.Invoke();
            foreach (var b in new[] { PlayButton, ComparePlayButton, AutoPlayButton }) b.Click += (_, _) => Play();
            GameCombo.SelectionChanged += async (_, _) => await ShowLaunchAsync();
            LaunchCombo.SelectionChanged += (_, _) => ChooseLaunch();
            TabCompare.Checked += (_, _) => ShowCompare();
            foreach (var (tab, page) in new (RadioButton, FrameworkElement)[] { (TabAuto, PageAuto), (TabLive, PageLive), (TabCompare, PageCompare), (TabGame, PageGame), (TabSafe, PageSafe) })
                tab.Checked += (_, _) => ShowPage(page);
            GameCombo.SelectionChanged += (_, _) => SelectRecommended();
            foreach (var b in new[] { PresetSmooth, PresetBalanced, PresetQuality, PresetCustom }) b.Checked += (_, _) => RefreshPlan();
            ApplyButton.Click += (_, _) => Guard(GameStatus, ApplyGame);
            UndoButton.Click += (_, _) => Guard(GameStatus, UndoGame);
            WindowsButton.Click += (_, _) => Guard(WindowsStatus, ApplyWindows);
            WindowsUndoButton.Click += (_, _) => Guard(WindowsStatus, () =>
            {
                int n = new GameBooster(_root).RestoreWindows();
                WindowsStatus.Text = n > 0 ? $"{n} Windows ayarı eski hâline döndü." : "Geri alınacak ayar yok.";
            });
            BoostCheck.Click += (_, _) => { _settings.Boost = BoostCheck.IsChecked == true; _settings.Save(_root); SettingsChanged?.Invoke(); };
            foreach (var c in new[] { OverlayCombo, CornerCombo }) c.SelectionChanged += (_, _) => ChooseOverlay();
            SafeCombo.SelectionChanged += (_, _) =>
            {
                Problems.ItemsSource = null;
                EnglishFixButton.Visibility = Visibility.Collapsed;
                RefreshPoints();
                bool online = (SafeCombo.SelectedItem as Option)?.Profile.GameType == GameType.Fallout76;
                EnglishButton.Visibility = (SafeCombo.SelectedItem as Option)?.Profile.GameType is GameType.Fallout76 or GameType.OblivionRemastered or null ? Visibility.Collapsed : Visibility.Visible;
                EnglishOpenButton.Visibility = EnglishButton.IsVisible && File.Exists(EnglishFile) ? Visibility.Visible : Visibility.Collapsed;
                TextButton.Visibility = online ? Visibility.Visible : Visibility.Collapsed;
                ScanButton.Content = online ? "Oyun metinlerini denetle" : "Mod çakışmalarını tara";
                LootButton.Visibility = PointButton.Visibility = online ? Visibility.Collapsed : Visibility.Visible;
                ShowTextUndo();
            };
            TextButton.Click += async (_, _) =>
            {
                if (SafeCombo.SelectedItem is not Option game || GameOpen(game, SafeStatus)) return;
                await RunAsync("Eksik metinler ekleniyor…", o =>
                {
                    int n = OnlineTextTable.Repair(o.Path, _root);
                    return (new List<ModProblem>(), n > 0 ? $"{n:N0} eksik satır eklendi; eski dosya yedeklendi. Oyun güncellenince yeni satırlar kendiliğinden eklenir." : "Eksik metin yok.");
                });
                ShowTextUndo();
            };
            TextUndoButton.Click += async (_, _) =>
            {
                if (SafeCombo.SelectedItem is not Option game || GameOpen(game, SafeStatus)) return;
                await RunAsync("Geri alınıyor…", o => (new List<ModProblem>(), $"{OnlineTextTable.Restore(o.Path, _root)} metin dosyası onarımdan önceki hâline döndü."));
                ShowTextUndo();
            };
            ScanButton.Click += async (_, _) => await RunAsync("Eklentiler okunuyor…", o =>
            {
                if (o.Profile.GameType == GameType.Fallout76)
                {
                    var old = OnlineTextTable.Check(o.Path);
                    return (old.Select(t => new ModProblem(ProblemLevel.Warning, $"{t.Name}: {t.Missing:N0} satır eksik",
                            $"Bu eski metin dosyası oyunun güncel dosyasının önüne geçiyor (kaynak: {t.Source}). Eksik satırlar oyunda LOOKUP FAILED diye görünür.")).ToList(),
                        old.Count > 0 ? "Eski metin dosyası bulundu. \"Eksik metinleri tamamla\" düğmesi yalnız eksik satırları ekler." : "Oyun metinlerinde eksik yok.");
                }
                if (!ConflictScanner.Supports(o.Profile.GameType)) return (new List<ModProblem>(), "Bu oyunda mod çakışması taranmaz.");
                var found = ConflictScanner.Scan(o.Profile.GameType, o.Path).Concat(ModDoctor.Examine(o.Profile.GameType, o.Path)).Concat(FileConflicts.Scan(o.Profile, o.Path))
                    .Concat(CrashCatcher.Latest(o.Profile.GameType, _root) is { } crash ? new[] { CrashCatcher.Explain(crash) } : Array.Empty<ModProblem>()).OrderByDescending(p => p.Level).ToList();
                int critical = found.Count(p => p.Level == ProblemLevel.Critical);
                return (found, critical > 0 ? $"{critical} önemli sorun bulundu; önce bunları düzelt."
                    : found.Count > 0 ? "Oyunun açılmasını engelleyen bir sorun yok. Aşağıdaki uyarılara ve aynı şeyi değiştiren modlara göz at."
                    : "Sorun bulunmadı.");
            });
            EnglishButton.Click += async (_, _) => await FindEnglishAsync();
            EnglishFixButton.Click += async (_, _) => { if (SafeCombo.SelectedItem is Option o && !GameOpen(o, SafeStatus)) await FindEnglishAsync(fix: true); };
            EnglishOpenButton.Click += (_, _) => { if (File.Exists(EnglishFile)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(EnglishFile) { UseShellExecute = true })?.Dispose(); };
            LineFixButton.Click += (_, _) => ShowLineFix();
            DriversButton.Click += async (_, _) => await ShowOldDriversAsync();
            FilesButton.Click += async (_, _) => await RunAsync("Oyun dosyaları denetleniyor…", o =>
            {
                var report = GameHealthService.Analyze(o.Profile, o.Path, deep: false);
                var list = report.Findings.OrderByDescending(f => f.Severity).Select(f => new ModProblem((ProblemLevel)(int)f.Severity, f.Message, f.Recommendation)).ToList();
                return (list, list.Any(p => p.Level == ProblemLevel.Critical) ? "Önemli bulgu var. Oyun kapalıyken Steam'de \"Oyun dosyalarının bütünlüğünü doğrula\" eksikleri tamamlar." : "Önemli bir eksik bulunmadı.");
            });
            TabSafe.Checked += (_, _) => { if (Problems.ItemsSource == null) ScanButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
            LootButton.Click += (_, _) => { if (SafeCombo.SelectedItem is Option o) SafeStatus.Text = LootLauncher.Launch(o.Profile.GameType, o.Path, autoSort: true) ?? "LOOT açıldı."; };
            PointButton.Click += async (_, _) => await RunAsync("Yedekleniyor…", o =>
            {
                if (!SafePoint.Supports(o.Profile.GameType)) return (null, "Fallout 76 ayarlarına ve dosyalarına dokunulmaz; kayıtlar Bethesda sunucusundadır.");
                SafePoint.Create(o.Profile.GameType, _root);
                return (null, "Güvenli nokta oluşturuldu.");
            });
            RestoreButton.Click += async (_, _) => await RestoreAsync();
            SetupAuto();
            Graph.SizeChanged += (_, _) => DrawGraph();
        }

        private bool _overlayLoading;

        private void ChooseOverlay()
        {
            if (_overlayLoading || _root.Length == 0 || OverlayCombo.SelectedIndex < 0 || CornerCombo.SelectedIndex < 0) return;
            _settings.Overlay = OverlayCombo.SelectedIndex < 3;
            if (_settings.Overlay) _settings.OverlayView = (OverlayView)OverlayCombo.SelectedIndex;
            _settings.OverlayCorner = (OverlayCorner)CornerCombo.SelectedIndex;
            CornerCombo.IsEnabled = _settings.Overlay;
            _settings.Save(_root);
            SettingsChanged?.Invoke();
        }

        internal void Setup(string root, PerformanceSettings settings, HardwareInfo? hardware, IReadOnlyList<(GameProfile, string)> games, GameType? current)
        {
            _root = root; _settings = settings; _games = games;
            BoostCheck.IsChecked = settings.Boost;
            _overlayLoading = true;
            OverlayCombo.SelectedIndex = settings.Overlay ? (int)settings.OverlayView : 3;
            CornerCombo.SelectedIndex = (int)settings.OverlayCorner;
            CornerCombo.IsEnabled = settings.Overlay;
            _overlayLoading = false;
            if (hardware != null && _hardware == null)
            {
                _hardware = hardware;
                var gpu = hardware.MainGpu;
                Subtitle.Text = $"{gpu?.Name ?? "Ekran kartı bulunamadı"}  •  {hardware.Processor}  •  {Gb(hardware.Memory)} GB RAM";
                Specs.Children.Clear();
                Spec("İşlemci", $"{hardware.Processor} ({hardware.Cores} çekirdek, {hardware.Threads} iş parçacığı)");
                foreach (var g in hardware.Gpus) Spec(g.IsIntegrated ? "Dahili ekran kartı" : "Ekran kartı", $"{g.Name}{(g.IsIntegrated ? "" : $", {Gb(g.VideoMemory)} GB, {GpuCatalog.Identify(g)!.PowerName.ToLowerInvariant()} sınıf")}{(g.DriverVersion.Length > 0 ? $", sürücü {g.DriverVersion}" : "")}");
                Spec("Bellek", string.Join(" + ", hardware.Modules.Select(m => $"{m.Size >> 30} GB")) + (hardware.Modules.Count > 0 && hardware.Modules[0].SpeedMhz > 0 ? $", {(hardware.Modules[0].Kind.Length > 0 ? hardware.Modules[0].Kind + " " : "")}{hardware.Modules.Min(m => m.SpeedMhz)} MHz" : $"{Gb(hardware.Memory)} GB"));
                Spec("Ekran", $"{hardware.ScreenWidth} × {hardware.ScreenHeight}, {hardware.RefreshRate} Hz");
                Spec("Bilgisayar", (hardware.IsLaptop ? "Dizüstü" + (hardware.GpuWatts > 0 ? $", ekran kartı gücü en çok {hardware.GpuWatts:0} W" : "") : "Masaüstü") + (hardware.FastCores > 0 && hardware.FastCores < hardware.Cores ? $", {hardware.FastCores} hızlı çekirdek" : ""));
                if (hardware.Disks.Count > 0) Spec("Diskler", string.Join(", ", hardware.Disks.Select(d => $"{d.Letter} {(d.Spinning ? "HDD (yavaş)" : "SSD")}")));
                Spec("Sistem", hardware.Windows);
                _ = ShowDiskSpeedAsync(root, hardware.OnBattery);
            }
            var options = games.Select(g => new Option(ShortName(g.Item1.GameType), g.Item1, g.Item2)).ToList();
            if (GameCombo.Items.Count != options.Count)
            {
                _loading = true;
                GameCombo.ItemsSource = options;
                SafeCombo.ItemsSource = options;
                int index = Math.Max(0, options.FindIndex(o => o.Profile.GameType == current));
                GameCombo.SelectedIndex = SafeCombo.SelectedIndex = options.Count > 0 ? index : -1;
                _loading = false;
            }
            SelectRecommended();
            RefreshPoints();
            if (!_autoRunning) ShowParts();
        }

        private static string ShortName(GameType type) => type switch
        {
            GameType.SkyrimSE => "Skyrim Special Edition", GameType.SkyrimLE => "Skyrim (2011)", GameType.SkyrimVR => "Skyrim VR", GameType.Fallout4 => "Fallout 4", GameType.Fallout4VR => "Fallout 4 VR",
            GameType.Fallout76 => "Fallout 76", GameType.Fallout3 => "Fallout 3", GameType.FalloutNV => "Fallout: New Vegas", GameType.OblivionClassic => "Oblivion", _ => "Oblivion Remastered"
        };

        private static string Gb(long bytes) => Math.Round(bytes / (double)(1L << 30)).ToString("0");

        private async System.Threading.Tasks.Task ShowDiskSpeedAsync(string root, bool onBattery)
        {
            if (App.IsPreview) return;
            var speed = await System.Threading.Tasks.Task.Run(() => DiskSpeed.Remembered(root, onBattery));
            string drive = System.IO.Path.GetPathRoot(root)?.TrimEnd('\\') ?? "";
            if (speed != null) Spec("Disk hızı", $"{drive} yazma {speed.Write:N0} MB/sn, okuma {speed.Read:N0} MB/sn");
            else if (onBattery) Spec("Disk hızı", "Bilgisayar fişe takılınca ölçülür");
        }

        private void Spec(string name, string value)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            var label = new TextBlock { Text = name, Width = 118, FontSize = 12, FontWeight = FontWeights.SemiBold };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            var text = new TextBlock { Text = value, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            row.Children.Add(label); row.Children.Add(text);
            Specs.Children.Add(row);
        }

        private void ShowPage(FrameworkElement page)
        {
            foreach (var p in new FrameworkElement[] { PageAuto, PageLive, PageCompare, PageGame, PageSafe }) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
            PageTransition.SlideIn(page);
        }

        internal void ShowCustomChoices() => PresetCustom.IsChecked = true;
        internal void ShowTab(int index) => (index switch { 1 => TabGame, 2 => TabSafe, 3 => TabAuto, 4 => TabCompare, _ => TabLive }).IsChecked = true;

        // ---- Canlı izleme ----
        internal void Show(LoadSample s, FrameStats? frames, string? gameName)
        {
            if (_hardware is { } old && !_autoRunning && old.Now() is var current && !ReferenceEquals(old, current)) { _hardware = current; ShowParts(); ResetDial(); } // fiş çekildi ya da takıldı
            _cpu.Set(s.Cpu, $"%{s.Cpu:0}", s.CpuMhz is { } m ? $"{m / 1000:0.0} GHz" : "");
            _gpu.Set(s.Gpu ?? 0, s.Gpu is { } g ? $"%{g:0}" : "—", string.Join("  •  ", new[] { s.GpuTemperature is { } t ? $"{t:0} °C" : null, s.GpuMhz is { } c ? $"{c:0} MHz" : null }.Where(x => x != null)));
            _ram.Set(100.0 * s.MemoryUsed / Math.Max(1, s.MemoryTotal), $"%{100.0 * s.MemoryUsed / Math.Max(1, s.MemoryTotal):0}", $"{s.MemoryUsed / 1073741824.0:0.0} / {Gb(s.MemoryTotal)} GB");
            long total = _hardware?.MainGpu?.VideoMemory ?? 0;
            double video = total > 0 && s.VideoMemoryUsed is { } u ? 100.0 * u / total : 0;
            _vram.Set(video, s.VideoMemoryUsed != null && total > 0 ? $"%{Math.Min(100, video):0}" : "—", s.VideoMemoryUsed is { } used ? $"{used / 1073741824.0:0.0} / {Gb(total)} GB" : "");
            ShowLevels(s.Cpu, s.Gpu ?? 0, 100.0 * s.MemoryUsed / Math.Max(1, s.MemoryTotal));
            _history.Enqueue((s.Cpu, s.Gpu ?? 0));
            while (_history.Count > 60) _history.Dequeue();
            DrawGraph();
            FpsText.Text = frames is { } f ? $"{f.Fps:0}" : "—";
            if (frames is { } fr) FpsDetail.Text = $"{gameName}: en düşük %1'lik {fr.Low1:0} FPS, kare süresi {fr.FrameMs:0.0} ms";
            ShowAdvice(LoadAdvisor.Explain(s, _hardware, frames, gameName));
        }

        internal void ShowSmooth(string text, bool running = false)
        {
            SmoothText.Text = text;
            SmoothText.Visibility = Visibility.Visible;
            SmoothButton.IsEnabled = !running;
        }

        internal void ShowSmoothReady() => SmoothButton.IsEnabled = true;

        internal void ShowFpsState(string text, bool running)
        {
            FpsDetail.Text = text;
            _measuring = running;
            FpsButton.Content = running ? "Ölçümü durdur" : "Yalnız ölçümü başlat";
        }

        private string _adviceKey = string.Empty;
        private void ShowAdvice(IReadOnlyList<string> lines)
        {
            string key = string.Join("\n", lines);
            if (key == _adviceKey) return;
            _adviceKey = key;
            Advice.Children.Clear();
            foreach (string line in lines)
            {
                var t = new TextBlock { Text = line, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
                t.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                Advice.Children.Add(t);
            }
            Advice.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(300)));
        }

        private static readonly Brush CpuBrush = Frozen(Color.FromRgb(0x7D, 0xD3, 0xFC)), GpuBrush = Frozen(Color.FromRgb(0x4A, 0xDE, 0x80)), GridBrush = Frozen(Color.FromArgb(0x30, 0x94, 0xA3, 0xB8));
        private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        private void DrawGraph()
        {
            double w = Graph.ActualWidth, h = Graph.ActualHeight;
            if (w < 10) return;
            Graph.Children.Clear();
            for (int i = 0; i <= 4; i++) Graph.Children.Add(new Line { X1 = 0, X2 = w, Y1 = h * i / 4, Y2 = h * i / 4, Stroke = GridBrush, StrokeThickness = 1 });
            var points = _history.ToArray();
            foreach (var (brush, pick) in new (Brush, Func<(double Cpu, double Gpu), double>)[] { (CpuBrush, p => p.Cpu), (GpuBrush, p => p.Gpu) })
                Graph.Children.Add(new Polyline { Stroke = brush, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round,
                    Points = new PointCollection(points.Select((p, i) => new System.Windows.Point(w - (points.Length - 1 - i) * w / 59, h - 1 - pick(p) * (h - 2) / 100))) });
            GraphLegend.Inlines.Clear();
            GraphLegend.Inlines.Add(new System.Windows.Documents.Run("● İşlemci   ") { Foreground = CpuBrush });
            GraphLegend.Inlines.Add(new System.Windows.Documents.Run("● Ekran kartı") { Foreground = GpuBrush });
        }

        // ---- Oyun ayarı ----
        private GraphicsPreset Preset => PresetSmooth.IsChecked == true ? GraphicsPreset.Smooth : PresetQuality.IsChecked == true ? GraphicsPreset.Quality : GraphicsPreset.Balanced;

        private void SelectRecommended()
        {
            if (_loading || _hardware == null || GameCombo.SelectedItem is not Option o) return;
            ShowCards(_hardware);
            var preset = Best(o).Preset;
            (preset switch { GraphicsPreset.Smooth => PresetSmooth, GraphicsPreset.Quality => PresetQuality, _ => PresetBalanced }).IsChecked = true;
            GameStatus.Text = string.Empty;
            RefreshPlan();
        }

        private void RefreshPlan()
        {
            if (_loading || _hardware == null || GameCombo.SelectedItem is not Option o) return;
            bool supported = GraphicsTuner.Supports(o.Profile.GameType);
            foreach (var b in new[] { PresetSmooth, PresetBalanced, PresetQuality, PresetCustom }) b.IsEnabled = supported;
            bool custom = supported && PresetCustom.IsChecked == true;
            CustomList.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            ChangeList.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
            if (!supported)
            {
                PresetNote.Text = o.Profile.GameType == GameType.Fallout76
                    ? "Fallout 76'nın ayar ve oyun dosyalarına dokunulmaz; kendi düzenlemelerin aynen kalır. Sağdaki Windows ayarları ve oyun açıkken destek bu oyunda da çalışır."
                    : "Bu oyunun grafik ayarı oyunun kendi menüsünden yapılır. Sağdaki Windows ayarları bu oyunda da çalışır.";
                ChangeList.ItemsSource = null;
                ApplyButton.IsEnabled = UndoButton.IsEnabled = false;
                return;
            }
            try
            {
                if (custom) { ShowCustom(o); return; }
                var changes = GraphicsTuner.Plan(o.Profile.GameType, Preset, null, _hardware);
                bool best = Best(o).Preset == Preset;
                bool file = GraphicsTuner.FileFor(o.Profile.GameType) is { } f && File.Exists(f);
                bool? pack = TexturePack.Plan(o.Profile.GameType, o.Path, _hardware);
                PresetNote.Text = (best ? "Bu bilgisayar için önerilen ayar. " : string.Empty) +
                    (!file ? "Oyunun ayar dosyası henüz yok; oyunu bir kez açıp kapat." : changes.Count == 0 && pack == null ? "Oyun zaten bu ayarda." : $"{changes.Count + (pack == null ? 0 : 1)} ayar değişecek:");
                ChangeList.ItemsSource = changes.Select(c => $"{SettingName(c.Key)}:  {Short(c.Before)} → {Short(c.After)}").Distinct()
                    .Concat(pack == null ? Array.Empty<string>() : new[] { pack == true ? "HD doku paketi:  Kapalı → Açık" : "HD doku paketi:  Açık → Kapalı (8 GB ekran belleği ister)" }).Select(Row).ToList();
                ApplyButton.IsEnabled = changes.Count > 0 || pack != null;
                UndoButton.IsEnabled = HasUndo(o);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { PresetNote.Text = "Ayar dosyası okunamadı: " + ex.Message; }
        }

        private static TextBlock Row(string text)
        {
            var t = new TextBlock { Text = text, FontSize = 12.5, Margin = new Thickness(0, 0, 0, 3), TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            return t;
        }

        private static string Short(string? v) => v != null && v.Contains('.') ? v.TrimEnd('0').TrimEnd('.') : v ?? "";

        private static string SettingName(string key) => key switch
        {
            "iShadowMapResolution" => "Gölge çözünürlüğü", "fShadowDistance" or "fDirShadowDistance" => "Gölge uzaklığı", "fInteriorShadowDistance" => "İç mekân gölge uzaklığı",
            "iShadowMaskQuarter" => "Gölge ayrıntısı", "iVolumetricLightingQuality" => "Işık huzmesi kalitesi", "bVolumetricLightingEnable" => "Işık huzmeleri", "bSAOEnable" => "Ortam gölgesi",
            "bScreenSpaceReflectionEnabled" or "bScreenSpaceReflections" => "Ekran yansımaları", "bUse64bitsHDRRenderTarget" => "Yüksek renk derinliği", "iMaxAnisotropy" => "Doku keskinliği",
            "fGrassStartFadeDistance" => "Çimen uzaklığı", "iMinGrassSize" => "Çimen seyrekliği", "bDoDepthOfField" => "Alan derinliği bulanıklığı", "fLODFadeOutMultObjects" => "Nesne görüş uzaklığı",
            "fLODFadeOutMultItems" => "Eşya görüş uzaklığı", "fLODFadeOutMultActors" => "Karakter görüş uzaklığı", "iMaxDesired" => "Parçacık sayısı", "fBlockLevel0Distance" => "Yakın arazi ayrıntısı", "fBlockLevel1Distance" => "Orta arazi ayrıntısı", "fBlockLevel2Distance" => "Uzak arazi ayrıntısı", "fBlockMaximumDistance" => "Arazi görüş uzaklığı", "fTreeLoadDistance" => "Ağaç görüş uzaklığı",
            "iMaxFocusShadows" or "iNumFocusShadow" => "Ayrıntılı gölge sayısı", "iMaxDecalsPerFrame" => "İz ve leke sayısı", "iTexMipMapSkip" => "Doku küçültme", "iMultiSample" => "Kenar yumuşatma",
            "uiOrthoShadowFilter" or "uiShadowFilter" or "iShadowFilter" => "Gölge yumuşaklığı", "bScreenSpaceSubsurfaceScattering" => "Ten ışığı", "bMBEnable" => "Hareket bulanıklığı", "bNVFlexEnable" => "Taş kırığı efekti",
            "iActorShadowCountInt" => "İçeride gölgeli karakter", "iActorShadowCountExt" => "Dışarıda gölgeli karakter", "bTransparencyMultisampling" => "Saydam yüzey yumuşatma",
            "iWaterReflectWidth" or "iWaterReflectHeight" => "Su yansıması", "bUseWaterReflectionsMisc" => "Suda nesne yansıması", "bUseWaterReflectionsTrees" => "Suda ağaç yansıması", _ => key
        };

        private bool GameOpen(Option o, TextBlock status)
        {
            if (!Core.Automation.ModAutoTranslator.IsGameRunning(o.Profile)) return false;
            status.Text = "Oyun açık. Kapanırken kendi ayarını yazacağı için önce oyunu kapat.";
            return true;
        }

        private void ApplyGame()
        {
            if (GameCombo.SelectedItem is not Option o || GameOpen(o, GameStatus)) return;
            int n;
            if (PresetCustom.IsChecked == true)
            {
                n = GraphicsTuner.ApplyCustom(o.Profile.GameType, CustomChoices(), _root);
                if (_settings.Applied.TryRemove(o.Profile.GameType.ToString(), out _)) _settings.Save(_root);
            }
            else n = ApplyPreset(o, Preset, _hardware!);
            RefreshPlan();
            GameStatus.Text = $"{n} ayar uygulandı. Eski ayarın yedeği saklandı.";
        }

        private void UndoGame()
        {
            if (GameCombo.SelectedItem is not Option o || GameOpen(o, GameStatus)) return;
            int n = UndoPreset(o);
            RefreshPlan();
            GameStatus.Text = $"{n} ayar senin eski değerine döndü.";
        }

        private void ApplyWindows()
        {
            if (_hardware == null) return;
            var exes = _games.SelectMany(g => g.Profile.ExecutableNames.Select(e => Path.Combine(g.Path, e))).Where(File.Exists).ToList();
            var done = new GameBooster(_root).ApplyWindows(exes, _hardware.HasTwoGpus, _hardware.IntegratedDrivesScreen);
            WindowsStatus.Text = done.Count == 0 ? "Hepsi zaten uygun durumda." : string.Join(", ", done.Take(3)) + (done.Count > 3 ? $" ve {done.Count - 3} oyun ayarı daha" : "") + ". Oyunlarda sonraki açılışta geçerli olur.";
        }

        private static void Guard(TextBlock status, Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { status.Text = "Yapılamadı: " + ex.Message; }
        }

        // ---- Denetim ve yedek ----
        private void RefreshPoints()
        {
            if (_loading || SafeCombo.SelectedItem is not Option o) return;
            var points = SafePoint.Supports(o.Profile.GameType) ? SafePoint.List(o.Profile.GameType, _root) : new();
            PointCombo.ItemsSource = points.Select(p => new Point(DateTime.TryParseExact(Path.GetFileName(p), "yyyy-MM-dd_HH-mm-ss", null, System.Globalization.DateTimeStyles.None, out var d) ? d.ToString("d MMMM yyyy, HH:mm", new System.Globalization.CultureInfo("tr-TR")) : Path.GetFileName(p), p)).ToList();
            PointCombo.SelectedIndex = points.Count > 0 ? 0 : -1;
            RestoreButton.IsEnabled = points.Count > 0;
        }

        private async Task RunAsync(string wait, Func<Option, (List<ModProblem>? Problems, string Text)> work)
        {
            if (_busy || SafeCombo.SelectedItem is not Option o) return;
            _busy = true;
            SafeStatus.Text = wait;
            try
            {
                var (problems, text) = await Task.Run(() => work(o));
                if (problems != null) Problems.ItemsSource = problems;
                SafeStatus.Text = text;
                RefreshPoints();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException) { SafeStatus.Text = "Tamamlanamadı: " + ex.Message; }
            finally { _busy = false; }
        }

        private string EnglishFile => Path.Combine(_root, "Raporlar", $"{(SafeCombo.SelectedItem as Option)?.Profile.GameType}_ingilizce_kalanlar.txt");

        internal async Task FindEnglishAsync(bool fix = false)
        {
            string file = EnglishFile;
            int fixable = 0;
            await RunAsync("Oyunun ve modların bütün metinleri okunuyor…", o =>
            {
                Core.Translation.RemainingEnglishReport Scan() => Core.Automation.LeftoverFixer.Read(o.Profile, o.Path, ExtraModFolders?.Invoke(o.Path), _root);
                var report = Scan();
                string done = "";
                var notes = new List<string>();
                if (fix)
                {
                    var result = Core.Automation.LeftoverFixer.Apply(o.Profile, o.Path, report, _root);
                    notes.AddRange(result.Skipped);
                    done = result.Lines > 0 ? $"{result.Lines} satır düzeltildi, eski dosyalar yedeklendi. " : "Düzeltilen satır yok. ";
                    if (result.Lines > 0) report = Scan();
                }
                fixable = report.All.TurkishPercent < 60 ? 0 : report.Fixable.Count;
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, report.ToText(o.Label), new System.Text.UTF8Encoding(true));
                string Samples(IEnumerable<Core.Translation.RemainingLine> lines) => string.Join("\n", lines.Select(Core.Translation.RemainingEnglishReport.Short).Distinct().Take(6));
                var list = Core.Translation.RemainingEnglishScanner.Kinds.Where(report.ByKind.ContainsKey).Select(k => new ModProblem(ProblemLevel.Information,
                    $"{k}: %{report.ByKind[k].TurkishPercent} Türkçe ({report.ByKind[k].Total:N0} metin, {report.ByKind[k].English:N0} İngilizce)",
                    string.Join("   ", report.ByKindCategory[k].OrderBy(c => c.Value.TurkishPercent).ThenByDescending(c => c.Value.Total).Select(c => $"{c.Key} %{c.Value.TurkishPercent}")))).ToList();
                if (notes.Count > 0) list.Insert(0, new ModProblem(ProblemLevel.Warning, "Yazılamayan satırlar var", string.Join("\n", notes.Take(8))));
                if (report.Skipped.Count > 0) list.Add(new ModProblem(ProblemLevel.Information, "Bilerek çevrilmeyenler (yüzdeye katılmaz)", string.Join("\n", report.Skipped.OrderByDescending(x => x.Value).Select(x => $"{x.Key}: {x.Value:N0}"))));
                list.AddRange(report.Lines.Where(l => l.MixedWord == null).GroupBy(l => l.Source).OrderByDescending(g => g.Count())
                    .Select(g => new ModProblem(ProblemLevel.Warning, $"{g.Key}: {g.Count()} satır İngilizce (%{report.BySource[g.Key].TurkishPercent} Türkçe)", Samples(g))));
                if (report.All.Mixed > 0) list.Add(new ModProblem(ProblemLevel.Information, $"{report.All.Mixed} Türkçe satırın içinde İngilizce sözcük olabilir", "Bir kısmı özel addır.\n" + Samples(report.Lines.Where(l => l.MixedWord != null && l.Text.Length < 140))));
                return (list, done + (report.All.English == 0 ? "İngilizce kalan satır bulunmadı." : $"%{report.All.TurkishPercent} Türkçe. {report.All.English:N0} satır İngilizce kalmış.") + (fixable > 0 ? $" {fixable} satırın doğrusu biliniyor." : "") + (fix ? "" : " Hiçbir dosya değiştirilmedi."));
            });
            EnglishFixButton.Visibility = fixable > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (File.Exists(file)) EnglishOpenButton.Visibility = Visibility.Visible;
        }

        private void ShowTextUndo() => TextUndoButton.Visibility = TextButton.Visibility == Visibility.Visible && OnlineTextTable.HasBackup(_root) ? Visibility.Visible : Visibility.Collapsed;

        private async Task RestoreAsync()
        {
            if (SafeCombo.SelectedItem is not Option o || PointCombo.SelectedItem is not Point p || GameOpen(o, SafeStatus)) return;
            if (MessageBox.Show($"{o.Label} eklenti listesi ve oyun ayarları {p.Label} tarihindeki hâline dönecek. Şimdiki hâli de yeni bir güvenli nokta olarak saklanır. Kayıtlarının üstüne yazılmaz.",
                "Güvenli noktaya dön", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            await RunAsync("Geri dönülüyor…", x =>
            {
                string copy = Path.Combine(Path.GetTempPath(), "aether_nokta_" + Guid.NewGuid().ToString("N"));
                try
                {
                    // Yeni nokta en eskisini silebilir; dönülecek nokta önce kenara alınır.
                    foreach (string f in Directory.GetFiles(p.Folder, "*", SearchOption.AllDirectories))
                    {
                        string t = Path.Combine(copy, Path.GetRelativePath(p.Folder, f));
                        Directory.CreateDirectory(Path.GetDirectoryName(t)!);
                        File.Copy(f, t);
                    }
                    SafePoint.Create(x.Profile.GameType, _root);
                    int n = SafePoint.Restore(x.Profile.GameType, copy);
                    return (null, n > 0 ? $"{n} dosya geri kondu." : "Zaten o noktayla aynı.");
                }
                finally { if (Directory.Exists(copy)) Directory.Delete(copy, true); }
            });
        }
    }

    /// <summary>Yay biçimli gösterge; değer yumuşakça akar, doluluğa göre renk değişir.</summary>
    internal sealed class Gauge : Border
    {
        private readonly TextBlock _value = new() { FontSize = 24, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center }, _detail = new() { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly ArcShape _arc = new() { StrokeThickness = 8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        private readonly SolidColorBrush _brush = new(Color.FromRgb(0x4A, 0xDE, 0x80));

        public Gauge(string title)
        {
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x0B, 0x0F, 0x16));
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x4C, 0x64, 0x74, 0x8B));
            BorderThickness = new Thickness(1);
            Margin = new Thickness(5, 0, 5, 0);
            Padding = new Thickness(8, 10, 8, 10);
            _value.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _detail.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            _arc.Stroke = _brush;
            var name = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            var dial = new Grid { Width = 124, Height = 104, Margin = new Thickness(0, 4, 0, 0) };
            dial.Children.Add(new ArcShape { Value = 100, StrokeThickness = 8, Stroke = new SolidColorBrush(Color.FromArgb(0x38, 0x94, 0xA3, 0xB8)), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
            dial.Children.Add(_arc);
            _value.VerticalAlignment = VerticalAlignment.Center;
            _value.Margin = new Thickness(0, 12, 0, 0);
            dial.Children.Add(_value);
            Child = new StackPanel { Children = { name, dial, _detail } };
            _value.Text = "—"; _detail.Text = " ";
        }

        public void Set(double percent, string value, string detail)
        {
            percent = Math.Clamp(percent, 0, 100);
            _value.Text = value;
            _detail.Text = detail.Length == 0 ? " " : detail;
            var time = TimeSpan.FromMilliseconds(700);
            _arc.BeginAnimation(ArcShape.ValueProperty, new DoubleAnimation(percent, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            var colour = percent >= 92 ? Color.FromRgb(0xF8, 0x71, 0x71) : percent >= 75 ? Color.FromRgb(0xFB, 0xBF, 0x24) : Color.FromRgb(0x4A, 0xDE, 0x80);
            _brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(colour, time));
        }
    }

    internal sealed class ArcShape : Shape
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(ArcShape), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

        protected override Geometry DefiningGeometry
        {
            get
            {
                const double start = 140, sweep = 260, cx = 62, cy = 62, r = 54;
                double end = start + sweep * Math.Clamp(Value, 0.5, 100) / 100;
                System.Windows.Point At(double a) => new(cx + r * Math.Cos(a * Math.PI / 180), cy + r * Math.Sin(a * Math.PI / 180));
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(At(start), false, false);
                    c.ArcTo(At(end), new Size(r, r), 0, end - start > 180, SweepDirection.Clockwise, true, true);
                }
                g.Freeze();
                return g;
            }
        }
    }
}
