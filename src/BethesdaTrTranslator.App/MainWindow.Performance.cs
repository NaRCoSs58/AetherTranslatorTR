using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using BethesdaTrTranslator.Core.Deployment.Health;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Performance;

namespace BethesdaTrTranslator.App
{
    /// <summary>Performans Merkezi: canlı izleme, oyun açılınca geçici destek, kare ölçümü ve oyunun üstündeki gösterge.</summary>
    public partial class MainWindow
    {
        private readonly DispatcherTimer _loadTimer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly DispatcherTimer _gameWatchTimer = new() { Interval = TimeSpan.FromSeconds(5) };
        private PerformanceSettings _performance = new();
        private HardwareInfo? _hardware;
        private LoadMonitor? _loadMonitor;
        private GameBooster? _booster;
        private SessionRecorder? _recorder;
        private (GameProfile Profile, int Id)? _runningGame;
        private bool _loadReading, _watching, _textChecked, _boostBattery, _steppedAside;
        private WindowState _beforeGame;
        private CancellationTokenSource? _frameCts;
        private Dictionary<int, FrameStats> _frames = new();
        private FpsOverlay? _fpsOverlay;

        private void StartPerformance()
        {
            _performance = PerformanceSettings.Load(_appDataRoot);
            _booster = new GameBooster(_appDataRoot);
            if (!App.IsPreview) _ = Task.Run(() =>
            {
                var hardware = HardwareInfo.Detect();
                if (hardware.HasTwoGpus && hardware.ScreenCard.Length > 0 && !hardware.IntegratedDrivesScreen) GameBooster.FreeSelf();
            });
            PerfPanel.CloseRequested += () => PanelPerformanceOverlay.Visibility = Visibility.Collapsed;
            PerfPanel.FpsRequested += () => { if (_frameCts != null) _frameCts.Cancel(); else _ = MeasureFramesAsync(null); };
            PerfPanel.SmoothRequested += async () => await TestSmoothAsync();
            PerfPanel.PlayRequested += async (profile, install, choice) => await PlayAsync(profile, install, choice);
            PerfPanel.ExtraModFolders = install => string.Equals(install, _currentGame?.InstallPath, StringComparison.OrdinalIgnoreCase) ? _extraModFolders.ToList() : new List<string>();
            PerfPanel.Backdrop = async (game, index) =>
            {
                if (_runningGame != null || !IsActive && !App.IsPreview) return null;
                var mode = game is { } g ? ResolveGameVisualMode(g) : StageTour[index % StageTour.Length];
                var slides = await PortalSlidesAsync(mode);
                if (slides.Count == 0) return null;
                var uri = slides[(game == null ? index / StageTour.Length : index) % slides.Count];
                return await Task.Run(() => DecodeCardSlide(uri, 1280));
            };
            PerfPanel.SettingsChanged += async () =>
            {
                if (!_performance.Overlay) CloseFpsOverlay();
                else if (_fpsOverlay != null) _fpsOverlay.Configure(_performance.OverlayView, _performance.OverlayCorner);
                else if (_runningGame != null && _frameCts != null) await OpenFpsOverlayAsync();
            };
            _loadTimer.Tick += async (_, _) => await ReadLoadAsync();
            _gameWatchTimer.Tick += async (_, _) => await WatchGameAsync();
            if (!App.IsPreview) _gameWatchTimer.Start();
        }

        private async void BtnOpenPerformance_Click(object sender, RoutedEventArgs e)
        {
            PanelPerformanceOverlay.Visibility = Visibility.Visible;
            var games = _guardGames.Count > 0 ? _guardGames.ToList()
                : _cachedPortalDetections.Where(d => d.Found && d.Profile != null).Select(d => (d.Profile!, d.InstallPath)).ToList();
            GameType? current = _runningGame?.Profile.GameType ?? _currentGame?.Profile?.GameType;
            PerfPanel.Setup(_appDataRoot, _performance, _hardware, games, current);
            await EnsureMonitorAsync();
            PerfPanel.Setup(_appDataRoot, _performance, _hardware, games, current);
            _loadTimer.Start();
        }

        private async Task EnsureMonitorAsync()
        {
            if (_loadMonitor != null) return;
            var hardware = _hardware ?? await Task.Run(HardwareInfo.Detect);
            _hardware = hardware;
            var monitor = await Task.Run(() => new LoadMonitor(hardware));
            if (_loadMonitor == null) _loadMonitor = monitor; else monitor.Dispose();
        }

