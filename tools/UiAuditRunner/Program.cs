using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BethesdaTrTranslator.App;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;
using BethesdaTrTranslator.Core.Translation;

namespace UiAuditRunner
{
    internal static class Program
    {
        private static int _renderCount;

        [STAThread]
        public static int Main(string[] args)
        {
            string outDir = args.Length > 0
                ? args[0]
                : Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "..", "_ui_audit"));
            Directory.CreateDirectory(outDir);
            _renderCount = 0;

            try
            {
            // app.Run() çağrılmadığı için await devamları arayüz iş parçacığına bu bağlamla döner.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var app = new BethesdaTrTranslator.App.App();
            app.InitializeComponent();
            MainWindow.AppDataRootOverride = Path.Combine(outDir, "isolated-user-data");
            LiveSteamArtworkService.CacheRootOverride = Path.Combine(outDir, "isolated-artwork-cache");
            Directory.CreateDirectory(MainWindow.AppDataRootOverride);

            var win = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            win.Show();
            SettleAnimations(350);

            var failures = new List<string>();
            AuditNativeWindowIcons(win, failures);
            bool dpapiVerified = AuditProtectedSettings(failures);
            AuditTurkishFontGlyphs(failures);
            var enterGameMethod = typeof(MainWindow).GetMethod("EnterGameWorkspace", BindingFlags.Instance | BindingFlags.NonPublic);

            // Portal: six unified game cards, edition selectors, and independent local Fallout slides.
            SetText(win, "PortalSkyrimStatus", "✔ Kurulu: 1.7.104 • 74 CC");
            SetText(win, "PortalFallout4Status", "✔ Kurulu: 1.10.984 • 12 CC");
            SetText(win, "PortalFallout3Status", "✔ Kurulu: 1.7.0.4");
            SetText(win, "PortalFalloutNVStatus", "✔ Kurulu: 1.4.0.525");
            SetText(win, "PortalFallout76Status", "Çevrimiçi profil · yama kapalı");
            SetText(win, "PortalOblivionClassicStatus", "✔ Kurulu: 1.2.0416");
            SetText(win, "PortalOblivionRemasteredStatus", "✔ Kurulu: 1.2.0 · Salt okunur");

            CaptureAndAudit(win, outDir, "01_portal_1180x780.png", 1180, 780, failures);
            AuditPortalCards(win, failures, "1180x780");
            AuditPortalEditionChoices(win, failures);
            CaptureAndAudit(win, outDir, "02_portal_980x660.png", 980, 660, failures);
            AuditPortalCards(win, failures, "980x660");
            AuditFallout76SingleImage(win, failures);
            string[] hoverCards = { "BtnCardSkyrim", "BtnCardFallout4", "BtnCardFallout3", "BtnCardFalloutNV", "BtnCardFallout76", "BtnCardOblivion" };
            RaiseMouse(win, System.Windows.Input.Mouse.MouseEnterEvent, hoverCards);
            SettleAnimations(5200);
            CaptureAndAudit(win, outDir, "02b_portal_hover_slides.png", 1180, 780, failures);
            RaiseMouse(win, System.Windows.Input.Mouse.MouseEnterEvent, "BtnPortalOblivionRemastered");
            SettleAnimations(1600);
            CaptureAndAudit(win, outDir, "02c_portal_hover_remastered.png", 1180, 780, failures);
            RaiseMouse(win, System.Windows.Input.Mouse.MouseLeaveEvent, hoverCards);
            SettleAnimations(700);
            CaptureAndAudit(win, outDir, "03_portal_fallout_slides_1180x780.png", 1180, 780, failures);

            ClickButton(win, "BtnOpenSettingsPortal");
            SettleAnimations(100);
            CaptureAndAudit(win, outDir, "03d_settings_portal_1180x780.png", 1180, 780, failures);
            ClickButton(win, "BtnCloseSettings");
            // 3. Skyrim Workspace (1160x770 & 980x660) with Mod Manager + Audit summary shown
            enterGameMethod?.Invoke(win, new object[] { GameType.SkyrimSE });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.Skyrim, failures);
            ClickButton(win, "BtnOpenSettingsWorkspace");
            SettleAnimations(100);
            CaptureAndAudit(win, outDir, "04a_settings_workspace_1160x770.png", 1160, 770, failures);
            ClickButton(win, "BtnCloseSettings");
            SettleAnimations(100);
            SetText(win, "ModManagerStatusText", "Algılandı: MO2 + Vortex. Paket dışa aktarılır; kurulum/etkinleştirme yalnızca yöneticilerin kendi arayüzünde yapılır.");
            if (win.FindName("AuditSummaryText") is TextBlock summaryTb)
            {
                summaryTb.Text = "UI DENETİMİ ÖRNEĞİ — sentetik metin; oyun testi yapılmadı | Çevrilen/Sözlük: 45.210 | Atlanan: 182 | Hata: 0";
                summaryTb.Visibility = Visibility.Visible;
            }
            CaptureAndAudit(win, outDir, "04_skyrim_1160x770.png", 1160, 770, failures);
            CaptureAndAudit(win, outDir, "05_skyrim_980x660.png", 980, 660, failures);

