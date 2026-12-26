using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Ana ekranın sahnesi: fare bir oyunun üstüne gelince bütün pencerenin arka planı o oyunun görsellerine döner; seçim yokken
    /// oyunlar sırayla ve soluk geçer. Üstünde seçilen mevsim teması vardır.
    /// </summary>
    public partial class MainWindow
    {
        private readonly Image[] _stage = new Image[2];
        private readonly DispatcherTimer _stageTimer = new();
        private AppVisualMode _stageMode = AppVisualMode.Bethesda;
        private int _stageFront, _stageIndex, _stageRun;
        private AppVisualMode _snowmanGame = AppVisualMode.Bethesda;
        private Snowman? _portalSnowman, _workspaceSnowman;

        /// <summary>Çeviri bitince kardan adam haber verir; her üç başarılı çeviride bir, yıldız verilene kadar GitHub'ı hatırlatır.</summary>
        private void CelebrateTranslation()
        {
            string file = System.IO.Path.Combine(_appDataRoot, "yildiz.txt");
            int count = 0;
            try { count = System.IO.File.Exists(file) && int.TryParse(System.IO.File.ReadAllText(file), out int n) ? n : 0; if (count >= 0) System.IO.File.WriteAllText(file, (++count).ToString()); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { }
            string done = SnowmanTalk.Done(string.Empty);
            AppendLog(done);
            bool ask = count > 0 && count % 3 == 0;
            foreach (var man in new[] { _portalSnowman, _workspaceSnowman })
            {
                man?.Say(done, 10);
                if (ask) man?.Next(SnowmanTalk.Star, 14, () =>
                {
                    try
                    {
                        System.IO.File.WriteAllText(file, "-1"); // bir daha sorulmaz
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SnowmanTalk.Repository) { UseShellExecute = true })?.Dispose();
                    }
                    catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
                });
            }
        }

        private Border[] PortalCards => new[] { BtnCardSkyrim, BtnCardOblivion, BtnCardFallout4, BtnCardFallout3, BtnCardFalloutNV, BtnCardFallout76 };

        // Seçilen oyunun sahnesi öne çıksın diye diğer kartlar hafifçe geri çekilir.
        private void DimPortalCards(AppVisualMode mode)
        {
            var keep = mode switch
            {
                AppVisualMode.Skyrim => BtnCardSkyrim, AppVisualMode.OblivionClassic or AppVisualMode.OblivionRemastered => BtnCardOblivion, AppVisualMode.Fallout4 => BtnCardFallout4,
                AppVisualMode.Fallout3 => BtnCardFallout3, AppVisualMode.FalloutNV => BtnCardFalloutNV, AppVisualMode.Fallout76 => BtnCardFallout76, _ => null
            };
            foreach (var card in PortalCards)
                card.BeginAnimation(OpacityProperty, new DoubleAnimation(keep == null || card == keep ? 1 : 0.58, TimeSpan.FromMilliseconds(320)));
        }

        private static readonly AppVisualMode[] StageTour = { AppVisualMode.Skyrim, AppVisualMode.Fallout4, AppVisualMode.OblivionClassic, AppVisualMode.FalloutNV, AppVisualMode.OblivionRemastered, AppVisualMode.Fallout76, AppVisualMode.Fallout3 };

        private void StartPortalStage()
        {
            if (PortalSkyrimAtmosphere.Parent is not Grid host) return;
            for (int i = 0; i < 2; i++)
            {
                _stage[i] = new Image { Stretch = Stretch.UniformToFill, Opacity = 0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) };
                RenderOptions.SetBitmapScalingMode(_stage[i], BitmapScalingMode.LowQuality);
                host.Children.Insert(i, _stage[i]);
            }
            host.Children.Add(new SeasonField(() => IsActive && PanelPortal.IsVisible && WindowState != WindowState.Minimized && _runningGame == null));
            if (WorkspaceFxCanvas.Parent is Panel workspace) workspace.Children.Insert(workspace.Children.IndexOf(WorkspaceFxCanvas) + 1, new SeasonField(() => IsActive && !PanelPortal.IsVisible && WindowState != WindowState.Minimized && _runningGame == null) { Opacity = 0.6 });
            GameFrame.Moving = () => IsActive && WindowState != WindowState.Minimized && _runningGame == null;
            foreach (var card in PortalCards)
            {
                if (card.Child is not Grid body) continue;
                card.BorderThickness = new Thickness(0);
                var frame = new GameFrame(2.5);
                Grid.SetRowSpan(frame, 9);
                body.Children.Add(frame);
                card.MouseEnter += (_, _) => frame.Thickness = 4;
                card.MouseLeave += (_, _) => frame.Thickness = 2.5;
            }
            // Kardan adam yalnız üst şeritte, başlık ile düğmeler arasındaki boş aralıkta gezer; hiçbir yazıyı ya da düğmeyi örtmez, yer kaplamaz.
            bool Awake() => App.IsPreview || IsActive && WindowState != WindowState.Minimized && _runningGame == null;
            Snowman AddSnowman(Grid header, double floor, Thickness spill, Func<bool> visible, Func<AppVisualMode> game, FrameworkElement buttons, params FrameworkElement[] texts)
            {
                Snowman man = null!;
                double Edge(FrameworkElement e, double x) => e.IsVisible ? e.TranslatePoint(new Point(x, 0), man).X : 0;
                man = new Snowman(() => Awake() && visible(), game, floor, () =>
                    (texts.Max(t => Edge(t, t is TextBlock ? Math.Min(t.ActualWidth, t.DesiredSize.Width) : t.ActualWidth)) + 14, Edge(buttons, 0) - 12));
                man.Margin = spill; // şeridin üstündeki ve altındaki boşluğa taşar; böylece şerit büyümeden daha iri görünür
                header.Children.Add(man);
                Panel.SetZIndex(man, 50);
                if (header.ColumnDefinitions.Count > 1) Grid.SetColumnSpan(man, header.ColumnDefinitions.Count);
                return man;
            }
            _portalSnowman = AddSnowman((Grid)PortalHeaderBorder.Parent, 12, new Thickness(0, -13, 0, 0), () => PanelPortal.IsVisible, () => _snowmanGame, (FrameworkElement)BtnOpenPerformancePortal.Parent, PortalTagline);
            _workspaceSnowman = AddSnowman((Grid)((FrameworkElement)BtnBackdropModeToggle.Parent).Parent, 0, new Thickness(0, -11, 0, -20), () => !PanelPortal.IsVisible, () => _activeVisualMode, (FrameworkElement)BtnBackdropModeToggle.Parent, HeaderAppTitle, HeaderTagline);
            // Kartlar yarı saydamdır; arkadaki sahne aralarından ve içlerinden görünür.
            foreach (var card in PortalCards)
                if (card.Background is { } solid) { var glass = solid.Clone(); glass.Opacity = 0.42; card.Background = glass; }
            _stageTimer.Tick += (_, _) => { if (PanelPortal.IsVisible && IsActive && _runningGame == null) _ = NextStageAsync(); };
            PanelPortal.IsVisibleChanged += (_, _) => { if (PanelPortal.IsVisible) { _ = NextStageAsync(); AnimatePortalCards(); } };
            foreach (var overlay in new[] { PanelSettingsOverlay, PanelMusicOverlay, PanelChangelogOverlay, PanelPerformanceOverlay }) AnimateOverlay(overlay);
            SetStage(AppVisualMode.Bethesda);
            AnimatePortalCards();
        }

        /// <param name="mode">Bethesda = seçim yok, oyunlar arasında gezinti.</param>
        private void SetStage(AppVisualMode mode)
        {
            if (_stage[0] == null || _stageMode == mode && _stageRun > 0) return;
            _stageMode = mode;
            // Kardan adama uzanırken fare karttan çıkar; başlık son oyunda kalır.
            if (mode != AppVisualMode.Bethesda) _snowmanGame = mode;
            _stageIndex = 0;
            _stageRun++;
            bool tour = mode == AppVisualMode.Bethesda;
            _stageTimer.Stop();
            _stageTimer.Interval = TimeSpan.FromSeconds(tour ? 7 : 4.5);
            _stageTimer.Start();
            DimPortalCards(mode);
            _ = tour ? LeaveStageAsync(_stageRun) : NextStageAsync();
        }

        // Fare kartlar arasında gezerken arka plan titremesin: kart boşalınca kısa süre son oyun kalır.
        private async Task LeaveStageAsync(int run)
        {
            if (run > 1) await Task.Delay(900);
            if (run == _stageRun) await NextStageAsync();
        }

        private async Task NextStageAsync()
        {
            int run = _stageRun;
            var mode = _stageMode;
            bool tour = mode == AppVisualMode.Bethesda;
            var game = tour ? StageTour[_stageIndex % StageTour.Length] : mode;
            var slides = await PortalSlidesAsync(game);
            BitmapImage? picture = null;
            for (int i = 0; i < Math.Max(1, slides.Count) && picture == null; i++)
            {
                if (slides.Count == 0) break;
                Uri uri = slides[(tour ? _stageIndex / StageTour.Length + i : _stageIndex + i) % slides.Count];
                picture = await Task.Run(() => DecodeCardSlide(uri, 1600));
            }
            if (picture == null || run != _stageRun) return;
            _stageIndex++;
            _stageFront = 1 - _stageFront;
            Image incoming = _stage[_stageFront], outgoing = _stage[1 - _stageFront];
            Panel.SetZIndex(incoming, 0);
            incoming.Source = picture;
            var time = TimeSpan.FromMilliseconds(tour ? 1800 : 700);
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            incoming.BeginAnimation(OpacityProperty, new DoubleAnimation(tour ? 0.5 : 0.85, time) { EasingFunction = ease });
            outgoing.BeginAnimation(OpacityProperty, new DoubleAnimation(0, time) { EasingFunction = ease });
            var zoom = (ScaleTransform)incoming.RenderTransform;
            var drift = new DoubleAnimation(1.02, 1.09, TimeSpan.FromSeconds(tour ? 10 : 7));
            Timeline.SetDesiredFrameRate(drift, 30);
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, drift);
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, drift);
        }

        /// <summary>Kartlar sırayla belirir.</summary>
        private void AnimatePortalCards()
        {
            int i = 0;
            foreach (var card in PortalCards)
            {
                if (card.RenderTransform is not TransformGroup { IsFrozen: false } group || group.Children.OfType<TranslateTransform>().FirstOrDefault() is not { } move) continue;
                var begin = TimeSpan.FromMilliseconds(55 * i++);
                var time = TimeSpan.FromMilliseconds(420);
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { BeginTime = begin, EasingFunction = ease });
                move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(26, 0, time) { BeginTime = begin, EasingFunction = ease });
            }
        }

        /// <summary>Ayarlar, müzik ve performans pencereleri birden belirmez; zemin kararır, içerik hafifçe büyüyerek gelir.</summary>
        private static void AnimateOverlay(Grid overlay)
        {
            overlay.IsVisibleChanged += (_, _) =>
            {
                if (!overlay.IsVisible) return;
                var time = TimeSpan.FromMilliseconds(240);
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
                if (overlay.Children.OfType<FrameworkElement>().FirstOrDefault() is not { } body) return;
                var scale = new ScaleTransform(0.96, 0.96);
                body.RenderTransformOrigin = new Point(0.5, 0.5);
                body.RenderTransform = scale;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, time) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, time) { EasingFunction = ease });
            };
        }
    }
}