        private async Task ReadLoadAsync()
        {
            bool panel = PanelPerformanceOverlay.Visibility == Visibility.Visible && WindowState != WindowState.Minimized && IsVisible;
            if (!panel && _fpsOverlay == null)
            {
                if (PanelPerformanceOverlay.Visibility != Visibility.Visible) _loadTimer.Stop(); // simge durumundayken yalnız bekler
                return;
            }
            if (_loadReading || _loadMonitor is not { } monitor) return;
            _loadReading = true;
            try
            {
                int id = _runningGame?.Id ?? 0;
                var sample = await Task.Run(() => monitor.Read(id));
                FrameStats? frames = id > 0 && _frames.TryGetValue(id, out var f) ? f : null;
                string? name = _runningGame is { } g ? ShortGameName(BethesdaTrTranslator.Core.Games.GameCatalog.GetFamily(g.Profile.GameType)) : null;
                if (panel) PerfPanel.Show(sample, frames, name);
                if (_fpsOverlay != null) { if (id == 0) CloseFpsOverlay(); else _fpsOverlay.Show(sample, frames); }
            }
            finally { _loadReading = false; }
        }

        private static (GameProfile, int)? FindGame(IEnumerable<(GameProfile Profile, string Path)> games)
        {
            foreach (var (profile, _) in games)
                foreach (string exe in profile.ExecutableNames)
                    foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                        using (p) return (profile, p.Id);
            return null;
        }

        private DateTime _presetsChecked;