            if (win.FindName("NavHealth") is RadioButton navHealth) navHealth.IsChecked = true;
            SettleAnimations(350);
            CaptureAndAudit(win, outDir, "05a_health_1160x770.png", 1160, 770, failures);
            CaptureAndAudit(win, outDir, "05b_health_980x660.png", 980, 660, failures);

            if (win.FindName("NavQuick") is RadioButton navMain) navMain.IsChecked = true;
            // Reset summary (empty in idle state) and capture all Fallout themes
            if (win.FindName("AuditSummaryText") is TextBlock summaryReset)
            {
                summaryReset.Text = string.Empty;
                summaryReset.Visibility = Visibility.Collapsed;
            }
            SettleAnimations(350);
            CaptureAndAudit(win, outDir, "04r_skyrim_readme.png", 1160, 770, failures);

            enterGameMethod?.Invoke(win, new object[] { GameType.Fallout4 });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.Fallout4, failures);
            CaptureAndAudit(win, outDir, "06_fallout4_1160x770.png", 1160, 770, failures);

            enterGameMethod?.Invoke(win, new object[] { GameType.Fallout3 });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.Fallout3, failures);
            CaptureAndAudit(win, outDir, "07_fallout3_1160x770.png", 1160, 770, failures);
            ClickButton(win, "BtnOpenMusicPortal");
            SettleAnimations(500);
            CaptureAndAudit(win, outDir, "07m_music_fallout3_1160x770.png", 1160, 770, failures);
            if (win.FindName("PanelMusicOverlay") is UIElement musicOverlay) musicOverlay.Visibility = Visibility.Collapsed;

            enterGameMethod?.Invoke(win, new object[] { GameType.FalloutNV });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.FalloutNV, failures);
            CaptureAndAudit(win, outDir, "08_fallout_nv_1160x770.png", 1160, 770, failures);

            // Oyun seçimine dönünce eski oyunun logosu/rengi kalmamalı; geç gelen tema isteği de geri getirmemeli.
            ClickButton(win, "BtnBackToPortal");
            typeof(MainWindow).GetMethod("ApplyVisualTheme", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(win, new object[] { AppVisualMode.FalloutNV, true });
            SettleAnimations(700);
            if (win.FindName("FalloutNVLogo") is UIElement { Visibility: Visibility.Visible } || win.FindName("BethesdaLogo") is UIElement { Visibility: not Visibility.Visible })
                failures.Add("Portala dönünce New Vegas logosu takılı kaldı.");
            CaptureAndAudit(win, outDir, "08b_portal_after_nv.png", 1180, 780, failures);

            enterGameMethod?.Invoke(win, new object[] { GameType.Fallout76 });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.Fallout76, failures);
            AuditFallout76WorkspaceLogo(win, failures);
            CaptureAndAudit(win, outDir, "09_fallout76_1160x770.png", 1160, 770, failures);

            enterGameMethod?.Invoke(win, new object[] { GameType.OblivionClassic });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.OblivionClassic, failures);
            CaptureAndAudit(win, outDir, "09a_oblivion_classic_1160x770.png", 1160, 770, failures);
            enterGameMethod?.Invoke(win, new object[] { GameType.OblivionRemastered });
            SettleAnimations(950);
            AuditTranslationFeatureScope(win, GameFamily.OblivionRemastered, failures);
            CaptureAndAudit(win, outDir, "09b_oblivion_remastered_1160x770.png", 1160, 770, failures);

            // 5. Files Tab & Glossary Tab at narrow 980x660
            if (win.FindName("NavFiles") is RadioButton navFiles) navFiles.IsChecked = true;
            SettleAnimations(350);
            CaptureAndAudit(win, outDir, "10_files_980x660.png", 980, 660, failures);

            if (win.FindName("NavGlossary") is RadioButton navGlossary) navGlossary.IsChecked = true;
            SettleAnimations(350);
            CaptureAndAudit(win, outDir, "11_glossary_980x660.png", 980, 660, failures);

            // 6. Changelog Modal
            ClickButton(win, "BtnShowChangelogSidebar");
            SettleAnimations(120);
            CaptureAndAudit(win, outDir, "12_changelog_1160x770.png", 1160, 770, failures);

            win.Close();

            string resultPath = Path.Combine(outDir, "UiAuditRunner-result.log");
            int renderCount = _renderCount;
            string resultText = failures.Count == 0
                ? $"UI AUDIT PASSED: {renderCount} renders and Turkish glyph coverage verified; DPAPI {(dpapiVerified ? "round trip verified" : "skipped: current sandbox user profile is not loaded")}. UTC={DateTime.UtcNow:O}"
                : $"UI AUDIT FAILED ({failures.Count} issue(s)). UTC={DateTime.UtcNow:O}{Environment.NewLine}{string.Join(Environment.NewLine, failures)}";
            File.WriteAllText(resultPath, resultText);

            if (failures.Count > 0)
            {
                Console.Error.WriteLine($"UI AUDIT FAILED ({failures.Count} issue(s)):");
                foreach (var f in failures)
                    Console.Error.WriteLine("  - " + f);
                return 1;
            }

            Console.WriteLine($"UI AUDIT PASSED: {renderCount} renders; DPAPI {(dpapiVerified ? "verified" : "skipped: sandbox profile unavailable")} -> {outDir}");
            return 0;
            }
            catch (Exception ex)
            {
                string crashPath = Path.Combine(outDir, $"UiAuditRunner-crash-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.log");
                try { File.WriteAllText(crashPath, ex.ToString()); }
                catch { }
                Console.Error.WriteLine($"UI AUDIT CRASH; full exception saved to {crashPath}{Environment.NewLine}{ex}");
                return 2;
            }
        }

        private static void AuditNativeWindowIcons(MainWindow win, List<string> failures)
        {
            const int WM_GETICON = 0x007F;
            var apply = typeof(MainWindow).GetMethod("ApplyVisualTheme", BindingFlags.Instance | BindingFlags.NonPublic);
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            if (hwnd == IntPtr.Zero || apply == null)
            {
                failures.Add("Windows native icon audit could not get the window handle or theme method.");
                return;
            }

            IntPtr ReadIcon(int kind) => SendMessage(hwnd, WM_GETICON, new IntPtr(kind), IntPtr.Zero);
            apply.Invoke(win, new object[] { AppVisualMode.Bethesda, false });
            var portalSmall = ReadIcon(0);
            var portalBig = ReadIcon(1);
            apply.Invoke(win, new object[] { AppVisualMode.Fallout4, false });
            var gameSmall = ReadIcon(0);
            var gameBig = ReadIcon(1);
            apply.Invoke(win, new object[] { AppVisualMode.Bethesda, false });
            var restoredSmall = ReadIcon(0);
            var restoredBig = ReadIcon(1);

            if (portalSmall == IntPtr.Zero || portalBig == IntPtr.Zero || gameSmall == IntPtr.Zero || gameBig == IntPtr.Zero)
                failures.Add("WM_GETICON returned an empty handle for a portal or game icon.");
            if (portalSmall == gameSmall || portalBig == gameBig)
                failures.Add("WM_SETICON did not switch the native icon handles for the selected game.");

            apply.Invoke(win, new object[] { AppVisualMode.OblivionClassic, false });
            var classicIcon = ReadIcon(1);
            apply.Invoke(win, new object[] { AppVisualMode.OblivionRemastered, false });
            var remasteredIcon = ReadIcon(1);
            if (classicIcon == IntPtr.Zero || remasteredIcon == IntPtr.Zero || classicIcon == remasteredIcon)
                failures.Add("Oblivion game-specific icon handles were not independently applied.");

            apply.Invoke(win, new object[] { AppVisualMode.Bethesda, false });

            if (restoredSmall != portalSmall || restoredBig != portalBig)
                failures.Add("Returning to the portal did not restore the original native icon handles.");
            if (win.Icon == null)
                failures.Add("WPF Window.Icon is empty after restoring the portal theme.");
        }

        private static void AuditPortalCards(MainWindow win, List<string> failures, string viewport)
        {
            string[] names =
            {
                "BtnCardSkyrim", "BtnCardOblivion", "BtnCardFallout4",
                "BtnCardFallout3", "BtnCardFalloutNV", "BtnCardFallout76"
            };
            int visible = 0;
            foreach (string name in names)
            {
                if (win.FindName(name) is FrameworkElement card && card.IsVisible &&
                    card.ActualWidth >= 250 && card.ActualHeight >= 180)
                    visible++;
                else
                    failures.Add($"Portal card {name} is missing, too small, or hidden at {viewport}.");
            }
            if (visible != 6)
                failures.Add($"Expected six unified game cards at {viewport}; found {visible}.");
        }

        private static void AuditPortalEditionChoices(MainWindow win, List<string> failures)
        {
            string[] expected =
            {
                "BtnPortalSkyrimSE", "BtnPortalSkyrimLE", "BtnPortalSkyrimVR",
                "BtnPortalOblivionClassic", "BtnPortalOblivionRemastered",
                "BtnPortalFallout4", "BtnPortalFallout4VR", "BtnPortalFallout3",
                "BtnPortalFalloutNV", "BtnPortalFallout76"
            };
            foreach (string name in expected)
                if (win.FindName(name) is not Button { IsVisible: true } button || button.ActualWidth < 50 || button.ActualHeight < 24)
                    failures.Add($"Portal edition/action choice {name} is not visible or usable.");

            if (win.FindName("BtnCardOblivion") is not FrameworkElement oblivion ||
                win.FindName("BtnPortalOblivionClassic") is not Button classic ||
                win.FindName("BtnPortalOblivionRemastered") is not Button remastered ||
                !IsVisualDescendant(oblivion, classic) || !IsVisualDescendant(oblivion, remastered))
                failures.Add("Oblivion Classic and Remastered are not presented inside one unified portal card.");
        }

        private static bool IsVisualDescendant(DependencyObject parent, DependencyObject child)
        {
            for (DependencyObject? node = child; node != null; node = VisualTreeHelper.GetParent(node))
                if (ReferenceEquals(node, parent)) return true;
            return false;
        }

        private static void AuditFallout76SingleImage(MainWindow win, List<string> failures)
        {
            if (win.FindName("PortalFallout76Status") is not TextBlock status ||
                status.Text.Contains("EN06", StringComparison.OrdinalIgnoreCase) ||
                status.Text.Contains("Kobra", StringComparison.OrdinalIgnoreCase) ||
                status.Text.Contains("Ultracite", StringComparison.OrdinalIgnoreCase) ||
                status.Text.Contains("Guardian", StringComparison.OrdinalIgnoreCase))
                failures.Add("Fallout 76 portal status contains unnecessary boss/theme labels.");
        }
        private static void AuditTranslationFeatureScope(MainWindow win, GameFamily family, List<string> failures)
        {
            bool skyrim = family == GameFamily.Skyrim;
            bool literary = TranslationContextProfile.IsLiteraryBookSupported(family);
            if (win.FindName("ChkSkipDragon") is not CheckBox dragon ||
                dragon.Visibility != (skyrim ? Visibility.Visible : Visibility.Collapsed))
                failures.Add($"Skyrim-only Dovahzul option leaked into or disappeared from {family} workspace.");
            if (win.FindName("ChkLiteraryBooks") is not CheckBox books ||
                books.Visibility != (literary ? Visibility.Visible : Visibility.Collapsed))
                failures.Add($"Literary book option visibility is incorrect for {family} workspace.");
        }

        private static void AuditFallout76WorkspaceLogo(MainWindow win, List<string> failures)
        {
            if (win.FindName("Fallout76Logo") is not Image { Source: not null })
                failures.Add("Fallout 76 workspace does not use its single existing game logo.");

            string visibleHeader = string.Join(" ", new[]
            {
                (win.FindName("HeaderAppTitle") as TextBlock)?.Text,
                (win.FindName("HeaderTagline") as TextBlock)?.Text,
                (win.FindName("ThemeModePillText") as TextBlock)?.Text
            });
            if (visibleHeader.Contains("EN06", StringComparison.OrdinalIgnoreCase) ||
                visibleHeader.Contains("Kobra", StringComparison.OrdinalIgnoreCase) ||
                visibleHeader.Contains("Ultracite", StringComparison.OrdinalIgnoreCase) ||
                visibleHeader.Contains("Guardian", StringComparison.OrdinalIgnoreCase))
                failures.Add("Fallout 76 workspace header still contains boss or theme labels.");
        }

        private static bool ImageUriContains(Image image, string expected)
        {
            return image.Source?.ToString().Contains(expected, StringComparison.OrdinalIgnoreCase) == true ||
                   image.Source is BitmapImage bitmap &&
                   bitmap.UriSource?.ToString().Contains(expected, StringComparison.OrdinalIgnoreCase) == true;
        }

        private static bool IsInsidePortalCard(DependencyObject node)
        {
            for (var parent = VisualTreeHelper.GetParent(node); parent != null; parent = VisualTreeHelper.GetParent(parent))
                if (parent is FrameworkElement element && element.Name.StartsWith("BtnCard", StringComparison.Ordinal))
                    return true;
            return false;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private static bool AuditProtectedSettings(List<string> failures)
        {
            string root = Path.Combine(Path.GetTempPath(), $"AetherSettingsAudit_{Guid.NewGuid():N}");
            string file = Path.Combine(root, "user_settings.json");
            const string sentinel = "audit-secret-not-for-production";
            const string cloudSecret = "google-cloud-audit-secret";
            const string azureSecret = "azure-audit-secret";
            try
            {
                var storeType = typeof(MainWindow).Assembly.GetType("BethesdaTrTranslator.App.UserSettingsStore", throwOnError: true)!;
                var store = Activator.CreateInstance(storeType, new object[] { file })!;
                storeType.GetMethod("Save")!.Invoke(store, new object[] { sentinel, 3, cloudSecret, azureSecret, "westeurope", 2, true, "", "", "", "Segoe UI", 1.0, "tr-TR", "tr-TR" });
                var loaded = storeType.GetMethod("Load")!.Invoke(store, null)!;
                string restored = (string)loaded.GetType().GetProperty("DeepLApiKey")!.GetValue(loaded)!;
                int engine = (int)loaded.GetType().GetProperty("EngineSelectionIndex")!.GetValue(loaded)!;
                string restoredCloud = (string)loaded.GetType().GetProperty("GoogleCloudApiKey")!.GetValue(loaded)!;
                string restoredAzure = (string)loaded.GetType().GetProperty("AzureTranslatorApiKey")!.GetValue(loaded)!;
                string applicationLanguage = (string)loaded.GetType().GetProperty("ApplicationLanguageCode")!.GetValue(loaded)!;
                string targetLanguage = (string)loaded.GetType().GetProperty("TargetLanguageCode")!.GetValue(loaded)!;
                int quality = (int)loaded.GetType().GetProperty("QualityProfileSelectionIndex")!.GetValue(loaded)!;
                bool fallback = (bool)loaded.GetType().GetProperty("AllowAutomaticFallback")!.GetValue(loaded)!;
                if (restored != sentinel || restoredCloud != cloudSecret || restoredAzure != azureSecret || engine != 3 || quality != 2 || !fallback || applicationLanguage != "tr-TR" || targetLanguage != "tr-TR")
                    failures.Add("DPAPI settings round trip did not preserve the key and engine choice.");
                string savedJson = File.ReadAllText(file);
                if (savedJson.Contains(sentinel, StringComparison.Ordinal) || savedJson.Contains(cloudSecret, StringComparison.Ordinal) || savedJson.Contains(azureSecret, StringComparison.Ordinal))
                    failures.Add("An API key was written to the settings file in plain text.");
                var reserve = storeType.GetMethod("TryReserveMyMemoryCharacters")!;
                if (!(bool)reserve.Invoke(store, new object[] { 4999 })!)
                    failures.Add("MyMemory daily quota could not reserve characters.");
                var restartedStore = Activator.CreateInstance(storeType, new object[] { file })!;
                if ((bool)reserve.Invoke(restartedStore, new object[] { 2 })!)
                    failures.Add("MyMemory daily quota reset when the settings store was recreated.");
                return true;
            }
            catch (TargetInvocationException ex) when (ex.InnerException is CryptographicException)
            {
                Console.WriteLine("DPAPI settings round trip skipped: the CodexSandboxOffline user profile is not loaded for CurrentUser DPAPI. No key-storage result is claimed.");
                return false;
            }
            catch (Exception ex)
            {
                failures.Add("DPAPI settings audit failed: " + ex);
                return false;
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        private static void AuditTurkishFontGlyphs(List<string> failures)
        {
            const string glyphs = "ĞğİıŞşÖöÜüÇç";
            foreach (var font in new[]
            {
                (Family: "Roboto Condensed", File: "RobotoCondensed.ttf"),
                (Family: "Ubuntu Mono", File: "UbuntuMono-Regular.ttf"),
                (Family: "JetBrains Mono", File: "JetBrainsMono-Medium.ttf"),
                (Family: "Cinzel", File: "Cinzel-Bold.ttf"),
                (Family: "Oswald", File: "Oswald-SemiBold.ttf")
            })
            {
                try
                {
                    var fontUri = new Uri($"pack://application:,,,/AetherTranslatorTR;component/Assets/Fonts/{font.File}");
                    var glyphTypeface = new GlyphTypeface(fontUri);
                    foreach (char ch in glyphs)
                    {
                        if (!glyphTypeface.CharacterToGlyphMap.ContainsKey(ch))
                            failures.Add($"Font '{font.Family}' is missing Turkish glyph U+{(int)ch:X4}.");
                    }
                }
                catch (Exception ex)
                {
                    failures.Add($"Turkish font audit failed for '{font.Family}': {ex.GetBaseException().Message}");
                }
            }

            foreach (string family in new[] { "Segoe UI", "Arial", "Georgia", "Consolas" })
            {
                var typeface = new Typeface(new FontFamily(family), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                if (!typeface.TryGetGlyphTypeface(out var systemGlyphs))
                {
                    failures.Add($"Windows system font '{family}' is not available for the app theme.");
                    continue;
                }
                foreach (char ch in glyphs)
                    if (!systemGlyphs.CharacterToGlyphMap.TryGetValue(ch, out ushort glyph) || glyph == 0)
                        failures.Add($"Windows system font '{family}' is missing Turkish glyph U+{(int)ch:X4}.");
            }
        }

        private static void SetText(Window win, string name, string text)
        {
            if (win.FindName(name) is TextBlock tb) tb.Text = text;
        }

        private static void ClickButton(Window win, string name)
        {
            if (win.FindName(name) is Button btn)
                btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private static void RaiseMouse(Window win, RoutedEvent what, params string[] names)
        {
            foreach (string name in names)
                if (win.FindName(name) is UIElement element)
                    element.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = what });
        }

        private static void SettleAnimations(int waitMs)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(waitMs);
            while (DateTime.UtcNow < until)
            {
                FlushDispatcher();
                Thread.Sleep(25);
            }
            FlushDispatcher();
        }

        private static void FlushDispatcher()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        /// <summary>Ekran görüntüleri depoda kullanılır: Windows kullanıcı adı görünmez.</summary>
        private static void HideUserName(DependencyObject node)
        {
            static string Mask(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"(?i)(C:\\Users\\)[^\\\s]+", "$1Kullanici");
            if (node is TextBlock { Text: { } a } tb && Mask(a) != a) tb.Text = Mask(a);
            if (node is TextBox { Text: { } b } box && Mask(b) != b) box.Text = Mask(b);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) HideUserName(VisualTreeHelper.GetChild(node, i));
        }

        private static void CaptureAndAudit(Window win, string outDir, string fileName, double width, double height, List<string> failures)
        {
            HideUserName(win);
            win.Width = width;
            win.Height = height;
            win.UpdateLayout();
            FlushDispatcher();
            win.UpdateLayout();

            if (win.Content is not FrameworkElement root)
                return;

            var rootRect = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
            AuditVisualSubtree(root, root, rootRect, fileName, failures);

            int pxW = Math.Max(1, (int)Math.Round(root.ActualWidth));
            int pxH = Math.Max(1, (int)Math.Round(root.ActualHeight));
            var rtb = new RenderTargetBitmap(pxW, pxH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);

            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(outDir, fileName));
            enc.Save(fs);
            _renderCount++;
        }

        private static void AuditVisualSubtree(DependencyObject current, FrameworkElement root, Rect clipBounds, string tag, List<string> failures)
        {
            if (current is UIElement uie && uie.Visibility != Visibility.Visible)
                return;

            Rect nextClip = clipBounds;

            if (current is FrameworkElement fe && fe.ActualWidth > 0 && fe.ActualHeight > 0)
            {
                bool isIntentionalArtOverlay = fe.Name is "WorkspaceBackdrop" or "PortalHeroBg" or "PortalHeroCharacter" or "LiveBackdropHost" or "BackdropLayerA" or "BackdropLayerB" or "CrtScanlinesOverlay" ||
                    (fe is Image && IsInsidePortalCard(fe)) ||
                    (fe is Image && FindAncestor<Button>(fe)?.Style == root.TryFindResource("LauncherPosterTile")) ||
                    (fe is Image && fe.Margin.Bottom < 0) ||
                    (fe is Grid g && g.Margin.Top < 0);

                if (!isIntentionalArtOverlay && !ReferenceEquals(fe, root))
                {
                    Rect bounds = fe.TransformToAncestor(root).TransformBounds(new Rect(0, 0, fe.ActualWidth, fe.ActualHeight));

                    if (bounds.Right > clipBounds.Right + 2.5 || bounds.Bottom > clipBounds.Bottom + 2.5 ||
                        bounds.Left < clipBounds.Left - 2.5 || bounds.Top < clipBounds.Top - 2.5)
                    {
                        if (FindAncestor<ScrollViewer>(fe) == null)
                        {
                            string id = string.IsNullOrEmpty(fe.Name) ? fe.GetType().Name : fe.Name;
                            if (fe is TextBlock t && !string.IsNullOrEmpty(t.Text)) id += $"(\"{t.Text}\")";
                            failures.Add($"[{tag}] OVERFLOW_BOUNDS {id}: elem=[{bounds.Left:0},{bounds.Top:0}..{bounds.Right:0},{bounds.Bottom:0}] > clip=[{clipBounds.Left:0},{clipBounds.Top:0}..{clipBounds.Right:0},{clipBounds.Bottom:0}]");
                        }
                    }

                    if (fe.ClipToBounds || fe is Border || fe is Button)
                    {
                        Rect inter = Rect.Intersect(clipBounds, bounds);
                        if (!inter.IsEmpty) nextClip = inter;
                    }
                }

                if (fe is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text))
                {
                    if (tb.TextWrapping == TextWrapping.NoWrap && tb.TextTrimming == TextTrimming.None)
                    {
                        var dpi = VisualTreeHelper.GetDpi(tb).PixelsPerDip;
                        var ft = new FormattedText(
                            tb.Text,
                            CultureInfo.CurrentCulture,
                            tb.FlowDirection,
                            new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch),
                            tb.FontSize,
                            Brushes.White,
                            dpi);
                        if (ft.WidthIncludingTrailingWhitespace > tb.ActualWidth + 3.0)
                        {
                            string id = string.IsNullOrEmpty(tb.Name) ? "TextBlock" : tb.Name;
                            failures.Add($"[{tag}] TEXT_CLIPPED {id}(\"{tb.Text}\"): desiredW={ft.WidthIncludingTrailingWhitespace:0.0} > actualW={tb.ActualWidth:0.0}");
                        }
                    }
                    else if (tb.TextWrapping == TextWrapping.Wrap && tb.ActualWidth > 10)
                    {
                        var dpi = VisualTreeHelper.GetDpi(tb).PixelsPerDip;
                        var ft = new FormattedText(
                            tb.Text,
                            CultureInfo.CurrentCulture,
                            tb.FlowDirection,
                            new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch),
                            tb.FontSize,
                            Brushes.White,
                            dpi)
                        {
                            MaxTextWidth = Math.Max(10, tb.ActualWidth + 0.5)
                        };
                        if (ft.Height > tb.ActualHeight + 4.0)
                        {
                            string id = string.IsNullOrEmpty(tb.Name) ? "TextBlock" : tb.Name;
                            failures.Add($"[{tag}] WRAPPED_TEXT_CLIPPED_VERTICALLY {id}(\"{tb.Text}\"): desiredH={ft.Height:0.0} > actualH={tb.ActualHeight:0.0}");
                        }
                    }
                }
            }

            if (current is Image img && img.Visibility == Visibility.Visible)
            {
                if (img.Source == null || img.ActualWidth < 6 || img.ActualHeight < 6)
                {
                    string id = string.IsNullOrEmpty(img.Name) ? "Image" : img.Name;
                    failures.Add($"[{tag}] BROKEN_OR_TINY_IMAGE {id}: Source={(img.Source == null ? "NULL" : "OK")}, size={img.ActualWidth:0}x{img.ActualHeight:0}");
                }
            }

            if (current is ScrollViewer)
                return;

            int count = VisualTreeHelper.GetChildrenCount(current);
            for (int i = 0; i < count; i++)
            {
                AuditVisualSubtree(VisualTreeHelper.GetChild(current, i), root, nextClip, tag, failures);
            }
        }

        private static T? FindAncestor<T>(DependencyObject d) where T : DependencyObject
        {
            var cur = VisualTreeHelper.GetParent(d);
            while (cur != null)
            {
                if (cur is T match) return match;
                cur = VisualTreeHelper.GetParent(cur);
            }
            return null;
        }
    }
}
