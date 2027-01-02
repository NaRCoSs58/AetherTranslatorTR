using BethesdaTrTranslator.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Media.Media3D;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Deployment.Health;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.App
{
    public sealed class GlossaryRow
    {
        public string English { get; init; } = string.Empty;
        public string Turkish { get; init; } = string.Empty;
    }

    [SupportedOSPlatform("windows10.0.17763")]
    public partial class MainWindow : Window
    {
        private const int MaxConcurrentGameTranslations = 3;

        private sealed class TranslationJobCard : INotifyPropertyChanged
        {
            private string _phase = "Ön kontrol";
            private string _detail = "Çeviri hazırlanıyor…";
            private double _percentage;

            public string GameName { get; init; } = string.Empty;
            public bool Done { get; set; }
            public string Phase { get => _phase; set { if (_phase == value) return; _phase = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Phase))); } }
            public string Detail { get => _detail; set { if (_detail == value) return; _detail = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Detail))); } }
            public double Percentage { get => _percentage; set { if (Math.Abs(_percentage - value) < 0.05) return; _percentage = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Percentage))); } }
            public event PropertyChangedEventHandler? PropertyChanged;
        }

        private sealed class TranslationJobContext
        {
            public bool Failed { get; set; }
            public double OverallPct { get; set; }
            public DateTime StartUtc { get; set; } = DateTime.UtcNow;
            public string Identity { get; init; } = string.Empty;
            public GameDetectionResult Game { get; init; } = null!;
            public List<DiscoveredPlugin> Plugins { get; init; } = null!;
            public TurkishGlossary Glossary { get; set; } = null!;
            public TranslationCacheDb Cache { get; set; } = null!;
            public string ActivityLogPath { get; init; } = string.Empty;
            public TranslationJobCard Card { get; init; } = null!;
            public CancellationTokenSource Cancellation { get; } = new();
            public Task<PipelineResult>? PipelineTask { get; set; }
            /// <summary>Çalışma sırası; iş bitince ya da kullanıcıya soru penceresi açılmadan önce bırakılır ki sıradaki oyun beklemesin.</summary>
            public IDisposable? Turn { get; set; }
            public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public DateTime LastUiProgressUtc { get; set; }
            public string LastLoggedPhase { get; set; } = string.Empty;
        }

        /// <summary>Çeviri başlarken ekrandaki seçimlerin kopyası; oyun değiştirilince ekrandaki ayarlar başka oyunun olur.</summary>
        private sealed record JobSettings(int Engine, int Quality, int Character, int Language, bool Fallback, bool Literary, bool Notes,
            bool SkipDragon, string Output, string Manager, List<string> ExtraModFolders);

        /// <summary>"Oyun + modlar birlikte" işinin ikinci yarısı: ekranda başka oyun açık olsa da aynı oyunun modlarıyla sürer.</summary>
        private sealed record ModFollowUp(GameDetectionResult Game, List<DiscoveredPlugin> Mods, TurkishGlossary Glossary, JobSettings Settings);

        private readonly BethesdaTrTranslator.Core.Automation.GameTurnQueue _gameTurns = new();

        private sealed record PortalThemePalette(
            string Hero,
            Color Base,
            Color Hover,
            Color AmbientA,
            Color AmbientB,
            Color HeaderGlow,
            Color HeaderBorder);

        public static string? AppDataRootOverride { get; set; }

        private TurkishGlossary _glossary = new();
        private TranslationCacheDb _cacheDb;
        private readonly Dictionary<string, TranslationCacheDb> _cacheDatabases = new(StringComparer.OrdinalIgnoreCase);
        private readonly string _appDataRoot;
        private string? _activeCachePath;
        private string? _activeGameScopeRoot;
        private string? _activeGameLogPath;
        private string? _customGlossaryPath;
        private string? _externalGlossaryPathFile;
        private string _activeWorkspaceIdentity = "portal";
        private readonly KeylessOnlineTranslator _onlineTranslator = new();
        private readonly UserSettingsStore _userSettingsStore;
        private UserSettings _userSettings = new();
        private readonly LiveSteamArtworkService _artworkService = new();
        private readonly GameMusicService _musicService;
        private readonly YoutubeMusicPlayer _skyrimYoutubePlayer;
        private readonly YoutubeMusicPlayer _fallout4YoutubePlayer;
        private readonly YoutubeMusicPlayer _fallout3YoutubePlayer;
        private readonly YoutubeMusicPlayer _falloutNVYoutubePlayer;
        private readonly YoutubeMusicPlayer _oblivionClassicYoutubePlayer;
        private readonly YoutubeMusicPlayer _fallout76YoutubePlayer;
        private readonly DispatcherTimer _musicUiTimer = new() { Interval = TimeSpan.FromSeconds(2) };
        private bool _syncingMusicSliders;
        private bool _loadingMusicTrackPicker;
        private string? _lastMusicIconUri;
        private bool _musicWaveBarsInitialized;
        private bool _musicWaveAnimating;
        private bool _musicProgressPollRunning;
        private double? _musicSeekPreviewPosition;
        private DateTime? _musicSeekPreviewUtc;
        private bool _musicShuffleEnabled;
        private bool _syncingMusicShuffleSetting;
        private bool _musicVinylSpinning;
        private bool _closeStarted;
        private bool _allowFinalClose;
        private string? _lastAnimatedMusicTrack;
        private int _lastUnresolvedLineCount;
        private readonly Dictionary<string, int> _unresolvedByWorkspace = new(StringComparer.OrdinalIgnoreCase);
        private double _volumeBeforeMute = 0.35;
        private int _musicModeRequestId;
        private readonly DispatcherTimer _backdropTimer = new() { Interval = TimeSpan.FromSeconds(8.5) };
        private readonly Dictionary<AppVisualMode, PortalThemePalette> _portalPalettes = new();
        private readonly Random _kenBurnsRng = new();
        private readonly ObservableCollection<DiscoveredPlugin> _plugins = new();
        /// <summary>_plugins listesinin ait olduğu oyun klasörü; başka oyunun mod listesiyle çeviri başlatılmasını önler.</summary>
        private string _pluginsGamePath = string.Empty;
        private readonly ObservableCollection<GlossaryRow> _glossaryRows = new();
        private readonly ObservableCollection<TranslationJobCard> _translationJobCards = new();
        private readonly Dictionary<string, TranslationJobContext> _translationJobs = new(StringComparer.OrdinalIgnoreCase);
        private List<BackupManifest> _backups = new();
        private List<SaveBackupManifest> _saveBackups = new();
        private CancellationTokenSource? _healthScanCts;
        private bool _healthScanRunning;

        private List<Uri> _activeSlides = new();
        private int _slideIndex;
        private bool _backdropLayerAActive = true;
        private bool _isLiveMotionMode = true;
        private AppVisualMode _activeVisualMode = AppVisualMode.Bethesda;
        private CancellationTokenSource? _artworkSyncCts;

        private GameDetectionResult? _currentGame;
        private readonly HashSet<string> _preparingJobs = new(StringComparer.OrdinalIgnoreCase);
        private bool _isRunning => _translationJobs.ContainsKey(_activeWorkspaceIdentity);
        private bool _isInternetAvailable;
        private readonly Queue<string> _logLines = new();
        private DateTime _lastUiProgressUtc = DateTime.MinValue;
        private string _lastLoggedPhase = string.Empty;
        private bool _isUiInitialized;
        private bool _suppressGameThemeChange;
        private bool _loadingWorkspacePreferences;
        private string _accentColorHex = string.Empty;
        private string _backgroundColorHex = string.Empty;
        private string _textColorHex = string.Empty;
        private readonly Dictionary<DependencyObject, double> _fontSizeBaselines = new();

        private static readonly System.Diagnostics.Stopwatch _traceSw = System.Diagnostics.Stopwatch.StartNew();
        internal static void T(string s)
        {
            if (Environment.GetEnvironmentVariable("AETHER_STARTUP_TRACE") == null) return;
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "aether_startup.log"), $"{_traceSw.ElapsedMilliseconds} {s}\n"); } catch { }
        }

        private readonly DispatcherTimer _pendingTimer = new() { Interval = TimeSpan.FromSeconds(30) };

        /// <summary>Oyun ya da mod yöneticisi kapanınca bekleyen işleri tamamlar.</summary>
        private async Task RunPendingWorkAsync()
        {
            if (_translationJobs.Count > 0 || _autoModRunning) return; // süren işle aynı dosyaya yazılmasın
            _pendingTimer.Stop();
            try
            {
                var done = await Task.Run(() => PendingWork.RunDue(_appDataRoot,
                    BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning));
                if (done.Count > 0) ShowSystemNotice("Arvelion Translator", string.Join(" ", done));
            }
            catch (Exception ex) { BethesdaTrTranslator.Core.Diagnostics.CrashLogWriter.TryWrite(ex, "PendingWork"); } // zamanlayıcı hatası programı düşürmesin
            finally { _pendingTimer.Start(); }
        }

        public MainWindow()
        {
            T("ctor-start");
            // Çeviri sırasında süreç BelowNormal'a düşürülür ve çeviri işçileri tüm çekirdekleri doldurur;
            // UI iş parçacığı işçilerle eşit öncelikte kalınca tıklamalar saniyelerce gecikir. UI'yi öne al.
            try { System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.Highest; } catch { }
            InitializeComponent();
            _pendingTimer.Tick += async (_, _) => await RunPendingWorkAsync();
            _pendingTimer.Start();
            ModSelectionModeCombo.SelectedIndex = ModSelectionStore.Manual ? 1 : 0;
            T("initcomp-done");
            ReplaceGlyphButtonsWithVectorIcons(this);
            T("glyph-done");
            PortalTranslationList.ItemsSource = _translationJobCards;
            _backdropTimer.Tick += (_, _) => AdvanceBackdropSlide();
            _appDataRoot = AppDataRootOverride ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder);
            _activeCachePath = Path.Combine(_appDataRoot, "Games", "Portal", "translation_cache.db");
            _cacheDb = CreateCacheDb(_activeCachePath);
            _cacheDatabases["portal"] = _cacheDb;
            _userSettingsStore = new UserSettingsStore(Path.Combine(_appDataRoot, "user_settings.json"));
            _userSettings = _userSettingsStore.Load();
            StartLanguage();
            _musicShuffleEnabled = _userSettings.MusicShuffleEnabled;
            _musicService = new GameMusicService(_appDataRoot, AppDomain.CurrentDomain.BaseDirectory);
            if (!string.IsNullOrWhiteSpace(_userSettings.MusicFolderPath))
                _musicService.SetUserMusicRoot(_userSettings.MusicFolderPath);
            _musicService.Configure(_userSettings.MusicEnabled, _userSettings.MusicVolume);
            _musicService.StateChanged += UpdateMusicUi;
            _musicService.ExternalAudioProbe = AudioActivityProbe.OtherAppPlaying;
            _skyrimYoutubePlayer = new YoutubeMusicPlayer(SkyrimYoutubePlayer, _appDataRoot, "Skyrim", GameYoutubePlaylists.Skyrim);
            _fallout4YoutubePlayer = new YoutubeMusicPlayer(Fallout4YoutubePlayer, _appDataRoot, "Fallout4", GameYoutubePlaylists.Fallout4);
            _fallout3YoutubePlayer = new YoutubeMusicPlayer(Fallout3YoutubePlayer, _appDataRoot, "Fallout3", GameYoutubePlaylists.Fallout3);
            _falloutNVYoutubePlayer = new YoutubeMusicPlayer(FalloutNVYoutubePlayer, _appDataRoot, "FalloutNewVegas", GameYoutubePlaylists.FalloutNV);
            _oblivionClassicYoutubePlayer = new YoutubeMusicPlayer(OblivionClassicYoutubePlayer, _appDataRoot, "OblivionClassic", GameYoutubePlaylists.OblivionClassic);
            _fallout76YoutubePlayer = new YoutubeMusicPlayer(Fallout76YoutubePlayer, _appDataRoot, "Fallout76", GameYoutubePlaylists.Fallout76);
            foreach (YoutubeMusicPlayer player in GetOnlineMusicPlayers()) player.ShuffleEnabled = _musicShuffleEnabled;
            _skyrimYoutubePlayer.StateChanged += UpdateMusicUi;
            _fallout4YoutubePlayer.StateChanged += UpdateMusicUi;
            _fallout3YoutubePlayer.StateChanged += UpdateMusicUi;
            _falloutNVYoutubePlayer.StateChanged += UpdateMusicUi;
            _oblivionClassicYoutubePlayer.StateChanged += UpdateMusicUi;
            _fallout76YoutubePlayer.StateChanged += UpdateMusicUi;
            _skyrimYoutubePlayer.Error += message =>
            {
                AppendLog(message);
                if (MusicDrawerSubtitle != null) MusicDrawerSubtitle.Text = message;
            };
            _fallout4YoutubePlayer.Error += message =>
            {
                AppendLog(message);
                if (MusicDrawerSubtitle != null) MusicDrawerSubtitle.Text = message;
            };
            _fallout3YoutubePlayer.Error += message =>
            {
                AppendLog(message);
                if (MusicDrawerSubtitle != null) MusicDrawerSubtitle.Text = message;
            };
            _falloutNVYoutubePlayer.Error += message =>
            {
                AppendLog(message);
                if (MusicDrawerSubtitle != null) MusicDrawerSubtitle.Text = message;
            };
            _oblivionClassicYoutubePlayer.Error += message =>
            {
                AppendLog(message);
                if (MusicDrawerSubtitle != null) MusicDrawerSubtitle.Text = message;
            };
            _fallout76YoutubePlayer.Error += message =>
            {
                AppendLog(message);
                if (MusicDrawerSubtitle != null) MusicDrawerSubtitle.Text = message;
            };
            _loadingMusicTrackPicker = true;
            MusicTrackPicker.ItemsSource = GameYoutubePlaylists.Skyrim.Tracks;
            SettingsMusicTrackPicker.DisplayMemberPath = nameof(YoutubeMusicTrack.DisplayName);
            MusicTrackPicker.SelectedIndex = 0;
            _loadingMusicTrackPicker = false;
            MusicVolumeSlider.Value = _musicService.Volume;
            MusicDrawerVolumeSlider.Value = _musicService.Volume;
            _volumeBeforeMute = _musicService.Volume > 0.02 ? _musicService.Volume : 0.35;
            _musicService.ShuffleEnabled = _musicShuffleEnabled;
            _musicUiTimer.Tick += MusicUiTimer_Tick;
            _musicUiTimer.Start();
            _accentColorHex = _userSettings.AccentColorHex;
            _backgroundColorHex = _userSettings.BackgroundColorHex;
            _textColorHex = _userSettings.TextColorHex;
            EngineCombo.SelectedIndex = 0; // açılışta her zaman Otomatik Mod
            SettingsEngineCombo.SelectedIndex = 0;
            InstallModeCombo.SelectedIndex = 1; // açılışta her zaman Bağımsız mod klasörü + ZIP
            QualityProfileCombo.SelectedIndex = _userSettings.QualityProfileSelectionIndex;
            SettingsQualityCombo.SelectedIndex = _userSettings.QualityProfileSelectionIndex;
            ChkEngineFallback.IsChecked = _userSettings.AllowAutomaticFallback;
            SettingsFallbackCheck.IsChecked = _userSettings.AllowAutomaticFallback;
            SettingsMinimizeToTrayCheck.IsChecked = _userSettings.MinimizeToTray;
            SettingsNormalWindowCheck.IsChecked = _userSettings.NormalWindow;
            SettingsAutoModsCheck.IsChecked = _userSettings.AutoTranslateMods;
            SettingsAutoPluginsCheck.IsChecked = _userSettings.AutoEnablePlugins;
            SettingsBlurAdultCheck.IsChecked = ModLibraryWindow.BlurAdult = _userSettings.BlurAdultImages;
            SettingsSeasonCombo.SelectedIndex = SeasonChoice(_userSettings.SeasonTheme);
            SeasonField.Theme = (SeasonTheme)SettingsSeasonCombo.SelectedIndex;
            SettingsSeasonCombo.SelectionChanged += (_, _) => SeasonField.Theme = (SeasonTheme)Math.Max(0, SettingsSeasonCombo.SelectedIndex);
            RefreshVoiceStatus();
            RefreshStoryStatus();
            ThemeFontCombo.SelectedIndex = _userSettings.UiFontFamily == "Theme" ? 0 : Math.Max(1, ThemeFontCombo.Items.Cast<ComboBoxItem>().ToList().FindIndex(i => string.Equals(i.Content?.ToString(), _userSettings.UiFontFamily, StringComparison.OrdinalIgnoreCase)));
            ThemeFontScaleSlider.Value = Math.Clamp(_userSettings.UiFontScale, 0.85, 1.25);
            _onlineTranslator.Configure(_userSettings.DeepLApiKey, _userSettings.GoogleCloudApiKey,
                _userSettings.AzureTranslatorApiKey, _userSettings.AzureTranslatorRegion,
                _userSettingsStore.TryReserveMyMemoryCharacters);
            T("pre-theme");
            ApplyVisualTheme(AppVisualMode.Bethesda, animate: false);
            StartPortalStage();
            KeepWindowPlacement();
            AttachPortalCardInteractions(); // kart ve düğme renkleri ilk çizimden önce hazır olsun (soluk → renkli sıçraması olmasın)
            T("theme-done");

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            TxtOutputFolder.Text = baseDir.Contains("_xTranslator", StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(baseDir, "ModOutput")
                : OutputFolderPolicy.GetDefault("Modlar");

            // Taranan dosyalar listesi yalnızca oyun/DLC/Creation Club dosyalarını gösterir; modlar Mod Kütüphanesi'ndedir.
            var pluginView = System.Windows.Data.CollectionViewSource.GetDefaultView(_plugins);
            pluginView.Filter = o => o is DiscoveredPlugin dp && !IsModPlugin(dp);
            PluginsGrid.ItemsSource = pluginView;
            GlossaryGrid.ItemsSource = _glossaryRows;

            foreach (var family in GameCatalog.FamilyMenuOptions)
                GameProfileCombo.Items.Add(family);
            GameProfileCombo.DisplayMemberPath = nameof(GameFamilyOption.DisplayName);
            GameProfileCombo.SelectedIndex = 0;
            BuildGameSwitcher(); // oyun kartları da ilk çizimde yerinde

            StateChanged += (_, _) =>
            {
                if (BtnWinMax != null)
                    WinMaxGlyph.Kind = WindowState == WindowState.Maximized ? CaptionGlyphKind.Restore : CaptionGlyphKind.Maximize;
            };
            SourceInitialized += (_, _) => { T("srcinit"); WindowMaximizeFix.Attach(this); T("srcinit-done"); };
            ContentRendered += (_, _) => T("content-rendered");
            Loaded += MainWindow_Loaded;
            _onlineArtTimer.Tick += (_, _) => { _ = RefreshOnlineGameArtAsync(); _ = RefreshPortalDetectionBadgesAsync(); };
            Loaded += (_, _) => { ShowOnlineGameArt(); _onlineArtTimer.Start(); _ = RefreshOnlineGameArtAsync(); };
            Closing += MainWindow_Closing;
            Closed += (_, _) =>
            {
                _windowClosed = true;
                _backdropTimer.Stop();
                _onlineArtTimer.Stop();
                _artworkSyncCts?.Cancel();
                _artworkSyncCts?.Dispose();
                _musicUiTimer.Stop();
                _fallout76YoutubePlayer.Dispose();
                _oblivionClassicYoutubePlayer.Dispose();
                _skyrimYoutubePlayer.Dispose();
                _fallout4YoutubePlayer.Dispose();
                _fallout3YoutubePlayer.Dispose();
                _falloutNVYoutubePlayer.Dispose();
                _musicService.Dispose();
                if (_disposeSharedResources)
                {
                    _artworkService.Dispose();
                    _onlineTranslator.Dispose();
                    foreach (TranslationCacheDb cache in _cacheDatabases.Values.Distinct())
                        cache.Dispose();
                }
                Application.Current.Shutdown();
            };
        }

        private TranslationCacheDb CreateCacheDb(string path)
        {
            var cache = new TranslationCacheDb(path);
            if (!string.IsNullOrWhiteSpace(cache.RecoveryWarning))
                AppendLog(cache.RecoveryWarning);
            return cache;
        }

        private async void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _prefsSaveTimer?.Stop();
            FlushWorkspacePreferences(); // kapanırken oyun ayarı kaybolmasın
            if (_allowFinalClose) return;
            if (_userSettings.MinimizeToTray && !_exitFromTray && !_closeStarted)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            if (_closeStarted)
            {
                e.Cancel = true;
                return;
            }
            DisposeTrayIcon();
            _closeStarted = true;
            _isClosing = true;
            e.Cancel = true;
            Hide();
            _backdropTimer.Stop();
            _artworkSyncCts?.Cancel();
            _autoModCts.Cancel(); // yarıda kalan mod çevirisi: modların Türkçesi kapanmadan yerine konur
            StopPerformance();
            foreach (TranslationJobContext job in _translationJobs.Values)
                job.Cancellation.Cancel();

            var pending = Task.WhenAll(new[] { _workspaceArtworkTask, _guardTask, _autoModTask.IsCompleted ? Task.CompletedTask : _autoModTask }
                .Concat(_translationJobs.Values.Select(job => job.Completion.Task)));
            try
            {
                if (!pending.IsCompleted)
                {
                    await Task.Yield();
                    await pending.WaitAsync(TimeSpan.FromSeconds(10));
                }
            }
            catch (TimeoutException) { _disposeSharedResources = false; }
            catch (Exception ex)
            {
                BethesdaTrTranslator.Core.Diagnostics.CrashLogWriter.TryWrite(ex, "MainWindow.ClosingBackgroundTasks");
            }

            try
            {
                await Task.WhenAll(
                    _skyrimYoutubePlayer.StopAsync(), _fallout4YoutubePlayer.StopAsync(),
                    _fallout3YoutubePlayer.StopAsync(), _falloutNVYoutubePlayer.StopAsync(),
                    _oblivionClassicYoutubePlayer.StopAsync(), _fallout76YoutubePlayer.StopAsync()).WaitAsync(TimeSpan.FromSeconds(3));
            }
            catch (Exception ex)
            {
                BethesdaTrTranslator.Core.Diagnostics.CrashLogWriter.TryWrite(ex, "MainWindow.StopMusicOnClose");
            }

            if (!_windowClosed)
                await Dispatcher.InvokeAsync(() =>
                {
                    _allowFinalClose = true;
                    try { Close(); } catch (InvalidOperationException) { Application.Current.Shutdown(); }
                }, DispatcherPriority.Background);
        }

        private void BuildLogContextMenu()
        {
            var menu = new ContextMenu();
            var copy = new MenuItem { Header = "Kopyala" };
            copy.Click += (_, _) => { try { Clipboard.SetText(string.IsNullOrEmpty(LogConsole.SelectedText) ? LogConsole.Text : LogConsole.SelectedText); } catch (Exception) { } };
            var copyAll = new MenuItem { Header = "Tüm günlüğü kopyala" };
            copyAll.Click += (_, _) => { try { Clipboard.SetText(ReadFullLogText()); } catch (Exception) { } };
            var save = new MenuItem { Header = "Günlük kaydı oluştur (dosyaya kaydet)..." };
            save.Click += (_, _) =>
            {
                try
                {
                    var dlg = new Microsoft.Win32.SaveFileDialog { FileName = $"Arvelion_gunluk_{DateTime.Now:yyyyMMdd_HHmmss}.txt", Filter = "Metin dosyası|*.txt" };
                    if (dlg.ShowDialog(this) == true) File.WriteAllText(dlg.FileName, ReadFullLogText(), System.Text.Encoding.UTF8);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            };
            var clear = new MenuItem { Header = "Ekranı temizle" };
            clear.Click += (_, _) => LogConsole.Clear();
            menu.Items.Add(copy); menu.Items.Add(copyAll); menu.Items.Add(save); menu.Items.Add(new Separator()); menu.Items.Add(clear);
            LogConsole.ContextMenu = menu;
        }

        private string ReadFullLogText()
        {
            try
            {
                string path = System.IO.Path.Combine(_activeWorkspaceIdentity ?? string.Empty, "activity.log");
                if (!string.IsNullOrEmpty(_activeWorkspaceIdentity) && File.Exists(path))
                    return File.ReadAllText(path, System.Text.Encoding.UTF8);
            }
            catch (IOException) { }
            return LogConsole.Text;
        }

        private System.Windows.Forms.NotifyIcon? _trayIcon;
        private bool _exitFromTray;

        /// <summary>Windows bildirimi (Eylem Merkezi'ne düşer); uygulama penceresini gizlemez.</summary>
        private void ShowSystemNotice(string title, string text, bool error = false, GameType? gameType = null)
        {
            try
            {
                Dispatcher.BeginInvoke(() =>
                {
                  try
                  {
                    // Önce gerçek Windows bildirimi (Eylem Merkezi); olmazsa eski balon bildirimi.
                    // Sade bildirim: oyun simgesi + kısa başlık/metin (ses ayrıca çalınır).
                    string? icon = NotificationService.ExtractIcon(new Uri(GetMusicIconUri(gameType.HasValue ? ResolveFamilyVisualMode(GameCatalog.GetFamily(gameType.Value)) : _activeVisualMode)));
                    string shortText = NoticeSafe(text, 250);
                    int cut = shortText.IndexOfAny(new[] { '\r', '\n' });
                    if (cut > 0) shortText = shortText.Substring(0, cut);
                    if (shortText.Length > 70) shortText = shortText.Substring(0, 67) + "...";
                    // Programın kendi temalı bildirimi; oyun açıkken üstüne pencere açılmasın diye Windows bildirimi kullanılır.
                    if (_runningGame == null && !_isClosing)
                    {
                        System.Windows.Media.Imaging.BitmapImage? picture = null;
                        if (icon != null) { picture = new(); picture.BeginInit(); picture.UriSource = new Uri(icon); picture.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; picture.EndInit(); }
                        MessageBox.Notify(NoticeSafe(title, 60), NoticeSafe(text, 250), error, picture, () => { if (!IsVisible) RestoreFromTray(); else { if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this); Activate(); } }, NoticeTint(gameType));
                        return;
                    }
                    if (NotificationService.ShowToast(NoticeSafe(title, 60), shortText, icon)) return;
                    EnsureTrayIcon();
                    _trayIcon!.Visible = true;
                    _trayIcon.ShowBalloonTip(8000, NoticeSafe(title, 60), NoticeSafe(text, 250), error ? System.Windows.Forms.ToolTipIcon.Warning : System.Windows.Forms.ToolTipIcon.Info);
                  }
                  catch (Exception) { }
                });
            }
            catch (Exception) { }
        }

        /// <summary>Bildirimde oyunun kendi rengi; Skyrim ve ötekiler açık temanın renginde kalır.</summary>
        private static System.Windows.Media.Color? NoticeTint(GameType? game) => game switch
        {
            GameType.Fallout4 or GameType.Fallout4VR => System.Windows.Media.Color.FromRgb(36, 255, 85),
            GameType.Fallout3 => System.Windows.Media.Color.FromRgb(164, 190, 150),
            GameType.FalloutNV => System.Windows.Media.Color.FromRgb(255, 138, 43),
            GameType.OblivionClassic => System.Windows.Media.Color.FromRgb(216, 188, 120),
            GameType.OblivionRemastered => System.Windows.Media.Color.FromRgb(232, 66, 56),
            _ => null
        };

        /// <summary>
        /// Windows bildirim yazı tipi ✔ ❗ ⚠ gibi simgeleri ve emojileri çizemez, beyaz kutucuk gösterir.
        /// Bunları düz metne çevirir, kalan simgeleri atar; Türkçe harfler korunur.
        /// </summary>
        private static string NoticeSafe(string? value, int max)
        {
            if (string.IsNullOrWhiteSpace(value)) return " ";
            string s = value.Replace("✔", "").Replace("✓", "").Replace("❗", "!").Replace("⚠", "Uyarı:")
                            .Replace("—", "-").Replace("–", "-").Replace("…", "...").Replace("•", "-");
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (char.IsSurrogate(c)) continue;
                var cat = char.GetUnicodeCategory(c);
                if (cat is System.Globalization.UnicodeCategory.OtherSymbol or System.Globalization.UnicodeCategory.PrivateUse
                    or System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.Control && c != '\n') continue;
                if (c > 0x24F && c != '₺') continue; // Latin + Türkçe dışı (Windows bildirim fontu gösteremez)
                sb.Append(c);
            }
            string r = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"[ \t]{2,}", " ").Trim();
            if (r.Length == 0) r = " ";
            return r.Length > max ? r.Substring(0, max - 3) + "..." : r;
        }

        private void HideToTray()
        {
            EnsureTrayIcon();
            _trayIcon!.Visible = true;
            Hide();
        }

        private void EnsureTrayIcon()
        {
            if (_trayIcon == null)
            {
                System.Drawing.Icon? icon = null;
                try { icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? string.Empty); } catch { }
                var menu = new System.Windows.Forms.ContextMenuStrip();
                menu.Items.Add(UiLanguage.T("Göster"), null, (_, _) => RestoreFromTray());
                menu.Items.Add(UiLanguage.T("Çıkış"), null, (_, _) =>
                {
                    _exitFromTray = true;
                    Dispatcher.Invoke(Close);
                });
                _trayIcon = new System.Windows.Forms.NotifyIcon
                {
                    Icon = icon ?? System.Drawing.SystemIcons.Application,
                    Text = "Arvelion Translator",
                    ContextMenuStrip = menu,
                    Visible = true
                };
                _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
            }
        }

        internal bool PrefersNormalWindow => _userSettings.NormalWindow;

        private void RestoreFromTray()
        {
            Dispatcher.Invoke(() =>
            {
                Show();
                WindowState = _userSettings.NormalWindow ? WindowState.Normal : WindowState.Maximized;
                Activate();
            });
        }

        private void DisposeTrayIcon()
        {
            MessageBox.CloseNotice();
            if (_trayIcon == null) return;
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        private bool _startupDetectionDone;
        private bool _isClosing;
        private bool _windowClosed;
        private Task _workspaceArtworkTask = Task.CompletedTask;
        private bool _disposeSharedResources = true;
        private bool CanUpdateWindow => !_isClosing && IsLoaded && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished;

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            T("loaded");
            // Pencere her açılışta öne gelsin (arka planda kalmasın).
            try { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Topmost = true; Activate(); Focus(); Topmost = false; } catch (Exception) { }
            InstallModeCombo_SelectionChanged(InstallModeCombo, null!);
            BuildLogContextMenu();
            DynamicIconFactory.ApplyWindowAndTaskbarIcon(this, AppVisualMode.Bethesda);
            T("icon-done");
            // Let the window paint first; heavy startup work runs right after so the app feels instant.
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            T("idle");
            var startupSw = System.Diagnostics.Stopwatch.StartNew();
            // "Kurulu" rozetleri sözlüğü beklemez: iki iş birlikte yürür.
            var badges = RefreshPortalDetectionBadgesAsync();
            await LoadDictionariesAsync();
            long tDict = startupSw.ElapsedMilliseconds;
            T("dicts-done");
            await badges;
            long tDetect = startupSw.ElapsedMilliseconds;
            T("detect-done");
            _isUiInitialized = true;
            _startupDetectionDone = true;
            if (Environment.GetEnvironmentVariable("AETHER_IMG_TEST") is { Length: > 0 } imgIds)
                _ = Task.Run(async () =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var res = await Task.WhenAll(imgIds.Split(',').Select(s => s.Contains(':') ? (s.Split(':')[0], int.Parse(s.Split(':')[1])) : ("skyrimspecialedition", int.Parse(s))).Select(dm => dm.Item2).Select(id => Dispatcher.InvokeAsync(() => NexusImageCache.FetchAsync(imgIds.Split(',').First(x => x.EndsWith(":" + id) || x == id.ToString()).Contains(':') ? imgIds.Split(',').First(x => x.EndsWith(":" + id)).Split(':')[0] : "skyrimspecialedition", id)).Task.Unwrap().ContinueWith(t => $"{id}:{(t.Result == null ? "yok" : new FileInfo(t.Result).Length + "B")}")));
                    File.WriteAllText(Path.Combine(Path.GetTempPath(), "aether_img.log"), $"{sw.Elapsed.TotalSeconds:0.0}s " + string.Join(" ", res));
                });
            if (Enum.TryParse<AppVisualMode>(Environment.GetEnvironmentVariable("AETHER_MUSIC_TEST"), out var musicTestMode))
                SetMusicMode(musicTestMode, autoPlay: true);
            {
                bool prevSuppress = _suppressGameThemeChange;
                _suppressGameThemeChange = true;
                try { GameProfileCombo_SelectionChanged(GameProfileCombo, null!); } finally { _suppressGameThemeChange = prevSuppress; }
            }
            StartPerformance();
            if (!App.IsPreview) StartAutoModTimer();
            AppendLog($"Açılış süresi: sözlük {tDict} ms, oyun algılama {tDetect - tDict} ms, kalan {startupSw.ElapsedMilliseconds - tDetect} ms (toplam {startupSw.ElapsedMilliseconds} ms, işlem başlangıcından {_traceSw.ElapsedMilliseconds} ms).");
            AppendLog($"Sistem donanımı: {Environment.ProcessorCount} mantıksal çekirdek • Hibrit Turbo Motor (Clients5 + 12 Bing LLM + Google-AT + DeepL) 3 aşamalı boru hattı hazır.");
        }
        private List<GameDetectionResult> _cachedPortalDetections = new();
        private bool _portalInteractionsAttached;

        private async Task RefreshPortalDetectionBadgesAsync()
        {
            var found = await Task.Run(GameDetector.AutoDetectAll);
            _cachedPortalDetections = found;

            var skyrimHits = found.Where(g => g.Profile?.GameType is GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR).ToList();
            PortalSkyrimStatus.Text = skyrimHits.Count > 0
                ? $"✔ Kurulu: {skyrimHits[0].GameVersion} • {skyrimHits[0].CreationClubCount} CC"
                : "";
            PortalSkyrimStatus.Foreground = (SolidColorBrush)FindResource(skyrimHits.Count > 0 ? "StatusGreen" : "TextSecondary");

            var f4Hits = found.Where(g => g.Profile?.GameType is GameType.Fallout4 or GameType.Fallout4VR).ToList();
            PortalFallout4Status.Text = f4Hits.Count > 0
                ? $"✔ Kurulu: {f4Hits[0].GameVersion}"
                : "";
            PortalFallout4Status.Foreground = (SolidColorBrush)FindResource(f4Hits.Count > 0 ? "StatusGreen" : "TextSecondary");

            var f3 = found.FirstOrDefault(g => g.Profile?.GameType == GameType.Fallout3);
            PortalFallout3Status.Text = f3 != null ? $"✔ Kurulu: {f3.GameVersion}" : "";
            PortalFallout3Status.Foreground = (SolidColorBrush)FindResource(f3 != null ? "StatusGreen" : "TextSecondary");
            var fnv = found.FirstOrDefault(g => g.Profile?.GameType == GameType.FalloutNV);
            PortalFalloutNVStatus.Text = fnv != null ? $"✔ Kurulu: {fnv.GameVersion}" : "";
            PortalFalloutNVStatus.Foreground = (SolidColorBrush)FindResource(fnv != null ? "StatusGreen" : "TextSecondary");

            var f76 = found.FirstOrDefault(g => g.Profile?.GameType == GameType.Fallout76);
            // Çevrimiçi oyun: yıl değil, güncel sürüm yazılır; oyun güncellendikçe kendiliğinden değişir.
            BtnPortalFallout76.Content = string.IsNullOrWhiteSpace(f76?.GameVersion) ? "Çevrimiçi" : $"Güncel sürüm · {f76.GameVersion}";
            PortalFallout76Status.Text = f76 != null ? "✔ Kurulu" : "";
            PortalFallout76Status.Foreground = (SolidColorBrush)FindResource(f76 != null ? "StatusGreen" : "TextSecondary");
            var oblClassic = found.FirstOrDefault(g => g.Profile?.GameType == GameType.OblivionClassic);
            PortalOblivionClassicStatus.Text = oblClassic != null ? $"✔ Kurulu: {oblClassic.GameVersion}" : "";
            PortalOblivionClassicStatus.Foreground = (SolidColorBrush)FindResource(oblClassic != null ? "StatusGreen" : "TextSecondary");
            var oblRemastered = found.FirstOrDefault(g => g.Profile?.GameType == GameType.OblivionRemastered);
            PortalOblivionRemasteredStatus.Text = oblRemastered != null ? $"✔ Kurulu: {oblRemastered.GameVersion} • Yama kapalı" : "";
            PortalOblivionRemasteredStatus.Foreground = (SolidColorBrush)FindResource(oblRemastered != null ? "StatusGreen" : "TextSecondary");
        }

        private void AttachPortalCardInteractions()
        {
            if (_portalInteractionsAttached) return;
            _portalInteractionsAttached = true;

            var restAmbientA = Color.FromArgb(0x26, 0x94, 0xA3, 0xB8);
            var restAmbientB = Color.FromArgb(0x18, 0xC5, 0xA0, 0x59);
            var restHeaderGlow = Color.FromArgb(0xBB, 0xD4, 0xB4, 0x6A);
            var restHeaderBorderColor = Color.FromArgb(0x4C, 0x64, 0x74, 0x8B);
            var headerBorderBrush = new SolidColorBrush(restHeaderBorderColor);
            if (PortalHeaderBorder != null) PortalHeaderBorder.BorderBrush = headerBorderBrush;

            var specs = new[]
            {
                (Mode: AppVisualMode.Skyrim, Card: BtnCardSkyrim, Hero: "skyrim_hero.jpg", Base: Color.FromRgb(0x47, 0x55, 0x69), Hover: Color.FromRgb(0x7D, 0xD3, 0xFC), AmbientA: Color.FromArgb(0x42, 0x7D, 0xD3, 0xFC), AmbientB: Color.FromArgb(0x2C, 0xE7, 0xC8, 0x73), HeaderGlow: Color.FromArgb(0xFF, 0xE7, 0xC8, 0x73)),
                (Mode: AppVisualMode.OblivionClassic, Card: BtnCardOblivion, Hero: "oblivion_classic_hero.jpg", Base: Color.FromRgb(0x5E, 0x50, 0x38), Hover: Color.FromRgb(0xD8, 0xBC, 0x78), AmbientA: Color.FromArgb(0x3A, 0xD8, 0xBC, 0x78), AmbientB: Color.FromArgb(0x26, 0x8A, 0x7A, 0x5C), HeaderGlow: Color.FromArgb(0xFF, 0xD8, 0xBC, 0x78)),
                (Mode: AppVisualMode.Fallout4, Card: BtnCardFallout4, Hero: "fallout4_hero.jpg", Base: Color.FromRgb(0x80, 0x6A, 0x2D), Hover: Color.FromRgb(0xFA, 0xCC, 0x15), AmbientA: Color.FromArgb(0x3E, 0x38, 0xBD, 0xF8), AmbientB: Color.FromArgb(0x2E, 0xFA, 0xCC, 0x15), HeaderGlow: Color.FromArgb(0xFF, 0xFA, 0xCC, 0x15)),
                (Mode: AppVisualMode.Fallout3, Card: BtnCardFallout3, Hero: "fallout3_hero.jpg", Base: Color.FromRgb(0x5E, 0x6B, 0x58), Hover: Color.FromRgb(0xA4, 0xBE, 0x96), AmbientA: Color.FromArgb(0x38, 0x86, 0x9C, 0x7A), AmbientB: Color.FromArgb(0x24, 0x9A, 0xA3, 0x92), HeaderGlow: Color.FromArgb(0xFF, 0xA4, 0xBE, 0x96)),
                (Mode: AppVisualMode.FalloutNV, Card: BtnCardFalloutNV, Hero: "fallout_nv_hero.jpg", Base: Color.FromRgb(0x94, 0x48, 0x14), Hover: Color.FromRgb(0xFF, 0x8A, 0x2B), AmbientA: Color.FromArgb(0x40, 0xFF, 0x8A, 0x2B), AmbientB: Color.FromArgb(0x28, 0xC2, 0x41, 0x0C), HeaderGlow: Color.FromArgb(0xFF, 0xFF, 0x8A, 0x2B)),
                (Mode: AppVisualMode.Fallout76, Card: BtnCardFallout76, Hero: "fallout76_hero.jpg", Base: Color.FromRgb(0x3C, 0x80, 0x64), Hover: Color.FromRgb(0x34, 0xD3, 0x99), AmbientA: Color.FromArgb(0x3C, 0x34, 0xD3, 0x99), AmbientB: Color.FromArgb(0x24, 0x10, 0xB9, 0x81), HeaderGlow: Color.FromArgb(0xFF, 0x34, 0xD3, 0x99)),
            };

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var enterDur = new Duration(TimeSpan.FromMilliseconds(180));
            var leaveDur = new Duration(TimeSpan.FromMilliseconds(260));
            var ambientDur = new Duration(TimeSpan.FromMilliseconds(240));

            foreach (var spec in specs)
            {
                if (spec.Card == null) continue;
                var palette = new PortalThemePalette(spec.Hero, spec.Base, spec.Hover, spec.AmbientA, spec.AmbientB,
                    spec.HeaderGlow, Color.FromArgb(0xA5, spec.Hover.R, spec.Hover.G, spec.Hover.B));
                _portalPalettes[spec.Mode] = palette;
                ApplyPortalChoiceButtonPalette(spec.Mode, spec.Base, spec.Hover);
                var cardScale = new ScaleTransform(1.0, 1.0);
                var cardTranslate = new TranslateTransform(0.0, 0.0);
                var cardTransforms = new TransformGroup();
                cardTransforms.Children.Add(cardScale);
                cardTransforms.Children.Add(cardTranslate);
                spec.Card.RenderTransformOrigin = new Point(0.5, 0.5);
                spec.Card.RenderTransform = cardTransforms;

                var cardBorderBrush = new SolidColorBrush(spec.Base);
                spec.Card.BorderBrush = cardBorderBrush;


                spec.Card.MouseEnter += (_, _) =>
                {
                    cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.022, enterDur) { EasingFunction = ease });
                    cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.022, enterDur) { EasingFunction = ease });
                    cardTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-2.5, enterDur) { EasingFunction = ease });
                    cardBorderBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(spec.Hover, enterDur));
                    headerBorderBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(0xA5, spec.Hover.R, spec.Hover.G, spec.Hover.B), enterDur));
                    ApplyPortalTheme(spec.Mode, isHover: true, ambientDur.TimeSpan);
                };

                spec.Card.MouseLeave += (_, _) =>
                {
                    cardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, leaveDur) { EasingFunction = ease });
                    cardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, leaveDur) { EasingFunction = ease });
                    cardTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, leaveDur) { EasingFunction = ease });
                    cardBorderBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(spec.Base, leaveDur));
                    ApplyPortalTheme(AppVisualMode.Bethesda, isHover: false, leaveDur.TimeSpan);
                };
                AttachPortalCardSlides(spec.Card, spec.Mode);
            }
            // Remastered aynı kartta durur ama kendi rengini (Oblivion kapısının ateş kızılı) taşır.
            Color ember = Color.FromRgb(0xF0, 0x5A, 0x3C), emberBase = Color.FromRgb(0x7A, 0x22, 0x16);
            _portalPalettes[AppVisualMode.OblivionRemastered] = new PortalThemePalette("oblivion_remastered_hero.jpg", emberBase, ember,
                Color.FromArgb(0x42, 0xF0, 0x5A, 0x3C), Color.FromArgb(0x2C, 0xF5, 0x9E, 0x0B), ember, Color.FromArgb(0xA5, ember.R, ember.G, ember.B));
            ApplyPortalChoiceButtonPalette(AppVisualMode.OblivionRemastered, emberBase, ember);
            ApplyPortalTheme(AppVisualMode.Bethesda, isHover: false, TimeSpan.Zero);
        }

        private void ApplyPortalChoiceButtonPalette(AppVisualMode mode, Color baseColor, Color accentColor)
        {
            IEnumerable<Button> buttons = mode switch
            {
                AppVisualMode.Skyrim => new[] { BtnPortalSkyrimSE, BtnPortalSkyrimLE, BtnPortalSkyrimVR },
                AppVisualMode.OblivionClassic => new[] { BtnPortalOblivionClassic },
                AppVisualMode.OblivionRemastered => new[] { BtnPortalOblivionRemastered },
                AppVisualMode.Fallout4 => new[] { BtnPortalFallout4, BtnPortalFallout4VR },
                AppVisualMode.Fallout3 => new[] { BtnPortalFallout3 },
                AppVisualMode.FalloutNV => new[] { BtnPortalFalloutNV },
                AppVisualMode.Fallout76 => new[] { BtnPortalFallout76 },
                _ => Array.Empty<Button>()
            };

            var accentBrush = new SolidColorBrush(accentColor);
            var baseBrush = new SolidColorBrush(Color.FromArgb(0xD0, baseColor.R, baseColor.G, baseColor.B));
            foreach (Button button in buttons)
            {
                button.Tag = accentBrush;
                button.Background = baseBrush;
                button.BorderBrush = new SolidColorBrush(Color.FromArgb(0xA5, accentColor.R, accentColor.G, accentColor.B));
                button.Foreground = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));
            }
        }

        private void ApplyPortalTheme(AppVisualMode mode, bool isHover, TimeSpan duration)
        {
            bool hasPalette = _portalPalettes.TryGetValue(mode, out var palette);


            Color ambientA = hasPalette ? palette!.AmbientA : Color.FromArgb(0x26, 0x94, 0xA3, 0xB8);
            Color ambientB = hasPalette ? palette!.AmbientB : Color.FromArgb(0x18, 0xC5, 0xA0, 0x59);
            Color glow = hasPalette ? palette!.HeaderGlow : Color.FromArgb(0xBB, 0xD4, 0xB4, 0x6A);
            Color border = hasPalette ? palette!.HeaderBorder : Color.FromArgb(0x4C, 0x64, 0x74, 0x8B);
            var animationDuration = duration == TimeSpan.Zero ? TimeSpan.FromMilliseconds(1) : duration;

            PortalAmbientStopA?.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(ambientA, animationDuration));
            PortalAmbientStopB?.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(ambientB, animationDuration));
            if (hasPalette)
            {
                PortalHeaderGlowStop?.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(glow, animationDuration));
                PortalShimmerStop?.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Lighten(glow), animationDuration));
            }
            else
            {
                PortalHeaderGlowStop?.BeginAnimation(GradientStop.ColorProperty, GameColourCycle(c => c));
                PortalShimmerStop?.BeginAnimation(GradientStop.ColorProperty, GameColourCycle(Lighten));
            }
            if (PortalHeaderBorder?.BorderBrush is SolidColorBrush headerBrush)
                headerBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(border, animationDuration));

            SetStage(isHover ? mode : AppVisualMode.Bethesda);
        }

        private static Color Lighten(Color c) => Color.FromRgb((byte)(c.R + (255 - c.R) / 2), (byte)(c.G + (255 - c.G) / 2), (byte)(c.B + (255 - c.B) / 2));

        /// <summary>Oyun seçilmemişken üst çizgi sırayla bütün oyunların renginden geçer.</summary>
        private ColorAnimationUsingKeyFrames GameColourCycle(Func<Color, Color> shade)
        {
            var cycle = new ColorAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            var colours = _portalPalettes.Values.Select(p => shade(p.HeaderGlow)).ToList();
            for (int i = 0; i <= colours.Count && colours.Count > 0; i++)
                cycle.KeyFrames.Add(new LinearColorKeyFrame(colours[i % colours.Count], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(i * 2.5))));
            return cycle;
        }

        /// <summary>Kapağa basmak altındaki düğmeye basmakla aynıdır.</summary>
        private void PortalCover_Click(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is string name && FindName(name) is Button { IsEnabled: true } button)
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private void PlayGameEntranceAnimation(AppVisualMode mode)
        {
            if (PanelWorkspace == null || WorkspaceEnterScale == null || WorkspaceEnterTranslate == null) return;
            var (sx, sy, ox, oy, ms, washA, washB) = mode switch
            {
                AppVisualMode.Skyrim => (0.962, 0.962, 0.0, 14.0, 580, Color.FromArgb(0x55, 0x7D, 0xD3, 0xFC), Color.FromArgb(0x36, 0xE7, 0xC8, 0x73)),
                AppVisualMode.OblivionClassic => (0.972, 0.972, 0.0, 22.0, 620, Color.FromArgb(0x5A, 0xD8, 0xBC, 0x78), Color.FromArgb(0x38, 0x8A, 0x7A, 0x5C)),
                AppVisualMode.OblivionRemastered => (0.972, 0.972, 0.0, 22.0, 620, Color.FromArgb(0x5A, 0xF0, 0x5A, 0x3C), Color.FromArgb(0x38, 0xF5, 0x9E, 0x0B)),
                AppVisualMode.Fallout4 => (0.985, 0.942, 0.0, 8.0, 500, Color.FromArgb(0x52, 0x38, 0xBD, 0xF8), Color.FromArgb(0x36, 0xFA, 0xCC, 0x15)),
                AppVisualMode.Fallout3 => (1.022, 0.945, 0.0, 0.0, 480, Color.FromArgb(0x52, 0x86, 0x9C, 0x7A), Color.FromArgb(0x28, 0xA4, 0xBE, 0x96)),
                AppVisualMode.FalloutNV => (1.022, 0.945, 0.0, 0.0, 480, Color.FromArgb(0x55, 0xFB, 0x92, 0x3C), Color.FromArgb(0x30, 0xF5, 0x9E, 0x0B)),
                AppVisualMode.Fallout76 => (0.982, 0.982, 24.0, 0.0, 540, Color.FromArgb(0x4E, 0x22, 0xD3, 0xEE), Color.FromArgb(0x32, 0x34, 0xD3, 0x99)),
                _ => (0.985, 0.985, 0.0, 10.0, 420, Color.FromArgb(0x40, 0x94, 0xA3, 0xB8), Color.FromArgb(0x20, 0xCB, 0xD5, 0xE1))
            };

            PanelWorkspace.Opacity = 0.0;
            WorkspaceEnterScale.ScaleX = sx;
            WorkspaceEnterScale.ScaleY = sy;
            WorkspaceEnterTranslate.X = ox;
            WorkspaceEnterTranslate.Y = oy;

            _ = Dispatcher.InvokeAsync(() =>
            {
                if (!CanUpdateWindow || PanelWorkspace.Visibility != Visibility.Visible) return;
                var dur = new Duration(TimeSpan.FromMilliseconds(ms));
                var washDur = new Duration(TimeSpan.FromMilliseconds(ms + 180));
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

                PanelWorkspace.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, dur) { EasingFunction = ease });
                WorkspaceEnterScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(sx, 1.0, dur) { EasingFunction = ease });
                WorkspaceEnterScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(sy, 1.0, dur) { EasingFunction = ease });
                WorkspaceEnterTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(ox, 0.0, dur) { EasingFunction = ease });
                WorkspaceEnterTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(oy, 0.0, dur) { EasingFunction = ease });

                if (WorkspaceTransitionWash != null && WorkspaceWashStopA != null && WorkspaceWashStopB != null)
                {
                    WorkspaceWashStopA.Color = washA;
                    WorkspaceWashStopB.Color = washB;
                    WorkspaceTransitionWash.BeginAnimation(OpacityProperty, new DoubleAnimation(0.42, 0.0, washDur) { EasingFunction = ease });
                }
            }, DispatcherPriority.Loaded);
        }

        private void ConfigureWorkspaceAtmosphere(AppVisualMode mode)
        {
            if (WorkspaceFxCanvas == null) return;
            WorkspaceFxCanvas.Children.Clear();
            if (mode == AppVisualMode.Bethesda) return;

            var (ambA, ambB, halo, _, _, _, hasScanBeam, beamColor) = mode switch
            {
                AppVisualMode.Skyrim => (Color.FromArgb(0x32, 0x7D, 0xD3, 0xFC), Color.FromArgb(0x20, 0xE7, 0xC8, 0x73), Color.FromArgb(0x88, 0x93, 0xC5, 0xFD), Color.FromArgb(0x90, 0xDC, 0xEF, 0xF8), Color.FromArgb(0x88, 0xF4, 0xC4, 0x66), false, false, Colors.Transparent),
                AppVisualMode.OblivionClassic => (Color.FromArgb(0x30, 0xD8, 0xBC, 0x78), Color.FromArgb(0x20, 0x8A, 0x7A, 0x5C), Color.FromArgb(0x80, 0xD8, 0xBC, 0x78), Color.FromArgb(0x85, 0xE8, 0xD2, 0x9C), Color.FromArgb(0x75, 0xB8, 0x9A, 0x5C), true, false, Colors.Transparent),
                AppVisualMode.OblivionRemastered => (Color.FromArgb(0x34, 0xF0, 0x5A, 0x3C), Color.FromArgb(0x22, 0xF5, 0x9E, 0x0B), Color.FromArgb(0x8A, 0xF0, 0x5A, 0x3C), Color.FromArgb(0x90, 0xFD, 0xA0, 0x47), Color.FromArgb(0x85, 0xEF, 0x44, 0x44), true, false, Colors.Transparent),
                AppVisualMode.Fallout4 => (Color.FromArgb(0x30, 0x38, 0xBD, 0xF8), Color.FromArgb(0x22, 0xFA, 0xCC, 0x15), Color.FromArgb(0x88, 0xFA, 0xCC, 0x15), Color.FromArgb(0x88, 0x38, 0xBD, 0xF8), Color.FromArgb(0x88, 0xFA, 0xCC, 0x15), true, true, Color.FromArgb(0x24, 0x38, 0xBD, 0xF8)),
                AppVisualMode.Fallout3 => (Color.FromArgb(0x2E, 0x86, 0x9C, 0x7A), Color.FromArgb(0x1C, 0x9A, 0xA3, 0x92), Color.FromArgb(0x88, 0xA4, 0xBE, 0x96), Color.FromArgb(0x85, 0xC4, 0xD4, 0xBA), Color.FromArgb(0x70, 0x86, 0x9C, 0x7A), false, true, Color.FromArgb(0x2A, 0xA4, 0xBE, 0x96)),
                AppVisualMode.FalloutNV => (Color.FromArgb(0x32, 0xFF, 0x8A, 0x2B), Color.FromArgb(0x22, 0xC2, 0x41, 0x0C), Color.FromArgb(0x88, 0xFF, 0x8A, 0x2B), Color.FromArgb(0x8A, 0xFF, 0x8A, 0x2B), Color.FromArgb(0x7A, 0xFD, 0xBA, 0x74), true, true, Color.FromArgb(0x2C, 0xFF, 0x8A, 0x2B)),
                AppVisualMode.Fallout76 => (Color.FromArgb(0x34, 0x22, 0xD3, 0xEE), Color.FromArgb(0x22, 0x34, 0xD3, 0x99), Color.FromArgb(0x8C, 0x22, 0xD3, 0xEE), Color.FromArgb(0x8E, 0x22, 0xD3, 0xEE), Color.FromArgb(0x80, 0x34, 0xD3, 0x99), true, true, Color.FromArgb(0x28, 0x22, 0xD3, 0xEE)),
                _ => (Color.FromArgb(0x22, 0x94, 0xA3, 0xB8), Color.FromArgb(0x14, 0xCB, 0xD5, 0xE1), Color.FromArgb(0x66, 0xCB, 0xD5, 0xE1), Color.FromArgb(0x70, 0xCB, 0xD5, 0xE1), Color.FromArgb(0x55, 0x94, 0xA3, 0xB8), false, false, Colors.Transparent)
            };

            WorkspaceAmbientStopA?.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(ambA, TimeSpan.FromMilliseconds(420)));
            WorkspaceAmbientStopB?.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(ambB, TimeSpan.FromMilliseconds(420)));
            if (WorkspaceHaloStop != null) WorkspaceHaloStop.Color = halo;

            var rng = new Random(1000 + (int)mode * 97);
            // Neon ışıklar yalnızca New Vegas'ta; etkinlik çizimleri parlak olduğundan 76'da arka plan kısılır, yazı okunur kalır.
            WorkspaceFxCanvas.Visibility = mode == AppVisualMode.FalloutNV ? Visibility.Visible : Visibility.Collapsed;
            LiveBackdropHost.Opacity = mode == AppVisualMode.Fallout76 ? 0.4 : 0.68;
            if (mode == AppVisualMode.FalloutNV) AddVegasLights(rng);
            if (hasScanBeam)
            {
                var beam = new System.Windows.Shapes.Rectangle
                {
                    Width = 1400,
                    Height = 2,
                    IsHitTestVisible = false,
                    Opacity = 0.55,
                    Fill = new LinearGradientBrush(new GradientStopCollection { new(Colors.Transparent, 0), new(beamColor, 0.5), new(Colors.Transparent, 1) }, new Point(0, 0), new Point(1, 0))
                };
                var beamMove = new TranslateTransform(0, -10);
                beam.RenderTransform = beamMove;
                WorkspaceFxCanvas.Children.Add(beam);
                beamMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, 820, TimeSpan.FromSeconds(5.4)) { RepeatBehavior = RepeatBehavior.Forever });
            }
        }

        /// <summary>Vault 76 kapısı: dişli çark ve ortasında numara.</summary>
        private static FrameworkElement VaultGear(Color accent)
        {
            var teeth = new GeometryGroup { FillRule = FillRule.Nonzero };
            teeth.Children.Add(new EllipseGeometry(new Point(13, 13), 10, 10));
            for (int i = 0; i < 8; i++) teeth.Children.Add(new RectangleGeometry(new Rect(10.6, 0.4, 4.8, 5), 0, 0, new RotateTransform(i * 45, 13, 13)));
            var gear = new Grid { Width = 26, Height = 26, Margin = new Thickness(0, -4, 6, -4) };
            gear.Children.Add(new System.Windows.Shapes.Path { Data = teeth, Fill = new SolidColorBrush(accent) });
            gear.Children.Add(new TextBlock
            {
                Text = "76", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(16, 24, 44)),
                FontFamily = new FontFamily("pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Bahnschrift"),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            var turn = new RotateTransform();
            gear.Children[0].RenderTransformOrigin = new Point(0.5, 0.5);
            gear.Children[0].RenderTransform = turn;
            turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(40)) { RepeatBehavior = RepeatBehavior.Forever });
            return gear;
        }

        /// <summary>The Strip: ufukta yanıp sönen neon ışık öbekleri (pembe, turuncu, camgöbeği, altın).</summary>
        private void AddVegasLights(Random rng)
        {
            Color[] neon = { Color.FromRgb(255, 60, 120), Color.FromRgb(255, 138, 43), Color.FromRgb(60, 200, 255), Color.FromRgb(255, 200, 70), Color.FromRgb(190, 80, 255) };
            for (int i = 0; i < 9; i++)
            {
                Color c = neon[i % neon.Length];
                double w = 220 + rng.NextDouble() * 220, h = w * 0.62;
                var fill = new RadialGradientBrush(Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
                fill.Freeze();
                var light = new System.Windows.Shapes.Ellipse { Width = w, Height = h, Fill = fill, IsHitTestVisible = false };
                Canvas.SetLeft(light, 220 + i * 150 - w / 2);
                Canvas.SetBottom(light, -h * 0.35 + rng.NextDouble() * 90);
                WorkspaceFxCanvas.Children.Add(light);
                light.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 0.95, TimeSpan.FromSeconds(1.6 + rng.NextDouble() * 2.2))
                    { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(rng.NextDouble() * 1.5), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
            }
        }

        private static DoubleAnimationUsingKeyFrames NeonFlicker()
        {
            var flicker = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(6) };
            foreach (var (at, value) in new[] { (0.0, 0.95), (3.2, 0.95), (3.26, 0.35), (3.34, 0.9), (3.42, 0.45), (3.52, 1.0), (6.0, 0.95) })
                flicker.KeyFrames.Add(new LinearDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at))));
            return flicker;
        }

        // Bir sonraki slayt resmi arka planda çözülür (2560px decode UI iş parçacığını kilitlemesin).
        private void PrefetchArtwork(Uri uri)
        {
            var svc = _artworkService;
            _ = Task.Run(() => { try { svc.LoadImage(uri); } catch { } });
        }

        private void PortalSkyrimSE_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.SkyrimSE);
        private void PortalSkyrimLE_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.SkyrimLE);
        private void PortalSkyrimVR_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.SkyrimVR);
        private void PortalOblivionClassic_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.OblivionClassic);
        private void PortalOblivionRemastered_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.OblivionRemastered);
        private void PortalFallout4_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.Fallout4);
        private void PortalFallout4VR_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.Fallout4VR);
        private void PortalFallout3_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.Fallout3);
        private void PortalFalloutNV_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.FalloutNV);
        private void PortalFallout76_Click(object sender, RoutedEventArgs e) => EnterGameWorkspace(GameType.Fallout76);
        /// <summary>
        /// Switching to another game never stops a running translation (each game has its own job with its profile fixed
        /// at start). Tell the user so it does not look like the wrong game is being translated.
        /// </summary>
        private void NotifyBackgroundJobsOnGameSwitch(GameFamily family)
        {
            var others = _translationJobs.Values
                .Where(j => j.Game?.Profile != null && GameCatalog.GetFamily(j.Game.Profile.GameType) != family)
                .Select(j => $"{j.Card.GameName} (%{j.Card.Percentage:0})")
                .ToList();
            if (others.Count == 0 || true) return; // artık açılır pencere yok; durum Windows bildirimleri ve etkin çeviriler şeridinde
            MessageBox.Show(this,
                "Arka planda çeviri sürüyor: " + string.Join(", ", others) + "\n\n" +
                "Oyun değiştirmek bu çeviriyi durdurmaz ve bozmaz; kendi oyunu için devam eder. " +
                "Bitince portaldaki etkin çeviriler şeridinden ya da o oyunun sayfasından görebilirsiniz.",
                "Çeviri arka planda devam ediyor", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void EnterGameWorkspace(GameType exactGameType)
        {
            var profile = GameCatalog.GetByType(exactGameType);
            var family = GameCatalog.GetFamily(exactGameType);

            _suppressGameThemeChange = true;
            for (int i = 0; i < GameProfileCombo.Items.Count; i++)
            {
                if (GameProfileCombo.Items[i] is GameFamilyOption opt && opt.Family == family)
                {
                    GameProfileCombo.SelectedIndex = i;
                    break;
                }
            }
            _suppressGameThemeChange = false;

            var visualMode = ResolveGameVisualMode(exactGameType);
            PanelPortal.Visibility = Visibility.Collapsed;
            SetMusicMode(visualMode, autoPlay: true);
            // Morph window icon, taskbar icon, emblem, watermark & entire launcher palette to this exact game!
            ApplyVisualTheme(visualMode, animate: true);
            ApplyTranslationFeatureVisibility(family);
            NotifyBackgroundJobsOnGameSwitch(family);

            PanelWorkspace.Visibility = Visibility.Visible;
            PlayGameEntranceAnimation(visualMode);

            var hit = _cachedPortalDetections.FirstOrDefault(d => d.Profile?.GameType == exactGameType)
                      // Açılış taraması bittiyse önbellek kesin: kurulu olmayan oyunda tüm diskleri UI'da yeniden tarama.
                      ?? (_startupDetectionDone ? null : GameDetector.AutoDetectAll().FirstOrDefault(d => d.Profile?.GameType == exactGameType));

            if (hit != null)
            {
                ApplyDetectedGame(hit);
            }
            else
            {
                _currentGame = new GameDetectionResult { Found = false, Profile = profile, StatusMessage = "Kurulum bulunamadı; klasör seçilebilir." };
                ActivatePortalWorkspace();
                GameFoundDot.Fill = (TryFindResource("StatusRed") as Brush ?? Brushes.IndianRed);
                GameStatusPill.Text = "Kurulu Değil";
                GameFoundTitle.Text = $"{profile.DisplayName} — Klasör Seçin";
                GamePathDisplay.Text = "Otomatik bulunamadıysa 'Klasör Seç' butonuyla oyun klasörünü seçin.";
                GameEditionDisplay.Text = $"Hedef Sürüm: {profile.DisplayName}";
                _plugins.Clear();
                UpdateModManagerStatus(profile);
                UpdateHealthCapabilities();
            }
        }

        private void BtnBackToPortal_Click(object sender, RoutedEventArgs e)
        {
            SetMusicMode(AppVisualMode.Bethesda, autoPlay: false);
            WorkspaceFxCanvas?.Children.Clear();
            PanelWorkspace.Visibility = Visibility.Collapsed;
            PanelPortal.Visibility = Visibility.Visible;
            ApplyVisualTheme(AppVisualMode.Bethesda, animate: false);
            ApplyPortalTheme(AppVisualMode.Bethesda, isHover: false, TimeSpan.FromMilliseconds(220));
            if (FindResource("PanelFadeIn") is Storyboard sb)
                sb.Begin(PanelPortal);
            UpdatePortalTranslationStrip();
        }

        private void BtnShowChangelog_Click(object sender, RoutedEventArgs e)
        {
            if (PanelChangelogOverlay != null)
                PanelChangelogOverlay.Visibility = Visibility.Visible;
        }

        private void BtnCloseChangelog_Click(object sender, RoutedEventArgs e)
        {
            if (PanelChangelogOverlay != null)
                PanelChangelogOverlay.Visibility = Visibility.Collapsed;
        }

        private void BtnOpenSettings_Click(object sender, RoutedEventArgs e)
        {
            SettingsDeepLApiKey.Password = _userSettings.DeepLApiKey;
            SettingsGoogleCloudApiKey.Password = _userSettings.GoogleCloudApiKey;
            SettingsAzureApiKey.Password = _userSettings.AzureTranslatorApiKey;
            SettingsAzureRegion.Text = _userSettings.AzureTranslatorRegion;
            SettingsEngineCombo.SelectedIndex = EngineCombo.SelectedIndex;
            SettingsQualityCombo.SelectedIndex = QualityProfileCombo.SelectedIndex;
            SettingsCharacterProfileCombo.SelectedIndex = CharacterProfileCombo.SelectedIndex;
            SettingsFallbackCheck.IsChecked = ChkEngineFallback.IsChecked;
            ThemeAccentButton.Background = ParseThemeColor(_accentColorHex) is Color accent ? new SolidColorBrush(accent) : Brushes.Transparent;
            ThemeBackgroundButton.Background = ParseThemeColor(_backgroundColorHex) is Color background ? new SolidColorBrush(background) : Brushes.Transparent;
            ThemeTextButton.Background = ParseThemeColor(_textColorHex) is Color text ? new SolidColorBrush(text) : Brushes.Transparent;
            SettingsDeepLStatus.Text = string.Empty;
            SettingsMusicFolderPath.Text = _musicService.UserMusicRoot;
            SettingsMusicUseLocalFiles.IsChecked = _userSettings.MusicUseLocalFiles;
            _syncingMusicShuffleSetting = true;
            SettingsMusicShuffleEnabled.IsChecked = _musicShuffleEnabled;
            _syncingMusicShuffleSetting = false;
            UpdateMusicUi();
            FillLanguageLists();
            PanelSettingsOverlay.Visibility = Visibility.Visible;
        }

        private void BtnCloseSettings_Click(object sender, RoutedEventArgs e)
        {
            SettingsSeasonCombo.SelectedIndex = SeasonChoice(_userSettings.SeasonTheme); // kaydedilmeyen seçim geri döner
            PanelSettingsOverlay.Visibility = Visibility.Collapsed;
        }

        private bool _settingsSaveRunning;

        private async void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            if (_settingsSaveRunning) return;
            bool wasMusicPlaying = _musicService.IsPlaying;
            string musicRoot = SettingsMusicFolderPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(musicRoot))
                musicRoot = Path.Combine(_appDataRoot, "Music");
            try
            {
                musicRoot = Path.GetFullPath(musicRoot);
                _musicService.SetUserMusicRoot(musicRoot);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Müzik klasörü yolu geçersiz:\n{ex.Message}", "MP3 Ayarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            // UI değerleri burada okunur; şifreleme + JSON yazımı arka planda yapılır (UI donmaz).
            string deepL = SettingsDeepLApiKey.Password, google = SettingsGoogleCloudApiKey.Password,
                azure = SettingsAzureApiKey.Password, azureRegion = SettingsAzureRegion.Text;
            int engineIdx = SettingsEngineCombo.SelectedIndex, qualityIdx = SettingsQualityCombo.SelectedIndex;
            bool fallback = SettingsFallbackCheck.IsChecked == true;
            string accent = _accentColorHex, background = _backgroundColorHex, text = _textColorHex;
            string font = ThemeFontCombo.SelectedIndex == 0 ? "Theme" : (ThemeFontCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Theme";
            double fontScale = ThemeFontScaleSlider.Value;
            string appLang = PickedLanguage(ApplicationLanguageCombo, _userSettings.ApplicationLanguageCode), targetLang = PickedLanguage(TargetLanguageCombo, _userSettings.TargetLanguageCode);
            bool useLocal = SettingsMusicUseLocalFiles.IsChecked == true, shuffle = _musicShuffleEnabled;
            bool tray = SettingsMinimizeToTrayCheck.IsChecked == true, autoMods = SettingsAutoModsCheck.IsChecked == true,
                autoPlugins = SettingsAutoPluginsCheck.IsChecked == true;
            int season = SettingsSeasonCombo.SelectedIndex;
            bool blurAdult = ModLibraryWindow.BlurAdult = SettingsBlurAdultCheck.IsChecked == true;
            bool normalWindow = SettingsNormalWindowCheck.IsChecked == true, windowChanged = normalWindow != _userSettings.NormalWindow;
            _settingsSaveRunning = true;
            try
            {
                _userSettings = await Task.Run(() => _userSettingsStore.Save(deepL, engineIdx,
                    google, azure, azureRegion, qualityIdx, fallback,
                    accent, background, text, font, fontScale, appLang, targetLang,
                    musicFolderPath: musicRoot, musicUseLocalFiles: useLocal,
                    musicShuffleEnabled: shuffle, minimizeToTray: tray, autoTranslateMods: autoMods, autoEnablePlugins: autoPlugins, seasonTheme: season, normalWindow: normalWindow, blurAdultImages: blurAdult));
            }
            catch (Exception ex)
            {
                SettingsDeepLStatus.Text = "Ayarlar kaydedilemedi: " + ex.Message;
                return;
            }
            finally { _settingsSaveRunning = false; }
            if (_isClosing) return;
            UiLanguage.Use(_userSettings.ApplicationLanguageCode);
            if (windowChanged) WindowState = normalWindow ? WindowState.Normal : WindowState.Maximized;
            StartAutoModTimer();
            ApplyUserAppearance();
            EngineCombo.SelectedIndex = _userSettings.EngineSelectionIndex;
            QualityProfileCombo.SelectedIndex = _userSettings.QualityProfileSelectionIndex;
            ChkEngineFallback.IsChecked = _userSettings.AllowAutomaticFallback;
            CharacterProfileCombo.SelectedIndex = SettingsCharacterProfileCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
            SettingsMusicFolderPath.Text = musicRoot;
            // Ayarları kaydetmek çalan müziği kesmesin: çalıyorduysa yeniden başlat.
            SetMusicMode(_musicService.CurrentMode, autoPlay: wasMusicPlaying);
            _onlineTranslator.Configure(_userSettings.DeepLApiKey, _userSettings.GoogleCloudApiKey,
                _userSettings.AzureTranslatorApiKey, _userSettings.AzureTranslatorRegion,
                _userSettingsStore.TryReserveMyMemoryCharacters);
            SettingsDeepLStatus.Text = "Ayarlar bu Windows hesabı için güvenli biçimde kaydedildi.";
        }

        private void EngineCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingWorkspacePreferences || EngineCombo == null || SettingsEngineCombo == null) return;
            SettingsEngineCombo.SelectedIndex = EngineCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
        }

        private void SettingsEngineCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingWorkspacePreferences || SettingsEngineCombo == null || EngineCombo == null) return;
            EngineCombo.SelectedIndex = SettingsEngineCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
        }

        private void InstallModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (InstallModeDescriptionText == null || InstallModeCombo == null) return;
            if (AddToManagerPanel != null)
                AddToManagerPanel.Visibility = InstallModeCombo.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            InstallModeDescriptionText.Text = InstallModeCombo.SelectedIndex switch
            {
                1 when _onlineGame => "Bağımsız mod klasörü + ZIP hazırlanır; Quick Configuration ya da Vortex ile kurulur. Oyun dosyalarına dokunulmaz.",
                1 => "Bağımsız mod klasörü + ZIP hazırlanır; MO2 profili varsa içine de kurulur. Oyun dosyalarına dokunulmaz.",
                0 => "Çeviri sonunda oyun Data dosyalarına yedekli kurulum yapılır.",
                _ => "Çıktı biçimini seçin."
            };
            if (!_loadingWorkspacePreferences) SaveWorkspaceTranslationPreferences();
        }

        private void WorkspaceToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (!_loadingWorkspacePreferences && _isUiInitialized) SaveWorkspaceTranslationPreferences();
        }

        private void QualityProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingWorkspacePreferences || QualityProfileCombo == null || SettingsQualityCombo == null) return;
            SettingsQualityCombo.SelectedIndex = QualityProfileCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
        }

        private void SettingsQualityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingWorkspacePreferences || SettingsQualityCombo == null || QualityProfileCombo == null) return;
            QualityProfileCombo.SelectedIndex = SettingsQualityCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
        }

        private void CharacterProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingWorkspacePreferences || CharacterProfileCombo == null || SettingsCharacterProfileCombo == null) return;
            SettingsCharacterProfileCombo.SelectedIndex = CharacterProfileCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
        }

        private void SettingsCharacterProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingWorkspacePreferences || SettingsCharacterProfileCombo == null || CharacterProfileCombo == null) return;
            CharacterProfileCombo.SelectedIndex = SettingsCharacterProfileCombo.SelectedIndex;
            SaveWorkspaceTranslationPreferences();
        }

        private void LiteraryProfile_Changed(object sender, RoutedEventArgs e)
        {
            if (!_loadingWorkspacePreferences) SaveWorkspaceTranslationPreferences();
        }

        private void SkyrimDragonProtection_Changed(object sender, RoutedEventArgs e)
        {
            if (!_loadingWorkspacePreferences) SaveWorkspaceTranslationPreferences();
        }

        private void FalloutNotes_Changed(object sender, RoutedEventArgs e)
        {
            if (!_loadingWorkspacePreferences) SaveWorkspaceTranslationPreferences();
        }

        private void ApplyTranslationFeatureVisibility(GameFamily family)
        {
            ApplyManagerNames(family == GameFamily.Fallout76);
            ChkSkipDragon.Visibility = family == GameFamily.Skyrim ? Visibility.Visible : Visibility.Collapsed;
            ChkLiteraryBooks.Visibility = TranslationContextProfile.IsLiteraryBookSupported(family)
                ? Visibility.Visible : Visibility.Collapsed;
            ChkFalloutNotes.Visibility = TranslationContextProfile.IsFalloutNoteSupported(family)
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private void EngineFallback_Changed(object sender, RoutedEventArgs e)
        {
            if (_loadingWorkspacePreferences) return;
            if (ChkEngineFallback == null || SettingsFallbackCheck == null) return;
            if (sender == ChkEngineFallback) SettingsFallbackCheck.IsChecked = ChkEngineFallback.IsChecked;
            else if (sender == SettingsFallbackCheck) ChkEngineFallback.IsChecked = SettingsFallbackCheck.IsChecked;
            SaveWorkspaceTranslationPreferences();
        }

        private void SaveWorkspaceTranslationPreferences()
        {
            var activeProfile = _currentGame?.Profile;
            if (_loadingWorkspacePreferences || _currentGame?.Found != true || activeProfile == null || string.IsNullOrWhiteSpace(_currentGame.InstallPath)) return;
            // Oyun değişirken ekranda bir an önceki oyunun anahtarları durur; yeni oyunun kaydı onlarla ezilmesin.
            if (_preferencesOf != (activeProfile.GameType, _currentGame.InstallPath)) return;
            // Değerler şimdi (UI thread) alınır; disk yazımı debounce ile arka planda yapılır.
            var snapshot = new WorkspaceTranslationPreferences
            {
                EngineSaved = true,
                InstallModeIndex = InstallModeCombo.SelectedIndex,
                LanguageStrategyIndex = LanguageStrategyCombo.SelectedIndex,
                FontGlyphPatch = ChkFontGlyphPatch.IsChecked == true,
                IncludeMods = ChkIncludeMods.IsChecked == true,
                AlsoTranslateMods = ChkAlsoTranslateMods.IsChecked == true,
                AddToManager = ChkAddToManager.IsChecked == true,
                ManagerKindIndex = CmbManagerKind.SelectedIndex,
                EngineSelectionIndex = Math.Clamp(EngineCombo.SelectedIndex, 0, 7),
                QualityProfileSelectionIndex = Math.Clamp(QualityProfileCombo.SelectedIndex, 0, 4),
                AllowAutomaticFallback = ChkEngineFallback.IsChecked == true,
                CharacterProfile = CharacterProfileCombo.SelectedIndex switch { 1 => "Heroic", 2 => "Formal", 3 => "Colloquial", _ => "Neutral" },
                LiteraryBookTranslation = TranslationContextProfile.IsLiteraryBookSupported(GameCatalog.GetFamily(activeProfile.GameType)) &&
                    ChkLiteraryBooks.IsChecked == true,
                FalloutNoteTranslation = TranslationContextProfile.IsFalloutNoteSupported(GameCatalog.GetFamily(activeProfile.GameType)) &&
                    ChkFalloutNotes.IsChecked == true,
                SkipSkyrimDragonLanguage = (activeProfile.GameType is GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR) &&
                    ChkSkipDragon.IsChecked == true
            };
            var gameType = activeProfile.GameType;
            string installPath = _currentGame.InstallPath;
            lock (_pendingPrefsLock) _pendingPrefs = (gameType, installPath, snapshot);
            if (_prefsSaveTimer == null)
            {
                _prefsSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                _prefsSaveTimer.Tick += (_, _) =>
                {
                    _prefsSaveTimer!.Stop();
                    _ = Task.Run(FlushWorkspacePreferences);
                };
            }
            _prefsSaveTimer.Stop();
            _prefsSaveTimer.Start();
        }

        private (GameType, string)? _preferencesOf; // ekrandaki anahtarların ait olduğu oyun
        private readonly object _pendingPrefsLock = new();
        private (GameType Game, string Install, WorkspaceTranslationPreferences Prefs)? _pendingPrefs;
        private DispatcherTimer? _prefsSaveTimer;

        /// <summary>Bekleyen oyun ayarını diske yazar (arka planda veya kapanışta senkron çağrılabilir).</summary>
        private void FlushWorkspacePreferences()
        {
            (GameType Game, string Install, WorkspaceTranslationPreferences Prefs)? item;
            lock (_pendingPrefsLock) { item = _pendingPrefs; _pendingPrefs = null; }
            if (item is not { } p) return;
            try { WorkspaceTranslationPreferencesStore.Save(p.Game, p.Install, p.Prefs, _appDataRoot); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        private async void BtnTestDeepL_Click(object sender, RoutedEventArgs e)
        {
            string key = SettingsDeepLApiKey.Password.Trim();
            if (string.IsNullOrEmpty(key))
            {
                SettingsDeepLStatus.Text = "Önce DeepL Free veya Pro API anahtarını girin.";
                return;
            }

            SettingsDeepLStatus.Text = "DeepL bağlantısı sınanıyor…";
            BtnOpenSettingsPortal.IsEnabled = false;
            BtnOpenSettingsWorkspace.IsEnabled = false;
            try
            {
                SettingsDeepLStatus.Text = await _onlineTranslator.TestDeepLConnectionAsync(key);
            }
            finally
            {
                BtnOpenSettingsPortal.IsEnabled = true;
                BtnOpenSettingsWorkspace.IsEnabled = true;
            }
        }

        private async void BtnTestGoogleCloud_Click(object sender, RoutedEventArgs e)
        {
            string key = SettingsGoogleCloudApiKey.Password.Trim();
            if (string.IsNullOrEmpty(key)) { SettingsDeepLStatus.Text = "Önce Google Cloud API anahtarını girin."; return; }
            SettingsDeepLStatus.Text = "Google Cloud bağlantısı sınanıyor; test çağrısı sağlayıcı kotasını kullanabilir…";
            try { SettingsDeepLStatus.Text = await _onlineTranslator.TestGoogleCloudConnectionAsync(key); }
            catch (Exception ex) { SettingsDeepLStatus.Text = $"Google Cloud testi başarısız: {ex.Message}"; }
        }

        private async void BtnTestAzure_Click(object sender, RoutedEventArgs e)
        {
            string key = SettingsAzureApiKey.Password.Trim();
            if (string.IsNullOrEmpty(key)) { SettingsDeepLStatus.Text = "Önce Azure Translator anahtarını girin."; return; }
            SettingsDeepLStatus.Text = "Azure bağlantısı sınanıyor; test çağrısı sağlayıcı kotasını kullanabilir…";
            try { SettingsDeepLStatus.Text = await _onlineTranslator.TestAzureTranslatorConnectionAsync(key, SettingsAzureRegion.Text); }
            catch (Exception ex) { SettingsDeepLStatus.Text = $"Azure testi başarısız: {ex.Message}"; }
        }

        private void LoadDictionaries()
        {
            var (glossary, embedded, report) = BuildDefaultGlossary();
            ApplyLoadedGlossary(glossary, embedded, report);
        }

        /// <summary>Açılışta sözlük (gömülü + dictionaries klasörü) arka planda okunur.</summary>
        private async Task LoadDictionariesAsync()
        {
            var (glossary, embedded, report) = await Task.Run(BuildDefaultGlossary);
            if (_isClosing) return;
            ApplyLoadedGlossary(glossary, embedded, report);
        }

        private static (TurkishGlossary Glossary, int Embedded, GlossaryLoadReport Report) BuildDefaultGlossary()
        {
            var glossary = new TurkishGlossary();
            int embedded = glossary.LoadEmbeddedForFamily(GameFamily.Skyrim);
            string exeDirDict = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries");
            var report = glossary.LoadFromDirectory(exeDirDict, GameFamily.Skyrim);
            return (glossary, embedded, report);
        }

        private void ApplyLoadedGlossary(TurkishGlossary glossary, int embedded, GlossaryLoadReport report)
        {
            _glossary = glossary;

            RefreshGlossaryGrid(TxtGlossarySearch?.Text ?? string.Empty);
            GlossaryPillText.Text = $"Sözlük: {_glossary.Count:N0} terim";
            LblGlossaryScanInfo.Text = $"Dahili + {report.ExternalFilesScanned} dosya ({_glossary.Count} terim)";
            AppendLog($"Türkçe sözlük hazır: {_glossary.Count} terim (Dahili: {embedded}, Dış dosya: {report.ExternalFilesScanned}).");
        }

        private async Task RefreshInternetStatusAsync()
        {
            try { _isInternetAvailable = await _onlineTranslator.CheckInternetAsync(); }
            catch { _isInternetAvailable = false; }
        }

        private void RunAutoDetection()
        {
            var selectedFamily = (GameProfileCombo.SelectedItem as GameFamilyOption)?.Family ?? GameFamily.Skyrim;
            var hit = GameDetector.AutoDetectForFamily(selectedFamily);
            if (hit == null)
            {
                var all = GameDetector.AutoDetectAll();
                if (all.Count > 0) hit = all[0];
            }

            if (hit != null)
            {
                ApplyDetectedGame(hit);
            }
            else
            {
                _currentGame = null;
                ActivatePortalWorkspace();
                GameFoundDot.Fill = (TryFindResource("StatusRed") as Brush ?? Brushes.IndianRed);
                GameStatusPill.Text = "Oyun Bulunamadı";
                GameFoundTitle.Text = "Seçili oyun otomatik tespit edilemedi";
                GamePathDisplay.Text = "Sağdaki 'Klasör Seç' butonundan oyunun klasörünü seçebilirsiniz.";
                GameEditionDisplay.Text = string.Empty;
                _plugins.Clear();
                AppendLog("Otomatik taramada oyun bulunamadı. 'Klasör Seç' ile oyun klasörünü gösterebilirsiniz.");
            }
        }

        private void ApplyDetectedGame(GameDetectionResult result)
        {
            ResetHealthView();
            _currentGame = result;
            if (result.Profile != null)
            {
                ApplyTranslationFeatureVisibility(GameCatalog.GetFamily(result.Profile.GameType));
                ApplyModsSectionVisibility(result.Profile.GameType);
            }
            if (!result.Found || result.Profile == null)
            {
                ActivatePortalWorkspace();
                GameFoundDot.Fill = (TryFindResource("StatusRed") as Brush ?? Brushes.IndianRed);
                GameStatusPill.Text = "Bulunamadı";
                GameFoundTitle.Text = "Oyun doğrulanamadı";
                GamePathDisplay.Text = result.StatusMessage;
                return;
            }

            ActivateGameWorkspace(result);

            var targetFamily = GameCatalog.GetFamily(result.Profile.GameType);
            bool prevSuppress = _suppressGameThemeChange;
            _suppressGameThemeChange = true;
            for (int i = 0; i < GameProfileCombo.Items.Count; i++)
            {
                if (GameProfileCombo.Items[i] is GameFamilyOption opt && opt.Family == targetFamily)
                {
                    if (GameProfileCombo.SelectedIndex != i)
                        GameProfileCombo.SelectedIndex = i;
                    break;
                }
            }
            _suppressGameThemeChange = prevSuppress;

            GameFoundDot.Fill = (SolidColorBrush)FindResource("StatusGreen");
            GameStatusPill.Text = "Oyun Hazır";
            GameFoundTitle.Text = $"{result.Profile.DisplayName}";
            GamePathDisplay.Text = $"{result.InstallPath}  ({result.DetectionSource})";
            string ccText = result.Profile.SupportsCreationClub
                ? (result.CreationClubCount > 0
                    ? $"{result.CreationClubCount} Creation dosyası algılandı ({result.Profile.ModToolkitLabel})"
                    : $"Creation dosyası yok • {result.Profile.ModToolkitLabel}")
                : result.Profile.ModToolkitLabel;
            GameEditionDisplay.Text = string.IsNullOrWhiteSpace(result.EditionLabel)
                ? ccText
                : $"{result.EditionLabel}  •  {ccText}";

            if (!_suppressGameThemeChange && _isUiInitialized)
                ApplyVisualTheme(ResolveGameVisualMode(result.Profile.GameType), animate: true);

            UpdateModManagerStatus(result.Profile);
            RescanCurrentGamePlugins();
            RefreshBackupsList();
            UpdateHealthCapabilities();
            AppendLog($"Oyun bulundu: {result.Profile.DisplayName} ({result.EditionLabel}) -> {result.InstallPath}");
            UpdateTranslationControlAvailability();
            WarmModLibrary(result);
        }

        private string GetWorkspaceIdentity(GameDetectionResult result)
        {
            if (result.Profile == null || string.IsNullOrWhiteSpace(result.InstallPath)) return "portal";
            return GameDataIsolation.GetScopeRoot(result.Profile.GameType, result.InstallPath, _appDataRoot);
        }

        private Task _glossaryLoad = Task.CompletedTask;

        /// <summary>Oyunun sözlüğü arka planda kurulur (kullanıcının dış sözlüğü 15 MB olabiliyor); çeviri başlarken bitmesi beklenir.</summary>
        private async Task LoadWorkspaceGlossaryAsync(string identity, GameFamily family, string customPath, string externalPathFile)
        {
            GlossaryPillText.Text = "Sözlük yükleniyor…";
            var (glossary, embedded, files, externalFiles, warnings) = await Task.Run(() =>
            {
                var warn = new List<string>();
                var g = new TurkishGlossary();
                int emb = g.LoadEmbeddedForFamily(family);
                int builtIn = g.LoadFromDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dictionaries"), family).ExternalFilesScanned;
                int external = 0;
                try
                {
                    if (File.Exists(customPath) &&
                        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(customPath)) is { } custom)
                        foreach (var term in custom) g.AddOrUpdate(term.Key, term.Value);
                }
                catch (Exception ex) { warn.Add($"Bu oyun için özel sözlük okunamadı: {ex.Message}"); }
                try
                {
                    if (File.Exists(externalPathFile))
                    {
                        string externalPath = File.ReadAllText(externalPathFile).Trim();
                        if (Directory.Exists(externalPath)) external = g.LoadFromDirectory(externalPath, family).ExternalFilesScanned;
                    }
                }
                catch (Exception ex) { warn.Add($"Bu oyun için dış sözlük okunamadı: {ex.Message}"); }
                g.RebuildPhraseRules();
                return (g, emb, builtIn, external, warn);
            });
            if (_isClosing || !string.Equals(identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase)) return; // başka oyuna geçildi
            foreach (string w in warnings) AppendLog(w);
            _glossary = glossary;
            RefreshGlossaryGrid(TxtGlossarySearch?.Text ?? string.Empty);
            GlossaryPillText.Text = $"Sözlük: {_glossary.Count:N0} terim";
            LblGlossaryScanInfo.Text = $"Dahili + {files + externalFiles} dosya";
            AppendLog($"Sözlük hazır; dahili: {embedded}, özel/dış sözlük dosyası: {externalFiles}.");
        }
        private void ActivateGameWorkspace(GameDetectionResult result)
        {
            string identity = GetWorkspaceIdentity(result);
            if (string.Equals(identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase))
            {
                UpdateTranslationControlAvailability();
                return;
            }

            _activeWorkspaceIdentity = identity;
            _activeGameScopeRoot = identity;
            Directory.CreateDirectory(identity);
            _activeCachePath = Path.Combine(identity, "translation_cache.db");
            if (_cacheDatabases.TryGetValue(identity, out var cachedDb))
                _cacheDb = cachedDb;
            else
            {
                _cacheDb = CreateCacheDb(_activeCachePath);
                _cacheDatabases[identity] = _cacheDb;
            }
            _activeGameLogPath = Path.Combine(identity, "activity.log");
            _customGlossaryPath = Path.Combine(identity, "custom_glossary.json");
            _externalGlossaryPathFile = Path.Combine(identity, "external_glossary_path.txt");
            LoadWorkspaceTranslationPreferences(result);
            GameFamily family = GameCatalog.GetFamily(result.Profile!.GameType);
            _glossaryLoad = LoadWorkspaceGlossaryAsync(identity, family, _customGlossaryPath, _externalGlossaryPathFile);

            // Varsayılan çıktı: %USERPROFILE%\Arvelion\Ciktilar\<Oyun>. Çıkarılmış USB / masaüstü kökü / eski
            // masaüstü klasörü kayıtlıysa varsayılana dönülür ve kayıt güncellenir (mevcut dosyalara dokunulmaz).
            string outputSettingsPath = Path.Combine(identity, "output_folder.txt");
            string storedOutput = string.Empty;
            try { if (File.Exists(outputSettingsPath)) storedOutput = File.ReadAllText(outputSettingsPath).Trim(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            string resolvedOutput = OutputFolderPolicy.Resolve(storedOutput, result.Profile.GameType.ToString(), out bool outputReplaced);
            TxtOutputFolder.Text = resolvedOutput;
            if (outputReplaced && !string.IsNullOrEmpty(storedOutput))
            {
                try { SaveGameWorkspaceSetting("output_folder.txt", resolvedOutput); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            _lastUnresolvedLineCount = _unresolvedByWorkspace.TryGetValue(identity, out int unresolved) ? unresolved : 0;
            if (_lastUnresolvedLineCount > 0)
            {
                BtnRetryMissing.Content = $"Sadece Eksik Satırları Tekrar Dene ({_lastUnresolvedLineCount:N0})";
                BtnRetryMissing.Visibility = Visibility.Visible;
            }
            else BtnRetryMissing.Visibility = Visibility.Collapsed;
            AppendLog($"{result.Profile.DisplayName} için ayrı çalışma alanı açıldı.");
            UpdateTranslationControlAvailability();
        }

        private void LoadWorkspaceTranslationPreferences(GameDetectionResult result)
        {
            if (result.Profile == null || string.IsNullOrWhiteSpace(result.InstallPath)) return;
            FlushWorkspacePreferences(); // önceki oyunun bekleyen ayarı kaybolmasın
            string path = WorkspaceTranslationPreferencesStore.GetPath(result.Profile.GameType, result.InstallPath, _appDataRoot);
            var preferences = File.Exists(path)
                ? WorkspaceTranslationPreferencesStore.Load(result.Profile.GameType, result.InstallPath, _appDataRoot)
                : new WorkspaceTranslationPreferences
                {
                    EngineSelectionIndex = _userSettings.EngineSelectionIndex,
                    QualityProfileSelectionIndex = _userSettings.QualityProfileSelectionIndex,
                    AllowAutomaticFallback = _userSettings.AllowAutomaticFallback,
                    LiteraryBookTranslation = true
                };
            _loadingWorkspacePreferences = true;
            try
            {
                // Oyun için kaydedilmiş motor varsa geri yüklenir; ilk kez açılan oyunda Otomatik Mod.
                int engineIndex = preferences.EngineSaved == true ? preferences.EngineSelectionIndex : 0;
                EngineCombo.SelectedIndex = engineIndex;
                SettingsEngineCombo.SelectedIndex = engineIndex;
                if (preferences.InstallModeIndex is int installMode) InstallModeCombo.SelectedIndex = installMode;
                if (preferences.LanguageStrategyIndex is int langMode) LanguageStrategyCombo.SelectedIndex = langMode;
                if (preferences.FontGlyphPatch is bool fontPatch) ChkFontGlyphPatch.IsChecked = fontPatch;
                if (preferences.AlsoTranslateMods is bool alsoMods) ChkAlsoTranslateMods.IsChecked = alsoMods;
                _workspaceOwnsModPrefs = preferences.IncludeMods.HasValue || preferences.AddToManager.HasValue;
                if (preferences.IncludeMods is bool includeMods)
                    ChkIncludeMods.IsChecked = includeMods;
                _loadingManagerPref = true;
                try
                {
                    if (preferences.AddToManager is bool addToManager) ChkAddToManager.IsChecked = addToManager;
                    _onlyMo2 = preferences.ManagerKindIndex == null && ModManagerLocator.OnlyMo2(result.Profile, result.InstallPath, _extraModFolders);
                    if (preferences.ManagerKindIndex is int managerKind) CmbManagerKind.SelectedIndex = managerKind;
                    else if (_onlyMo2) CmbManagerKind.SelectedIndex = 0;
                }
                finally { _loadingManagerPref = false; }
                QualityProfileCombo.SelectedIndex = preferences.QualityProfileSelectionIndex;
                SettingsQualityCombo.SelectedIndex = preferences.QualityProfileSelectionIndex;
                ChkEngineFallback.IsChecked = preferences.AllowAutomaticFallback;
                SettingsFallbackCheck.IsChecked = preferences.AllowAutomaticFallback;
                int characterIndex = preferences.CharacterProfile switch { "Heroic" => 1, "Formal" => 2, "Colloquial" => 3, _ => 0 };
                CharacterProfileCombo.SelectedIndex = SettingsCharacterProfileCombo.SelectedIndex = characterIndex;
                GameFamily family = GameCatalog.GetFamily(result.Profile!.GameType);
                ChkLiteraryBooks.IsChecked = TranslationContextProfile.IsLiteraryBookSupported(family) && preferences.LiteraryBookTranslation;
                ChkFalloutNotes.IsChecked = TranslationContextProfile.IsFalloutNoteSupported(family) && preferences.FalloutNoteTranslation;
                ChkSkipDragon.IsChecked = family == GameFamily.Skyrim && preferences.SkipSkyrimDragonLanguage;
            }
            finally { _loadingWorkspacePreferences = false; }
            _preferencesOf = (result.Profile.GameType, result.InstallPath);
            if (!File.Exists(path)) SaveWorkspaceTranslationPreferences();
        }

        private void SaveGameWorkspaceSetting(string fileName, string value)
        {
            if (string.IsNullOrWhiteSpace(_activeGameScopeRoot)) return;
            Directory.CreateDirectory(_activeGameScopeRoot);
            string path = Path.Combine(_activeGameScopeRoot, fileName);
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, value);
            File.Move(tempPath, path, overwrite: true);
        }

        private void ActivatePortalWorkspace()
        {
            const string portalIdentity = "portal";
            if (string.Equals(_activeWorkspaceIdentity, portalIdentity, StringComparison.OrdinalIgnoreCase)) return;
            _activeWorkspaceIdentity = portalIdentity;
            _preferencesOf = null;
            _activeGameScopeRoot = null;
            _activeGameLogPath = null;
            _customGlossaryPath = null;
            _externalGlossaryPathFile = null;
            _loadingWorkspacePreferences = true;
            try
            {
                EngineCombo.SelectedIndex = SettingsEngineCombo.SelectedIndex = 0;
                QualityProfileCombo.SelectedIndex = SettingsQualityCombo.SelectedIndex = _userSettings.QualityProfileSelectionIndex;
                ChkEngineFallback.IsChecked = SettingsFallbackCheck.IsChecked = _userSettings.AllowAutomaticFallback;
                CharacterProfileCombo.SelectedIndex = SettingsCharacterProfileCombo.SelectedIndex = 0;
                ChkLiteraryBooks.IsChecked = false;
                ChkFalloutNotes.IsChecked = false;
                ChkSkipDragon.IsChecked = true;
            }
            finally { _loadingWorkspacePreferences = false; }
            _activeCachePath = Path.Combine(_appDataRoot, "Games", "Portal", "translation_cache.db");
            if (_cacheDatabases.TryGetValue(portalIdentity, out var cachedDb))
                _cacheDb = cachedDb;
            else
            {
                _cacheDb = CreateCacheDb(_activeCachePath);
                _cacheDatabases[portalIdentity] = _cacheDb;
            }
            LoadDictionaries();
            TxtOutputFolder.Text = OutputFolderPolicy.GetDefault("Modlar");
            _lastUnresolvedLineCount = 0;
            BtnRetryMissing.Visibility = Visibility.Collapsed;
            UpdateTranslationControlAvailability();
            UpdatePortalTranslationStrip();
        }

        private void UpdateModManagerStatus(GameProfile profile)
        {
            if (profile.GameType == GameType.Fallout76) { UpdateOnlineManagerStatus(profile); return; }
            string? vortex = GameDetector.DetectVortexDownloadsFolder(profile);
            string installPath = _currentGame?.InstallPath ?? string.Empty;
            List<ManagedMod> managed = new();
            if (installPath.Length > 0)
            {
                try { managed = ModManagerLocator.Discover(profile, installPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }

            var found = new List<string>();
            if ((installPath.Length > 0 && ModManagerLocator.Mo2Instances(profile, installPath, _extraModFolders.ToList()).Count > 0) || managed.Any(m => m.Manager == "MO2")) found.Add("MO2");
            if (!string.IsNullOrEmpty(vortex) || managed.Any(m => m.Manager == "Vortex")) found.Add("Vortex");

            if (found.Count > 0)
            {
                int updates = managed.Count(m => m.HasUpdate);
                string upd = updates > 0 ? $" {updates} modun güncellemesi var (güncellemeyi MO2/Vortex içinden yapın; sonra çeviri otomatik yenilenir)." : string.Empty;
                ModManagerStatusText.Text = $"Algılandı: {string.Join(" + ", found)} ({managed.Count} etkin mod taranabilir). Paket dışa aktarılır; kurulum ve etkinleştirme yalnızca bu yöneticilerin kendi arayüzünde yapılır.{upd}";
            }
            else
            {
                ModManagerStatusText.Text = "MO2 / Vortex bulunamadı. Güvenli varsayılan, oyun klasöründen ayrı mod paketi üretir.";
            }
        }

        private static BitmapImage LogoAsset(string file) => new(new Uri("pack://application:,,,/ArvelionTranslator;component/Assets/" + file, UriKind.Absolute));

        private void ApplyVisualTheme(AppVisualMode mode, bool animate = true)
        {
            if (BethesdaLogo == null || SkyrimLogo == null || OblivionLogo == null || Fallout4Logo == null || Fallout3Logo == null || FalloutNVLogo == null || Fallout76Logo == null)
                return;
            // Geç biten bir tarama, oyun seçme ekranına dönülmüşken eski oyunun logosunu ve renklerini geri getirmesin.
            if (mode != AppVisualMode.Bethesda && PanelPortal.Visibility == Visibility.Visible) return;

            _activeVisualMode = mode;
            DynamicIconFactory.ApplyWindowAndTaskbarIcon(this, mode);

            BethesdaLogo.Visibility = mode == AppVisualMode.Bethesda ? Visibility.Visible : Visibility.Collapsed;
            SkyrimLogo.Visibility = mode == AppVisualMode.Skyrim ? Visibility.Visible : Visibility.Collapsed;
            OblivionLogo.Visibility = mode is AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered ? Visibility.Visible : Visibility.Collapsed;
            OblivionLogo.Source = LogoAsset(mode == AppVisualMode.OblivionRemastered ? "oblivion_remastered_logo.png" : "oblivion_logo.png");
            Fallout4Logo.Visibility = mode == AppVisualMode.Fallout4 ? Visibility.Visible : Visibility.Collapsed;
            Fallout3Logo.Visibility = mode == AppVisualMode.Fallout3 ? Visibility.Visible : Visibility.Collapsed;
            FalloutNVLogo.Visibility = mode == AppVisualMode.FalloutNV ? Visibility.Visible : Visibility.Collapsed;
            Fallout76Logo.Visibility = mode == AppVisualMode.Fallout76 ? Visibility.Visible : Visibility.Collapsed;

            Color bgPrimary, bgSidebar, bgCard, bgCardHover, bgInput, borderSubtle, accentGold, accentHover, accentSec, txtPrimary, txtSecondary;
            Color titleLeft, titleMid, titleRight, titleGlow;
            string headFont, menuFont;
            // Bütün oyunlarda köşeler kare ve eşittir.
            const double cardCorner = 0, btnCorner = 0;
            bool showScanlines = false;


            switch (mode)
            {
                case AppVisualMode.Skyrim:
                    HeaderAppTitle.Text = "THE ELDER SCROLLS V: SKYRIM";
                    ThemeModePillText.Text = "KLASİK & ANNIVERSARY";
                    HeaderTagline.Text = "Skyrim SE / AE / LE / VR • Türkçe yama çalışma alanı";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(7, 8, 11);
                    titleMid = Color.FromRgb(18, 21, 28);
                    titleRight = Color.FromRgb(7, 8, 11);
                    titleGlow = Color.FromArgb(165, 226, 232, 240);
                    bgPrimary = Color.FromRgb(4, 5, 7);
                    bgSidebar = Color.FromArgb(168, 8, 10, 14);
                    bgCard = Color.FromArgb(128, 10, 12, 17);
                    bgCardHover = Color.FromArgb(182, 26, 30, 40);
                    bgInput = Color.FromArgb(165, 5, 6, 9);
                    borderSubtle = Color.FromArgb(115, 148, 163, 184);
                    accentGold = Color.FromRgb(241, 245, 249);
                    accentHover = Color.FromRgb(255, 255, 255);
                    accentSec = Color.FromRgb(186, 196, 210);
                    txtPrimary = Color.FromRgb(248, 250, 252);
                    txtSecondary = Color.FromRgb(190, 200, 214);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow Condensed, Segoe UI";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow Condensed, Segoe UI";
                    break;

                case AppVisualMode.Fallout4:
                    HeaderAppTitle.Text = "FALLOUT 4";
                    ThemeModePillText.Text = "NEXT-GEN / GOTY";
                    HeaderTagline.Text = "Next-Gen, GOTY, Standart ve VR • Türkçe yama çalışma alanı";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(4, 14, 6);
                    titleMid = Color.FromRgb(8, 26, 12);
                    titleRight = Color.FromRgb(4, 12, 6);
                    titleGlow = Color.FromArgb(185, 36, 255, 85);
                    bgPrimary = Color.FromRgb(3, 9, 5);
                    bgSidebar = Color.FromArgb(176, 6, 20, 9);
                    bgCard = Color.FromArgb(186, 6, 24, 10);
                    bgCardHover = Color.FromArgb(215, 14, 48, 20);
                    bgInput = Color.FromArgb(184, 4, 14, 7);
                    borderSubtle = Color.FromArgb(145, 34, 218, 72);
                    accentGold = Color.FromRgb(36, 255, 85);
                    accentHover = Color.FromRgb(102, 255, 138);
                    accentSec = Color.FromRgb(25, 204, 64);
                    txtPrimary = Color.FromRgb(226, 255, 232);
                    txtSecondary = Color.FromRgb(146, 235, 164);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Segoe UI";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Segoe UI";
                    showScanlines = true;
                    break;

                case AppVisualMode.Fallout76:
                    HeaderAppTitle.Text = "FALLOUT 76";
                    ThemeModePillText.Text = "APPALACHIA • S.P.E.C.I.A.L.";
                    HeaderTagline.Text = "Çevrimiçi oyun • Vortex / Quick Configuration" + (_currentGame is { Found: true, GameVersion.Length: > 0 } g76 && g76.Profile?.GameType == GameType.Fallout76 ? $" • Güncel sürüm {g76.GameVersion}" : "");
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(14, 15, 13);
                    titleMid = Color.FromRgb(24, 25, 21);
                    titleRight = Color.FromRgb(12, 13, 11);
                    titleGlow = Color.FromArgb(185, 246, 208, 82);
                    bgPrimary = Color.FromRgb(10, 11, 10);
                    bgSidebar = Color.FromArgb(186, 17, 18, 15);
                    bgCard = Color.FromArgb(184, 21, 22, 19);
                    bgCardHover = Color.FromArgb(215, 38, 37, 30);
                    bgInput = Color.FromArgb(186, 13, 14, 12);
                    borderSubtle = Color.FromArgb(120, 180, 158, 86);
                    accentGold = Color.FromRgb(246, 208, 82);
                    accentHover = Color.FromRgb(255, 225, 118);
                    accentSec = Color.FromRgb(224, 184, 60);
                    txtPrimary = Color.FromRgb(247, 245, 238);
                    txtSecondary = Color.FromRgb(204, 200, 186);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Segoe UI";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Segoe UI";
                    break;

                case AppVisualMode.Fallout3:
                    HeaderAppTitle.Text = "FALLOUT 3";
                    ThemeModePillText.Text = "GAME OF THE YEAR";
                    HeaderTagline.Text = "Fallout 3 çalışma alanı";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(12, 15, 12);
                    titleMid = Color.FromRgb(26, 32, 25);
                    titleRight = Color.FromRgb(11, 14, 11);
                    titleGlow = Color.FromArgb(185, 164, 190, 150);
                    bgPrimary = Color.FromRgb(9, 11, 9);
                    bgSidebar = Color.FromArgb(184, 15, 19, 15);
                    bgCard = Color.FromArgb(160, 20, 25, 20);
                    bgCardHover = Color.FromArgb(204, 38, 46, 36);
                    bgInput = Color.FromArgb(176, 11, 14, 11);
                    borderSubtle = Color.FromArgb(125, 128, 146, 120);
                    accentGold = Color.FromRgb(164, 190, 150);
                    accentHover = Color.FromRgb(200, 220, 188);
                    accentSec = Color.FromRgb(152, 166, 146);
                    txtPrimary = Color.FromRgb(234, 239, 230);
                    txtSecondary = Color.FromRgb(188, 199, 181);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#JetBrains Mono, Segoe UI";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Overpass Mono, Consolas";
                    showScanlines = true;
                    break;

                case AppVisualMode.FalloutNV:
                    HeaderAppTitle.Text = "FALLOUT: NEW VEGAS";
                    ThemeModePillText.Text = "ULTIMATE EDITION";
                    HeaderTagline.Text = "Fallout: New Vegas çalışma alanı";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(24, 9, 3);
                    titleMid = Color.FromRgb(46, 18, 5);
                    titleRight = Color.FromRgb(20, 8, 3);
                    titleGlow = Color.FromArgb(185, 255, 138, 43);
                    bgPrimary = Color.FromRgb(14, 6, 2);
                    bgSidebar = Color.FromArgb(178, 24, 10, 3);
                    bgCard = Color.FromArgb(150, 32, 14, 4);
                    bgCardHover = Color.FromArgb(200, 60, 27, 8);
                    bgInput = Color.FromArgb(174, 16, 7, 2);
                    borderSubtle = Color.FromArgb(125, 226, 112, 28);
                    accentGold = Color.FromRgb(255, 138, 43);
                    accentHover = Color.FromRgb(255, 172, 92);
                    accentSec = Color.FromRgb(240, 104, 48);
                    txtPrimary = Color.FromRgb(255, 238, 220);
                    txtSecondary = Color.FromRgb(236, 184, 142);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#JetBrains Mono, Segoe UI";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Overpass Mono, Consolas";
                    showScanlines = true;
                    break;

                case AppVisualMode.OblivionClassic:
                    HeaderAppTitle.Text = "THE ELDER SCROLLS IV: OBLIVION";
                    ThemeModePillText.Text = "2006 • CLASSIC";
                    HeaderTagline.Text = "Oblivion 2006 (TES4 Classic) • Türkçe yama çalışma alanı";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(16, 15, 13);
                    titleMid = Color.FromRgb(32, 30, 25);
                    titleRight = Color.FromRgb(13, 12, 11);
                    titleGlow = Color.FromArgb(180, 216, 188, 120);
                    bgPrimary = Color.FromRgb(11, 11, 10);
                    bgSidebar = Color.FromArgb(188, 22, 21, 18);
                    bgCard = Color.FromArgb(176, 29, 27, 23);
                    bgCardHover = Color.FromArgb(208, 48, 44, 35);
                    bgInput = Color.FromArgb(182, 16, 15, 13);
                    borderSubtle = Color.FromArgb(135, 164, 142, 92);
                    accentGold = Color.FromRgb(216, 188, 120);
                    accentHover = Color.FromRgb(238, 216, 160);
                    accentSec = Color.FromRgb(168, 150, 112);
                    txtPrimary = Color.FromRgb(242, 235, 217);
                    txtSecondary = Color.FromRgb(202, 191, 165);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Cinzel, Palatino Linotype";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Cinzel, Palatino Linotype";
                    break;

                case AppVisualMode.OblivionRemastered:
                    HeaderAppTitle.Text = "OBLIVION REMASTERED";
                    ThemeModePillText.Text = "REMASTERED • 2025";
                    HeaderTagline.Text = "Oblivion Remastered (Unreal Engine 5) • Türkçe yama çalışma alanı";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    // Yeni sürümün menüsü: siyah zemin, kan kırmızısı vurgu, düz ve dar yazı.
                    titleLeft = Color.FromRgb(9, 8, 9);
                    titleMid = Color.FromRgb(26, 12, 13);
                    titleRight = Color.FromRgb(8, 7, 8);
                    titleGlow = Color.FromArgb(180, 206, 44, 38);
                    bgPrimary = Color.FromRgb(7, 6, 7);
                    bgSidebar = Color.FromArgb(196, 13, 11, 12);
                    bgCard = Color.FromArgb(184, 17, 14, 15);
                    bgCardHover = Color.FromArgb(214, 48, 18, 19);
                    bgInput = Color.FromArgb(196, 9, 8, 9);
                    borderSubtle = Color.FromArgb(120, 130, 58, 56);
                    accentGold = Color.FromRgb(232, 66, 56);
                    accentHover = Color.FromRgb(255, 112, 98);
                    accentSec = Color.FromRgb(214, 204, 200);
                    txtPrimary = Color.FromRgb(246, 242, 240);
                    txtSecondary = Color.FromRgb(202, 192, 190);
                    headFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow Condensed, Bahnschrift";
                    menuFont = "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow, Segoe UI";
                    break;

                default:
                    HeaderAppTitle.Text = "BETHESDA TÜRKÇE ÇEVİRİ STÜDYOSU";
                    ThemeModePillText.Text = "BETHESDA STUDIO";
                    HeaderTagline.Text = "Bethesda Stüdyo Modu • 3 Aşamalı Turbo Sistem";
                    SidebarHotkeysText.Text = "[E] Çevir • [ESC] Portal";
                    TitleBarThemeTag.Text = "v2.0";
                    titleLeft = Color.FromRgb(12, 14, 19);
                    titleMid = Color.FromRgb(22, 25, 34);
                    titleRight = Color.FromRgb(10, 12, 16);
                    titleGlow = Color.FromArgb(140, 148, 163, 184);
                    bgPrimary = Color.FromRgb(6, 7, 10);
                    bgSidebar = Color.FromArgb(174, 11, 13, 18);
                    bgCard = Color.FromArgb(140, 14, 17, 24);
                    bgCardHover = Color.FromArgb(190, 26, 30, 40);
                    bgInput = Color.FromArgb(172, 7, 9, 13);
                    borderSubtle = Color.FromArgb(115, 82, 91, 110);
                    accentGold = Color.FromRgb(243, 244, 246);
                    accentHover = Color.FromRgb(255, 255, 255);
                    accentSec = Color.FromRgb(203, 213, 225);
                    txtPrimary = Color.FromRgb(248, 250, 252);
                    txtSecondary = Color.FromRgb(186, 196, 212);
                    headFont = "Segoe UI";
                    menuFont = "Segoe UI";
                    break;
            }

            string titleFont = GetTitleFont(mode);

            if (CrtScanlinesOverlay != null)
                CrtScanlinesOverlay.Visibility = Visibility.Collapsed; // scanlines made small text hazy

            TitleBarGradLeft.Color = titleLeft;
            TitleBarGradMid.Color = titleMid;
            TitleBarGradRight.Color = titleRight;
            TitleBarBottomGlow.Color = titleGlow;

            if (Application.Current != null)
            {
                Application.Current.Resources["CardCorner"] = new CornerRadius(cardCorner);
                Application.Current.Resources["ButtonCorner"] = new CornerRadius(btnCorner);
            }

            SetThemeColor("BgPrimary", bgPrimary);
            SetThemeColor("BgSidebar", bgSidebar);
            SetThemeColor("BgCard", bgCard);
            SetThemeColor("BgCardHover", bgCardHover);
            SetThemeColor("BgInput", bgInput);
            SetThemeColor("BorderSubtle", borderSubtle);
            SetThemeColor("AccentGold", accentGold);
            SetThemeColor("AccentGoldHover", accentHover);
            SetThemeColor("AccentSecondary", accentSec);
            SetThemeColor("TextPrimary", txtPrimary);
            SetThemeColor("TextSecondary", txtSecondary);
            ApplyMenuDecor(mode, accentGold);
            SetThemeFont("GameHeadingFont", headFont);
            SetThemeFont("GameMenuFont", menuFont);
            string bodyFont = mode switch
            {
                AppVisualMode.Fallout3 or AppVisualMode.FalloutNV => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Overpass Mono, Consolas",
                AppVisualMode.OblivionClassic => "Palatino Linotype, Segoe UI", // Georgia'da rakamlar farklı boydaydı (2025)
                    AppVisualMode.Fallout4 or AppVisualMode.Fallout76 => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Bahnschrift",
                _ => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow, Segoe UI"
            };
            SetThemeFont("GameBodyFont", bodyFont);
            RenderSidebarHotkeys();
            BuildHeaderOrnament(mode, accentGold);
            HeaderAppTitle.FontFamily = new FontFamily(titleFont);
            HeaderAppTitle.FontSize = mode is AppVisualMode.Skyrim or AppVisualMode.OblivionClassic or AppVisualMode.FalloutNV ? 18 : 26;
            WorkspaceShimmerStop.Color = accentHover;
            // New Vegas: başlık neon tabela gibi parlar.
            HeaderAppTitle.Effect = mode == AppVisualMode.FalloutNV
                ? new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(255, 72, 40), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.95 } : null;
            if (HeaderAppTitle.Effect is { } neon)
                neon.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, NeonFlicker());
            ApplyUserAppearance();
            ConfigureWorkspaceAtmosphere(mode);
            ActivateSlideshowForMode(mode);

            if (animate && FindResource("LogoFadeIn") is Storyboard sb)
            {
                var activeLogo = mode switch
                {
                    AppVisualMode.Skyrim => (FrameworkElement)SkyrimLogo,
                    AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => OblivionLogo,
                    AppVisualMode.Fallout4 => Fallout4Logo,
                    AppVisualMode.Fallout3 => Fallout3Logo,
                    AppVisualMode.FalloutNV => FalloutNVLogo,
                    AppVisualMode.Fallout76 => Fallout76Logo,
                    _ => BethesdaLogo
                };
                sb.Begin(activeLogo);
            }
        }

        /// <summary>
        /// Oyunun kendi menü dilini taklit eden düğme/menü süslemeleri: Skyrim ince ve keskin,
        /// Fallout 3 Pip-Boy köşe ayraçları, New Vegas/Fallout 4/76 ters renkli seçim çubuğu, Oblivion çift çerçeve, Remastered kor dolgu.
        /// </summary>
        private static void ApplyMenuDecor(AppVisualMode mode, Color accent)
        {
            if (Application.Current == null) return;

            double bracket = 0, inner = 0, marker = 0;
            byte fillAlpha = 34;
            Color hoverText = Colors.White;

            switch (mode)
            {
                case AppVisualMode.Skyrim:
                    fillAlpha = 30; hoverText = Colors.White;
                    break;
                case AppVisualMode.Fallout3: // Pip-Boy köşe ayraçları
                    fillAlpha = 44; hoverText = accent; bracket = 0.8;
                    break;
                case AppVisualMode.FalloutNV: // dolu turuncu tabela
                    fillAlpha = 224; hoverText = Color.FromRgb(24, 9, 2); marker = 1;
                    break;
                case AppVisualMode.Fallout4:
                    fillAlpha = 236; hoverText = Color.FromRgb(10, 12, 14); marker = 1;
                    break;
                case AppVisualMode.Fallout76:
                    fillAlpha = 214; hoverText = Color.FromRgb(10, 12, 14); bracket = 0.35; marker = 1;
                    break;
                case AppVisualMode.OblivionClassic: // deri cilt üstünde altın çift çerçeve
                    fillAlpha = 40; hoverText = accent; inner = 0.65;
                    break;
                case AppVisualMode.OblivionRemastered: // kor kızılı dolgu
                    fillAlpha = 150; hoverText = Colors.White; marker = 1;
                    break;
            }

            SetBrushResource("BtnHoverFill", Color.FromArgb(fillAlpha, accent.R, accent.G, accent.B));
            SetBrushResource("BtnHoverText", hoverText);
            SetBrushResource("BtnGlowEdge", Color.FromArgb(110, accent.R, accent.G, accent.B));
            Application.Current.Resources["BtnBracketOpacity"] = bracket;
            Application.Current.Resources["BtnInnerFrameOpacity"] = inner;
            Application.Current.Resources["NavMarkerOpacity"] = marker;
        }

        private static void SetBrushResource(string key, Color color)
        {
            if (Application.Current == null) return;
            if (Application.Current.Resources[key] is SolidColorBrush brush && !brush.IsFrozen)
                brush.Color = color;
            else
                Application.Current.Resources[key] = new SolidColorBrush(color);
        }

        // Emoji/symbol glyphs render as blurry monochrome fallbacks at small sizes; these vector
        // paths stay sharp at any DPI and take the button's own (theme) foreground colour.
        private static readonly Dictionary<string, (string Data, bool Filled)> VectorIconData = new()
        {
            ["▶"] = ("M7,4 L19,12 L7,20 Z", true),
            ["⏸"] = ("M6,4 H10 V20 H6 Z M14,4 H18 V20 H14 Z", true),
            ["⏮"] = ("M5,4 H8 V20 H5 Z M20,4 L9,12 L20,20 Z", true),
            ["⏭"] = ("M16,4 H19 V20 H16 Z M4,4 L15,12 L4,20 Z", true),
            ["🔀"] = ("M3,7 H7 L15,17 H20 M3,17 H7 L9.6,13.8 M12.4,10.2 L15,7 H20 M17.5,4.5 L20,7 L17.5,9.5 M17.5,14.5 L20,17 L17.5,19.5", false),
            ["🔊"] = ("M3,9 H7 L12,5 V19 L7,15 H3 Z M15.5,9 A4,4 0 0 1 15.5,15 M18,6 A8,8 0 0 1 18,18", false),
            ["＋"] = ("M12,4 V20 M4,12 H20", false),
        };

        private static UIElement? CreateVectorIcon(string glyph, double size)
        {
            if (!VectorIconData.TryGetValue(glyph, out var spec)) return null;
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(spec.Data),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                StrokeThickness = spec.Filled ? 0 : 2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = true,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var binding = new Binding(nameof(Control.Foreground)) { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) };
            path.SetBinding(spec.Filled ? System.Windows.Shapes.Shape.FillProperty : System.Windows.Shapes.Shape.StrokeProperty, binding);
            return path;
        }

        private void ReplaceGlyphButtonsWithVectorIcons(DependencyObject root)
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is Button { Content: string glyph } button && CreateVectorIcon(glyph.Trim(), button.FontSize >= 13 ? 14 : 11) is UIElement icon)
                    button.Content = icon;
                if (child is DependencyObject next)
                    ReplaceGlyphButtonsWithVectorIcons(next);
            }
        }

        private bool _fitQueued;

        private void PanelQuick_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_fitQueued || QuickContent == null) return;
            _fitQueued = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, new Action(FitQuickPanel));
        }

        /// <summary>Çeviri ekranı küçük pencerede kaymasın diye içerik, sığana kadar (en çok %30) orantılı küçültülür.</summary>
        private void FitQuickPanel()
        {
            _fitQueued = false;
            double w = PanelQuick.ActualWidth, h = PanelQuick.ActualHeight;
            if (w < 100 || h < 100) return;
            double scale = 1;
            QuickContent.MinHeight = 0;
            for (; ; scale -= 0.02)
            {
                QuickContent.LayoutTransform = scale >= 1 ? Transform.Identity : new ScaleTransform(scale, scale);
                QuickContent.Measure(new Size(w, double.PositiveInfinity));
                if (QuickContent.DesiredSize.Height <= h || scale <= 0.70) break;
            }
            QuickContent.MinHeight = Math.Floor(h / scale);
            PanelQuick.InvalidateMeasure();
        }

        private void RenderSidebarHotkeys()
        {
            if (SidebarHotkeysPanel == null || SidebarHotkeysText == null) return;
            SidebarHotkeysPanel.Children.Clear();

            var accent = FindResource("AccentGold") as SolidColorBrush;
            var secondary = FindResource("TextSecondary") as SolidColorBrush;
            var menuFont = FindResource("GameMenuFont") as FontFamily ?? FontFamily;
            Color accentColor = accent?.Color ?? Colors.Goldenrod;

            foreach (string token in SidebarHotkeysText.Text.Split('•', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int keyEnd = token.IndexOf(']');
                string key = keyEnd > 0 && token.StartsWith('[')
                    ? token[1..keyEnd].Replace('-', '–')
                    : token;
                string description = keyEnd > 0 && token.StartsWith('[')
                    ? token[(keyEnd + 1)..].Trim()
                    : string.Empty;

                var keyText = new TextBlock
                {
                    Text = key,
                    Foreground = accent ?? Brushes.Goldenrod,
                    FontFamily = menuFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                // Flat, crisp keycap: solid fill, 1px accent outline, no glow/shadow (effects blur text).
                var keyCap = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(0x26, accentColor.R, accentColor.G, accentColor.B)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(0xB0, accentColor.R, accentColor.G, accentColor.B)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(0),
                    Height = 22,
                    Width = 46,
                    Child = keyText,
                    VerticalAlignment = VerticalAlignment.Center
                };
                // Fixed key column + trimmed description: nothing reflows or shifts when the theme font changes.
                var entry = new Grid { Margin = new Thickness(0, 0, 6, 5), VerticalAlignment = VerticalAlignment.Center };
                entry.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
                entry.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                entry.Children.Add(keyCap);
                if (!string.IsNullOrWhiteSpace(description))
                {
                    var desc = new TextBlock
                    {
                        Text = description,
                        Foreground = secondary ?? Brushes.Gainsboro,
                        FontFamily = menuFont,
                        FontSize = 11,
                        Margin = new Thickness(6, 0, 0, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = description,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(desc, 1);
                    entry.Children.Add(desc);
                }
                System.Windows.Automation.AutomationProperties.SetName(entry, string.IsNullOrWhiteSpace(description) ? key : $"{key}: {description}");
                SidebarHotkeysPanel.Children.Add(entry);
            }
        }

        private async void SetMusicMode(AppVisualMode mode, bool autoPlay)
        {
            int requestId = Interlocked.Increment(ref _musicModeRequestId);
            YoutubeMusicPlayer? activeOnlinePlayer = _userSettings.MusicUseLocalFiles ? null : GetOnlineMusicPlayer(mode);
            int startupTrackIndex = GetOnlineMusicPlaylist(mode)?.StartupTrackIndex ?? 0;
            YoutubeMusicPlayer[] allPlayers = GetOnlineMusicPlayers();
            _musicService.SetGameMode(mode, autoPlay: false);
            await Task.WhenAll(allPlayers.Select(player => player.PauseAsync()));
            if (requestId != Volatile.Read(ref _musicModeRequestId)) return;

            activeOnlinePlayer?.SelectChapter(startupTrackIndex);
            _musicService.SetGameMode(mode, activeOnlinePlayer == null && autoPlay);
            if (activeOnlinePlayer != null && autoPlay && _musicService.IsEnabled && _musicService.Volume > 0.001)
            {
                await activeOnlinePlayer.InitializeAsync();
                if (requestId != Volatile.Read(ref _musicModeRequestId))
                {
                    await activeOnlinePlayer.PauseAsync();
                    return;
                }
                await activeOnlinePlayer.SetVolumeAsync(_musicService.Volume);
                if (requestId != Volatile.Read(ref _musicModeRequestId)) return;
                await activeOnlinePlayer.PlayChapterAsync(startupTrackIndex);
            }
            UpdateMusicUi();
        }

        private YoutubeMusicPlayer[] GetOnlineMusicPlayers() => new[]
        {
            _skyrimYoutubePlayer, _fallout4YoutubePlayer, _fallout3YoutubePlayer,
            _falloutNVYoutubePlayer, _oblivionClassicYoutubePlayer, _fallout76YoutubePlayer
        };

        private YoutubeMusicPlayer? GetOnlineMusicPlayer(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => _skyrimYoutubePlayer,
            AppVisualMode.Fallout4 => _fallout4YoutubePlayer,
            AppVisualMode.Fallout3 => _fallout3YoutubePlayer,
            AppVisualMode.FalloutNV => _falloutNVYoutubePlayer,
            AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => _oblivionClassicYoutubePlayer,
            AppVisualMode.Fallout76 => _fallout76YoutubePlayer,
            _ => null
        };

        private static YoutubeMusicPlaylist? GetOnlineMusicPlaylist(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => GameYoutubePlaylists.Skyrim,
            AppVisualMode.Fallout4 => GameYoutubePlaylists.Fallout4,
            AppVisualMode.Fallout3 => GameYoutubePlaylists.Fallout3,
            AppVisualMode.FalloutNV => GameYoutubePlaylists.FalloutNV,
            AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => GameYoutubePlaylists.OblivionClassic,
            AppVisualMode.Fallout76 => GameYoutubePlaylists.Fallout76,
            _ => null
        };

        private void UpdateMusicUi()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke((Action)UpdateMusicUi);
                return;
            }

            AppVisualMode mode = _musicService.CurrentMode;
            YoutubeMusicPlaylist? onlinePlaylist = _userSettings.MusicUseLocalFiles ? null : GetOnlineMusicPlaylist(mode);
            YoutubeMusicPlayer? youtubePlayer = onlinePlaylist == null ? null : GetOnlineMusicPlayer(mode);
            bool youtubeMode = onlinePlaylist != null && youtubePlayer != null;
            IReadOnlyList<GameMusicTrack> localTracks = _musicService.Tracks;
            System.Collections.IEnumerable trackSource = youtubeMode ? onlinePlaylist!.Tracks : localTracks;
            bool playing = youtubeMode ? youtubePlayer!.IsPlaying : _musicService.IsPlaying;
            string title = youtubeMode ? youtubePlayer!.CurrentTrack.Title : _musicService.CurrentTrackLabel;
            int trackNumber = youtubeMode ? youtubePlayer!.ChapterIndex + 1 : localTracks.Count == 0 ? 0 : _musicService.TrackIndex + 1;
            int trackCount = youtubeMode ? onlinePlaylist!.Tracks.Count : localTracks.Count;
            string playGlyph = playing ? "⏸" : "▶";
            string trackAnimationKey = $"{_musicService.CurrentMode}:{trackNumber}:{title}";
            if (youtubeMode && _lastAnimatedMusicTrack != null && _lastAnimatedMusicTrack != trackAnimationKey)
                AnimateMusicTrackChange();
            _lastAnimatedMusicTrack = trackAnimationKey;
            SetMusicVinylRotation(playing);
            bool trackTitleChanged = MusicTrackText != null && !string.Equals(MusicTrackText.Text, title, StringComparison.Ordinal);
            if (MusicTrackText != null) MusicTrackText.Text = title;
            if (trackTitleChanged)
            {
                _musicSeekPreviewPosition = null;
                _musicSeekPreviewUtc = null;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(ConfigureMusicTitleMarquee));
            }
            if (MusicCompactTrackCount != null) MusicCompactTrackCount.Text = trackCount > 0 ? $"{trackNumber}/{trackCount}" : "MP3 ekle";
            if (MusicDrawerTitle != null) MusicDrawerTitle.Text = title;
            if (MusicDrawerTrackIndex != null) MusicDrawerTrackIndex.Text = youtubeMode ? $"{trackNumber} / {trackCount}" : _musicService.CurrentTrackIndexLabel;
            if (MusicDrawerSubtitle != null)
                MusicDrawerSubtitle.Text = youtubeMode
                    ? "Seçilen oyun parçası çevrimiçi oynatılır."
                    : _musicService.HasLocalTracks
                        ? $"Yerel parçalar: {_musicService.CurrentFolderPath}"
                        : "Bu oyuna MP3 eklemek için müzik ayarlarını aç.";
            bool hasTracks = youtubeMode || _musicService.HasLocalTracks;
            if (MusicSeekPanel != null)
                MusicSeekPanel.Visibility = hasTracks ? Visibility.Visible : Visibility.Collapsed;
            if (MusicTrackPicker != null || SettingsMusicTrackPicker != null)
            {
                _loadingMusicTrackPicker = true;
                foreach (System.Windows.Controls.Primitives.Selector? picker in new System.Windows.Controls.Primitives.Selector?[] { MusicTrackPicker, SettingsMusicTrackPicker })
                {
                    if (picker == null) continue;
                    if (!ReferenceEquals(picker.ItemsSource, trackSource)) picker.ItemsSource = trackSource;
                    picker.Visibility = trackCount > 0 ? Visibility.Visible : Visibility.Collapsed;
                    picker.SelectedIndex = trackCount == 0 ? -1 : youtubeMode ? youtubePlayer!.ChapterIndex : _musicService.TrackIndex;
                    if (picker is ListBox list && list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
                }
                _loadingMusicTrackPicker = false;
            }
            if (BtnMusicToggle != null) BtnMusicToggle.Content = CreateVectorIcon(playing ? "⏸" : "▶", 14) ?? (object)playGlyph;
            if (MusicDrawerPlayGlyph != null) MusicDrawerPlayGlyph.Text = playGlyph;
            ApplyShuffleButtonState(BtnMusicShuffle);
            ApplyShuffleButtonState(BtnMusicCompactShuffle);
            if (BtnMusicPrev != null) BtnMusicPrev.IsEnabled = hasTracks;
            if (BtnMusicNext != null) BtnMusicNext.IsEnabled = hasTracks;
            if (BtnMusicCompactShuffle != null) BtnMusicCompactShuffle.IsEnabled = hasTracks;
            if (BtnMusicToggle != null) BtnMusicToggle.IsEnabled = hasTracks;
            if (BtnMusicCompactMute != null) BtnMusicCompactMute.IsEnabled = hasTracks;
            if (BtnMusicRewind != null) BtnMusicRewind.IsEnabled = hasTracks;
            if (BtnMusicForward != null) BtnMusicForward.IsEnabled = hasTracks;
            if (MusicSeekSlider != null) MusicSeekSlider.IsEnabled = hasTracks;
            if (MusicMiniSeekSlider != null) MusicMiniSeekSlider.IsEnabled = hasTracks;
            if (MusicVolumeSlider != null) MusicVolumeSlider.IsEnabled = hasTracks;
            if (MusicDrawerVolumeSlider != null) MusicDrawerVolumeSlider.IsEnabled = hasTracks;
            if (BtnMusicMute != null) BtnMusicMute.IsEnabled = hasTracks;
            if (MusicVolumeLabel != null) MusicVolumeLabel.Text = $"{(int)Math.Round(_musicService.Volume * 100)}%";
            if (MusicDrawerVolumeLabel != null) MusicDrawerVolumeLabel.Text = $"{(int)Math.Round(_musicService.Volume * 100)}%";
            string iconUri = GetMusicIconUri(mode);
            if (!string.Equals(_lastMusicIconUri, iconUri, StringComparison.OrdinalIgnoreCase))
            {
                _lastMusicIconUri = iconUri;
                Resources["MusicGameIconSource"] = new BitmapImage(new Uri(iconUri));
            }
            if (MusicDrawerArt != null && !string.Equals(MusicDrawerArt.Source?.ToString(), iconUri, StringComparison.OrdinalIgnoreCase))
                MusicDrawerArt.Source = new BitmapImage(new Uri(iconUri));
            if (MusicPlayGameIcon != null && !string.Equals(MusicPlayGameIcon.Source?.ToString(), iconUri, StringComparison.OrdinalIgnoreCase))
                MusicPlayGameIcon.Source = new BitmapImage(new Uri(iconUri));
            if (MusicCompactGameIcon != null && !string.Equals(MusicCompactGameIcon.Source?.ToString(), iconUri, StringComparison.OrdinalIgnoreCase))
                MusicCompactGameIcon.Source = new BitmapImage(new Uri(iconUri));
            if (MusicWaveBarsPanel != null)
            {
                EnsureMusicWaveBars();
                MusicWaveBarsPanel.Visibility = hasTracks && playing ? Visibility.Visible : Visibility.Collapsed;
                SetMusicWaveAnimation(hasTracks && playing);
            }
        }

        /// <summary>Oyuna özel başlık süsü: her tema için ayrı bir çizgi/ayraç deseni.</summary>
        private void BuildHeaderOrnament(AppVisualMode mode, Color accent)
        {
            if (SkyrimOrnamentTop == null) return;
            SkyrimOrnamentTop.Children.Clear();
            SkyrimOrnamentTop.Margin = new Thickness(0, 4, 0, 5);
            SkyrimOrnamentTop.VerticalAlignment = VerticalAlignment.Center;

            System.Windows.Shapes.Rectangle Bar(double w, double h, double opacity, bool fadeRight, double margin = 0)
            {
                var r = new System.Windows.Shapes.Rectangle { Width = w, Height = h, Opacity = opacity, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(margin, 0, margin, 0) };
                if (fadeRight)
                    r.Fill = new LinearGradientBrush(accent, Colors.Transparent, 0);
                else
                    r.Fill = new LinearGradientBrush(Colors.Transparent, accent, 0);
                return r;
            }
            System.Windows.Shapes.Polygon Poly(string pts, double size, double opacity = 1, double margin = 6)
            {
                var pg = new System.Windows.Shapes.Polygon { Points = PointCollection.Parse(pts), Fill = new SolidColorBrush(accent), Opacity = opacity, Width = size, Height = size, Stretch = Stretch.Fill, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(margin, 0, margin, 0) };
                return pg;
            }
            System.Windows.Shapes.Rectangle Solid(double w, double h, double opacity, double margin = 0)
                => new System.Windows.Shapes.Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(accent), Opacity = opacity, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(margin, 0, margin, 0) };

            var kids = SkyrimOrnamentTop.Children;
            switch (mode)
            {
                case AppVisualMode.Skyrim:
                    // Nordik: ortada çift baklava, iki yana solan çelik çizgiler
                    kids.Add(Bar(110, 1.4, 0.9, false));
                    kids.Add(Poly("5,0 10,5 5,10 0,5", 7, 0.7, 6));
                    kids.Add(Poly("5,0 10,5 5,10 0,5", 11, 1, 0));
                    kids.Add(Poly("5,0 10,5 5,10 0,5", 7, 0.7, 6));
                    kids.Add(Bar(110, 1.4, 0.9, true));
                    break;

                case AppVisualMode.OblivionRemastered:
                    // Oblivion kapısı: ortada alev, iki yana incelen kızıl kılıç ağzı
                    kids.Add(Blade(150, false));
                    kids.Add(new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M8,0 C9,4 14,7 14,13 C14,17 11,20 8,20 C5,20 2,17 2,13 C2,10 4,9 5,6 C6,8 6,9 7,10 C8,7 7,4 8,0 Z"),
                        Fill = new LinearGradientBrush(Color.FromRgb(255, 176, 84), accent, 90), Width = 13, Height = 19, Stretch = Stretch.Uniform,
                        Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
                        Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = accent, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.9 }
                    });
                    kids.Add(Blade(150, true));
                    break;

                case AppVisualMode.OblivionClassic:
                    // Cyrodiil: çift ince çerçeve çizgisi ve ortada halka
                    {
                        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                        left.Children.Add(Bar(100, 1.6, 1, false));
                        left.Children.Add(WithMargin(Bar(100, 1.2, 0.75, false), 0, 3, 0, 0));
                        kids.Add(left);
                        kids.Add(new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Stroke = new SolidColorBrush(accent), StrokeThickness = 1.4, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                        var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                        right.Children.Add(Bar(100, 1.6, 1, true));
                        right.Children.Add(WithMargin(Bar(100, 1.2, 0.75, true), 0, 3, 0, 0));
                        kids.Add(right);
                    }
                    break;

                case AppVisualMode.Fallout4:
                    // Vault-Tec: eğik dilimler ve onlara bitişik tek parça çubuk
                    for (int i = 0; i < 4; i++)
                    {
                        var s = Solid(7, 11, 0.95 - i * 0.18, 2);
                        s.RenderTransform = new SkewTransform(-24, 0);
                        kids.Add(s);
                    }
                    kids.Add(Solid(150, 3, 0.9));
                    kids.Add(new System.Windows.Shapes.Rectangle { Width = 60, Height = 3, VerticalAlignment = VerticalAlignment.Center, Fill = new LinearGradientBrush(Color.FromArgb(230, accent.R, accent.G, accent.B), Color.FromArgb(0, accent.R, accent.G, accent.B), 0) });
                    break;

                case AppVisualMode.Fallout76:
                    // Appalachia: ok uçları ve ince tel çizgi
                    kids.Add(VaultGear(accent));
                    for (int i = 0; i < 3; i++)
                        kids.Add(Poly("0,0 6,5 0,10 2,10 8,5 2,0", 8, 0.95 - i * 0.28, 2));
                    kids.Add(Bar(150, 2, 0.85, true, 6));
                    break;

                case AppVisualMode.Fallout3:
                    // Pip-Boy ölçek çizgisi: simetrik cetvel
                    kids.Add(Solid(2, 12, 0.9, 3));
                    for (int i = 0; i < 26; i++)
                        kids.Add(Solid(1.2, i % 5 == 0 ? 10 : 5, i % 5 == 0 ? 0.95 : 0.6, 2.2));
                    kids.Add(Solid(2, 12, 0.9, 3));
                    break;

                case AppVisualMode.FalloutNV:
                    // Las Vegas: sırayla yanan tabela ampulleri, ortada şerif yıldızı
                    AddBulbs(0);
                    AddSuit("♠", Color.FromRgb(255, 226, 190)); AddSuit("♥", Color.FromRgb(255, 72, 64));
                    kids.Add(Poly("5,0 6.2,3.6 10,3.8 7,6.1 8,9.8 5,7.6 2,9.8 3,6.1 0,3.8 3.8,3.6", 15, 1, 5));
                    AddSuit("♦", Color.FromRgb(255, 72, 64)); AddSuit("♣", Color.FromRgb(255, 226, 190));
                    AddBulbs(6);
                    break;

                default:
                    kids.Add(Bar(110, 1.4, 0.9, false));
                    kids.Add(Poly("5,0 10,5 5,10 0,5", 9, 1, 7));
                    kids.Add(Bar(110, 1.4, 0.9, true));
                    break;
            }

            // Ortaya doğru kalınlaşan, ucu sivri çizgi.
            FrameworkElement Blade(double w, bool right) => new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(right ? "M0,0 L1,0.5 L0,1 Z" : "M1,0 L0,0.5 L1,1 Z"), Stretch = Stretch.Fill, Width = w, Height = 4,
                Fill = new LinearGradientBrush(right ? accent : Colors.Transparent, right ? Colors.Transparent : accent, 0), VerticalAlignment = VerticalAlignment.Center
            };

            // İskambil işaretleri
            void AddSuit(string sign, Color color) => kids.Add(new TextBlock
            {
                Text = sign, FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 15, Foreground = new SolidColorBrush(color), Margin = new Thickness(3, -3, 3, 0), VerticalAlignment = VerticalAlignment.Center
            });

            void AddBulbs(int first)
            {
                Color[] neon = { Color.FromRgb(255, 196, 92), Color.FromRgb(255, 90, 60), Color.FromRgb(255, 120, 190) };
                for (int i = first; i < first + 6; i++)
                {
                    var bulb = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center, Fill = new RadialGradientBrush(Colors.White, neon[i % 3]) };
                    bulb.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.22, TimeSpan.FromSeconds(0.55)) { BeginTime = TimeSpan.FromSeconds(i % 3 * 0.37), AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
                    kids.Add(bulb);
                }
            }

            static FrameworkElement WithMargin(FrameworkElement fe, double l, double t, double r, double b)
            {
                fe.Margin = new Thickness(l, t, r, b);
                return fe;
            }
        }

        private void SetMusicVinylRotation(bool playing)
        {
            if (MusicVinylRotation == null || playing == _musicVinylSpinning) return;
            if (playing)
            {
                var spin = new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromSeconds(3.2))
                {
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
                };
                MusicVinylRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, spin);
            }
            else
            {
                MusicVinylRotation.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
                MusicVinylRotation.Angle = 0;
            }
            _musicVinylSpinning = playing;
        }

        private static bool IsCuratedOnlineMusicMode(AppVisualMode mode) => GetOnlineMusicPlaylist(mode) != null;

        private YoutubeMusicPlayer? GetCurrentOnlineMusicPlayer() => _userSettings.MusicUseLocalFiles
            ? null
            : GetOnlineMusicPlayer(_musicService.CurrentMode);

        private static string GetMusicModeName(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => "Skyrim",
            AppVisualMode.OblivionClassic => "Oblivion",
            AppVisualMode.OblivionRemastered => "Oblivion Remastered",
            AppVisualMode.Fallout4 => "Fallout 4",
            AppVisualMode.Fallout3 => "Fallout 3",
            AppVisualMode.FalloutNV => "New Vegas",
            AppVisualMode.Fallout76 => "Fallout 76",
            _ => "Bethesda"
        };

        private static string GetMusicIconUri(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => "pack://application:,,,/ArvelionTranslator;component/Assets/music_skyrim.png",
            AppVisualMode.OblivionClassic => "pack://application:,,,/ArvelionTranslator;component/Assets/music_oblivion.png",
            AppVisualMode.OblivionRemastered => "pack://application:,,,/ArvelionTranslator;component/Assets/music_oblivion_remastered.png",
            AppVisualMode.Fallout4 => "pack://application:,,,/ArvelionTranslator;component/Assets/fallout4_vaultboy_icon.png",
            AppVisualMode.Fallout3 => "pack://application:,,,/ArvelionTranslator;component/Assets/music_fo3.png",
            AppVisualMode.FalloutNV => "pack://application:,,,/ArvelionTranslator;component/Assets/music_nv.png",
            AppVisualMode.Fallout76 => "pack://application:,,,/ArvelionTranslator;component/Assets/music_fo76.png",
            _ => "pack://application:,,,/ArvelionTranslator;component/Assets/music_skyrim.png"
        };

        private void EnsureMusicWaveBars()
        {
            if (_musicWaveBarsInitialized || MusicWaveBarsPanel == null) return;
            _musicWaveBarsInitialized = true;
            for (int i = 0; i < 7; i++)
            {
                var bar = new Border
                {
                    Width = 3,
                    Height = 8 + (i % 3) * 4,
                    Margin = new Thickness(2, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = (Brush)FindResource("AccentGold"),
                    CornerRadius = new CornerRadius(0),
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new ScaleTransform(1, 0.35)
                };
                MusicWaveBarsPanel.Children.Add(bar);
            }
        }

        private void SetMusicWaveAnimation(bool active)
        {
            if (MusicWaveBarsPanel == null) return;
            if (_musicWaveAnimating == active) return;
            _musicWaveAnimating = active;
            for (int i = 0; i < MusicWaveBarsPanel.Children.Count; i++)
            {
                if (MusicWaveBarsPanel.Children[i] is not Border bar || bar.RenderTransform is not ScaleTransform scale) continue;
                if (active)
                {
                    var animation = new DoubleAnimation(0.25, 1.0, TimeSpan.FromMilliseconds(280 + i * 85))
                    {
                        AutoReverse = true,
                        RepeatBehavior = RepeatBehavior.Forever,
                        BeginTime = TimeSpan.FromMilliseconds(i * 65),
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                    };
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation, HandoffBehavior.SnapshotAndReplace);
                }
                else
                {
                    scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    scale.ScaleY = 0.35;
                }
            }
        }

        private void AnimateMusicTrackChange()
        {
            foreach (TextBlock? target in new[] { MusicDrawerTitle, MusicTrackText })
            {
                if (target == null) continue;
                target.Opacity = 0;
                target.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }
        }

        private void MusicTrackTitleViewport_SizeChanged(object sender, SizeChangedEventArgs e) => ConfigureMusicTitleMarquee();

        private void ConfigureMusicTitleMarquee()
        {
            if (MusicTrackText == null || MusicTrackTitleViewport == null || MusicTrackTitleTransform == null ||
                MusicTrackTitleViewport.ActualWidth <= 0 || string.IsNullOrWhiteSpace(MusicTrackText.Text)) return;

            MusicTrackTitleTransform.BeginAnimation(TranslateTransform.XProperty, null);
            MusicTrackTitleTransform.X = 0;
            // No sliding text: shrink the title until it fits, then fall back to an ellipsis (full name in the tooltip).
            MusicTrackText.TextTrimming = TextTrimming.CharacterEllipsis;
            MusicTrackText.Width = double.NaN;
            for (double size = 13.5; size >= 10.5; size -= 0.5)
            {
                MusicTrackText.FontSize = size;
                MusicTrackText.Measure(new Size(10000, Math.Max(20, MusicTrackTitleViewport.ActualHeight)));
                if (MusicTrackText.DesiredSize.Width <= MusicTrackTitleViewport.ActualWidth) break;
            }
            MusicTrackText.MaxWidth = MusicTrackTitleViewport.ActualWidth;
            double travel = 0;
            if (travel <= 4) return;

            MusicTrackTitleTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -travel,
                TimeSpan.FromSeconds(Math.Clamp(travel / 22.0, 2.5, 9.0)))
            {
                BeginTime = TimeSpan.FromMilliseconds(650),
                AutoReverse = true,
                RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
            });
        }

        private async void MusicUiTimer_Tick(object? sender, EventArgs e)
        {
            try { _musicService.PollExternalAudio(); } catch { }
            // Gizli/simge durumundaki pencerede ilerleme çubuğu güncellenmez (WebView2 sorgusu boşa çalışmasın).
            if (!IsVisible || WindowState == WindowState.Minimized) return;
            await RefreshMusicProgressAsync();
        }

        private async Task RefreshMusicProgressAsync()
        {
            if (!_isUiInitialized || _isClosing || _musicProgressPollRunning) return;
            _musicProgressPollRunning = true;
            try
            {
                TimeSpan position;
                TimeSpan duration;
                if (GetCurrentOnlineMusicPlayer() is { } player)
                {
                    double? absolutePosition = await player.GetVideoTimeAsync();
                    double? videoDuration = await player.GetVideoDurationAsync();
                    YoutubeMusicTrack track = player.CurrentTrack;
                    double start = track.StartSeconds;
                    double total = track.DurationSeconds > 0
                        ? track.DurationSeconds
                        : Math.Max(0, (videoDuration ?? start) - start);
                    position = TimeSpan.FromSeconds(Math.Clamp((absolutePosition ?? start) - start, 0, total));
                    duration = TimeSpan.FromSeconds(total);
                }
                else if (_musicService.HasLocalTracks)
                {
                    position = _musicService.CurrentPosition;
                    duration = _musicService.CurrentDuration;
                }
                else return;

                SetMusicProgressControls(position, duration);
            }
            catch { }
            finally { _musicProgressPollRunning = false; }
        }

        private void SetMusicProgressControls(TimeSpan position, TimeSpan duration)
        {
            double max = Math.Max(1, duration.TotalSeconds);
            double current = Math.Clamp(position.TotalSeconds, 0, max);
            bool sliderCaptured = MusicMiniSeekSlider?.IsMouseCaptureWithin == true || MusicSeekSlider?.IsMouseCaptureWithin == true;
            if (_musicSeekPreviewPosition is double preview && !sliderCaptured &&
                (Math.Abs(current - preview) <= 1.5 || (_musicSeekPreviewUtc.HasValue && DateTime.UtcNow - _musicSeekPreviewUtc.Value > TimeSpan.FromSeconds(8))))
            {
                _musicSeekPreviewPosition = null;
                _musicSeekPreviewUtc = null;
            }
            double displayPosition = Math.Clamp(_musicSeekPreviewPosition ?? current, 0, max);
            string currentText = FormatMusicTime(displayPosition);
            string totalText = FormatMusicTime(duration.TotalSeconds);
            if (MusicTimeCurrent != null) MusicTimeCurrent.Text = currentText;
            if (MusicTimeTotal != null) MusicTimeTotal.Text = totalText;
            if (MusicMiniTimeCurrent != null) MusicMiniTimeCurrent.Text = currentText;
            if (MusicMiniTimeTotal != null) MusicMiniTimeTotal.Text = totalText;
            _syncingMusicSliders = true;
            foreach (Slider? slider in new[] { MusicSeekSlider, MusicMiniSeekSlider })
            {
                if (slider == null || slider.IsMouseCaptureWithin) continue;
                slider.Maximum = max;
                slider.Value = displayPosition;
            }
            _syncingMusicSliders = false;
        }

        private static string FormatMusicTime(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Max(0, double.IsFinite(seconds) ? seconds : 0));
            return $"{(int)time.TotalMinutes}:{time.Seconds:00}";
        }

        private void UpdateMusicSeekPreview(double seconds)
        {
            _musicSeekPreviewPosition = Math.Clamp(seconds, 0, Math.Max(1, MusicMiniSeekSlider?.Maximum ?? MusicSeekSlider?.Maximum ?? 1));
            _musicSeekPreviewUtc = DateTime.UtcNow;
            string preview = FormatMusicTime(_musicSeekPreviewPosition.Value);
            if (MusicTimeCurrent != null) MusicTimeCurrent.Text = preview;
            if (MusicMiniTimeCurrent != null) MusicMiniTimeCurrent.Text = preview;
        }

        private async void BtnMusicToggle_Click(object sender, RoutedEventArgs e)
        {
            if (GetCurrentOnlineMusicPlayer() is { } player)
            {
                await player.TogglePlayPauseAsync();
                if (!player.IsReady) await player.InitializeAsync();
            }
            else _musicService.TogglePlayPause();
            _userSettingsStore.SaveMusicPreferences(_musicService.IsEnabled, _musicService.Volume);
        }

        private async void BtnMusicNext_Click(object sender, RoutedEventArgs e)
        {
            if (GetCurrentOnlineMusicPlayer() is { } player)
                await player.NextAsync();
            else _musicService.NextTrack();
        }

        private async void BtnMusicPrev_Click(object sender, RoutedEventArgs e)
        {
            if (GetCurrentOnlineMusicPlayer() is { } player)
                await player.PreviousAsync();
            else _musicService.PreviousTrack();
        }

        private async void MusicTrackPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingMusicTrackPicker || sender is not System.Windows.Controls.Primitives.Selector picker || picker.SelectedIndex < 0) return;
            YoutubeMusicPlayer? player = GetCurrentOnlineMusicPlayer();
            if (player == null)
                _musicService.SelectTrack(picker.SelectedIndex);
            else
            {
                await player.InitializeAsync();
                await player.PlayChapterAsync(picker.SelectedIndex);
            }
            UpdateMusicUi();
        }

        private void MusicVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!_isUiInitialized || _syncingMusicSliders) return;
            SetMusicVolume(e.NewValue);
        }

        private async void BtnOpenMusicDrawer_Click(object sender, RoutedEventArgs e)
        {
            if (_musicService.CurrentMode == AppVisualMode.Bethesda)
                SetMusicMode(AppVisualMode.Skyrim, autoPlay: false);
            PanelMusicOverlay.Visibility = Visibility.Visible;
            UpdateMusicUi();
            if (GetCurrentOnlineMusicPlayer() is { } player)
                await player.InitializeAsync();
        }

        private void BtnCloseMusicDrawer_Click(object sender, RoutedEventArgs e) => PanelMusicOverlay.Visibility = Visibility.Collapsed;
        private void MusicSource_Changed(object sender, RoutedEventArgs e)
        {
            if (_isUiInitialized)
                SettingsDeepLStatus.Text = "Müzik kaynağı tercihi Kaydet'e basıldığında uygulanır.";
        }

        private async void SettingsMusicShuffle_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isUiInitialized || _syncingMusicShuffleSetting || SettingsMusicShuffleEnabled == null) return;
            bool enabled = SettingsMusicShuffleEnabled.IsChecked == true;
            SetMusicShuffleEnabled(enabled);
            if (enabled) await PlayRandomMusicTrackAsync();
        }

        private void BtnBrowseMusicFolder_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "MP3 kitaplığının ana klasörünü seçin. Her oyun için ayrı alt klasör kullanılır.",
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(SettingsMusicFolderPath.Text) ? SettingsMusicFolderPath.Text : _musicService.UserMusicRoot
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                SettingsMusicFolderPath.Text = dialog.SelectedPath;
        }

        private void BtnOpenMusicFolder_Click(object sender, RoutedEventArgs e)
        {
            string folder = _musicService.CurrentFolderPath;
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        private async void BtnMusicShuffle_Click(object sender, RoutedEventArgs e)
        {
            SetMusicShuffleEnabled(!_musicShuffleEnabled);
            if (_musicShuffleEnabled) await PlayRandomMusicTrackAsync();
        }

        // Yapay zeka köprüsü: çevrilecek metinleri çıkar / çevirisini önbelleğe al. Köprünün önbelleği doldurduğu
        // çeviriler, "Oyunu Çevir" / "Modları Çevir" çalıştığında normal güvenlik denetimlerinden geçerek yazılır.
        // Önbellek kapsamı çeviri ekranındaki seçimlerle (karakter üslubu, kitaplar, notlar) AYNI olmalı;
        // yoksa köprü çevirileri "Oyunu Çevir" sırasında bulunamaz.
        private TranslationOptions BuildBridgeOptions(GameFamily family) => new()
        {
            TargetGameFamily = family,
            CharacterProfile = CharacterProfileCombo.SelectedIndex switch { 1 => "Heroic", 2 => "Formal", 3 => "Colloquial", _ => "Neutral" },
            LiteraryBookTranslation = TranslationContextProfile.IsLiteraryBookSupported(family) && ChkLiteraryBooks.IsChecked == true,
            FalloutNoteTranslation = TranslationContextProfile.IsFalloutNoteSupported(family) && ChkFalloutNotes.IsChecked == true,
            ApplicationLanguageCode = _userSettings.ApplicationLanguageCode,
            TargetLanguageCode = _userSettings.TargetLanguageCode,
            SkipSkyrimDragonLanguage = family == GameFamily.Skyrim && ChkSkipDragon.IsChecked == true,
            ForceUtf8 = false
        };

        /// <summary>Mod çevirisinin (otomatik + "Modları Çevir") kullandığı kapsam: Neutral, kitap/not kapalı.</summary>
        private string ModRunScope(GameFamily family) => TranslationContextProfile.CacheScope(new TranslationOptions
        {
            TargetGameFamily = family,
            CharacterProfile = "Neutral", // kapsam üsluptan bağımsız
            TargetLanguageCode = _userSettings.TargetLanguageCode
        });

        private string BridgeDir()
        {
            string dir = Path.Combine(string.IsNullOrEmpty(_activeWorkspaceIdentity) ? _appDataRoot : _activeWorkspaceIdentity, "AiBridge");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private async void BtnAiBridgeExport_Click(object sender, RoutedEventArgs e)
        {
            var profile = _currentGame?.Profile;
            if (_currentGame?.Found != true || profile == null || string.IsNullOrWhiteSpace(_currentGame.InstallPath))
            { AiBridgeStatus.Text = "Önce portaldan kurulu bir oyun seçin."; return; }

            AiBridgeStatus.Text = "Çevrilecek metinler çıkarılıyor…";
            string installPath = _currentGame.InstallPath;
            var family = GameCatalog.GetFamily(profile.GameType);
            var options = BuildBridgeOptions(family);
            var glossary = _glossary;
            var cache = _cacheDb;
            string outDir = BridgeDir();
            var extra = _extraModFolders.ToList();
            try
            {
                var res = await Task.Run(() => AiTranslationBridge.Export(profile, installPath, options, glossary, cache, outDir, modsOnly: false, extra));
                if (res.LineCount == 0)
                {
                    AiBridgeStatus.Text = $"Çevrilecek yeni metin yok (önbellek/sözlükte {res.AlreadyCached:N0} satır zaten var).";
                    return;
                }
                AiBridgeStatus.Text = $"{res.LineCount:N0} satır çıkarıldı ({res.AlreadyCached:N0} zaten hazır). Dosya: {Path.GetFileName(res.PromptPath)} — yapay zekaya çevirtip 'İçe Aktar' deyin.";
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{res.PromptPath}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AiBridgeStatus.Text = "Dışa aktarma başarısız: " + ex.Message;
                AppendLog("AI köprüsü dışa aktarma hatası: " + ex);
            }
        }

        private async void BtnAiBridgeReview_Click(object sender, RoutedEventArgs e)
        {
            var profile = _currentGame?.Profile;
            if (_currentGame?.Found != true || profile == null || string.IsNullOrWhiteSpace(_currentGame.InstallPath))
            { AiBridgeStatus.Text = "Önce portaldan kurulu bir oyun seçin."; return; }

            AiBridgeStatus.Text = "Çevrilmiş satırlar doğrulama için hazırlanıyor…";
            string installPath = _currentGame.InstallPath;
            var family = GameCatalog.GetFamily(profile.GameType);
            var options = BuildBridgeOptions(family);
            var glossary = _glossary;
            var cache = _cacheDb;
            string outDir = BridgeDir();
            var extra = _extraModFolders.ToList();
            try
            {
                var res = await Task.Run(() => AiTranslationBridge.ExportForReview(profile, installPath, options, glossary, cache, outDir, modsOnly: false, extra));
                if (res.LineCount == 0) { AiBridgeStatus.Text = "Doğrulanacak çevrilmiş satır bulunamadı (önce bir çeviri çalıştırın)."; return; }
                AiBridgeStatus.Text = $"{res.LineCount:N0} çevrilmiş satır doğrulama dosyasına yazıldı ({Path.GetFileName(res.PromptPath)}; büyükse 1500 satırlık parçalara bölünür). Yapay zekanın düzeltmelerini 'İçe Aktar' ile alın.";
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{res.PromptPath}\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AiBridgeStatus.Text = "Doğrulama dosyası hazırlanamadı: " + ex.Message;
                AppendLog("AI köprüsü doğrulama hatası: " + ex);
            }
        }

        private async void BtnAiBridgeImport_Click(object sender, RoutedEventArgs e)
        {
            var profile = _currentGame?.Profile;
            if (_currentGame?.Found != true || profile == null)
            { AiBridgeStatus.Text = "Önce portaldan kurulu bir oyun seçin."; return; }

            string outDir = BridgeDir();
            string sourcePath = Path.Combine(outDir, AiTranslationBridge.SourceFileName);
            if (!File.Exists(sourcePath))
            { AiBridgeStatus.Text = "Önce 'Dışa Aktar' ile kaynak dosyası oluşturun."; return; }

            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Yapay zekadan gelen çeviri dosyasını seçin",
                Filter = "Çeviri dosyası|*.jsonl;*.txt|Tüm dosyalar|*.*",
                InitialDirectory = outDir,
                FileName = AiTranslationBridge.ResultFileName
            };
            if (dialog.ShowDialog(this) != true) return;

            var family = GameCatalog.GetFamily(profile.GameType);
            var options = BuildBridgeOptions(family);
            var cache = _cacheDb;
            string translated = dialog.FileName; string modScope = ModRunScope(family);
            AiBridgeStatus.Text = "Çeviriler doğrulanıp önbelleğe yazılıyor…";
            try
            {
                var res = await Task.Run(() => AiTranslationBridge.ImportToCache(options, cache, sourcePath, translated, new[] { modScope }));
                AiBridgeStatus.Text = $"{res.Imported:N0} çeviri önbelleğe eklendi. Reddedilen (bozuk etiket/boş): {res.SkippedInvalid:N0}, dokunulmayan (doğru kabul edilen): {res.Unmatched:N0}. Şimdi 'Oyunu Çevir' / 'Modları Çevir' ile uygulanır.";
                AppendLog($"AI köprüsü içe aktarma: {res.Imported} eklendi, {res.SkippedInvalid} reddedildi, {res.Unmatched} eşleşmedi.");
            }
            catch (Exception ex)
            {
                AiBridgeStatus.Text = "İçe aktarma başarısız: " + ex.Message;
                AppendLog("AI köprüsü içe aktarma hatası: " + ex);
            }
        }

        private void SetMusicShuffleEnabled(bool enabled)
        {
            _musicShuffleEnabled = enabled;
            _musicService.ShuffleEnabled = enabled;
            foreach (YoutubeMusicPlayer player in GetOnlineMusicPlayers()) player.ShuffleEnabled = enabled;
            ApplyShuffleButtonState(BtnMusicShuffle);
            ApplyShuffleButtonState(BtnMusicCompactShuffle);
            if (SettingsMusicShuffleEnabled != null && SettingsMusicShuffleEnabled.IsChecked != enabled)
            {
                _syncingMusicShuffleSetting = true;
                SettingsMusicShuffleEnabled.IsChecked = enabled;
                _syncingMusicShuffleSetting = false;
            }
            _userSettingsStore.SaveMusicPreferences(_musicService.IsEnabled, _musicService.Volume, enabled);
        }

        private void ApplyShuffleButtonState(Button? button)
        {
            if (button == null) return;
            bool flat = ReferenceEquals(button, BtnMusicCompactShuffle);
            button.Style = (Style)FindResource(flat ? (_musicShuffleEnabled ? "MusicFlatButtonActive" : "MusicFlatButton") : (_musicShuffleEnabled ? "PrimaryGoldButton" : "SecondaryButton"));
            button.ToolTip = _musicShuffleEnabled ? "Rastgele çalma açık — kapat" : "Rastgele çalma kapalı — aç";
        }

        private async Task PlayRandomMusicTrackAsync()
        {
            YoutubeMusicPlayer? online = GetCurrentOnlineMusicPlayer();
            int count = online?.TrackCount ?? _musicService.Tracks.Count;
            if (count <= 0) return;
            int current = online?.ChapterIndex ?? _musicService.TrackIndex;
            int next = count == 1 ? 0 : Random.Shared.Next(count - 1);
            if (count > 1 && next >= current) next++;
            if (online != null) await online.PlayChapterAsync(next);
            else _musicService.SelectTrack(next);
            UpdateMusicUi();
        }

        private async void BtnMusicRewind_Click(object sender, RoutedEventArgs e) => await SkipMusicSecondsAsync(-5);
        private async void BtnMusicForward_Click(object sender, RoutedEventArgs e) => await SkipMusicSecondsAsync(5);

        private async Task SkipMusicSecondsAsync(double delta)
        {
            if (GetCurrentOnlineMusicPlayer() is { } player)
            {
                double position = await player.GetVideoTimeAsync() ?? player.CurrentTrack.StartSeconds;
                await player.SeekWithinChapterAsync(position - player.CurrentTrack.StartSeconds + delta);
            }
            else _musicService.SkipSeconds(delta);
        }
        private void BtnMusicMute_Click(object sender, RoutedEventArgs e)
        {
            double volume = _musicService.Volume > 0.01 ? 0 : (_volumeBeforeMute > 0.02 ? _volumeBeforeMute : 0.35);
            SetMusicVolume(volume);
        }

        private void BtnMusicVolumeDown_Click(object sender, RoutedEventArgs e) => SetMusicVolume(_musicService.Volume - 0.1);

        private void SetMusicVolume(double value)
        {
            double volume = Math.Clamp(value, 0, 1);
            if (volume > 0.01) _volumeBeforeMute = volume;
            _syncingMusicSliders = true;
            if (MusicVolumeSlider != null) MusicVolumeSlider.Value = volume;
            if (MusicDrawerVolumeSlider != null) MusicDrawerVolumeSlider.Value = volume;
            _syncingMusicSliders = false;
            _musicService.SetVolume(volume);
            if (GetCurrentOnlineMusicPlayer() is { } player) _ = player.SetVolumeAsync(volume);
            _userSettingsStore.SaveMusicPreferences(_musicService.IsEnabled, volume);
            UpdateMusicUi();
        }
        private void MusicSeekSlider_DragStart(object sender, System.Windows.Input.MouseButtonEventArgs e) { }
        private async void MusicSeekSlider_DragEnd(object sender, System.Windows.Input.MouseButtonEventArgs e) => await SeekToSelectedMusicPositionAsync(MusicSeekSlider);
        private async void MusicMiniSeekSlider_DragEnd(object sender, System.Windows.Input.MouseButtonEventArgs e) => await SeekToSelectedMusicPositionAsync(MusicMiniSeekSlider);

        private async Task SeekToSelectedMusicPositionAsync(Slider? slider)
        {
            if (slider == null) return;
            double target = Math.Clamp(slider.Value, 0, Math.Max(1, slider.Maximum));
            UpdateMusicSeekPreview(target);
            try
            {
                if (GetCurrentOnlineMusicPlayer() is { } player)
                    await player.SeekWithinChapterAsync(target);
                else _musicService.Seek(TimeSpan.FromSeconds(target));
            }
            catch (Exception ex)
            {
                AppendLog("Müzik parçasına atlanamadı: " + ex.Message);
            }
            await RefreshMusicProgressAsync();
        }

        private void MusicSeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_syncingMusicSliders) return;
            UpdateMusicSeekPreview(e.NewValue);
            if (GetCurrentOnlineMusicPlayer() == null) _musicService.Seek(TimeSpan.FromSeconds(e.NewValue));
        }

        private void MusicMiniSeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_syncingMusicSliders) return;
            UpdateMusicSeekPreview(e.NewValue);
            if (GetCurrentOnlineMusicPlayer() == null) _musicService.Seek(TimeSpan.FromSeconds(e.NewValue));
        }
        private void BtnMusicGameSkyrim_Click(object sender, RoutedEventArgs e) => SetMusicMode(AppVisualMode.Skyrim, false);
        private void BtnMusicGameOblivion_Click(object sender, RoutedEventArgs e) => SetMusicMode(AppVisualMode.OblivionClassic, false);
        private void BtnMusicGameFallout4_Click(object sender, RoutedEventArgs e) => SetMusicMode(AppVisualMode.Fallout4, false);
        private void BtnMusicGameFallout3_Click(object sender, RoutedEventArgs e) => SetMusicMode(AppVisualMode.Fallout3, false);
        private void BtnMusicGameFalloutNV_Click(object sender, RoutedEventArgs e) => SetMusicMode(AppVisualMode.FalloutNV, false);
        private void BtnMusicGameFallout76_Click(object sender, RoutedEventArgs e) => SetMusicMode(AppVisualMode.Fallout76, false);
        private void BtnMusicImport_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Ses dosyaları|*.mp3;*.wav;*.wma;*.m4a", Multiselect = true };
            if (dialog.ShowDialog(this) == true)
            {
                int added = _musicService.ImportTracks(dialog.FileNames);
                AppendLog($"{added} parça müzik klasörüne eklendi: {_musicService.CurrentFolderPath}");
                if (added > 0)
                {
                    _userSettings = _userSettingsStore.SaveMusicLibrary(_musicService.UserMusicRoot, useLocalFiles: true);
                    SetMusicMode(_musicService.CurrentMode, autoPlay: true);
                }
                UpdateMusicUi();
            }
        }

        private void ActivateSlideshowForMode(AppVisualMode mode)
        {
            _backdropTimer.Stop();
            _artworkSyncCts?.Cancel();
            _artworkSyncCts?.Dispose();
            _artworkSyncCts = null;

            if (mode == AppVisualMode.Bethesda)
                return;

            var builtIn = _artworkService.GetBuiltInSlides(mode);
            var cached = _artworkService.GetCachedSteamSlides(mode);
            _activeSlides = FilterSelectedSlides(WithCustomSlides(cached.Count > 0 ? cached : builtIn));
            _slideIndex = 0;

            if (_activeSlides.Count > 0)
            {
                ApplyBackdropSlide(_activeSlides[0], immediate: true);
                if (_activeSlides.Count > 1) _backdropTimer.Start();
            }

            // Refresh latest game artworks asynchronously in background from official Steam Store API
            _artworkSyncCts = new CancellationTokenSource();
            var token = _artworkSyncCts.Token;
            var capturedMode = mode;
            _workspaceArtworkTask = Task.Run(async () =>
            {
                try
                {
                    var updated = await _artworkService.SyncLatestFromSteamAsync(capturedMode, forceRefresh: false, token);
                    if (token.IsCancellationRequested || updated.Count == 0 || !CanUpdateWindow) return;
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (CanUpdateWindow && _activeVisualMode == capturedMode && !token.IsCancellationRequested)
                        {
                            _activeSlides = FilterSelectedSlides(WithCustomSlides(updated));
                            if (_activeSlides.Count > 1) _backdropTimer.Start();
                            else _backdropTimer.Stop();
                        }
                    });
                }
                catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { }
            }, token);
        }

        // Çevrimiçi oyun (Fallout 76): etkinlik görselleri program açıkken de kendiliğinden yenilenir.
        private readonly DispatcherTimer _onlineArtTimer = new() { Interval = TimeSpan.FromHours(3) };

        private async Task RefreshOnlineGameArtAsync()
        {
            try
            {
                bool changed = await Task.Run(() => _artworkService.SyncOnlineEventArtAsync(CancellationToken.None));
                if (!changed || !CanUpdateWindow) return;
                ShowOnlineGameArt();
                if (_activeVisualMode == AppVisualMode.Fallout76) ActivateSlideshowForMode(AppVisualMode.Fallout76);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or InvalidOperationException or IOException) { }
        }

        /// <summary>Seçim ekranındaki Fallout 76 kartına son etkinliğin resmini ve güncel oyun kapağını koyar.</summary>
        private void ShowOnlineGameArt()
        {
            if (_artworkService.OnlineEventImage is { } art && _artworkService.LoadImage(art) is { } picture) PortalFallout76Art.ImageSource = picture;
        }

        private void AdvanceBackdropSlide()
        {
            if (_activeSlides.Count <= 1 || PanelWorkspace.Visibility != Visibility.Visible)
                return;
            _slideIndex = (_slideIndex + 1) % _activeSlides.Count;
            ApplyBackdropSlide(_activeSlides[_slideIndex], immediate: false);
            PrefetchArtwork(_activeSlides[(_slideIndex + 1) % _activeSlides.Count]);
        }

        private void ApplyBackdropSlide(Uri slideUri, bool immediate)
        {
            var imgSource = _artworkService.LoadImage(slideUri);
            if (imgSource == null || BackdropLayerA == null || BackdropLayerB == null)
                return;

            var incoming = _backdropLayerAActive ? BackdropLayerB : BackdropLayerA;
            var outgoing = _backdropLayerAActive ? BackdropLayerA : BackdropLayerB;
            var scaleTransform = _backdropLayerAActive ? BackdropScaleB : BackdropScaleA;
            var transTransform = _backdropLayerAActive ? BackdropTransB : BackdropTransA;
            _backdropLayerAActive = !_backdropLayerAActive;

            incoming.Source = imgSource;

            if (_isLiveMotionMode && _activeSlides.Count > 1)
            {
                bool zoomIn = _slideIndex % 2 == 0;
                double fromS = zoomIn ? 1.0 : 1.09;
                double toS = zoomIn ? 1.09 : 1.0;
                double panX = (_kenBurnsRng.NextDouble() - 0.5) * 26.0;
                double panY = (_kenBurnsRng.NextDouble() - 0.5) * 16.0;
                var motionDur = new Duration(TimeSpan.FromSeconds(10.0));
                scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(fromS, toS, motionDur));
                scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(fromS, toS, motionDur));
                transTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-panX, panX, motionDur));
                transTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-panY, panY, motionDur));
            }
            else
            {
                scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                transTransform.BeginAnimation(TranslateTransform.XProperty, null);
                transTransform.BeginAnimation(TranslateTransform.YProperty, null);
                scaleTransform.ScaleX = 1.0;
                scaleTransform.ScaleY = 1.0;
                transTransform.X = 0;
                transTransform.Y = 0;
            }

            if (immediate)
            {
                incoming.BeginAnimation(OpacityProperty, null);
                outgoing.BeginAnimation(OpacityProperty, null);
                incoming.Opacity = 1.0;
                outgoing.Opacity = 0.0;
                return;
            }

            var fadeDur = new Duration(TimeSpan.FromSeconds(1.4));
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            incoming.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, fadeDur) { EasingFunction = ease });
            outgoing.BeginAnimation(OpacityProperty, new DoubleAnimation(outgoing.Opacity, 0.0, fadeDur) { EasingFunction = ease });
        }

        // Önizlemede pencereyi gerçekten açar ve düğmeye basar; dönen yanıtlar dosyaya yazılır.
        private string PressNotices()
        {
            string Press(string? label)
            {
                var press = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                string place = "açılmadı";
                press.Tick += (_, _) =>
                {
                    if (OwnedWindows.OfType<Window>().FirstOrDefault(w => w.Title == "Deneme") is not { } open) return;
                    press.Stop();
                    place = $"{open.Left - Left:0},{open.Top - Top:0} {open.ActualWidth:0}x{open.ActualHeight:0}";
                    if (label == null) open.Close(); else MessageBox.Click(open, label);
                };
                press.Start();
                return $"{label ?? "kapat"}: {MessageBox.Show("Metin", "Deneme", MessageBoxButton.YesNo, MessageBoxImage.Question)} ({place})";
            }
            return string.Join("\n", Press("Evet"), Press("Hayır"), Press(null));
        }

        public async Task RenderUiPreviewSnapshotsAsync(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            async Task CaptureAsync(string name, Action? pose = null)
            {
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                await Task.Delay(180);
                if (pose != null) { pose(); await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render); }
                int w = Math.Max(1180, (int)ActualWidth);
                int h = Math.Max(780, (int)ActualHeight);
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(this);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = new FileStream(Path.Combine(outputDir, name), FileMode.Create, FileAccess.Write);
                enc.Save(fs);
            }

            await Task.Delay(300);
            Opacity = 1;
            UpdateLayout();
            async Task CaptureNoticesAsync()
            {
            if (((Content as Decorator)?.Child ?? Content) is Panel page)
                foreach (var (mode, file, image, buttons) in new[] { (AppVisualMode.Skyrim, "07a_uyari_skyrim.png", MessageBoxImage.Question, MessageBoxButton.YesNo), (AppVisualMode.Fallout4, "07b_uyari_fallout4.png", MessageBoxImage.Error, MessageBoxButton.OK), (AppVisualMode.Fallout76, "07c_uyari_fallout76.png", MessageBoxImage.Warning, MessageBoxButton.YesNo) })
                {
                    ApplyVisualTheme(mode, animate: false);
                    var notice = MessageBox.Build("Fallout 76 çevrim içi bir oyundur. Yalnız metin değiştirmenin riski düşüktür ama sıfır değildir; Bethesda üçüncü taraf dosyaları desteklemez.\n\nİĞÜŞÖÇ ığüşöç. Devam edilsin mi?", "Fallout 76 Türkçe Yama", buttons, image, MessageBoxResult.No, _ => { });
                    var shade = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xA8, 0, 0, 0)), Children = { notice } };
                    Grid.SetRowSpan(shade, 20); Grid.SetColumnSpan(shade, 20); Panel.SetZIndex(shade, 9999);
                    page.Children.Add(shade);
                    UpdateLayout();
                    await CaptureAsync(file);
                    page.Children.Remove(shade);
                }
            if (((Content as Decorator)?.Child ?? Content) is Panel stage)
            {
                var news = MessageBox.BuildNotice("Fallout 76 — çeviri bitti", "Türkçe yama hazır. İĞÜŞÖÇ ığüşöç", false, new System.Windows.Media.Imaging.BitmapImage(new Uri(GetMusicIconUri(_activeVisualMode))));
                news.HorizontalAlignment = HorizontalAlignment.Right; news.VerticalAlignment = VerticalAlignment.Bottom;
                Grid.SetRowSpan(news, 20); Grid.SetColumnSpan(news, 20); Panel.SetZIndex(news, 9999);
                stage.Children.Add(news);
                UpdateLayout();
                await CaptureAsync("07d_bildirim.png");
                stage.Children.Remove(news);
                var splash = new Grid { Background = Brushes.Black, Children = { new Grid { Width = 560, Height = 420, Children = { SplashScreenHost.BuildContent(false) } } } };
                Grid.SetRowSpan(splash, 20); Grid.SetColumnSpan(splash, 20); Panel.SetZIndex(splash, 9999);
                stage.Children.Add(splash);
                UpdateLayout();
                await CaptureAsync("07e_acilis.png");
                stage.Children.Remove(splash);
            }
            }
            // Klasör adı "uyari" ile bitiyorsa yalnız uyarı pencereleri çizilir.
            if (outputDir.EndsWith("uyari", StringComparison.OrdinalIgnoreCase)) { (Width, Height) = (1536, 824); PanelPortal.Visibility = Visibility.Collapsed; UpdateLayout(); await CaptureNoticesAsync(); await File.WriteAllTextAsync(Path.Combine(outputDir, "yanitlar.txt"), PressNotices()); return; }
            // "modlar" ile bitiyorsa mod kartlarının Etkin / Devre Dışı / Kaldırıldı görünümü çizilir.
            if (outputDir.EndsWith("modlar", StringComparison.OrdinalIgnoreCase) && ((Content as Decorator)?.Child ?? Content) is Panel cardsPage)
            {
                var sample = ModLibraryWindow.SampleStates();
                Grid.SetRowSpan(sample, 20); Grid.SetColumnSpan(sample, 20); Panel.SetZIndex(sample, 9999);
                cardsPage.Children.Add(sample);
                UpdateLayout();
                await CaptureAsync("14_mod_durumlari.png");
                return;
            }
            // "durdur" ile bitiyorsa çeviri ekranı önce boşta, sonra "Durdur" görünürken çizilir ve kutu ölçüleri yazılır (çeviri başlatılmaz).
            if (outputDir.EndsWith("durdur", StringComparison.OrdinalIgnoreCase)) { await CaptureStopLayoutAsync(outputDir, f => CaptureAsync(f)); return; }
            // "sira" ile bitiyorsa üç oyunluk çeviri sırası çizilir.
            if (outputDir.EndsWith("sira", StringComparison.OrdinalIgnoreCase)) { await CaptureQueueAsync(f => CaptureAsync(f)); return; }
            // "suslu" ile bitiyorsa yalnız ana menü, oyun kutuları ve özel gün süsleri çizilir.
            if (outputDir.EndsWith("suslu", StringComparison.OrdinalIgnoreCase)) { await CaptureDecorAsync(f => CaptureAsync(f)); return; }
            // "temiz" ile bitiyorsa README görüntüleri: süssüz ve kullanıcı adı yazmadan; süs ve kardan adam kareleri atlanır.
            bool temiz = outputDir.EndsWith("temiz", StringComparison.OrdinalIgnoreCase);
            if (temiz)
            {
                SeasonField.Theme = SeasonTheme.Off;
                await Task.Delay(700);
                await CaptureAsync("01_portal.png");
                PanelSettingsOverlay.Visibility = Visibility.Visible;
                SettingsSections.SelectedIndex = 0;
                await Task.Delay(700);
                await CaptureAsync("13_ayarlar.png");
                PanelSettingsOverlay.Visibility = Visibility.Collapsed;
                foreach (var (game, file) in new[] { (GameType.SkyrimSE, "02_skyrim.png"), (GameType.Fallout4, "03_fallout4.png"), (GameType.FalloutNV, "04_new_vegas.png"), (GameType.OblivionClassic, "05_oblivion.png") })
                {
                    EnterGameWorkspace(game);
                    await Task.Delay(2500);
                    TxtOutputFolder.Text = @"C:\Users\Kullanıcı\AppData\Local\ArvelionTranslator\ModTranslations";
                    UpdateLayout();
                    await CaptureAsync(file);
                }
            }
            if (!temiz)
            {
            await CaptureAsync("01_portal.png");
            var (oldWidth, oldHeight) = (Width, Height);
            (Width, Height) = (1536, 824); // 1920x1080 ekranda %125 ölçekle tam pencere
            await Task.Delay(700);
            await CaptureAsync("01_portal_genis.png");
            (Width, Height) = (oldWidth, oldHeight);
            await Task.Delay(300);

            PanelSettingsOverlay.Visibility = Visibility.Visible;
            for (int i = 0; i < SettingsSections.Items.Count; i++)
            {
                SettingsSections.SelectedIndex = i;
                await Task.Delay(i == 0 ? 700 : 150);
                await CaptureAsync($"07_ayarlar_{i}.png");
            }
            SettingsSections.SelectedIndex = 0;
            PanelSettingsOverlay.Visibility = Visibility.Collapsed;

            SetStage(AppVisualMode.Fallout4);
            await Task.Delay(1500);
            await CaptureAsync("01b_portal_fallout4.png");
            foreach (var season in new[] { SeasonTheme.NewYear, SeasonTheme.Halloween })
            {
                SeasonField.Theme = season;
                await Task.Delay(1500);
                await CaptureAsync($"01b_mevsim_{season}.png");
            }
            SeasonField.Theme = SeasonTheme.NewYear;
            foreach (var hat in new[] { AppVisualMode.Bethesda, AppVisualMode.Skyrim, AppVisualMode.Fallout4, AppVisualMode.FalloutNV, AppVisualMode.Fallout3, AppVisualMode.OblivionClassic, AppVisualMode.Fallout76 })
            {
                _snowmanGame = hat;
                await Task.Delay(150);
                await CaptureAsync($"01g_kardan_{hat}.png");
            }
            var man = _portalSnowman!;
            SeasonField.Theme = SeasonTheme.Spring;
            foreach (var hero in Snowman.Heroes)
            {
                _snowmanGame = hero.Game;
                await Task.Delay(120);
                foreach (var mood in new[] { Snowman.Mood.Wave, Snowman.Mood.Flee, Snowman.Mood.Fight }) await CaptureAsync($"01k_{Array.IndexOf(Snowman.Heroes, hero):00}_{mood}.png", () => man.Pose(hero.Name, mood));
            }
            SeasonField.Theme = SeasonTheme.NewYear;
            _snowmanGame = AppVisualMode.Fallout76;
            await Task.Delay(200);
            var said = new List<string>();
            foreach (var g in new[] { AppVisualMode.Skyrim, AppVisualMode.Fallout4, AppVisualMode.FalloutNV, AppVisualMode.Fallout3, AppVisualMode.OblivionClassic, AppVisualMode.OblivionRemastered, AppVisualMode.Fallout76 })
            {
                SnowmanTalk.Known(g);
                await Task.Delay(400);
                said.Add($"[{g}]");
                var first = SnowmanTalk.Next(g);
                for (var q = first; q != null; q = SnowmanTalk.Next(g)) { said.Add($"  {q.Ask} | {q.Yes} | {q.No}"); if (q.Ask.Length > first!.Ask.Length) first = q; }
                if (first == null) continue;
                man.Say(first.Ask, 8, null, first);
                await Task.Delay(700);
                await CaptureAsync($"01i_kayit_{g}.png");
            }
            File.WriteAllLines(Path.Combine(outputDir, "kayit_sozleri.txt"), said);
            var steps = new List<string>();
            Point at = man.TransformToAncestor(this).Transform(man.Center);
            steps.Add($"tıklanan: {VisualTreeHelper.HitTest(this, at)?.VisualHit.GetType().Name}, yanı: {VisualTreeHelper.HitTest(this, new Point(at.X - 60, at.Y))?.VisualHit.GetType().Name}");
            man.Say("Bir şey görüyorum… Doğru mu?", 8, null, new SnowmanTalk.Guess("", "Biliyordum!", ""));
            await Task.Delay(500);
            var button = man.TransformToAncestor(this).Transform(man.YesButton);
            bool reached = false;
            VisualTreeHelper.HitTest(this, null, h => { reached |= h.VisualHit == man; return HitTestResultBehavior.Continue; }, new PointHitTestParameters(button));
            man.Answer(true);
            await Task.Delay(500);
            steps.Add($"Evet düğmesi: {reached}, ardından: {man.Said}");
            await CaptureAsync("01h_cevap.png");
            foreach (string shot in new[] { "kacis", "yakalandi", "selam" })
            {
                if (shot is "kacis" or "yakalandi") man.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = MouseLeftButtonDownEvent });
                await Task.Delay(shot == "selam" ? 1500 : 500);
                steps.Add($"{shot}: {man.State}");
                await CaptureAsync($"01h_{shot}.png");
            }
            File.WriteAllLines(Path.Combine(outputDir, "kardan.txt"), steps);
            }
            SeasonField.Theme = temiz ? SeasonTheme.Off : SeasonTheme.Auto;
            WindowState = WindowState.Normal;
            PanelPerformanceOverlay.Visibility = Visibility.Visible;
            BtnOpenPerformance_Click(this, new RoutedEventArgs());
            if (temiz) await Task.Delay(8000);
            await Task.Delay(9000);
            PerfPanel.SelectGame(GameType.FalloutNV);
            await Task.Delay(1800);
            await CaptureAsync("01c_secim.png");
            var scan = PerfPanel.RunAutoAsync(apply: false); // önizleme hiçbir ayarı değiştirmez
            await Task.Delay(420);
            await CaptureAsync("01c_tarama.png");
            await CaptureAsync("01c_tarama2.png");
            await scan;
            PerfPanel.SelectGame(GameType.Fallout4);
            await Task.Delay(900);
            await CaptureAsync("01c_f4.png");
            await PerfPanel.RunAutoAsync(apply: false);
            await Task.Delay(900);
            await CaptureAsync("01c_tek_tus.png");
            PerfPanel.ShowTab(0);
            await Task.Delay(2500);
            await CaptureAsync("01c_performans.png");
            var places = new System.Text.StringBuilder();
            // Gösterge gerçek ekranın köşesinde açılır; yalnız klasör adı "gosterge" ile bitiyorsa çizilir.
            for (int view = 0; view < 3 && outputDir.EndsWith("gosterge", StringComparison.OrdinalIgnoreCase); view++)
            {
                var overlay = new FpsOverlay();
                overlay.Configure((OverlayView)view, (OverlayCorner)(view + 1));
                overlay.Show(new BethesdaTrTranslator.Core.Performance.LoadSample(78, null, 8, 16, 35, null, 3L << 30, 61, null, null, null), new BethesdaTrTranslator.Core.Performance.FrameStats(60, 47, 16, 60, 47, 0, 60));
                overlay.Show();
                await Task.Delay(400);
                var small = new RenderTargetBitmap((int)overlay.ActualWidth * 3, (int)overlay.ActualHeight * 3, 288, 288, PixelFormats.Pbgra32);
                small.Render(overlay);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(small) } };
                using (var fs = File.Create(Path.Combine(outputDir, $"01c_gosterge_{view}.png"))) png.Save(fs);
                places.AppendLine($"{overlay.Left} {overlay.Top} {overlay.ActualWidth}x{overlay.ActualHeight} / {SystemParameters.PrimaryScreenWidth}x{SystemParameters.PrimaryScreenHeight}");
                overlay.Close();
            }
            File.WriteAllText(Path.Combine(outputDir, "gosterge.txt"), places.ToString());
            PerfPanel.ShowTab(4);
            await Task.Delay(1200);
            await CaptureAsync("01c_once_sonra_bos.png");
            var day = new DateTime(2026, 12, 24, 20, 0, 0);
            PerfPanel.ShowCompare(new()
            {
                new BethesdaTrTranslator.Core.Performance.PlaySession(day, "q", "Quality", 14, 41, 22, 7.5, 97, 100, 38, 72),
                new BethesdaTrTranslator.Core.Performance.PlaySession(day.AddHours(1), "b", "Balanced", 16, 60, 47, 0.8, 78, 86, 35, 66)
            });
            await Task.Delay(1000);
            await CaptureAsync("01c_once_sonra.png");
            PerfPanel.ShowTab(1);
            await Task.Delay(700);
            PerfPanel.ShowCustomChoices();
            await Task.Delay(300);
            await CaptureAsync("01d_oyun_ayari.png");
            PerfPanel.ShowTab(2);
            await Task.Delay(3500);
            await CaptureAsync("01e_denetim.png");
            PerfPanel.SelectGame(GameType.SkyrimSE);
            await PerfPanel.FindEnglishAsync();
            await Task.Delay(500);
            await CaptureAsync("01f_ingilizce.png");
            PanelPerformanceOverlay.Visibility = Visibility.Collapsed;
            PanelPortal.Visibility = Visibility.Collapsed;
            PanelWorkspace.Visibility = Visibility.Visible;

            ApplyVisualTheme(AppVisualMode.Skyrim, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.Skyrim);
            UpdateLayout();
            await CaptureAsync("02_skyrim_quest_ui.png");
            var (keepWidth, keepHeight) = (Width, Height);
            foreach (int wide in new[] { 1536, 1920 })
            {
                (Width, Height) = (wide, wide == 1536 ? 824 : 1040);
                await Task.Delay(500);
                await CaptureAsync($"02_skyrim_{wide}.png");
            }
            (Width, Height) = (keepWidth, keepHeight);
            await Task.Delay(300);

            ApplyVisualTheme(AppVisualMode.OblivionClassic, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.OblivionClassic);
            UpdateLayout();
            await CaptureAsync("04_oblivion_ui.png");

            ApplyVisualTheme(AppVisualMode.OblivionRemastered, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.OblivionRemastered);
            UpdateLayout();
            await CaptureAsync("04b_oblivion_remastered_ui.png");

            ApplyVisualTheme(AppVisualMode.Fallout4, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.Fallout4);
            UpdateLayout();
            await CaptureAsync("05_fallout4_ui.png");

            ApplyVisualTheme(AppVisualMode.Fallout3, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.Fallout3);
            UpdateLayout();
            await CaptureAsync("05b_fallout3_ui.png");

            ApplyVisualTheme(AppVisualMode.FalloutNV, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.FalloutNV);
            UpdateLayout();
            await CaptureAsync("05c_newvegas_ui.png");

            ApplyVisualTheme(AppVisualMode.Fallout76, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.Fallout76);
            UpdateLayout();
            await CaptureAsync("06_fallout76_modern.png");
            await CaptureNoticesAsync();
        }

        /// <summary>Eski sürümde seçilmiş mevsimler otomatiğe döner; listede yalnız Kapalı, Otomatik ve Yılbaşı vardır.</summary>
        private static int SeasonChoice(int stored) => stored is >= 0 and <= 2 ? stored : 1;

        /// <summary>Üç oyunluk sırayı gerçek sıra ve kartlarla gösterir; hiçbir oyun dosyasına dokunmaz. İkinci iş bilerek hata verir.</summary>
        private async Task CaptureStopLayoutAsync(string outputDir, Func<string, Task> capture)
        {
            PanelPortal.Visibility = Visibility.Collapsed;
            PanelWorkspace.Visibility = Visibility.Visible;
            ApplyVisualTheme(AppVisualMode.Fallout4, animate: false);
            ApplyTranslationFeatureVisibility(GameFamily.Fallout4);
            var lines = new System.Text.StringBuilder();
            foreach (var (w, h) in new[] { (1536d, 824d), (1180d, 780d) })
                foreach (bool running in new[] { false, true })
                {
                    (Width, Height) = (w, h);
                    BtnCancelTop.Visibility = running ? Visibility.Visible : Visibility.Hidden;
                    BtnStartTop.IsEnabled = BtnStartMods.IsEnabled = !running;
                    ModLibraryRow.Visibility = running ? Visibility.Hidden : Visibility.Visible;
                    await Task.Delay(900);
                    UpdateLayout();
                    string state = running ? "durdur" : "bosta";
                    lines.AppendLine($"== {w}x{h} {state}");
                    foreach (var (name, element) in new (string, FrameworkElement)[] { ("OyunuCevir", BtnStartTop), ("ModlariCevir", BtnStartMods), ("OyunuKurtar", BtnUninstallTop), ("ModlariKurtar", BtnRestoreMods), ("Durdur", BtnCancelTop), ("Kutucuk", ChkAlsoTranslateMods), ("DugmeAlani", (FrameworkElement)BtnStartTop.Parent), ("MotorKutusu", EngineCombo), ("KurulumKutusu", InstallModeCombo), ("Ilerleme", MonitorProgress) })
                    {
                        if (!element.IsVisible) continue;
                        var r = element.TransformToAncestor(this).TransformBounds(new Rect(element.RenderSize));
                        lines.AppendLine(FormattableString.Invariant($"{name}: x={r.X:0.##} y={r.Y:0.##} g={r.Width:0.##} y2={r.Height:0.##} sag={r.Right:0.##}"));
                    }
                    await capture($"{w}_{state}.png");
                }
            await File.WriteAllTextAsync(Path.Combine(outputDir, "olculer.txt"), lines.ToString());
        }

        private async Task CaptureQueueAsync(Func<string, Task> capture)
        {
            (Width, Height) = (1536, 824);
            PanelPortal.Visibility = Visibility.Visible; PanelWorkspace.Visibility = Visibility.Collapsed;
            async Task Run(string game, TaskCompletionSource finish, bool ok)
            {
                if (await EnterOnlineTurnAsync(game, preview: true) is not { } work) return;
                work.Card.Percentage = 40;
                await finish.Task;
                LeaveOnlineTurn(work, ok);
            }
            var ends = new[] { new TaskCompletionSource(), new TaskCompletionSource(), new TaskCompletionSource() };
            var runs = new[] { Run("Skyrim", ends[0], true), Run("Fallout 4", ends[1], false), Run("Fallout 76", ends[2], true) };
            await Task.Delay(600);
            await capture("1_ilk_oyun_calisiyor.png");
            ends[0].SetResult(); await Task.Delay(400);
            await capture("2_ikinci_basladi.png");
            ends[1].SetResult(); await Task.Delay(400);
            await capture("3_ikinci_hata_verdi_ucuncu_basladi.png");
            ends[2].SetResult(); await Task.WhenAll(runs);
            await capture("4_bitti.png");
        }

        private async Task CaptureDecorAsync(Func<string, Task> capture)
        {
            (Width, Height) = (1536, 824);
            ShowJobCard(new TranslationJobCard { GameName = "Skyrim", Phase = "Çevriliyor", Detail = "12.480 / 60.112 satır", Percentage = 21 });
            ShowJobCard(new TranslationJobCard { GameName = "Fallout 76", Phase = "Sırada", Detail = "Önceki oyun bitince kendiliğinden başlar." });
            foreach (var theme in new[] { SeasonTheme.NewYear, SeasonTheme.Halloween, SeasonTheme.Off })
            {
                SeasonField.Theme = theme;
                PanelPortal.Visibility = Visibility.Visible; PanelWorkspace.Visibility = Visibility.Collapsed;
                await Task.Delay(900);
                await capture($"ana_{theme}.png");
                PanelPortal.Visibility = Visibility.Collapsed; PanelWorkspace.Visibility = Visibility.Visible;
                foreach (var (mode, family) in new[] { (AppVisualMode.Skyrim, GameFamily.Skyrim), (AppVisualMode.Fallout76, GameFamily.Fallout76) })
                {
                    ApplyVisualTheme(mode, animate: false);
                    ApplyTranslationFeatureVisibility(family);
                    BuildGameSwitcher();
                    if (family == GameFamily.Fallout76) { _switcherPage = 1; RenderGameSwitcher(); }
                    UpdateLayout();
                    await Task.Delay(500);
                    await capture($"oyun_{theme}_{mode}.png");
                }
            }
            SeasonField.Theme = SeasonTheme.Auto;
        }

        private static string BackdropCustomDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "Backgrounds");
        private string BackdropSelectionFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "backdrop-selection-" + _activeVisualMode + ".txt");

        private List<string>? LoadBackdropSelection()
        {
            try { return File.Exists(BackdropSelectionFile) ? File.ReadAllLines(BackdropSelectionFile).Where(l => l.Length > 0).ToList() : null; }
            catch (IOException) { return null; }
        }

        private List<Uri> WithCustomSlides(IEnumerable<Uri> slides)
        {
            var list = slides.ToList();
            try
            {
                if (Directory.Exists(BackdropCustomDir))
                    foreach (var f in Directory.GetFiles(BackdropCustomDir))
                    {
                        var ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext is ".jpg" or ".jpeg" or ".png" or ".bmp")
                        {
                            var u = new Uri(f);
                            if (list.All(x => x.ToString() != u.ToString())) list.Add(u);
                        }
                    }
            }
            catch (IOException) { }
            return list;
        }

        private List<Uri> FilterSelectedSlides(List<Uri> slides)
        {
            var sel = LoadBackdropSelection();
            if (sel == null) return slides;
            var set = new HashSet<string>(sel);
            var filtered = slides.Where(u => set.Contains(u.ToString())).ToList();
            return filtered.Count > 0 ? filtered : slides;
        }

        private void BtnToggleBackdropMode_Click(object sender, RoutedEventArgs e)
        {
            var all = WithCustomSlides(_activeSlides.Count > 0 ? _activeSlides : _artworkService.GetBuiltInSlides(_activeVisualMode));
            var cur = LoadBackdropSelection();
            var picker = new BackgroundPickerWindow(all, cur, BackdropCustomDir) { Owner = this };
            if (picker.ShowDialog() != true || picker.Result == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BackdropSelectionFile)!);
                File.WriteAllLines(BackdropSelectionFile, picker.Result);
            }
            catch (IOException) { }
            ActivateSlideshowForMode(_activeVisualMode);
        }

        private void BtnNextSlide_Click(object sender, RoutedEventArgs e) => AdvanceBackdropSlide();

        private void BtnWinMin_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void BtnWinMax_Click(object sender, RoutedEventArgs e) =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void BtnWinClose_Click(object sender, RoutedEventArgs e) => Close();

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (PanelChangelogOverlay.Visibility == Visibility.Visible)
                {
                    PanelChangelogOverlay.Visibility = Visibility.Collapsed;
                    e.Handled = true;
                    return;
                }
                if (PanelWorkspace.Visibility == Visibility.Visible && !_isRunning)
                {
                    BtnBackToPortal_Click(this, new RoutedEventArgs());
                    e.Handled = true;
                    return;
                }
            }

            if (PanelWorkspace.Visibility != Visibility.Visible)
                return;


            // Do not intercept typing characters inside input TextBoxes or open ComboBoxes
            if (Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is ComboBoxItem)
                return;

            if (e.Key == Key.E && NavQuick.IsChecked == true && !_isRunning && BtnStartTop.IsEnabled)
            {
                BtnStartTranslation_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.R && !_isRunning)
            {
                BtnAutoDetect_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private static void SetThemeColor(string key, Color color)
        {
            if (Application.Current?.Resources[key] is SolidColorBrush brush && !brush.IsFrozen)
                brush.Color = color;
            else if (Application.Current != null)
                Application.Current.Resources[key] = new SolidColorBrush(color);
        }

        private static void SetThemeFont(string key, string fontNames)
        {
            if (Application.Current != null)
                Application.Current.Resources[key] = new FontFamily(fontNames);
        }

        private static Color? ParseThemeColor(string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return null;
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return null; }
        }

        private void ApplyUserAppearance()
        {
            if (Application.Current == null) return;
            if (ParseThemeColor(_accentColorHex) is Color accent) SetThemeColor("AccentGold", accent);
            if (ParseThemeColor(_backgroundColorHex) is Color background)
            {
                SetThemeColor("BgPrimary", background);
                SetThemeColor("BgSidebar", DeriveBackground(background, alpha: 0xE8, lift: 10));
                SetThemeColor("BgCard", DeriveBackground(background, alpha: 0xE2, lift: 18));
                SetThemeColor("BgInput", DeriveBackground(background, alpha: 0xF0, lift: -3));
            }
            if (ParseThemeColor(_textColorHex) is Color text) SetThemeColor("TextPrimary", text);

            bool forceSegoe = ThemeFontCombo?.SelectedIndex == 1 ||
                              (ThemeFontCombo == null && string.Equals(_userSettings.UiFontFamily, "Segoe UI", StringComparison.OrdinalIgnoreCase));
            if (forceSegoe)
            {
                SetThemeFont("GameHeadingFont", "Segoe UI");
                SetThemeFont("GameMenuFont", "Segoe UI");
                SetThemeFont("GameBodyFont", "Segoe UI");
                FontFamily = new FontFamily("Segoe UI");
            }
            else
            {
                string titleF = GetTitleFont(_activeVisualMode);
                SetThemeFont("GameHeadingFont", titleF);
                SetThemeFont("GameMenuFont", _activeVisualMode switch
                {
                    AppVisualMode.Fallout3 or AppVisualMode.FalloutNV => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Overpass Mono, Consolas",
                    _ => titleF
                });
                string bodyFont = _activeVisualMode switch
                {
                    AppVisualMode.Fallout3 or AppVisualMode.FalloutNV => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Overpass Mono, Consolas",
                    AppVisualMode.OblivionClassic => "Palatino Linotype, Segoe UI",
                    AppVisualMode.Fallout4 or AppVisualMode.Fallout76 => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Bahnschrift",
                    _ => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow, Segoe UI"
                };
                SetThemeFont("GameBodyFont", bodyFont);
                FontFamily = new FontFamily(bodyFont);
            }
            if (HeaderAppTitle != null) HeaderAppTitle.FontFamily = new FontFamily(forceSegoe ? "Segoe UI" : GetTitleFont(_activeVisualMode));
            ApplyFontScale(this, ThemeFontScaleSlider?.Value ?? _userSettings.UiFontScale);
        }

        private static string GetTitleFont(AppVisualMode mode) => mode switch
        {
            AppVisualMode.Skyrim => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow Condensed, Georgia",
            AppVisualMode.OblivionClassic => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Cinzel, Palatino Linotype",
            AppVisualMode.OblivionRemastered => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Barlow Condensed, Bahnschrift",
            AppVisualMode.Fallout4 => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Bahnschrift",
            AppVisualMode.Fallout3 or AppVisualMode.FalloutNV => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Overpass Mono, Consolas",
            AppVisualMode.Fallout76 => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Roboto Condensed, Bahnschrift",
            _ => "pack://application:,,,/ArvelionTranslator;component/Assets/Fonts/#Cinzel, Segoe UI"
        };

        private static Color DeriveBackground(Color color, byte alpha, int lift) => Color.FromArgb(
            alpha,
            (byte)Math.Clamp(color.R + lift, 0, 255),
            (byte)Math.Clamp(color.G + lift, 0, 255),
            (byte)Math.Clamp(color.B + lift, 0, 255));

        private void ApplyFontScale(DependencyObject node, double scale)
        {
            if (node is Control control)
            {
                if (!_fontSizeBaselines.ContainsKey(control)) _fontSizeBaselines[control] = control.FontSize;
                control.FontSize = Math.Clamp(_fontSizeBaselines[control] * scale, 8, 30);
            }
            else if (node is TextBlock textBlock)
            {
                if (!_fontSizeBaselines.ContainsKey(textBlock)) _fontSizeBaselines[textBlock] = textBlock.FontSize;
                textBlock.FontSize = Math.Clamp(_fontSizeBaselines[textBlock] * scale, 8, 30);
            }

            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;
            for (int index = 0; index < count; index++)
                ApplyFontScale(VisualTreeHelper.GetChild(node, index), scale);
        }

        private void PickThemeColor(string? currentHex, Action<string> apply)
        {
            var color = ParseThemeColor(currentHex) ?? Colors.White;
            using var dialog = new System.Windows.Forms.ColorDialog
            {
                FullOpen = true,
                Color = System.Drawing.Color.FromArgb(color.R, color.G, color.B)
            };
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            apply($"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}");
            ApplyUserAppearance();
            if (PanelSettingsOverlay.Visibility == Visibility.Visible)
            {
                ThemeAccentButton.Background = ParseThemeColor(_accentColorHex) is Color a ? new SolidColorBrush(a) : Brushes.Transparent;
                ThemeBackgroundButton.Background = ParseThemeColor(_backgroundColorHex) is Color b ? new SolidColorBrush(b) : Brushes.Transparent;
                ThemeTextButton.Background = ParseThemeColor(_textColorHex) is Color t ? new SolidColorBrush(t) : Brushes.Transparent;
            }
        }

        private void BtnPickAccentColor_Click(object sender, RoutedEventArgs e) => PickThemeColor(_accentColorHex, value => _accentColorHex = value);
        private void BtnPickBackgroundColor_Click(object sender, RoutedEventArgs e) => PickThemeColor(_backgroundColorHex, value => _backgroundColorHex = value);
        private void BtnPickTextColor_Click(object sender, RoutedEventArgs e) => PickThemeColor(_textColorHex, value => _textColorHex = value);

        private void ThemeFontCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isUiInitialized) return;
            if (PanelPortal.Visibility == Visibility.Visible) ApplyUserAppearance();
            else ApplyVisualTheme(_activeVisualMode, animate: false);
        }

        private void ThemeFontScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUiInitialized) ApplyUserAppearance();
        }

        private void BtnResetAppearance_Click(object sender, RoutedEventArgs e)
        {
            _accentColorHex = _backgroundColorHex = _textColorHex = string.Empty;
            ThemeFontCombo.SelectedIndex = 0;
            ThemeFontScaleSlider.Value = 1;
            ApplyVisualTheme(_activeVisualMode, animate: false);
        }

        private static AppVisualMode ResolveGameVisualMode(GameType gameType) => gameType switch
        {
            GameType.Fallout4 or GameType.Fallout4VR => AppVisualMode.Fallout4,
            GameType.Fallout76 => AppVisualMode.Fallout76,
            GameType.Fallout3 => AppVisualMode.Fallout3,
            GameType.FalloutNV => AppVisualMode.FalloutNV,
            GameType.OblivionClassic => AppVisualMode.OblivionClassic,
            GameType.OblivionRemastered => AppVisualMode.OblivionRemastered,
            _ => AppVisualMode.Skyrim
        };

        private static AppVisualMode ResolveFamilyVisualMode(GameFamily family) => family switch
        {
            GameFamily.Fallout4 => AppVisualMode.Fallout4,
            GameFamily.Fallout76 => AppVisualMode.Fallout76,
            GameFamily.Fallout3 => AppVisualMode.Fallout3,
            GameFamily.FalloutNV => AppVisualMode.FalloutNV,
            GameFamily.OblivionClassic => AppVisualMode.OblivionClassic,
            GameFamily.OblivionRemastered => AppVisualMode.OblivionRemastered,
            _ => AppVisualMode.Skyrim
        };

        private Task _pluginScan = Task.CompletedTask;
        private int _pluginScanVersion;

        private void RescanCurrentGamePlugins() => _pluginScan = RescanCurrentGamePluginsAsync();

        /// <summary>Eklenti ve mod taraması arka planda yürür (çok modlu kurulumda arayüzü 1-2 sn donduruyordu).</summary>
        private async Task RescanCurrentGamePluginsAsync()
        {
            if (_currentGame == null || !_currentGame.Found || _currentGame.Profile == null)
                return;

            LoadModSourceSettings();
            var game = _currentGame;
            var profile = _currentGame.Profile;
            string[] extraFolders = _extraModFolders.ToArray();
            int version = ++_pluginScanVersion;
            _plugins.Clear();
            ModScanSummaryText.Text = FooterStatusText.Text = "Oyun ve mod dosyaları taranıyor…";
            List<DiscoveredPlugin> scanned;
            try { scanned = await Task.Run(() => PluginScanner.ScanPlugins(profile, game.InstallPath, extraFolders)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppendLog($"Dosya taraması tamamlanamadı: {ex.Message}");
                scanned = new List<DiscoveredPlugin>();
            }
            // Bu sırada başka oyuna geçildiyse ya da yeni tarama başladıysa eski sonuç yazılmaz.
            if (_isClosing || version != _pluginScanVersion || !ReferenceEquals(_currentGame, game)) return;
            // Taranan dosyaların hepsi varsayılan AÇIK; yalnızca çerçeve/çeviri modları tarayıcı tarafından kapalı bırakılır.
            if (ChkIncludeMods.IsChecked != true)
            {
                bool wasLoaded = _modSourceSettingsLoaded;
                _modSourceSettingsLoaded = false;
                ChkIncludeMods.IsChecked = true;
                if (ChkIncludeModsSettings != null) ChkIncludeModsSettings.IsChecked = true;
                _modSourceSettingsLoaded = wasLoaded;
            }
            _plugins.Clear();
            foreach (var p in scanned)
                _plugins.Add(p);
            _pluginsGamePath = game.InstallPath;

            int mo2 = _plugins.Count(p => p.SourceLabel.StartsWith("MO2", StringComparison.Ordinal));
            int vortex = _plugins.Count(p => p.SourceLabel.StartsWith("Vortex", StringComparison.Ordinal));
            int mods = _plugins.Count(IsModPlugin);
            ModScanSummaryText.Text = mods == 0
                ? "Mod eklentisi bulunamadı."
                : $"{mods} mod eklentisi bulundu (MO2: {mo2}, Vortex: {vortex}).";
            if (profile.GameType == GameType.Fallout76) await ShowOnlineModsAsync(profile, game);

            FooterStatusText.Text = _currentGame.Profile.SupportsCreationClub
                ? $"{_plugins.Count(p => !IsModPlugin(p))} oyun/DLC/Creation Club dosyası bulundu."
                : $"{_plugins.Count(p => !IsModPlugin(p))} oyun/DLC dosyası bulundu ({_currentGame.Profile.ModToolkitLabel}).";
        }

        // ---- Mod support (MO2 / Vortex / Data mods) -------------------------------------------------

        private readonly List<string> _extraModFolders = new();
        private bool _modSourceSettingsLoaded;

        private sealed class ModSourceSettings
        {
            public bool IncludeMods { get; set; }
            public List<string> ExtraFolders { get; set; } = new();
        }

        private string ModSourceSettingsPath => Path.Combine(_appDataRoot, "mod_sources.json");

        private string ModBackupRoot => System.IO.Path.Combine(_appDataRoot, "ModBackups");

        /// <summary>Mod çevirisi öncesi seçili mod eklentilerinin birebir yedeğini alır (Modları Kurtar ile geri yüklenir).</summary>
        private void BackupModPlugins(List<DiscoveredPlugin> plugins)
        {
            try
            {
                string dir = System.IO.Path.Combine(ModBackupRoot, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                System.IO.Directory.CreateDirectory(dir);
                var manifest = new List<string>();
                int i = 0;
                foreach (var p in plugins)
                {
                    if (string.IsNullOrEmpty(p.FilePath) || !System.IO.File.Exists(p.FilePath)) continue;
                    if (new System.IO.FileInfo(p.FilePath).Length > LargeModFileBytes) continue; // büyük dosya: yedeksiz doğrudan üzerine yazılır
                    string name = $"{i++:D4}_{System.IO.Path.GetFileName(p.FilePath)}";
                    System.IO.File.Copy(p.FilePath, System.IO.Path.Combine(dir, name), true);
                    manifest.Add(name + "\t" + p.FilePath);
                }
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "manifest.txt"), manifest);
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
        }

        private const long LargeModFileBytes = 200L * 1024 * 1024;

        /// <summary>
        /// Çevrilmiş mod dosyalarını modun kendi dosyalarının üzerine yazar (MO2 mod klasörü, Vortex hazırlama klasörü +
        /// Data kopyası veya Data). Her dosyanın doğrulanmış yedeği alınmadan hiçbir şey yazılmaz.
        /// </summary>
        private ModInPlaceResult ApplyModTranslationInPlace(List<DiscoveredPlugin> plugins, string outputFolder, GameProfile profile, string installPath, ModOriginalSession? originals, string narration)
        {
            var targets = ModInPlaceWriter.Plan(plugins, outputFolder, System.IO.Path.Combine(installPath, "Data"));
            if (profile.ExecutableNames.Any(e => BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsProcessRunning(System.IO.Path.GetFileNameWithoutExtension(e))))
            {
                // Oyun açıkken mod dosyaları kilitli: hepsi birlikte, oyun kapanınca yazılır.
                PendingWork.AddMods(_appDataRoot, outputFolder, ModBackupRoot, targets, profile.GameType);
                originals?.Dispose();
                var waiting = new ModInPlaceResult();
                waiting.Messages.Add("Oyun açık; mod dosyaları oyun kapanınca kendiliğinden yazılacak.");
                return waiting;
            }
            var applied = ModInPlaceWriter.Apply(targets, ModBackupRoot, profile.GameType);
            originals?.Dispose();
            BethesdaTrTranslator.Core.Automation.ModAutoTranslator.RecordManual(profile, plugins, targets, applied, _appDataRoot, narration);
            return applied;
        }

        private void BtnRestoreMods_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                bool online = _currentGame?.Profile?.GameType == GameType.Fallout76;
                if (online && BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(_currentGame!.Profile))
                {
                    MessageBox.Show("Fallout 76 açık. Oyunu kapatınca modlar geri yüklenebilir.", "Modları Kurtar", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var last = ModInPlaceWriter.LatestBackup(online ? OnlineModBackupRoot : ModBackupRoot);
                if (last == null)
                {
                    MessageBox.Show("Geri yüklenecek mod yedeği yok.", "Modları Kurtar", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                if (MessageBox.Show("Son mod yedeği (" + System.IO.Path.GetFileName(last) + ") geri yüklenecek; modların orijinal dosyaları geri konur. Devam?",
                        "Modları Kurtar", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                var r = ModInPlaceWriter.Restore(last);
                string extra = r.Messages.Count > 0 ? "\n\nDokunulmayanlar:\n" + string.Join("\n", r.Messages.Take(15)) : string.Empty;
                MessageBox.Show(r.Replaced + " mod dosyası orijinal haline döndürüldü." + extra, "Modları Kurtar", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                MessageBox.Show("Geri yükleme başarısız: " + ex.Message, "Modları Kurtar", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        private static bool IsModPlugin(DiscoveredPlugin p) =>
            p.Category == PluginCategory.Mod || !string.IsNullOrEmpty(p.SourceDirectory);

        private void LoadModSourceSettings()
        {
            if (_modSourceSettingsLoaded) return;
            _modSourceSettingsLoaded = true;
            bool workspaceOwns = _workspaceOwnsModPrefs; // oyun başına kayıt varsa global değer onu ezmez
            if (!workspaceOwns) LoadManagerPref();
            try
            {
                if (!File.Exists(ModSourceSettingsPath)) return;
                var s = JsonSerializer.Deserialize<ModSourceSettings>(File.ReadAllText(ModSourceSettingsPath));
                if (s == null) return;
                _extraModFolders.Clear();
                _extraModFolders.AddRange(s.ExtraFolders.Where(Directory.Exists));
                if (!workspaceOwns) ChkIncludeMods.IsChecked = s.IncludeMods;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        }

        private string ManagerPrefPath => Path.Combine(_appDataRoot, "manager_pref.txt");
        private bool _loadingManagerPref;
        private bool _workspaceOwnsModPrefs;
        private bool _onlyMo2; // oyunun kayıtlı seçimi yok ve modları yalnız MO2'de: genel tercih Vortex olsa da MO2 seçilir

        private void LoadManagerPref()
        {
            try
            {
                if (!File.Exists(ManagerPrefPath)) return;
                var parts = File.ReadAllText(ManagerPrefPath).Trim().Split('|');
                _loadingManagerPref = true;
                ChkAddToManager.IsChecked = parts[0] == "1";
                CmbManagerKind.SelectedIndex = _onlyMo2 || parts.Length > 1 && parts[1] == "0" ? 0 : 1;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            finally { _loadingManagerPref = false; }
        }

        private void ManagerPref_Changed(object sender, RoutedEventArgs e)
        {
            if (_loadingManagerPref || !_isUiInitialized || CmbManagerKind == null || ChkAddToManager == null) return;
            SaveWorkspaceTranslationPreferences();
            try
            {
                Directory.CreateDirectory(_appDataRoot);
                File.WriteAllText(ManagerPrefPath, (ChkAddToManager.IsChecked == true ? "1" : "0") + "|" + CmbManagerKind.SelectedIndex);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        private void SaveModSourceSettings()
        {
            try
            {
                Directory.CreateDirectory(_appDataRoot);
                var s = new ModSourceSettings { IncludeMods = ChkIncludeMods.IsChecked == true, ExtraFolders = _extraModFolders.ToList() };
                File.WriteAllText(ModSourceSettingsPath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        private void IncludeMods_Changed(object sender, RoutedEventArgs e)
        {
            if (_isUiInitialized && !_loadingWorkspacePreferences) SaveWorkspaceTranslationPreferences();
            if (!_isUiInitialized || !_modSourceSettingsLoaded) return;
            bool on = ChkIncludeMods.IsChecked == true;
            if (ChkIncludeModsSettings != null && ChkIncludeModsSettings.IsChecked != on) ChkIncludeModsSettings.IsChecked = on;
            foreach (var p in _plugins.Where(IsModPlugin)) p.Selected = on;
            PluginsGrid.Items.Refresh();
            SaveModSourceSettings();
            AppendLog(on
                ? "Mod dosyaları da çeviriye dahil edildi (modların kendi dosyalarına dokunulmaz; ayrı mod üretilir)."
                : "Mod dosyaları çeviriden çıkarıldı.");
        }

        private void IncludeModsSettings_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isUiInitialized || ChkIncludeMods == null) return;
            LoadModSourceSettings();
            bool on = ChkIncludeModsSettings.IsChecked == true;
            if (ChkIncludeMods.IsChecked != on) ChkIncludeMods.IsChecked = on; // IncludeMods_Changed kaydeder
        }

        private void ModSelectionModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ModSelectionModeCombo != null) ModSelectionStore.Manual = ModSelectionModeCombo.SelectedIndex == 1;
        }

        private void BtnModLibrary_Click(object sender, RoutedEventArgs e) =>
            PageTransition.Measure("Mod kütüphanesi", OpenModLibraryCore, AppendLog);

        private void OpenModLibraryCore()
        {
            if (_currentGame == null || !_currentGame.Found || _currentGame.Profile == null)
            {
                FooterStatusText.Text = "Önce bir oyun seçin ve bulun.";
                return;
            }
            var profile = _currentGame.Profile;
            string installPath = _currentGame.InstallPath;
            LoadModSourceSettings();
            var win = new ModLibraryWindow(profile.DisplayName, LibraryMods(profile, installPath),
                () => BtnAddModFolder_Click(this, new RoutedEventArgs()),
                profile.GameType,
                () => MissingModFinder.Find(profile, installPath,
                    ModManagerLocator.Discover(profile, installPath, _extraModFolders.ToList(), includeDisabled: true)))
            { Owner = this, InstallPath = installPath, AppDataRoot = _appDataRoot, Profile = profile, ExtraModFolders = () => PerfPanel.ExtraModFolders?.Invoke(installPath) };
            win.Show();
        }

        private Func<List<ManagedMod>> LibraryMods(GameProfile profile, string installPath)
        {
            var extra = _extraModFolders.ToList();
            return () => ModManagerLocator.Discover(profile, installPath, extra, includeDisabled: true)
                .Concat(ModManagerLocator.DiscoverDataMods(profile, installPath)).ToList();
        }

        // Oyun seçilince mod kütüphanesinin kartları arkada hazırlanır: pencere resimleriyle birlikte anında açılır.
        private void WarmModLibrary(GameDetectionResult game)
        {
            if (game.Profile is not { } profile) return;
            ModLibraryWindow.Translate ??= texts => _onlineTranslator.TranslateBatchAsync(texts);
            LoadModSourceSettings();
            _ = ModLibraryWindow.WarmAsync(profile.DisplayName, LibraryMods(profile, game.InstallPath), profile.GameType);
        }

        private void BtnAddModFolder_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = (_onlineGame ? "" : "MO2 kurulum/örnek klasörünü, ") + "Vortex hazırlama (staging) klasörünü veya mod klasörlerinin bulunduğu klasörü seçin",
                UseDescriptionForTitle = true
            };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            LoadModSourceSettings();
            if (!_extraModFolders.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
                _extraModFolders.Add(dlg.SelectedPath);
            SaveModSourceSettings();
            RescanCurrentGamePlugins();
        }

        private void RefreshBackupsList()
        {
            BackupsList.Items.Clear();
            if (_currentGame == null || !_currentGame.Found) return;

            _backups = BackupManager.ListBackups(_currentGame.InstallPath);
            foreach (var b in _backups)
            {
                BackupsList.Items.Add($"{b.BackupId}  |  {b.Files.Count} dosya  |  {b.CreatedUtc.ToLocalTime():dd.MM.yyyy HH:mm}");
            }

            RefreshSaveBackups();
        }

        private void RefreshSaveBackups()
        {
            SaveBackupsCombo.ItemsSource = null;
            if (_currentGame?.Found != true || _currentGame.Profile == null) return;
            _saveBackups = SaveSafetyService.ListBackups(_currentGame.Profile.GameType, _currentGame.InstallPath, _appDataRoot).ToList();
            SaveBackupsCombo.ItemsSource = _saveBackups;
            if (_saveBackups.Count > 0) SaveBackupsCombo.SelectedIndex = 0;
        }

        private void RefreshGlossaryGrid(string filter)
        {
            _glossaryRows.Clear();
            var items = _glossary.ExactTerms
                .Where(kv => string.IsNullOrWhiteSpace(filter) ||
                             kv.Key.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                             kv.Value.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Take(1000);

            foreach (var kv in items)
                _glossaryRows.Add(new GlossaryRow { English = kv.Key, Turkish = kv.Value });
        }

        private void BtnPlayNav_Click(object sender, RoutedEventArgs e)
        {
            NavQuick.IsChecked = true;
            BtnStartTranslation_Click(sender, e);
        }

        private void NavMods_Click(object sender, RoutedEventArgs e)
        {
            if (NavMods != null) NavMods.IsChecked = false;
            BtnModLibrary_Click(sender, e);
        }

        private void BtnOpenGlossaryFromSettings_Click(object sender, RoutedEventArgs e)
        {
            BtnCloseSettings_Click(sender, e);
            NavGlossary.IsChecked = true;
        }

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelQuick == null) return;
            PageTransition.Measure("Menü geçişi", NavSwitchCore, AppendLog);
        }

        private void NavSwitchCore()
        {

            PanelQuick.Visibility = NavQuick.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelFiles.Visibility = NavFiles.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelGlossary.Visibility = NavGlossary.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            PanelHealth.Visibility = NavHealth.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            var activePanel = NavQuick.IsChecked == true ? (FrameworkElement)PanelQuick
                : NavFiles.IsChecked == true ? PanelFiles
                : NavGlossary.IsChecked == true ? PanelGlossary : PanelHealth;
            if (NavHealth.IsChecked == true) UpdateHealthCapabilities();
            PageTransition.SlideIn(activePanel);
        }

        private void GameProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GameProfileCombo.SelectedItem is GameFamilyOption opt)
            {
                if (!_startupDetectionDone) return; // startup: game detection runs after the window is shown
                Dispatcher.BeginInvoke(new Action(() => { if (GameSwitcherPanel != null && GameSwitcherPanel.Children.Count > 0) RenderGameSwitcher(); }));
                if (_isUiInitialized && !_suppressGameThemeChange)
                {
                    ApplyVisualTheme(ResolveFamilyVisualMode(opt.Family), animate: true);
                    SetMusicMode(ResolveFamilyVisualMode(opt.Family), autoPlay: true);
                }

                if (_currentGame == null || !_currentGame.Found || _currentGame.Profile == null ||
                    GameCatalog.GetFamily(_currentGame.Profile.GameType) != opt.Family)
                {
                    var foundForFamily = _cachedPortalDetections.Count > 0 ? GameCatalog.GetProfilesForFamily(opt.Family).Select(p => _cachedPortalDetections.FirstOrDefault(r => r.Profile?.GameType == p.GameType)).FirstOrDefault(r => r != null) : (_startupDetectionDone ? null : GameDetector.AutoDetectForFamily(opt.Family));
                    if (foundForFamily != null)
                    {
                        ApplyDetectedGame(foundForFamily);
                    }
                    else
                    {
                        _currentGame = null;
                        ResetHealthView();
                        ActivatePortalWorkspace();
                        GameFoundDot.Fill = (TryFindResource("StatusRed") as Brush ?? Brushes.IndianRed);
                        GameStatusPill.Text = "Kurulu Değil";
                        GameFoundTitle.Text = $"{opt.DisplayName} bulunamadı";
                        GamePathDisplay.Text = "Bilgisayarınızda kuruluysa 'Klasör Seç' ile klasörü gösterebilirsiniz.";
                        GameEditionDisplay.Text = string.Empty;
                        _plugins.Clear();
                    }
                }
            }
        }

        private void BtnAutoDetect_Click(object sender, RoutedEventArgs e) => RunAutoDetection();

        private void BtnBrowseGameFolder_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Oyun klasörünü seçin (örn: Skyrim Special Edition, Skyrim, Fallout 4 veya Data klasörü)",
                UseDescriptionForTitle = true
            };

            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                var family = (GameProfileCombo.SelectedItem as GameFamilyOption)?.Family ?? GameFamily.Skyrim;
                var result = GameDetector.DetectFromManualFolder(dlg.SelectedPath, family);
                ApplyDetectedGame(result);
                if (!result.Found)
                {
                    MessageBox.Show(result.StatusMessage, "Oyun Bulunamadı", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void BtnRescanPlugins_Click(object sender, RoutedEventArgs e) => RescanCurrentGamePlugins();

        private void BtnSelectAllPlugins_Click(object sender, RoutedEventArgs e)
        {
            foreach (var p in _plugins) p.Selected = true;
            PluginsGrid.Items.Refresh();
        }

        private void BtnDeselectAllPlugins_Click(object sender, RoutedEventArgs e)
        {
            foreach (var p in _plugins) p.Selected = false;
            PluginsGrid.Items.Refresh();
        }

        private void TxtGlossarySearch_TextChanged(object sender, TextChangedEventArgs e) =>
            RefreshGlossaryGrid(TxtGlossarySearch.Text);

        private void BtnAddGlossaryTerm_Click(object sender, RoutedEventArgs e)
        {
            string en = TxtNewEn.Text.Trim();
            string tr = TxtNewTr.Text.Trim();
            if (string.IsNullOrWhiteSpace(en) || string.IsNullOrWhiteSpace(tr)) return;

            _glossary.AddOrUpdate(en, tr);
            _glossary.RebuildPhraseRules();
            if (!string.IsNullOrWhiteSpace(_customGlossaryPath))
            {
                var savedTerms = File.Exists(_customGlossaryPath)
                    ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_customGlossaryPath)) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                savedTerms[en] = tr;
                string tempPath = _customGlossaryPath + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(savedTerms, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tempPath, _customGlossaryPath, overwrite: true);
            }
            TxtNewEn.Clear();
            TxtNewTr.Clear();
            GlossaryPillText.Text = $"Sözlük: {_glossary.Count:N0} terim";
            RefreshGlossaryGrid(TxtGlossarySearch.Text);
            AppendLog($"Sözlüğe eklendi: {en} -> {tr}");
        }

        private void BtnScanExternalDictionary_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Türkçe sözlük dosyalarının (.json, .csv, .txt, xTranslator .xml, _English/_Turkish.STRINGS) klasörünü seçin",
                UseDescriptionForTitle = true
            };

            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                if (!string.IsNullOrWhiteSpace(_activeGameScopeRoot))
                    SaveGameWorkspaceSetting("external_glossary_path.txt", dlg.SelectedPath);
                GameFamily? family = _currentGame?.Profile == null ? null : GameCatalog.GetFamily(_currentGame.Profile.GameType);
                var report = _glossary.LoadFromDirectory(dlg.SelectedPath, family);
                GlossaryPillText.Text = $"Sözlük: {_glossary.Count:N0} terim";
                RefreshGlossaryGrid(TxtGlossarySearch.Text);
                LblGlossaryScanInfo.Text = $"{report.ExternalFilesScanned} dosya (+{report.ExternalTermsLoaded} terim)";
                AppendLog($"Dış sözlük tarandı ({dlg.SelectedPath}): {report.ExternalFilesScanned} dosya, +{report.ExternalTermsLoaded} terim.");
            }
        }

        private void BtnBrowseOutputFolder_Click(object sender, RoutedEventArgs e)
        {
            using var dlg = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Mod çıktısının kaydedileceği klasörü seçin",
                UseDescriptionForTitle = true
            };

            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                TxtOutputFolder.Text = dlg.SelectedPath;
                if (!string.IsNullOrWhiteSpace(_activeGameScopeRoot))
                    SaveGameWorkspaceSetting("output_folder.txt", dlg.SelectedPath);
            }
        }

        private void BtnRefreshBackups_Click(object sender, RoutedEventArgs e) => RefreshBackupsList();

        private void UpdateHealthCapabilities()
        {
            if (_currentGame?.Profile == null)
            {
                ResetHealthView();
                HealthCapabilitiesText.Text = "Önce desteklenen bir oyun kurulumunu seçin.";
                HealthSavePathText.Text = string.Empty;
                return;
            }

            var profile = _currentGame.Profile;
            var capabilities = GameHealthService.GetCapabilities(profile.GameType);
            if (!_currentGame.Found)
            {
                ResetHealthView();
                HealthCapabilitiesText.Text = $"{profile.DisplayName}: {capabilities.SaveFormatSupport}\nDestek: {profile.SupportStatus}\nPlugin denetimi: {(capabilities.PluginDependencyScanSupported ? "salt okunur başlık/master denetimi" : "desteklenmiyor")}.";
                HealthSavePathText.Text = $"Onarım yolu: {capabilities.RepairMethod}";
                return;
            }
            string? saves = SaveSafetyService.GetSaveDirectory(profile.GameType);
            HealthCapabilitiesText.Text = $"{profile.DisplayName}: {capabilities.SaveFormatSupport}\n" +
                $"Eksik ana dosya denetimi: {(capabilities.PluginDependencyScanSupported ? "var (yükleme sırası denetlenmez)" : "yok")}.";
            HealthSavePathText.Text = capabilities.HasServerOwnedSaves
                ? "Fallout 76: sunucu tarafı kayıtlar; yerel kurtarma yok."
                : $"Save klasörü: {saves}\nOnarım yolu: {capabilities.RepairMethod}";
            RefreshSaveBackups();
        }

        private void ResetHealthView()
        {
            _healthScanCts?.Cancel();
            HealthFindingsGrid.ItemsSource = null;
            HealthSavesGrid.ItemsSource = null;
            SaveBackupsCombo.ItemsSource = null;
            _saveBackups.Clear();
            HealthStatusText.Text = "Henüz tarama yapılmadı.";
            if (TranslationReadinessText != null) TranslationReadinessText.Text = "Henüz kontrol edilmedi.";
        }

        private async void BtnHealthQuick_Click(object sender, RoutedEventArgs e) => await RunHealthAnalysisAsync(false);
        private async void BtnHealthDeep_Click(object sender, RoutedEventArgs e) => await RunHealthAnalysisAsync(true);
        private async void BtnTranslationReadiness_Click(object sender, RoutedEventArgs e) => await RunHealthAnalysisAsync(false, evaluateTranslationReadiness: true);

        private async Task RunHealthAnalysisAsync(bool deep, bool evaluateTranslationReadiness = false)
        {
            if (_currentGame?.Found != true || _currentGame.Profile == null)
            {
                UpdateHealthCapabilities();
                if (evaluateTranslationReadiness && TranslationReadinessText != null)
                    TranslationReadinessText.Text = "HAZIR DEĞİL — Önce portalda desteklenen bir oyunu seçip kurulum klasörünü tanıtın.";
                return;
            }
            if (_healthScanRunning) return;
            _healthScanRunning = true;
            var profile = _currentGame.Profile;
            string path = _currentGame.InstallPath;
            _healthScanCts?.Dispose();
            _healthScanCts = deep ? new CancellationTokenSource() : null;
            BtnHealthCancel.Visibility = deep ? Visibility.Visible : Visibility.Collapsed;
            HealthStatusText.Text = deep ? "Derin tarama: dosyalar sırayla hash'leniyor; oyun dosyaları değiştirilmiyor…" : "Hızlı analiz çalışıyor…";
            try
            {
                var report = await Task.Run(() => GameHealthService.Analyze(profile, path, deep));
                if (deep)
                {
                    var baseline = GameHealthService.LoadInventory(profile.GameType, path, _appDataRoot);
                    var token = _healthScanCts!.Token;
                    var current = await Task.Run(() => GameHealthService.CreateInventory(profile.GameType, path, cancellationToken: token), token);
                    if (baseline == null)
                        report.Findings.Add(new HealthFinding { Severity = HealthSeverity.Information, Area = "Integrity", Message = "İlk yerel hash envanteri oluşturuldu; bu resmi/orijinal referans değildir.", Recommendation = "Sonraki taramalarda yalnızca değişiklik tespiti için kullanılır; onarım kaynağı olarak kullanılmaz." });
                    else report.Findings.AddRange(GameHealthService.CompareInventories(baseline, current));
                    GameHealthService.SaveInventory(current, _appDataRoot);
                }
                string reportPath = GameHealthService.SaveReport(report, _appDataRoot);
                HealthFindingsGrid.ItemsSource = report.Findings.Select(f => new { f.Severity, Area = f.AreaLabel, Message = f.Message + " — " + f.Recommendation }).ToArray();
                HealthStatusText.Text = $"{(deep ? "Derin" : "Hızlı")} analiz tamamlandı: {report.Findings.Count} bulgu. Kayıt: {reportPath}";
                if (evaluateTranslationReadiness) UpdateTranslationReadiness(profile, report);
                FooterStatusText.Text = HealthStatusText.Text;
            }
            catch (Exception ex)
            {
                if (ex is OperationCanceledException)
                {
                    HealthStatusText.Text = "Derin tarama kullanıcı tarafından durduruldu; mevcut dosyalara dokunulmadı.";
                    if (evaluateTranslationReadiness && TranslationReadinessText != null)
                        TranslationReadinessText.Text = "KONTROL TAMAMLANAMADI — tarama durduruldu; yama hazır sonucu verilmedi.";
                }
                else
                {
                    HealthStatusText.Text = "Analiz tamamlanamadı: " + ex.Message;
                    if (evaluateTranslationReadiness && TranslationReadinessText != null)
                        TranslationReadinessText.Text = "KONTROL TAMAMLANAMADI — " + ex.Message;
                    AppendLog("Oyun sağlık analizi başarısız: " + ex.Message);
                }
            }
            finally
            {
                _healthScanRunning = false;
                BtnHealthCancel.Visibility = Visibility.Collapsed;
                _healthScanCts?.Dispose();
                _healthScanCts = null;
            }
        }

        private void UpdateTranslationReadiness(GameProfile profile, GameHealthReport report)
        {
            if (TranslationReadinessText == null) return;
            var blockers = new List<string>();
            if (!profile.IsFullTranslationSupported)
                blockers.Add(string.IsNullOrWhiteSpace(profile.SupportStatus) || profile.SupportStatus == "Tam destek"
                    ? "Bu oyun profili tam yama üretimini desteklemiyor."
                    : profile.SupportStatus);
            blockers.AddRange(report.Findings
                .Where(f => f.Severity == HealthSeverity.Critical)
                .Select(f => $"{f.AreaLabel}: {f.Message}"));

            const string caveat = "Bu salt okunur ön kontroldür; tamamlanmış çeviri paketi veya oyunda başarıyla test edilmiş yama anlamına gelmez.";
            TranslationReadinessText.Text = blockers.Count == 0
                ? $"ÖN KONTROL: UYGUN — {profile.DisplayName} için yama üretim profili açık ve kritik kurulum engeli bulunmadı. {caveat}"
                : $"HAZIR DEĞİL — {string.Join(" ", blockers.Distinct(StringComparer.OrdinalIgnoreCase).Take(4))} {caveat}";
        }

        private void BtnHealthCancel_Click(object sender, RoutedEventArgs e) => _healthScanCts?.Cancel();

        private async void BtnHealthCrashes_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame?.Found != true || _currentGame.Profile == null) { UpdateHealthCapabilities(); return; }
            var profile = _currentGame.Profile;
            HealthStatusText.Text = "Crash kayıtları salt okunur olarak taranıyor…";
            try
            {
                var findings = await Task.Run(() => CrashDiagnosticService.Collect(profile, _currentGame.InstallPath));
                HealthFindingsGrid.ItemsSource = findings.Select(f => new { f.Severity, Area = f.AreaLabel, Message = f.Message + " — " + f.Recommendation }).ToArray();
                string scope = GameDataIsolation.GetScopeRoot(profile.GameType, _currentGame.InstallPath, _appDataRoot);
                string folder = Path.Combine(scope, "HealthReports");
                Directory.CreateDirectory(folder);
                string log = Path.Combine(folder, "crash_diagnostics_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".json");
                File.WriteAllText(log, JsonSerializer.Serialize(findings, new JsonSerializerOptions { WriteIndented = true }));
                HealthStatusText.Text = $"{findings.Count} crash bulgusu; rapor: {log}";
            }
            catch (Exception ex) { HealthStatusText.Text = "Crash taraması tamamlanamadı: " + ex.Message; }
        }

        private async void BtnSaveAnalyze_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame?.Found != true || _currentGame.Profile == null) { UpdateHealthCapabilities(); return; }
            var profile = _currentGame.Profile;
            HealthStatusText.Text = "Kayıt dosyaları inceleniyor; hiçbiri değiştirilmez…";
            try
            {
                var report = await Task.Run(() => SaveSafetyService.Analyze(profile.GameType, _currentGame.InstallPath));
                HealthSavesGrid.ItemsSource = report.Files;
                string scope = GameDataIsolation.GetScopeRoot(profile.GameType, _currentGame.InstallPath, _appDataRoot);
                string folder = Path.Combine(scope, "HealthReports");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "save_analysis_" + report.CreatedUtc.ToString("yyyyMMdd_HHmmss_fff") + ".json");
                File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
                HealthStatusText.Text = $"{report.Files.Count} kayıt/yardımcı dosya incelendi. {string.Join(" ", report.Findings)}";
                HealthSavePathText.Text = report.SaveDirectory.Length == 0 ? report.FormatLimit : $"Save klasörü: {report.SaveDirectory}\n{report.FormatLimit}";
            }
            catch (Exception ex) { HealthStatusText.Text = "Save analizi tamamlanamadı: " + ex.Message; }
        }

        private async void BtnSaveBackup_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame?.Found != true || _currentGame.Profile == null) return;
            var profile = _currentGame.Profile;
            if (GameHealthService.GetCapabilities(profile.GameType).HasServerOwnedSaves)
            {
                MessageBox.Show("Fallout 76 karakter kayıtları sunucu tarafındadır; yerel Save yedeği oluşturulmadı.", "Save Güvenliği", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (MessageBox.Show("Bulunan Save ve eşlikçi dosyaları seçili oyunun yalıtılmış uygulama alanına kopyalanacak. Orijinal kayıtlar değiştirilmeyecek. Devam edilsin mi?", "Save Yedeği", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                var backup = await Task.Run(() => SaveSafetyService.CreateBackup(profile.GameType, _currentGame.InstallPath, _appDataRoot));
                RefreshSaveBackups();
                HealthStatusText.Text = $"Save yedeği hash ile doğrulandı: {backup.BackupId} ({backup.Files.Count} dosya). Orijinaller değişmedi.";
            }
            catch (Exception ex) { HealthStatusText.Text = "Save yedeği durduruldu: " + ex.Message; }
        }

        private void BtnSaveRestore_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame?.Found != true || _currentGame.Profile == null || SaveBackupsCombo.SelectedItem is not SaveBackupManifest backup) return;
            using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Doğrulanmış Save kopyasının çıkarılacağı ayrı kurtarma klasörünü seçin.", UseDescriptionForTitle = true };
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath)) return;
            if (MessageBox.Show($"{backup.Files.Count} dosya {dialog.SelectedPath} altındaki yeni klasöre kopyalanacak. Oyun Save klasörüne yazılmayacak. Devam edilsin mi?", "Ayrı Save Kurtarma Kopyası", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try
            {
                string output = SaveSafetyService.RestoreToSeparateFolder(_currentGame.Profile.GameType, _currentGame.InstallPath, _appDataRoot, backup.BackupId, dialog.SelectedPath);
                HealthStatusText.Text = "Hash doğrulanmış ayrı Save kopyası oluşturuldu; orijinal kayıtlar değişmedi: " + output;
            }
            catch (Exception ex) { HealthStatusText.Text = "Kurtarma kopyası oluşturulmadı: " + ex.Message; }
        }

        private void BtnRepairPlan_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame?.Found != true || _currentGame.Profile == null) { UpdateHealthCapabilities(); return; }
            var profile = _currentGame.Profile;
            string plan = GameHealthService.GetCapabilities(profile.GameType).RepairMethod;
            string details = HealthFindingsGrid.Items.Count == 0 ? "Önce hızlı/derin analiz çalıştırın." : string.Join("\n", HealthFindingsGrid.Items.Cast<object>().Take(8));
            MessageBox.Show($"Önerilen resmi onarım yolu:\n{plan}\n\nSon görülen bulgular:\n{details}\n\nBu uygulama doğrulama/indirmeyi başlatmadı. Platform doğrulaması modları, Creation içeriklerini veya yerel ayarları etkileyebilir; uygulamadan önce kapsamını kontrol edin.", "Onarım Planı — Kullanıcı Onayı Gerekli", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnRestoreBackup_Click(object sender, RoutedEventArgs e)
        {
            int idx = BackupsList.SelectedIndex;
            if (idx < 0 || idx >= _backups.Count)
            {
                MessageBox.Show("Lütfen geri yüklemek istediğiniz yedeği listeden seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var selected = _backups[idx];
            if (string.Equals(selected.GameType, GameType.Fallout76.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Fallout 76'da resmi olmayan dosya geri yükleme desteklenmiyor ve engellendi.", "Fallout 76 Güvenlik Kısıtı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_currentGame?.Found != true || !string.Equals(
                Path.GetFullPath(selected.GameInstallPath).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(_currentGame.InstallPath).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Yedek bu oyun kurulumuyla eşleşmiyor; hiçbir dosya değiştirilmedi.", "Güvenlik Kontrolü", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var confirm = MessageBox.Show(
                $"{selected.BackupId} tarihli yedek oyunun Data klasörüne geri yüklenecek. Devam edilsin mi?",
                "Yedeği Geri Yükle",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm == MessageBoxResult.Yes)
            {
                try
                {
                    int restored = BackupManager.RestoreBackup(selected);
                    AppendLog($"Yedek geri yüklendi ({selected.BackupId}): {restored} doğrulanmış dosya geri alındı.");
                    MessageBox.Show($"{restored} doğrulanmış dosya geri alındı.", "Tamamlandı", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    AppendLog($"Güvenli geri yükleme durduruldu: {ex.Message}");
                    MessageBox.Show(ex.Message, "Güvenli Geri Yükleme Durduruldu", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        /// <summary>
        /// Genel ilerleme: aşama başına sabit aralık ([1] 0-10, [2] 10-85, [3] 85-100). Aşama içi yüzde bu aralığa
        /// yerleştirilir ve hiçbir zaman geri düşmez, böylece her yeni alt aşamada çubuk sıfıra dönmez.
        /// </summary>
        private static double ComputeOverallProgress(TranslationJobContext job, TranslationProgressReport rep)
        {
            string phase = rep.Phase ?? string.Empty;
            (double lo, double hi) = phase.StartsWith("[3]", StringComparison.Ordinal) ? (85.0, 100.0)
                : phase.StartsWith("[2]", StringComparison.Ordinal) ? (10.0, 85.0)
                : (0.0, 10.0);
            double within = rep.Total <= 0 ? 0 : Math.Clamp(rep.Completed / (double)rep.Total, 0, 1);
            double value = lo + (hi - lo) * within;
            if (rep.Total > 0 && rep.Completed >= rep.Total && phase.StartsWith("[3]", StringComparison.Ordinal) &&
                phase.Contains("ONAY", StringComparison.OrdinalIgnoreCase))
                value = 100;
            if (value > job.OverallPct) job.OverallPct = Math.Min(100, value);
            return job.OverallPct;
        }

        private static string FormatEta(TranslationJobContext job, double overallPct)
        {
            double elapsed = (DateTime.UtcNow - job.StartUtc).TotalSeconds;
            if (overallPct >= 99.5) return $" • Geçen {FormatDuration(elapsed)}";
            if (overallPct < 3 || elapsed < 20) return $" • Geçen {FormatDuration(elapsed)} • süre hesaplanıyor";
            double remaining = elapsed / overallPct * (100 - overallPct);
            return $" • Geçen {FormatDuration(elapsed)} • Kalan ≈ {FormatDuration(remaining)}";
        }

        private static string FormatDuration(double seconds)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
            if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours} sa {ts.Minutes} dk";
            if (ts.TotalMinutes >= 1) return $"{(int)ts.TotalMinutes} dk {ts.Seconds} sn";
            return $"{ts.Seconds} sn";
        }

        private async void BtnStartTranslation_Click(object sender, RoutedEventArgs e) => await StartTranslationAsync(ReferenceEquals(sender, BtnStartMods), null);

        private JobSettings ReadJobSettings() => new(EngineCombo.SelectedIndex, QualityProfileCombo.SelectedIndex, CharacterProfileCombo.SelectedIndex,
            LanguageStrategyCombo.SelectedIndex, ChkEngineFallback.IsChecked == true, ChkLiteraryBooks.IsChecked == true, ChkFalloutNotes.IsChecked == true,
            ChkSkipDragon.IsChecked == true, TxtOutputFolder.Text.Trim(),
            InstallModeCombo.SelectedIndex == 1 && ChkAddToManager.IsChecked == true ? (CmbManagerKind.SelectedIndex == 1 ? "Vortex" : "MO2") : string.Empty,
            _extraModFolders.ToList());

        /// <summary>Çeviriyi sıraya koyar. En fazla 3 oyun: biri çalışır, ötekiler geliş sırasıyla kendiliğinden başlar.</summary>
        private async Task StartTranslationAsync(bool modsOnly, ModFollowUp? followUp)
        {
            if (followUp == null && TargetNotReady()) return;
            if (followUp == null && (_currentGame?.Found != true || _currentGame.Profile == null))
            {
                MessageBox.Show("Önce oyunu tespit edin veya 'Klasör Seç' ile oyun klasörünü seçin.", "Oyun Seçilmedi", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (followUp == null) await Task.WhenAll(_pluginScan, _glossaryLoad); // tarama / sözlük yükleme sürüyorsa bitmesini bekle
            var game = followUp?.Game ?? _currentGame;
            if (game?.Found != true || game.Profile == null) return;
            GameProfile profile = game.Profile;
            if (profile.GameType == GameType.Fallout76 && modsOnly) { await TranslateOnlineModsAsync(profile, game.InstallPath); return; }
            string identity = GetWorkspaceIdentity(game);
            if (_translationJobs.ContainsKey(identity)) return;
            string installPathKey = Path.GetFullPath(game.InstallPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (_translationJobs.Values.Any(active => string.Equals(
                    Path.GetFullPath(active.Game.InstallPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    installPathKey, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("Bu oyunun çevirisi zaten çalışıyor ya da sırada.", "Kurulum Zaten İşleniyor", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (_translationJobCards.Count(c => !c.Done) >= MaxConcurrentGameTranslations)
            {
                MessageBox.Show("Sırada en fazla 3 oyun olabilir. Biri bitince yeni oyun ekleyebilirsin.", "Üç Oyun Sınırı", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!profile.IsFullTranslationSupported || profile.GameType == GameType.Fallout76)
            {
                string reason = profile.GameType switch
                {
                    GameType.Fallout76 => "Bethesda'nın çevrim içi güvenlik kısıtları nedeniyle Fallout 76'da yama işlemi kapalıdır.",
                    GameType.OblivionRemastered => "Bethesda Remastered için resmî mod desteği bildirmiyor; yama dışa aktarma ve kurulum engellendi.",
                    GameType.OblivionClassic => "Oblivion'a özgü kayıt/strings doğrulaması henüz tamamlanmadı; güvenlik nedeniyle yama başlatılmadı.",
                    _ => profile.SupportStatus
                };
                MessageBox.Show(reason + " Bu oyun için salt okunur tanılama kullanılabilir.", "Çeviri Güvenlik Kapısı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Oyun çevirisi ve mod çevirisi ayrı düğmelerle başlatılır.
            if (modsOnly && BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(profile))
            {
                _runningGames.Add(profile.GameType);
                _modsWhenClosed.Add(profile.GameType);
                AppendLog($"{profile.DisplayName} açık; mod çevirisi ve ses tamamlama oyun kapanınca kendiliğinden başlayacak.");
                ShowSystemNotice(ShortGameName(GameCatalog.GetFamily(profile.GameType)) + " — Mod Çevirisi", "Oyun şu an açık. Oyunu kapatınca modların çevirisi ve sesleri kendiliğinden başlar.", false, profile.GameType);
                return;
            }
            if (followUp == null && _plugins.Count > 0 && !string.Equals(_pluginsGamePath, game.InstallPath, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Oyun az önce değiştirildi; dosyalar bu oyun için yeniden taranıyor. Birkaç saniye sonra tekrar başlatın.", "Dosyalar Taranıyor", MessageBoxButton.OK, MessageBoxImage.Information);
                _ = RescanCurrentGamePluginsAsync();
                return;
            }
            var settings = followUp?.Settings ?? ReadJobSettings();
            // Oyun bitince modlara geçilecekse mod listesi şimdi alınır; o sırada ekranda başka oyun açık olabilir.
            bool modsAfterGame = !modsOnly && ChkAlsoTranslateMods.IsChecked == true;
            var plugins = followUp?.Mods ?? _plugins.ToList();
            string narrationCode = settings.Character switch { 1 => "Heroic", 2 => "Formal", 3 => "Colloquial", _ => "Neutral" };
            var renew = new HashSet<string>();
            if (modsOnly)
            {
                // Defter ve yedek klasörleri diskten okunur; pencere donmasın diye arkada. Bu sırada ikinci tıklama işi iki kez başlatmaz.
                if (!_preparingJobs.Add(identity)) return;
                try
                {
                    var mods = plugins.Where(IsModPlugin).ToList();
                    renew = await Task.Run(() => BethesdaTrTranslator.Core.Automation.ModAutoTranslator.OutdatedOwnTranslations(profile, mods, _appDataRoot, narrationCode));
                }
                finally { _preparingJobs.Remove(identity); }
                if (_translationJobs.ContainsKey(identity) || !CanUpdateWindow) return;
            }
            var selectedPlugins = plugins.Where(p => (p.Selected || renew.Contains(p.FilePath)) && IsModPlugin(p) == modsOnly && (!modsOnly || ModSelectionStore.Allows(p.FilePath, p.SourceDirectory))).ToList();
            foreach (var p in selectedPlugins) p.Selected = true;
            if (selectedPlugins.Count == 0)
            {
                if (modsOnly) _voicesDue = true;
                if (followUp != null) return;
                MessageBox.Show(modsOnly ? "Çevrilecek seçili mod eklentisi yok. Mod Kütüphanesi'nden mod klasörü ekleyin." : "Çevrilecek en az bir oyun eklentisi seçin.", "Seçim Yok", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }


            if (false && !modsOnly)
            {
                var directInstallConfirmation = MessageBox.Show(
                    "Bu seçenek, çeviri tamamlandıktan sonra doğrulanmış yedek alıp seçilen oyun Data dosyalarına yazabilir. Bu işlem mevcut oyun kurulumunu değiştirir. Devam edilsin mi?",
                    "Doğrudan Oyun Kurulumu Onayı",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (directInstallConfirmation != MessageBoxResult.Yes) return;
            }

            GameFamily family = GameCatalog.GetFamily(profile.GameType);
            var job = new TranslationJobContext
            {
                Identity = identity,
                Game = game,
                Plugins = selectedPlugins,
                ActivityLogPath = Path.Combine(identity, "activity.log"),
                Card = new TranslationJobCard { GameName = ShortGameName(family) + (modsOnly ? " — Mod Çevirisi" : ""), Phase = "Hazırlanıyor", Detail = "Sözlük ve çeviri belleği açılıyor…" }
            };
            // Sözlük kopyası ve çeviri belleği arkada hazırlanır; terimler burada alınır ki sonraki değişiklik karışmasın.
            var terms = (followUp?.Glossary ?? _glossary).ExactTerms.ToArray();
            _cacheDatabases.TryGetValue(identity, out var openCache);
            _translationJobs.Add(identity, job);
            ShowJobCard(job.Card);
            UpdateTranslationControlAvailability();

            // All screen settings come from the snapshot. The user may switch profiles while this job runs.
            int engineIndex = settings.Engine;
            int qualityIndex = settings.Quality;
            int characterIndex = settings.Character;
            int installIndex = 1; // "OYUNU ÇEVİR" oyuna (yedekli) kurar; yalnızca mod çevirisi ayrı çıktı üretir.
            // Metni .esm/.esp içinde taşıyan oyunlar (Fallout 3 / New Vegas / Oblivion) doğrudan oyuna kurulamaz:
            // ana oyun dosyalarına dokunmamak için yalıtılmış mod çıktısı (+ZIP, Vortex/MO2) üretilir.
            if (profile.GameType is GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic)
                installIndex = 0;
            int languageIndex = settings.Language;
            bool useFallback = settings.Fallback;
            bool literaryBooks = settings.Literary;
            bool falloutNotes = settings.Notes;
            bool patchFont = true; // Türkçe harf (İıŞşĞğ) yamalı fontlar her zaman kurulur: kutucuk/soru işareti çıkmasın.
            bool skipDragonLanguage = settings.SkipDragon;
            string outputDirectory = settings.Output;
            string addToManager = settings.Manager;
            if (modsOnly)
            {
                // Mod çevirisi: çıktı her seferinde boş, ayrı bir klasöre üretilir; sonra yedek alınarak modların kendi
                // dosyalarının üzerine yazılır. Ayrı çıktı modu yöneticiye eklenmez (aynı eklenti iki kez olmasın).
                outputDirectory = Path.Combine(_appDataRoot, "ModTranslations", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                addToManager = string.Empty;
                installIndex = 0;
            }

            try
            {
                // Pencere takılırsa süresi ve adımı ui_donma.log'a yazılır (çeviri başlarken 3-5 sn donma).
                using var stallWatch = new UiStallWatch(Dispatcher, Path.Combine(_appDataRoot, "ui_donma.log"), () => job.Card.Phase);
                job.Glossary = await Task.Run(() => CloneGlossary(terms, family));
                job.Cache = openCache ?? await Task.Run(() => new TranslationCacheDb(Path.Combine(identity, "translation_cache.db")));
                if (openCache == null)
                {
                    // Bellek açılırken kullanıcı bu oyuna geçtiyse aynı dosya zaten açılmıştır; o kullanılır.
                    if (_cacheDatabases.TryGetValue(identity, out var opened)) { job.Cache.Dispose(); job.Cache = opened; }
                    else _cacheDatabases[identity] = job.Cache;
                    if (!string.IsNullOrWhiteSpace(job.Cache.RecoveryWarning)) AppendLog(job.Cache.RecoveryWarning);
                }
                job.Cancellation.Token.ThrowIfCancellationRequested();
                if (_gameTurns.IsBusy)
                {
                    job.Card.Phase = "Sırada";
                    job.Card.Detail = "Önceki oyun bitince kendiliğinden başlar.";
                    AppendTranslationJobLog(job, "Sıraya alındı; önceki oyunun çevirisi bitince kendiliğinden başlayacak.");
                    UpdatePortalTranslationStrip();
                    UpdateTranslationControlAvailability();
                }
                job.Turn = await _gameTurns.EnterAsync(job.Cancellation.Token);
                // Sırada beklerken oyun açılmış olabilir: açık oyunun dosyasına dokunulmaz.
                if (BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(profile))
                {
                    job.Failed = true;
                    if (modsOnly) { _runningGames.Add(profile.GameType); _modsWhenClosed.Add(profile.GameType); }
                    string open = modsOnly ? "Oyun açık. Oyunu kapatınca modların çevirisi kendiliğinden başlar." : "Oyun açık olduğu için çeviri başlamadı. Oyunu kapatıp yeniden başlat.";
                    AppendTranslationJobLog(job, open);
                    ShowSystemNotice(job.Card.GameName + " — çeviri başlamadı", open, !modsOnly, profile.GameType);
                    return;
                }
                job.StartUtc = DateTime.UtcNow; // kalan süre sırada beklenen zamanı saymaz
                job.Card.Phase = "Ön sağlık kontrolü";
                job.Card.Detail = "Oyun dosyaları salt okunur denetleniyor…";
                await _guardTask; // yama koruması çeviri sürerken dosyalara dokunmaz
                var preflight = await Task.Run(() => GameHealthService.Analyze(profile, game.InstallPath, deep: false), job.Cancellation.Token);
                job.Cancellation.Token.ThrowIfCancellationRequested();
                string preflightPath = GameHealthService.SaveReport(preflight, _appDataRoot);
                var criticalFindings = preflight.Findings.Where(f => f.Severity == HealthSeverity.Critical).ToList();
                if (criticalFindings.Count > 0)
                {
                    string criticalSummary = string.Join("\n", criticalFindings.Select(f => "• " + f.Message));
                    job.Failed = true;
                    job.Turn?.Dispose(); // pencere açık kalsa da sıradaki oyun başlar
                    MessageBox.Show($"Yama öncesi sağlık kontrolü kritik sorun buldu; çeviri/kurulum başlatılmadı.\n\n{criticalSummary}\n\nRapor: {preflightPath}", "Yama Güvenlik Kapısı", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                job.Card.Phase = "Bağlantı kontrolü";
                job.Card.Detail = "Çeviri motoru bağlantısı denetleniyor…";
                _isInternetAvailable = await _onlineTranslator.CheckInternetAsync();
                job.Cancellation.Token.ThrowIfCancellationRequested();
                if (!_isInternetAvailable)
                {
                    job.Failed = true;
                    job.Turn?.Dispose(); // pencere açık kalsa da sıradaki oyun başlar
                    MessageBox.Show("İnternet bağlantısı bulunamadı! Bu program internetsiz çeviri yapmaz. Lütfen internet bağlantınızı kontrol edin.", "İnternet Gerekli", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                if (!modsOnly && profile.GameType is GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic)
                {
                    // Kaynak hep orijinal İngilizce olsun: önceki kurulumun Türkçe dosyası kaynak alınırsa İngilizce kalanlar atlanır.
                    var (restored, fromBackup) = await Task.Run(() => PluginGameInstaller.RestoreEnglishOriginals(game.InstallPath, _appDataRoot,
                        m => Dispatcher.BeginInvoke(() => AppendLog(m))));
                    if (restored > 0) AppendLog($"Çeviri kaynağı orijinal İngilizce dosyalara döndürüldü ({restored} dosya, yedek: {fromBackup}).");
                    try
                    {
                        var esms = Directory.EnumerateFiles(Path.Combine(game.InstallPath, "Data"), "*.esm").Select(Path.GetFileName).OfType<string>();
                        var off = PluginActivationChecker.FindInactiveTranslatedPlugins(profile.GameType, game.InstallPath, esms);
                        if (off.Count > 0) AppendLog($"UYARI: Şu DLC/eklentiler oyunda kapalı, Türkçesi görünmez — Vortex/MO2'den etkinleştirin: {string.Join(", ", off)}");
                    }
                    catch (IOException) { }
                }

                if (string.Equals(identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase))
                {
                    BtnRetryMissing.Visibility = Visibility.Collapsed;
                    var look = ResolveGameVisualMode(profile.GameType);
                    if (_activeVisualMode != look) ApplyVisualTheme(look, animate: true); // aynı görünüm yeniden kurulmaz; pencereyi bekletir
                    AuditSummaryText.Text = string.Empty;
                    AuditSummaryText.Visibility = Visibility.Collapsed;
                }

                var engineMode = engineIndex switch
                {
                    1 => TranslationEngineMode.DeepLAndHybrid,
                    2 => TranslationEngineMode.BingOnly,
                    3 => TranslationEngineMode.GoogleOnly,
                    4 => TranslationEngineMode.LingvaAndMyMemory,
                    5 => TranslationEngineMode.DeepLOnly,
                    6 => TranslationEngineMode.GoogleCloudOnly,
                    7 => TranslationEngineMode.AzureTranslatorOnly,
                    _ => TranslationEngineMode.AutoMultiEngine
                };
                var qualityProfile = (TranslationQualityProfile)Math.Clamp(qualityIndex, 0, 4);
                int maxConcurrency = qualityProfile switch
                {
                    TranslationQualityProfile.Fast => 8,
                    TranslationQualityProfile.Professional => 4,
                    TranslationQualityProfile.UltraQuality => 3,
                    TranslationQualityProfile.SmartAutomatic => 6,
                    _ => 8
                };
                // Parça sayısı bilgisayara göre: işlemci çekirdeğinin yarısı (2–8); kaliteli profilde yarısı.
                int cpuChunks = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
                int chunkCount = qualityProfile == TranslationQualityProfile.UltraQuality ? Math.Max(2, cpuChunks / 2) : cpuChunks;
                var installMode = installIndex switch
                {
                    0 => InstallMode.ModManager,
                    _ => InstallMode.DirectInstall
                };
                var options = new TranslationOptions
                {
                    InstallMode = installMode,
                    LanguageStrategy = languageIndex == 1 ? LanguageDeploymentStrategy.AddTurkishLanguage : LanguageDeploymentStrategy.ReplaceEnglishFiles,
                    EngineMode = engineMode,
                    TargetGameFamily = family,
                    CharacterProfile = characterIndex switch { 1 => "Heroic", 2 => "Formal", 3 => "Colloquial", _ => "Neutral" },
                    LiteraryBookTranslation = TranslationContextProfile.IsLiteraryBookSupported(family) && literaryBooks,
                    FalloutNoteTranslation = TranslationContextProfile.IsFalloutNoteSupported(family) && falloutNotes,
                    ApplicationLanguageCode = _userSettings.ApplicationLanguageCode,
                    TargetLanguageCode = _userSettings.TargetLanguageCode,
                    DeepLApiKey = _userSettings.DeepLApiKey,
                    GoogleCloudApiKey = _userSettings.GoogleCloudApiKey,
                    AzureTranslatorApiKey = _userSettings.AzureTranslatorApiKey,
                    AzureTranslatorRegion = _userSettings.AzureTranslatorRegion,
                    QualityProfile = qualityProfile,
                    AllowAutomaticFallback = useFallback,
                    OutputDirectory = outputDirectory,
                    AddToManager = addToManager,
                    ModName = GetModNameForProfile(profile.GameType),
                    CreateZipArchive = true,
                    PatchTurkishFontGlyphs = patchFont,
                    UseInstalledGameTexts = modsOnly,
                    SkipSkyrimDragonLanguage = family == GameFamily.Skyrim && skipDragonLanguage,
                    CreateBackupBeforeDirectInstall = true,
                    BackupSavesBeforeDirectInstall = true,
                    ForceUtf8 = false,
                    ChunkCount = chunkCount,
                    MaxConcurrency = maxConcurrency
                };

                if (Directory.Exists(identity))
                    File.WriteAllText(Path.Combine(identity, "output_folder.txt"), outputDirectory);
                job.Card.Phase = "Çeviri başlıyor";
                job.Card.Detail = "Dosyalar taranıyor…";

                var progress = new CoalescingProgress<TranslationProgressReport>(Dispatcher, rep =>
                {
                    if (!CanUpdateWindow) return;
                    job.Card.Phase = rep.Phase;
                    job.Card.Detail = rep.Message;
                    double overall = ComputeOverallProgress(job, rep);
                    job.Card.Percentage = overall;
                    UpdatePortalTranslationStrip();
                    DateTime now = DateTime.UtcNow;
                    bool phaseChanged = !string.Equals(job.LastLoggedPhase, rep.Phase, StringComparison.Ordinal);
                    bool updateWorkspace = string.Equals(identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase);
                    if (!phaseChanged && (now - job.LastUiProgressUtc).TotalMilliseconds < 200 && rep.Completed < rep.Total)
                        return;

                    job.LastUiProgressUtc = now;
                    if (updateWorkspace)
                    {
                        MonitorPhaseText.Text = job.Card.GameName + " — " + GetFriendlyProgressLabel(rep.Phase);
                        MonitorDetailText.Text = GetFriendlyProgressLabel(rep.Message);
                        MonitorProgress.Value = overall;
                        MonitorPercentText.Text = $"%{overall:0.0}{FormatEta(job, overall)}";
                        FooterStatusText.Text = $"{GetFriendlyProgressLabel(rep.Phase)}: {GetFriendlyProgressLabel(rep.Message)}";
                        FooterProgressText.Text = rep.Total > 0 ? $"{rep.Completed}/{rep.Total}" : string.Empty;
                        UpdateStageBadges(rep.Phase);
                    }
                    if (phaseChanged || rep.Completed >= rep.Total)
                    {
                        job.LastLoggedPhase = rep.Phase;
                        AppendTranslationJobLog(job, $"[{rep.Phase}] {rep.Message}");
                    }
                }, (rep, prev) => prev == null
                    || !string.Equals(prev.Phase, rep.Phase, StringComparison.Ordinal)
                    || (rep.Total > 0 && rep.Completed >= rep.Total));

                var pipeline = new TranslationPipeline(job.Glossary, job.Cache, _onlineTranslator);
                // Yeniden çevrilen modun kaynağı kendi orijinali olsun; yazılmayan dosyaya eski Türkçesi geri konur.
                using var modOriginals = modsOnly
                    ? await Task.Run(() => ModOriginalSession.Begin(job.Plugins, Path.Combine(game.InstallPath, "Data"), ModBackupRoot))
                    : null;
                if (modOriginals?.Count > 0) AppendTranslationJobLog(job, $"{modOriginals.Count} mod dosyası orijinalinden yeniden çevriliyor.");
                var runTask = Task.Run(() => pipeline.RunAsync(
                    profile, game.InstallPath, job.Plugins, options, progress, job.Cancellation.Token));
                job.PipelineTask = runTask;
                // Çeviri sürerken oyun/bilgisayar kasmasın: işlem önceliği düşürülür, bitince eski haline döner.
                System.Diagnostics.Process? self = null;
                try { self = System.Diagnostics.Process.GetCurrentProcess(); self.PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch { }
                // Bütün işlemci çeviriyle doluyken de pencere tıklamaya cevap versin.
                Thread.CurrentThread.Priority = ThreadPriority.AboveNormal;
                try { var result0 = await runTask; }
                catch { }
                finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; try { if (self != null) self.PriorityClass = System.Diagnostics.ProcessPriorityClass.Normal; } catch { } }
                var result = await runTask;
                job.Cancellation.Token.ThrowIfCancellationRequested();
                PluginInstallResult? pluginInstall = null;
                if (!modsOnly && profile.GameType is GameType.Fallout3 or GameType.FalloutNV or GameType.OblivionClassic &&
                    !string.IsNullOrEmpty(result.Deployment.OutputFolder) && result.Audit.IsZeroErrorComplete)
                {
                    // Yasal uyarı + jenerik (Data\Credits*.txt): komutlara dokunmadan unvan/yasal metin çevrilir.
                    foreach (string cf in new[] { "Credits.txt", "CreditsWacky.txt" })
                    {
                        string src = Path.Combine(game.InstallPath, "Data", cf);
                        if (profile.GameType == GameType.OblivionClassic || !File.Exists(src)) continue;
                        try
                        {
                            job.Card.Phase = "Jenerik ve yasal metin"; job.Card.Detail = cf + " çevriliyor…";
                            var (changed, lines) = await CreditsFileTranslator.TranslateAsync(src,
                                async batch => await _onlineTranslator.TranslateBatchAsync(batch, job.Cancellation.Token), job.Cancellation.Token);
                            if (changed > 0)
                            {
                                CreditsFileTranslator.Save(Path.Combine(result.Deployment.OutputFolder!, cf), lines);
                                AppendTranslationJobLog(job, $"{cf}: {changed} satır Türkçeleştirildi.");
                            }
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            AppendTranslationJobLog(job, $"{cf} çevrilemedi: {ex.Message}");
                        }
                    }
                    string[] procs = profile.GameType == GameType.Fallout3 ? new[] { "Fallout3" } : profile.GameType == GameType.FalloutNV ? new[] { "FalloutNV" } : new[] { "Oblivion" };
                    if (procs.Any(p => System.Diagnostics.Process.GetProcessesByName(p).Length > 0))
                    {
                        PendingWork.AddPlugins(_appDataRoot, result.Deployment.OutputFolder!, game.InstallPath, profile.GameType);
                        pluginInstall = new PluginInstallResult { Error = "Oyun açık; kapanınca yama kendiliğinden kurulacak." };
                    }
                    else
                        pluginInstall = await Task.Run(() => PluginGameInstaller.Install(result.Deployment.OutputFolder!, game.InstallPath, _appDataRoot,
                            m => AppendTranslationJobLog(job, m), profile.GameType));
                    if (pluginInstall.Success)
                    {
                        PendingWork.Cancel(_appDataRoot, "plugins", game.InstallPath);
                        // Menü dosyalarına ve resimlere gömülü yazılar eklentilerle birlikte Türkçeleşsin.
                        try { await Task.Run(() => BethesdaTrTranslator.Core.Automation.GamebryoMenuLocalizer.Run(profile, game.InstallPath, _appDataRoot, m => AppendTranslationJobLog(job, m))); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                        { AppendTranslationJobLog(job, $"Menü resimleri Türkçeleştirilemedi: {ex.Message}"); }
                    }
                    AppendTranslationJobLog(job, pluginInstall.Success
                        ? $"Oyuna kuruldu: {pluginInstall.Copied} dosya. Yedek: {pluginInstall.BackupDirectory}"
                        : $"OYUNA KURULAMADI: {pluginInstall.Error}");
                }
                ModInPlaceResult? modInPlace = null;
                int modVoices = 0;
                if (modsOnly && !string.IsNullOrEmpty(result.Deployment.OutputFolder))
                {
                    var inPlace = await Task.Run(() => ApplyModTranslationInPlace(selectedPlugins, result.Deployment.OutputFolder, profile, game.InstallPath, modOriginals, options.CharacterProfile));
                    modInPlace = inPlace;
                    AppendTranslationJobLog(job, $"Mod dosyalarına Türkçe yazıldı: {inPlace.Replaced} dosya değişti, {inPlace.Created} yeni çeviri dosyası, {inPlace.Skipped} atlandı. Orijinaller yedeklendi: {inPlace.BackupDirectory} (\"Modları Kurtar\" ile geri alınır).");
                    foreach (string m in inPlace.Messages.Take(30)) AppendTranslationJobLog(job, "  atlandı: " + m);
                    // Yapay ses üretimi dakikalar sürebilir; çeviri sonucu onu beklemez, sesler arka planda eklenir.
                    if (!_voiceTask.IsCompleted || new BethesdaTrTranslator.Core.Voice.VoiceSynthesizer(_appDataRoot).IsInstalled) _voicesDue = true;
                    else modVoices = await CompleteVoicesAsync(profile, game.InstallPath, settings.ExtraModFolders);
                }
                try
                {
                    var cov = result.Coverage.Total;
                    string coveragePath = TranslationCoverageReport.Save(result.Coverage, _appDataRoot, profile.DisplayName);
                    AppendTranslationJobLog(job,
                        $"Kapsam raporu: çevrilebilir {cov.TranslatableTotal:N0} satırın %{cov.TranslatableCoveragePercent:0.##}'i Türkçe/onaylı " +
                        $"(çevrildi {cov.Translated:N0}, değişmeden onaylı {cov.VerifiedUnchanged:N0}, korunan karakter adı {cov.ProtectedCharacterNames:N0}, " +
                        $"teknik atlanan {cov.SkippedTechnical:N0}, Nida/yabancı {cov.SkippedDragonOrNonEnglish:N0}, etiket hatası {cov.BrokenTag:N0}, hata {cov.Failed:N0}); {coveragePath}");
                }
                catch (Exception coverageEx) when (coverageEx is IOException or UnauthorizedAccessException)
                {
                    AppendTranslationJobLog(job, $"Kapsam raporu kaydedilemedi: {coverageEx.Message}");
                }
                var postflight = await Task.Run(() => GameHealthService.Analyze(profile, game.InstallPath, deep: false));
                string postflightPath = GameHealthService.SaveReport(postflight, _appDataRoot);
                AppendTranslationJobLog(job, $"Yama sonrası salt okunur sağlık kontrolü: {postflight.Findings.Count} bulgu; {postflightPath}");
                bool postflightHasCritical = postflight.Findings.Any(f => f.Severity == HealthSeverity.Critical);
                string rollbackMessage = string.Empty;
                if (postflightHasCritical && result.Deployment.Mode == InstallMode.DirectInstall)
                {
                    var rollback = BackupManager.UninstallTurkishPatchDetailed(game.InstallPath);
                    rollbackMessage = string.IsNullOrWhiteSpace(rollback.Error)
                        ? $" Kritik sağlık bulgusu sonrası yalnızca hash eşleşen Translator dosyaları geri alındı ({rollback.Actions} işlem)."
                        : $" Kritik bulgu sonrası otomatik geri alma güvenlik nedeniyle durdu: {rollback.Error}";
                    AppendTranslationJobLog(job, rollbackMessage);
                }

                bool isCurrentJob = string.Equals(identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase);
                if (isCurrentJob)
                {
                    _unresolvedByWorkspace[identity] = result.Metrics.UnresolvedLines;
                    _lastUnresolvedLineCount = result.Metrics.UnresolvedLines;
                    if (_lastUnresolvedLineCount > 0)
                    {
                        BtnRetryMissing.Content = result.UnresolvedDialogueCount > 0
                            ? $"Sadece Eksik Satırları Tekrar Dene ({_lastUnresolvedLineCount:N0}; diyalog {result.UnresolvedDialogueCount:N0})"
                            : $"Sadece Eksik Satırları Tekrar Dene ({_lastUnresolvedLineCount:N0})";
                        BtnRetryMissing.Visibility = Visibility.Visible;
                    }
                    PluginsGrid.Items.Refresh();
                    RefreshBackupsList();
                }
                else
                    _unresolvedByWorkspace[identity] = result.Metrics.UnresolvedLines;

                var audit = result.Audit;
                var analysis = result.Analysis;
                var gameTest = result.GameTest;
                string fontMsg = result.Deployment.FontReport?.Message ?? "Font yaması kapalı";
                string deployMsg = modInPlace != null && modInPlace.Replaced + modInPlace.Created > 0
                    ? "Modlar Türkçeleştirildi."
                    : result.Deployment.Mode == InstallMode.DirectInstall
                    ?$"Oyuna Kuruldu (Doğrulanmış yedek: {result.Deployment.BackupCreated?.BackupId} | Geri alma: uygulama içinden)"
                    : BuildModDeploySummary(result.Deployment);
                string statsPart = string.IsNullOrWhiteSpace(audit.EngineStatsSummary) ? "" : $" | Motor: {audit.EngineStatsSummary}";
                bool translationApproved = audit.IsZeroErrorComplete;
                bool runApproved = translationApproved && gameTest.Passed && !postflightHasCritical;
                string outcome = runApproved
                    ? audit.KeptOriginalCount > 0
                        ? $"✔ YAMA TÜRKÇELEŞTİRİLDİ ({audit.KeptOriginalCount:N0} satır orijinal bırakıldı, ayrıntı günlükte)"
                        : "✔ YAMA TÜRKÇELEŞTİRİLDİ (%100)"
                    : translationApproved
                        ? postflightHasCritical ? "⚠ YAMA SONRASI KRİTİK SAĞLIK BULGUSU — TAMAMLANDI SAYILMADI" : "⚠ ÇEVİRİLER DENETİMDEN GEÇTİ; UYARI VAR"
                        : $"⚠ YAMA TAMAMLANMADI ({audit.TagErrors + audit.EmptyErrors + audit.UntranslatedRemaining:N0} eksik/şüpheli satır)";
                var dep = result.Deployment;
                bool notInstalled = dep.Mode != InstallMode.DirectInstall && !dep.InstalledToMo2 && !dep.InstalledToVortex && pluginInstall?.Success != true && modInPlace == null;
                if (modInPlace != null)
                    outcome = (modInPlace.Replaced + modInPlace.Created > 0
                        ? $"✔ MODLAR TÜRKÇELEŞTİRİLDİ — {modInPlace.Replaced + modInPlace.Created} dosya oyundaki modlara yazıldı."
                        : "✔ MODLAR ZATEN TÜRKÇE — değişen dosya yok.") + (modVoices > 0 ? $" {modVoices} eksik ses eklendi." : string.Empty) + "\n" + outcome;
                if (pluginInstall?.Success == true)
                    outcome = $"✔ OYUNA KURULDU — {pluginInstall.Copied} dosya Data klasörüne yazıldı; orijinaller yedekte: {pluginInstall.BackupDirectory} " +
                              $"(geri almak için içindeki Aether_Geri_Al.bat). Oyunu açıp gerçekten Türkçe olduğunu kontrol edin; bu program oyunu başlatmadı.\n" + outcome;
                else if (pluginInstall != null)
                    outcome = $"❗ OYUNA KURULAMADI: {pluginInstall.Error} Oyun hâlâ İngilizce.\n" + outcome;
                if (notInstalled)
                    outcome = "❗ OYUNA KURULMADI — oyun bu dosyaları görmez. Oyunda görmek için Kurulum yönetiminden " +
                              "\"Oyun dosyasına kur\" seçip tekrar Başlat'a basın (önbellekten birkaç dakikada biter, önce yedek alınır) " +
                              "ya da çıktı klasörünü MO2/Vortex ile kurun.\n" + outcome;
                string summary =
                    $"{outcome} | Çevrilen/Sözlük: {analysis.ToTranslateCount + analysis.GlossaryReadyCount:N0} | " +
                    $"Atlanan (Gereksiz/Nida/Kod): {analysis.SkippedDragonCount + analysis.SkippedTechnicalCount:N0} | Onarılan: {audit.RepairedCount} | " +
                    $"Hata: {audit.TagErrors + audit.EmptyErrors + audit.UntranslatedRemaining}\n" +
                    $"{gameTest.Summary} | {fontMsg} | {deployMsg}{rollbackMessage}{statsPart}";
                AppendTranslationJobLog(job, summary.Replace(Environment.NewLine, " "));

                job.Card.Phase = runApproved ? "Tamamlandı" : "Doğrulama uyarısı";
                int leftLines = audit.TagErrors + audit.EmptyErrors + audit.UntranslatedRemaining;
                string plainReason = postflightHasCritical ? "Kurulumdan sonra oyunun dosyalarında ciddi bir sorun bulundu."
                    : !translationApproved ? $"{leftLines:N0} satır Türkçeye çevrilemedi ya da hatalı çıktı. \"Eksik satırları tekrar dene\" ile sürdürebilirsin."
                    : "Bütün satırlar çevrildi, kalan satır 0; ama dosya denetimi takıldı: " + gameTest.Summary.Replace("Dosya uyumluluk kontrolü başarısız: ", string.Empty);
                if (!runApproved) AppendTranslationJobLog(job, "Neden tamamlanmadı: " + plainReason);
                job.Card.Detail = runApproved ? "Paket ve oyun denetimi tamamlandı." : plainReason;
                job.Card.Percentage = 100;
                UpdatePortalTranslationStrip();
                if (isCurrentJob)
                {
                    AuditSummaryText.Text = summary;
                    AuditSummaryText.Visibility = Visibility.Visible;
                    MonitorProgress.Value = audit.TotalEntries <= 0 ? 0 : Math.Clamp(audit.VerifiedZeroError * 100.0 / audit.TotalEntries, 0, 100);
                    MonitorPercentText.Text = $"Doğrulanan {audit.VerifiedZeroError:N0}/{audit.TotalEntries:N0}";
                    MonitorPhaseText.Text = runApproved
                        ? "✔ Çeviri denetimi ve paket dosyası doğrulaması tamamlandı; oyun başlatılmadı"
                        : translationApproved
                            ? postflightHasCritical ? "Yama tamamlandı sayılmadı: kritik sağlık bulgusu oluştu" : "Çeviri denetimi tamamlandı; doğrulama uyarısı var"
                            : $"Tamamlanmadı: {audit.TagErrors + audit.EmptyErrors + audit.UntranslatedRemaining:N0} eksik/şüpheli satır";
                    // Başarılı / "oyuna kurulmadı" bilgi pencereleri gösterilmez (özet panelde ve günlükte kalır).
                    // Sonuç Windows bildirimi olarak gösterilir (açılır pencere yok).
                }
                // Hangi oyunun sayfası açık olursa olsun, biten her işlem kendi bildirimini ve müziğini alır.
                NotificationService.QueueCompletionSound(profile.GameType, _musicService.Volume);
                if (runApproved && !notInstalled) CelebrateTranslation();
                ShowSystemNotice(job.Card.GameName + " — " + (modInPlace != null && runApproved ? "modlar Türkçe" : notInstalled ? "Türkçe yama oyuna kurulmadı" : runApproved ? "Türkçe yama hazır" : "Türkçe yama tamamlanmadı"), !runApproved ? plainReason : summary.Length > 240 ? summary.Substring(0, 240) + "…" : summary, !runApproved, profile.GameType);
            }
            catch (OperationCanceledException)
            {
                HandleUserCancellation(job);
            }
            catch (Exception ex)
            {
                if (job.Cancellation.IsCancellationRequested || ex is TaskCanceledException || ex.InnerException is OperationCanceledException)
                    HandleUserCancellation(job);
                else
                {
                    job.Failed = true;
                    job.Turn?.Dispose(); // hata penceresi açık kalsa da sıradaki oyun başlar
                    AppendTranslationJobLog(job, $"HATA: {ex.Message}");
                    ShowSystemNotice(job.Card.GameName + " — çeviri durdu", ex.Message, true, profile.GameType);
                    if (string.Equals(identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase) && PanelWorkspace.Visibility == Visibility.Visible)
                        MessageBox.Show(ex.Message, "İşlem Hatası", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                // "Oyun + modlar birlikte": oyun çevirisi başarıyla bitince mod çevirisi otomatik başlar.
                bool chainMods = modsAfterGame && !job.Failed && !_isClosing
                                 && !job.Cancellation.IsCancellationRequested;
                _translationJobs.Remove(identity);
                job.Turn?.Dispose(); // sıradaki oyun başlar
                // Yeni kurulan metinlerin düzeltmesi 10 dakikalık turu beklemez; yoksa hemen açılan oyunda İngilizce satır kalıyordu.
                if (_translationJobs.Count == 0 && !_autoModRunning && !_isClosing) _autoModTask = RunAutoModsAsync();
                FinishJobCard(job.Card);
                job.Cancellation.Dispose();
                job.Completion.TrySetResult();
                UpdateTranslationControlAvailability();
                if (chainMods)
                {
                    AppendTranslationJobLog(job, "Oyun çevirisi bitti; modların çevirisi otomatik başlatılıyor.");
                    _ = Dispatcher.BeginInvoke(new Action(() => _ = StartTranslationAsync(true, new ModFollowUp(game, plugins, job.Glossary, settings))));
                }
            }
        }

        private static TurkishGlossary CloneGlossary(TurkishGlossary source, GameFamily family) => CloneGlossary(source.ExactTerms, family);

        private static TurkishGlossary CloneGlossary(IEnumerable<KeyValuePair<string, string>> terms, GameFamily family)
        {
            var snapshot = new TurkishGlossary();
            snapshot.LoadEmbeddedForFamily(family);
            foreach (var term in terms)
                snapshot.AddOrUpdate(term.Key, term.Value);
            snapshot.RebuildPhraseRules();
            return snapshot;
        }

        /// <summary>Kendi yolundan çevrilen Fallout 76 işi de aynı sıraya girer ve ana menüde kartı görünür. Sıra dolu ise null döner.</summary>
        private async Task<(TranslationJobCard Card, IDisposable Turn)?> EnterOnlineTurnAsync(string name, bool preview = false)
        {
            if (_translationJobCards.Count(c => !c.Done) >= MaxConcurrentGameTranslations)
            {
                MessageBox.Show("Sırada en fazla 3 oyun olabilir. Biri bitince yeni oyun ekleyebilirsin.", "Üç Oyun Sınırı", MessageBoxButton.OK, MessageBoxImage.Information);
                return null;
            }
            var card = new TranslationJobCard { GameName = name, Phase = _gameTurns.IsBusy ? "Sırada" : "Çevriliyor", Detail = _gameTurns.IsBusy ? "Önceki oyun bitince kendiliğinden başlar." : "Metinler hazırlanıyor…" };
            ShowJobCard(card);
            IDisposable turn;
            try { turn = await _gameTurns.EnterAsync(_autoModCts.Token); }
            catch (OperationCanceledException) { FinishJobCard(card); return null; }
            if (!preview && BethesdaTrTranslator.Core.Automation.ModAutoTranslator.IsGameRunning(GameCatalog.GetByType(GameType.Fallout76)))
            {
                turn.Dispose();
                FinishJobCard(card);
                AppendLog("Fallout 76 açık olduğu için çeviri başlamadı; hiçbir dosya değişmedi.");
                ShowSystemNotice(name + " — çeviri başlamadı", "Fallout 76 açık. Oyunu kapatıp yeniden başlat.", true, GameType.Fallout76);
                return null;
            }
            card.Phase = "Çevriliyor";
            card.Detail = "Metinler hazırlanıyor…";
            UpdatePortalTranslationStrip();
            return (card, turn);
        }

        /// <summary>Fallout 76 işi bitti: sıra sonrakine geçer, başarılı iş bildirime gider.</summary>
        private void LeaveOnlineTurn((TranslationJobCard Card, IDisposable Turn) work, bool done)
        {
            work.Turn.Dispose();
            FinishJobCard(work.Card);
            if (done) ShowSystemNotice(work.Card.GameName + " — tamamlandı", "Çeviri tamamlandı.", false, GameType.Fallout76);
        }

        private void UpdatePortalTranslationStrip()
        {
            if (PortalActiveTranslationsPanel == null) return;
            int running = _translationJobCards.Count(c => !c.Done);
            PortalActiveTranslationsPanel.Visibility = _translationJobCards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            PortalActiveTranslationsTitle.Text = "ÇEVİRİLER SÜRÜYOR";
            int waiting = _translationJobCards.Count(c => !c.Done && c.Phase == "Sırada");
            PortalActiveTranslationsCount.Text = running == 0 ? string.Empty : $"{running}/{MaxConcurrentGameTranslations} oyun" + (waiting > 0 ? $", {waiting} sırada" : string.Empty);
        }

        /// <summary>Ana menünün altındaki şeride kart koyar; aynı oyunun eski kartı ve yer yoksa en eski biten kart kalkar.</summary>
        private void ShowJobCard(TranslationJobCard card)
        {
            card.Done = false;
            foreach (var old in _translationJobCards.Where(c => c.Done && c != card && c.GameName == card.GameName).ToList()) _translationJobCards.Remove(old);
            while (_translationJobCards.Count >= MaxConcurrentGameTranslations && _translationJobCards.FirstOrDefault(c => c.Done && c != card) is { } finished) _translationJobCards.Remove(finished);
            if (!_translationJobCards.Contains(card)) _translationJobCards.Add(card);
            UpdatePortalTranslationStrip();
        }

        /// <summary>Şeritte yalnız süren ve sıradaki işler durur; biten iş kalkar, haberi bildirimle verilir.</summary>
        private void FinishJobCard(TranslationJobCard card)
        {
            card.Done = true;
            _translationJobCards.Remove(card);
            UpdatePortalTranslationStrip();
        }

        private void UpdateTranslationControlAvailability()
        {
            if (!IsLoaded || Dispatcher.HasShutdownStarted) return;
            SnowmanTalk.Working = _translationJobs.Count > 0;
            bool currentRunning = _isRunning;
            BtnStartTop.IsEnabled = !currentRunning;
            BtnStartMods.IsEnabled = !currentRunning;
            GameProfileCombo.IsEnabled = true; // çeviri sürerken de oyunlar arası geçiş serbest
            EngineCombo.IsEnabled = QualityProfileCombo.IsEnabled = ChkEngineFallback.IsEnabled = CharacterProfileCombo.IsEnabled = !currentRunning;
            SettingsEngineCombo.IsEnabled = SettingsQualityCombo.IsEnabled = SettingsFallbackCheck.IsEnabled = SettingsCharacterProfileCombo.IsEnabled = !currentRunning;
            BtnOpenSettingsPortal.IsEnabled = BtnOpenSettingsWorkspace.IsEnabled = true;
            // Çeviri sürerken modu/çeviriyi etkileyen ayarlar gizlenir; ayarlar düğmesi hep açıktır.
            var hideWhileBusy = _translationJobs.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            if (ChkIncludeModsSettings != null) ChkIncludeModsSettings.Visibility = hideWhileBusy;
            if (SettingsAutoModsCheck != null) SettingsAutoModsCheck.Visibility = hideWhileBusy;
            if (ModLibraryRow != null && _currentGame != null) ModLibraryRow.Visibility = _translationJobs.Count > 0 ? Visibility.Hidden : Visibility.Visible;
            BtnCancelTop.Visibility = currentRunning ? Visibility.Visible : Visibility.Hidden; // gizliyken de yerini tutar, kutular kaymaz
            BtnRetryMissing.Visibility = currentRunning || _lastUnresolvedLineCount <= 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_translationJobs.TryGetValue(_activeWorkspaceIdentity, out var activeJob))
            {
                MonitorPhaseText.Text = activeJob.Card.GameName + " — " + GetFriendlyProgressLabel(activeJob.Card.Phase);
                MonitorDetailText.Text = GetFriendlyProgressLabel(activeJob.Card.Detail);
                MonitorProgress.Value = activeJob.Card.Percentage;
                MonitorPercentText.Text = $"%{activeJob.Card.Percentage:0.0}{FormatEta(activeJob, activeJob.Card.Percentage)}";
            }
        }

        private void AppendTranslationJobLog(TranslationJobContext job, string message)
        {
            if (string.Equals(job.Identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase))
            {
                AppendLog(message);
                return;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(job.ActivityLogPath)!);
                File.AppendAllText(job.ActivityLogPath, $"[{DateTime.Now:O}] {message}{Environment.NewLine}");
            }
            catch { /* A per-game log must never interrupt translation. */ }
        }

        private void BtnRetryMissing_Click(object sender, RoutedEventArgs e)
        {
            if (_isRunning || _lastUnresolvedLineCount <= 0) return;
            var answer = MessageBox.Show(
                $"Son çalışmada {_lastUnresolvedLineCount:N0} eksik/şüpheli satır kaldı. Tekrar tarama önbelleği kullanır; doğrulanmış çevirileri yeniden motora göndermez. Devam edilsin mi?",
                "Eksik Satırları Tekrar Dene", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Yes)
                BtnStartTranslation_Click(this, new RoutedEventArgs());
        }

        private void UpdateStageBadges(string phase)
        {
            var goldBorder = (SolidColorBrush)FindResource("AccentGold");
            var subtleBorder = (SolidColorBrush)FindResource("BorderSubtle");
            var greenBorder = (SolidColorBrush)FindResource("StatusGreen");

            bool isStage1 = phase.Contains("[1]", StringComparison.Ordinal) || phase.Contains("Sistem 1", StringComparison.OrdinalIgnoreCase);
            bool isStage2 = phase.Contains("[2]", StringComparison.Ordinal) || phase.Contains("Sistem 2", StringComparison.OrdinalIgnoreCase);
            bool isStage3 = phase.Contains("[3]", StringComparison.Ordinal) || phase.Contains("Sistem 3", StringComparison.OrdinalIgnoreCase) ||
                            phase.Contains("Oyun Testi", StringComparison.OrdinalIgnoreCase) || phase.Contains("ONAYLANDI", StringComparison.OrdinalIgnoreCase);

            BadgeSys1.BorderBrush = isStage1 ? goldBorder : (isStage2 || isStage3 ? greenBorder : subtleBorder);
            BadgeSys2.BorderBrush = isStage2 ? goldBorder : (isStage3 ? greenBorder : subtleBorder);
            BadgeGameTest.BorderBrush = isStage3 ? greenBorder : subtleBorder;
        }

        private static string GetFriendlyProgressLabel(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return value;
            return value
                .Replace("[1] Sistem 1 —", "Tarama ve çeviri —", StringComparison.OrdinalIgnoreCase)
                .Replace("[2] Sistem 2 —", "Kalite kontrolü —", StringComparison.OrdinalIgnoreCase)
                .Replace("[3] Sistem 3 —", "Paketleme —", StringComparison.OrdinalIgnoreCase)
                .Replace("Sistem 1", "Çeviri", StringComparison.OrdinalIgnoreCase)
                .Replace("Sistem 2", "Kalite kontrolü", StringComparison.OrdinalIgnoreCase)
                .Replace("Sistem 3", "Paketleme", StringComparison.OrdinalIgnoreCase)
                .Replace("[1]", string.Empty, StringComparison.Ordinal)
                .Replace("[2]", string.Empty, StringComparison.Ordinal)
                .Replace("[3]", string.Empty, StringComparison.Ordinal)
                .Trim();
        }

        private static string BuildModDeploySummary(DeploymentResult dep)
        {
            var parts = new List<string>();
            if (dep.InstalledToMo2) parts.Add($"MO2: {dep.Mo2ModFolder}");
            if (dep.InstalledToVortex) parts.Add($"Vortex ZIP: {dep.VortexZipPath}");
            parts.Add($"Paket ZIP: {dep.ZipPath ?? dep.OutputFolder}");
            if (!string.IsNullOrEmpty(dep.UninstallBatPath) && dep.Mode != InstallMode.DirectInstall)
                parts.Add($"Mod kaldırma: {dep.UninstallBatPath}");
            return string.Join(" | ", parts);
        }

        private void HandleUserCancellation(TranslationJobContext job)
        {
            int savedCount = job.Cache.GetEntryCount();
            job.Card.Phase = "Durduruldu";
            job.Card.Detail = $"{savedCount:N0} çeviri önbelleğe kaydedildi.";
            if (string.Equals(job.Identity, _activeWorkspaceIdentity, StringComparison.OrdinalIgnoreCase))
            {
                MonitorPhaseText.Text = "Durduruldu";
                MonitorDetailText.Text = $"Çeviri durduruldu. {savedCount:N0} çeviri önbelleğe kaydedildi; tekrar Başlat dediğinizde kaldığı yerden devam eder.";
                FooterStatusText.Text = "Durduruldu (İlerleme kaydedildi).";
            }
            AppendTranslationJobLog(job, $"İşlem kullanıcı tarafından durduruldu. Önbellekte kayıtlı çeviri: {savedCount:N0}");
        }

        private void BtnCancelTranslation_Click(object sender, RoutedEventArgs e)
        {
            if (_translationJobs.TryGetValue(_activeWorkspaceIdentity, out var job))
                job.Cancellation.Cancel();
        }

        private void BtnUninstallPatch_Click(object sender, RoutedEventArgs e)
        {
            if (_currentGame == null || !_currentGame.Found || _currentGame.Profile == null)
            {
                MessageBox.Show("Önce oyunu tespit edin veya oyun klasörünü seçin.", "Oyun Seçilmedi", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_currentGame.Profile.GameType == GameType.Fallout76)
            {
                MessageBox.Show("Bethesda Fallout 76 için üçüncü taraf mod/patch desteği vermiyor. Dosya değişikliği ve yama kaldırma engellendi.", "Fallout 76 Güvenlik Kısıtı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"{_currentGame.Profile.DisplayName} için manifestte kayıtlı Türkçe yama dosyaları geri alınsın mı? INI ve mod yöneticisi dosyaları korunur.",
                "Türkçe Yamayı Kaldır",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            var report = BackupManager.UninstallTurkishPatchDetailed(_currentGame.InstallPath);
            if (!string.IsNullOrWhiteSpace(report.Error))
            {
                AppendLog($"Güvenli kaldırma durduruldu: {report.Error}");
                MessageBox.Show(report.Error, "Güvenli Kaldırma Durduruldu", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            RefreshBackupsList();
            string status = !report.HasPotentialResiduals
                ? "Manifest dışı olası Türkçe override bulunmadı; İngilizce oyun durumu bu taramayla doğrulanmış sayılmaz."
                : "İngilizce durum doğrulanamadı. Korunmuş/şüpheli yollar: " + string.Join(", ", report.UnresolvedLocalizationPaths);
            AppendLog($"Manifestteki yama geri alındı: {report.Actions} işlem. {status}");
            MessageBox.Show(
                $"Manifestteki yama geri alındı ({report.Actions} işlem).\n{status}",
                "İngilizce Durum Doğrulanmadı",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        private static string GetModNameForProfile(GameType gameType) => gameType switch
        {
            GameType.Fallout4 or GameType.Fallout4VR => "Fallout4_Turkce_Yama_TR",
            GameType.Fallout76 => "Fallout76_Turkce_Yama_TR",
            GameType.Fallout3 => "Fallout3_Turkce_Yama_TR",
            GameType.FalloutNV => "FalloutNV_Turkce_Yama_TR",
            _ => "Skyrim_Turkce_Yama_TR"
        };

        private void AppendLog(string message)
        {
            // Birleştirilmiş günlük: her satır için TextBox'ı yeniden kurmak ve UI iş parçacığında dosyaya
            // yazmak yerine satırlar kuyruğa alınır, tek bir arka plan önceliğinde boşaltılır; dosya G/Ç arka planda.
            DateTime now = DateTime.Now;
            _pendingLog.Enqueue((now, message, _activeGameLogPath));
            if (System.Threading.Interlocked.Exchange(ref _logFlushScheduled, 1) == 0)
                Dispatcher.BeginInvoke(FlushPendingLog, DispatcherPriority.Background);
        }

        private readonly System.Collections.Concurrent.ConcurrentQueue<(DateTime Time, string Message, string? Path)> _pendingLog = new();
        private int _logFlushScheduled;
        private static readonly object LogFileLock = new();
        private Task _logWriteChain = Task.CompletedTask;

        private void FlushPendingLog()
        {
            System.Threading.Interlocked.Exchange(ref _logFlushScheduled, 0);
            var fileLines = new List<(string Path, string Line)>();
            bool any = false;
            while (_pendingLog.TryDequeue(out var item))
            {
                any = true;
                _logLines.Enqueue($"[{item.Time:HH:mm:ss}] {UiLanguage.T(item.Message)}"); // dosyada Türkçe kalır
                if (!string.IsNullOrWhiteSpace(item.Path))
                    fileLines.Add((item.Path!, $"[{item.Time:O}] {item.Message}{Environment.NewLine}"));
            }
            if (!any) return;
            while (_logLines.Count > 200)
                _logLines.Dequeue();
            LogConsole.Text = string.Join(Environment.NewLine, _logLines);
            LogConsole.ScrollToEnd();
            if (fileLines.Count > 0)
            {
                // Zincirleme: dosyaya yazım sırası korunur.
                _logWriteChain = _logWriteChain.ContinueWith(_ =>
                {
                    lock (LogFileLock)
                    {
                        foreach (var group in fileLines.GroupBy(f => f.Path))
                        {
                            try { File.AppendAllText(group.Key, string.Concat(group.Select(g => g.Line))); }
                            catch { /* Logging must not interrupt translation or deployment. */ }
                        }
                    }
                }, TaskScheduler.Default);
            }
        }
    }
}