        private async Task KeepPresetsAsync(IEnumerable<GameProfile> games)
        {
            try
            {
                var list = games.ToList();
                var changed = await Task.Run(() => _performance.KeepApplied(list, _appDataRoot));
                foreach (string note in changed) AppendLog(note);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // dosya o an kullanımda; sonraki turda denenir
        }

        private async Task WatchGameAsync()
        {
            if (_watching || _isClosing) return;
            _watching = true;
            try
            {
                var games = _guardGames.ToList();
                if (games.Count == 0) return;
                var before = _runningGame;
                var now = await Task.Run(() => FindGame(games));
                if (now != null)
                {
                    try { _backgroundCts?.Cancel(); } catch (ObjectDisposedException) { }
                    _onlineCts?.Cancel();
                }
                if (now == null && !_textChecked)
                {
                    // Yalnız kullanıcı onarımı bir kez istemişse: oyun güncellemesiyle gelen yeni satırlar tabloya eklenir.
                    _textChecked = true;
                    var online = games.FirstOrDefault(g => g.Item1.GameType == GameType.Fallout76);
                    if (online.Item1 != null && OnlineTextTable.HasBackup(_appDataRoot) && !OnlineTurkish.IsInstalled(_appDataRoot))
                        try { await Task.Run(() => OnlineTextTable.Repair(online.Item2, _appDataRoot)); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { } // Steam dosyayı yazıyor olabilir; sonraki açılışta denenir
                }
                if (games.FirstOrDefault(g => g.Item1.GameType == GameType.Fallout76) is { Item1: not null } f76)
                    _ = KeepOnlineTurkishAsync(f76.Item2, now != null);
                if (now == null && before == null && !App.IsPreview && DateTime.UtcNow - _presetsChecked > TimeSpan.FromSeconds(30))
                {
                    _presetsChecked = DateTime.UtcNow;
                    await KeepPresetsAsync(games.Select(g => g.Item1));
                }
                if (now?.Item2 == before?.Id)
                {
                    // Oyun açıkken fiş çekildi ya da takıldı: güç planı hemen, grafik ayarı oyun kapanınca değişir.
                    if (now is { } open && _performance.Boost && _hardware is { IsLaptop: true } && _hardware.Now().OnBattery != _boostBattery)
                    {
                        _boostBattery = !_boostBattery;
                        await Task.Run(() => { _booster!.Stop(); _booster.Start(open.Item1.GameType, open.Item2, laptop: true); });
                        AppendLog(_boostBattery ? "Fiş çekildi: güç planı pile göre ayarlandı. Oyunun grafiği, oyunu kapatıp açınca hafifler." : "Fiş takıldı: güç planı eski hâline döndü. Oyunun grafiği, oyunu kapatıp açınca yükselir.");
                    }
                    if (now is { } playing && _recorder is { } recorder && _loadMonitor is { } monitor)
                    {
                        recorder.Add(await Task.Run(() => monitor.Read(playing.Item2)), _frames.TryGetValue(playing.Item2, out var frames) ? frames : null);
                        // Çevrim içi oyunun görüntüsü okunmaz.
                        if (playing.Item1.GameType != GameType.Fallout76 && !_smoothBusy && DateTime.UtcNow >= _smoothDue) _ = SampleSmoothAsync(playing.Item2, recorder);
                    }
                    return;
                }
                _runningGame = now;
                if (before is { } closed)
                {
                    await Task.Run(() => { _booster!.Stop(); ScreenPacing.Rest(); });
                    CloseFpsOverlay();
                    if (_recorder?.Screen is { } seen) { string told = ScreenPacing.Explain(seen, null); AppendLog($"{closed.Profile.DisplayName}: {told}"); PerfPanel.ShowSmooth(told); }
                    if (_steppedAside && WindowState == WindowState.Minimized) WindowState = _beforeGame;
                    _steppedAside = false;
                    var type = closed.Profile.GameType;
                    if (_recorder?.Finish(DateTime.Now) is { } session)
                    {
                        await Task.Run(() => SessionLog.Add(type, _appDataRoot, session));
                        AppendLog($"{closed.Profile.DisplayName}: oturum kaydedildi{(session.Fps is { } fps ? $" ({fps:0} FPS, en yavaş anlar {session.Low1:0})" : "")}. Game Optimizer > Önce / sonra bölümünde görünür.");
                        PerfPanel.ShowCompare();
                    }
                    _recorder = null;
                    if (SafePoint.Supports(type))
                    {
                        await Task.Run(() => SafePoint.Create(type, _appDataRoot));
                        AppendLog($"{closed.Profile.DisplayName}: eklenti listesi, ayarlar ve son kayıtlar yedeklendi (güvenli nokta).");
                    }
                }
                if (now is { } opened)
                {
                    string install = games.First(g => g.Item1 == opened.Item1).Item2;
                    _ = BackupSavesAsync(opened.Item1, install); // program dışından (Vortex vb.) açılan oyun; beklenmez, destek gecikmesin
                    await EnsureMonitorAsync();
                    var settings = await Task.Run(() => BestSettings.Current(opened.Item1.GameType, install, null, _hardware?.Now()));
                    _recorder = new SessionRecorder(settings, _hardware?.MainGpu, DateTime.Now, _hardware?.Now().CardKey);
                    if (CrashCatcher.Start(opened.Item1.GameType, install, _appDataRoot, opened.Item2) is { } catcher) _ = ReportCrashAsync(catcher, opened.Item1);
                    _smoothDue = DateTime.UtcNow.AddSeconds(90); // açılış ve yükleme ekranları ölçülmez
                    if (_performance.Boost)
                    {
                        if (await Task.Run(ScreenPacing.KeepAwake)) AppendLog("Dahili ekran birimi oyun boyunca uyanık tutuluyor; uyanırken görüntüyü donduruyordu.");
                        var done = await Task.Run(() => _booster!.Start(opened.Item1.GameType, opened.Item2, _hardware?.IsLaptop == true));
                        _boostBattery = _hardware?.Now().OnBattery == true;
                        if (done.Count > 0) AppendLog($"{opened.Item1.DisplayName} açıldı; geçici destek: {string.Join(", ", done)}. Oyun kapanınca eski hâline döner.");
                    }
                    if (_frameCts != null) await OpenFpsOverlayAsync();
                    // Oyunun arkasında açık kalan pencere çizilmeye devam eder ve oyunun kartından pay alır; simge durumunda hiç çizilmez.
                    if (_performance.Boost && WindowState != WindowState.Minimized) { _steppedAside = true; _beforeGame = WindowState; WindowState = WindowState.Minimized; }
                }
                else if (before == null) await Task.Run(() => _booster!.Stop()); // önceki açılıştan kalan destek geri alınır
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                AppendLog("Performans desteği bu turda çalışamadı: " + ex.Message);
            }
            finally { _watching = false; }
        }

        /// <summary>Oyun çöktüyse ya da donduysa nedenini sade Türkçe ile bildirir.</summary>
        private async Task ReportCrashAsync(CrashCatcher catcher, GameProfile profile)
        {
            if (await catcher.Result is not { } record || _isClosing) return;
            var told = CrashCatcher.Explain(record);
            AppendLog($"{profile.DisplayName} - {told.Title}. {told.Detail}");
            while (_runningGame != null && !_isClosing) await Task.Delay(1000); // bildirim oyun kapandıktan sonra gösterilir
            if (!_isClosing) MessageBox.Show(told.Detail + "\n\nAyrıntı: Game Optimizer > Mod çakışmalarını tara.", $"{profile.DisplayName} - {told.Title}", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // ---- Akıcılık testi: ekranda gerçekten görünen kareler ----
        private bool _smoothBusy;
        private DateTime _smoothDue;

        private async Task SampleSmoothAsync(int id, SessionRecorder recorder)
        {
            _smoothBusy = true;
            try { if (await Task.Run(() => ScreenPacing.Measure(id, 15)) is { } s) recorder.Add(s); }
            finally { _smoothDue = DateTime.UtcNow.AddMinutes(3); _smoothBusy = false; }
        }

        private async Task TestSmoothAsync()
        {
            if (_runningGame is not { } game) { PerfPanel.ShowSmooth("Önce oyunu aç, sonra bu düğmeye bas."); return; }
            if (game.Profile.GameType == GameType.Fallout76) { PerfPanel.ShowSmooth("Fallout 76 çevrim içi olduğu için görüntüsü okunmaz."); return; }
            if (_smoothBusy) { PerfPanel.ShowSmooth("Şu an arka planda ölçülüyor; birazdan yeniden dene."); return; }
            _smoothBusy = true;
            try
            {
                PerfPanel.ShowSmooth("Oyuna dön ve dolaş. Oyun öne gelince 20 saniye ölçülür.", running: true);
                bool front = false;
                for (int i = 0; i < 90 && !front && _runningGame?.Id == game.Id; i++) { await Task.Delay(1000); GetWindowThreadProcessId(GetForegroundWindow(), out uint owner); front = owner == game.Id; }
                await Task.Delay(1500);
                var s = front ? await Task.Run(() => ScreenPacing.Measure(game.Id, 20)) : null;
                double? gpu = _loadMonitor is { } monitor ? (await Task.Run(() => monitor.Read(game.Id))).Gpu : null;
                string text = s is { } r ? ScreenPacing.Explain(r, gpu) : front ? "Görüntü okunamadı. Programı kapatıp açtıktan sonra yeniden dene." : "Oyun öne gelmedi; ölçüm yapılmadı.";
                PerfPanel.ShowSmooth(text);
                AppendLog($"{game.Profile.DisplayName} akıcılık testi: {text}");
            }
            finally { _smoothBusy = false; PerfPanel.ShowSmoothReady(); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        private void StopPerformance()
        {
            ScreenPacing.Rest();
            _loadTimer.Stop();
            _gameWatchTimer.Stop();
            try { if (_runningGame is { } g && _recorder?.Finish(DateTime.Now) is { } session) SessionLog.Add(g.Profile.GameType, _appDataRoot, session); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            _recorder = null;
            _frameCts?.Cancel();
            CloseFpsOverlay();
            try { _booster?.Stop(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            _loadMonitor?.Dispose();
            _loadMonitor = null;
        }

        // ---- Kare ölçümü: yönetici izni yalnız küçük yardımcı işleme verilir ----
        private async Task MeasureFramesAsync(TaskCompletionSource<bool>? ready)
        {
            var cts = _frameCts = new CancellationTokenSource();
            string pipe = "aether_kare_" + Guid.NewGuid().ToString("N");
            string message = "Ölçüm durduruldu.";
            try
            {
                using var server = new NamedPipeServerStream(pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                PerfPanel.ShowFpsState("Windows'un izin penceresi bekleniyor…", true);
                string exe = Environment.ProcessPath!;
                using var helper = await Task.Run(() => Process.Start(new ProcessStartInfo(exe, $"{FrameTrace.Argument} {pipe} {Environment.ProcessId}") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }));
                using (var wait = CancellationTokenSource.CreateLinkedTokenSource(cts.Token))
                {
                    wait.CancelAfter(TimeSpan.FromSeconds(20));
                    await server.WaitForConnectionAsync(wait.Token);
                }
                PerfPanel.ShowFpsState(_runningGame == null ? "Ölçüm açık. Oyunu başlatınca FPS burada görünür." : "Ölçüm açık.", true);
                ready?.TrySetResult(true);
                if (_runningGame != null) await OpenFpsOverlayAsync();
                using var reader = new StreamReader(server);
                using var stop = cts.Token.Register(() => server.Dispose());
                while (await reader.ReadLineAsync() is { } line)
                {
                    if (line.StartsWith("HATA")) { message = $"Windows kare kaydını açmadı (kod {line[4..].Trim()})."; break; }
                    _frames = FrameTrace.Parse(line);
                }
            }
            catch (System.ComponentModel.Win32Exception) { message = "İzin verilmedi; ölçüm başlamadı."; }
            catch (OperationCanceledException) { if (!cts.IsCancellationRequested) message = "Yardımcı işlem yanıt vermedi; ölçüm başlamadı."; }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or UnauthorizedAccessException) { if (!cts.IsCancellationRequested) message = "Ölçüm kesildi: " + ex.Message; }
            finally
            {
                _frames = new();
                _frameCts = null;
                ready?.TrySetResult(false);
                cts.Dispose();
                CloseFpsOverlay();
                if (!_isClosing) PerfPanel.ShowFpsState(message, false);
            }
        }

        // ---- Oyunu başlatma ----
        private bool _playing;
        private string? _launchWarned; // uyarı bir kez gösterilir; aynı düğmeye yeniden basmak "yine de aç" demektir

        private async Task PlayAsync(GameProfile profile, string install, LaunchChoice choice)
        {
            if (_playing) return;
            _playing = true;
            try
            {
                if (choice.Problem != null) { PerfPanel.ShowPlayNote(choice.Problem); return; }
                if (await Task.Run(() => FindGame(new[] { (profile, install) })) != null) { PerfPanel.ShowPlayNote("Oyun zaten açık."); return; }
                string working = Path.Combine(_appDataRoot, "ModBackups", "_cevrim_surerken");
                if (Directory.Exists(working) && Directory.EnumerateDirectories(working).Any()) { PerfPanel.ShowPlayNote("Modların çevirisi sürüyor. Dosyalar yarım kalmasın diye oyun, çeviri bitince başlatılabilir."); return; }
                if (choice.Kind != LaunchKind.ModOrganizer && await Task.Run(() => LaunchCheck.Warning(profile.GameType, install) ?? LaunchCheck.SaveWarning(profile.GameType, install)) is { } warning && _launchWarned != warning)
                {
                    _launchWarned = warning;
                    AppendLog(warning);
                    PerfPanel.ShowPlayNote(warning + " Yine de açmak için düğmeye bir kez daha bas.");
                    return;
                }
                await KeepPresetsAsync(new[] { profile });
                bool measured = _frameCts != null;
                if (!measured)
                {
                    PerfPanel.ShowPlayNote("Windows izin penceresi bekleniyor. İzin vermezsen oyun yine açılır, yalnız FPS ölçülmez.");
                    var ready = new TaskCompletionSource<bool>();
                    _ = MeasureFramesAsync(ready);
                    measured = await ready.Task;
                }
                // Script yükleyicisi Steam kapalıyken çalışırsa Steam oyunu eklentisiz yeniden açar; bu yüzden önce Steam beklenir.
                if (GameLauncher.InSteam(install) && !choice.IsUrl && !SteamReady())
                {
                    PerfPanel.ShowPlayNote("Steam açılıyor…");
                    if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) is not string steam || !File.Exists(steam)) { PerfPanel.ShowPlayNote("Steam bulunamadı; oyun başlatılmadı."); return; }
                    Process.Start(new ProcessStartInfo(steam, "-silent") { UseShellExecute = true })?.Dispose();
                    for (int i = 0; i < 60 && !SteamReady(); i++) await Task.Delay(1000);
                    if (!SteamReady()) { PerfPanel.ShowPlayNote("Steam oturumu açılmadı. Steam'e girip yeniden dene."); return; }
                }
                string backupFailed = await BackupSavesAsync(profile, install);
                Process.Start(new ProcessStartInfo(choice.File, choice.Arguments) { UseShellExecute = true, WorkingDirectory = choice.Folder })?.Dispose();
                AppendLog($"{profile.DisplayName} başlatıldı: {choice.Label}.");
                PerfPanel.ShowPlayNote($"Oyun başlatıldı: {choice.Label}." + (measured ? " FPS ölçülüyor." : " FPS ölçümü kapalı.") + backupFailed);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                PerfPanel.ShowPlayNote("Oyun başlatılamadı: " + ex.Message);
            }
            finally { _playing = false; }
        }

        /// <summary>Oyundan önce kayıt yedeği. Hiçbir hata başlatmayı durdurmaz; alınamadıysa söylenecek cümleyi döndürür.</summary>
        private async Task<string> BackupSavesAsync(GameProfile profile, string install)
        {
            try
            {
                if (await Task.Run(() => SaveSafetyService.AutoBackup(profile.GameType, install, _appDataRoot)) is { } backup)
                    AppendLog($"{profile.DisplayName}: oyundan önce kayıtların yedeklendi ({backup.Files.Count} dosya).");
                return string.Empty;
            }
            catch (Exception ex)
            {
                AppendLog($"{profile.DisplayName}: kayıt yedeği alınamadı. {ex.Message}");
                return " Kayıtlarının yedeği bu sefer alınamadı.";
            }
        }

        private static bool SteamReady()
        {
            const string key = @"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess";
            if (Microsoft.Win32.Registry.GetValue(key, "pid", 0) is not int id || id == 0 || Microsoft.Win32.Registry.GetValue(key, "ActiveUser", 0) is not int user || user == 0) return false;
            try { using var p = Process.GetProcessById(id); return p.ProcessName.Equals("steam", StringComparison.OrdinalIgnoreCase); }
            catch (ArgumentException) { return false; }
        }

        private async Task OpenFpsOverlayAsync()
        {
            if (!_performance.Overlay || _fpsOverlay != null || _isClosing) return;
            await EnsureMonitorAsync();
            _fpsOverlay = new FpsOverlay();
            _fpsOverlay.Configure(_performance.OverlayView, _performance.OverlayCorner);
            _fpsOverlay.Show();
            _loadTimer.Start();
        }

        private void CloseFpsOverlay()
        {
            _fpsOverlay?.Close();
            _fpsOverlay = null;
        }
    }

    internal enum OverlayView { Full, Fps, FpsTemperature }
    internal enum OverlayCorner { TopRight, TopLeft, BottomRight, BottomLeft }

    /// <summary>Oyunun üstünde, fareyi ve klavyeyi hiç almayan küçük gösterge. Tam ekran (özel) kipte Windows üstüne çizdirmez.</summary>
    internal sealed class FpsOverlay : Window
    {
        private readonly TextBlock _names = Column(0xA8, TextAlignment.Left), _values = Column(0xFF, TextAlignment.Right);
        private OverlayView _view;
        private OverlayCorner _corner;

        private static TextBlock Column(byte alpha, TextAlignment align) => new()
            { FontSize = 11, LineHeight = 14, Foreground = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255)), TextAlignment = align };

        public FpsOverlay()
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false;
            ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; IsHitTestVisible = false;
            _values.Margin = new Thickness(8, 0, 0, 0);
            _values.MinWidth = 22; // sayı 99 → 100 olunca kutu oynamasın
            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x8C, 8, 11, 16)), BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 3, 7, 4),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _names, _values } }
            };
            SizeChanged += (_, _) => Place();
            SourceInitialized += (_, _) =>
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x20 | 0x80 | 0x8000000); // tıklama geçer, listede görünmez, odak almaz
            };
        }

        public void Configure(OverlayView view, OverlayCorner corner) { _view = view; _corner = corner; Place(); }

        private void Place()
        {
            const double gap = 8;
            Left = _corner is OverlayCorner.TopLeft or OverlayCorner.BottomLeft ? gap : SystemParameters.PrimaryScreenWidth - ActualWidth - gap;
            Top = _corner is OverlayCorner.TopLeft or OverlayCorner.TopRight ? gap : SystemParameters.PrimaryScreenHeight - ActualHeight - gap;
        }

        public void Show(LoadSample s, FrameStats? f)
        {
            var rows = new List<(string Name, string Value)> { ("FPS", f != null ? $"{f.Fps:0}" : "–") };
            if (_view == OverlayView.Full && f != null) rows.Add(("En az", $"{f.Low1:0}"));
            if (_view == OverlayView.Full && s.Gpu is { } g) rows.Add(("Kart", $"%{g:0}"));
            if (_view != OverlayView.Fps && s.GpuTemperature is { } t) rows.Add(("Isı", $"{t:0}°"));
            if (_view == OverlayView.Full)
            {
                rows.Add(("CPU", $"%{s.Cpu:0}"));
                rows.Add(("RAM", $"%{100.0 * s.MemoryUsed / Math.Max(1, s.MemoryTotal):0}"));
            }
            _names.Text = string.Join("\n", rows.Select(r => r.Name));
            _values.Text = string.Join("\n", rows.Select(r => r.Value));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int index);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int index, int value);
    }
}
