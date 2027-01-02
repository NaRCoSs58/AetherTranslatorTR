using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Runtime.Versioning;
using System.Windows;
using BethesdaTrTranslator.Core.Diagnostics;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    [SupportedOSPlatform("windows10.0.17763")]
    public partial class App : Application
    {
        /// <summary>Yalnız ekran görüntüsü alınır; oyunlara ve arka plan işlerine dokunulmaz.</summary>
        internal static bool IsPreview { get; private set; }
        /// <summary>Önizlemenin dili: --ui-lang ru; Windows dili gibi davranması için --ui-lang windows:de.</summary>
        internal static string PreviewLanguage { get; private set; } = "tr";

        private Mutex? _instanceMutex;
        private bool _ownsMutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Yükseltilmiş küçük yardımcı: pencere açmaz, yalnız kare zamanlarını sayar.
            if (e.Args.Length == 3 && e.Args[0] == BethesdaTrTranslator.Core.Performance.FrameTrace.Argument && int.TryParse(e.Args[2], out int parentId))
            {
                int code = 1;
                try { code = BethesdaTrTranslator.Core.Performance.FrameTrace.RunHelper(e.Args[1], parentId); }
                catch (Exception ex) { CrashLogWriter.TryWrite(ex, "FrameTrace"); }
                Environment.Exit(code);
                return;
            }

            string? previewOutDir = null;
            for (int i = 0; i < e.Args.Length - 1; i++)
            {
                if (string.Equals(e.Args[i], "--ui-preview", StringComparison.OrdinalIgnoreCase))
                {
                    previewOutDir = e.Args[i + 1];
                    break;
                }
            }

            if (!string.IsNullOrWhiteSpace(previewOutDir))
            {
                IsPreview = true;
                int lang = Array.IndexOf(e.Args, "--ui-lang");
                if (lang >= 0 && lang + 1 < e.Args.Length)
                {
                    PreviewLanguage = e.Args[lang + 1];
                    if (PreviewLanguage.StartsWith("windows:")) { UiLanguage.Windows = System.Globalization.CultureInfo.GetCultureInfo(PreviewLanguage[8..]); PreviewLanguage = "auto"; }
                }
                base.OnStartup(e);
                var previewWin = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false, ShowActivated = false, Focusable = false, Opacity = 0, Left = -4000, Top = -4000 };
                MainWindow = previewWin;
                previewWin.Loaded += async (_, _) =>
                {
                    try
                    {
                        await previewWin.RenderUiPreviewSnapshotsAsync(previewOutDir);
                        if (UiLanguage.Current != "tr") System.IO.File.WriteAllLines(System.IO.Path.Combine(previewOutDir, "eksik_" + UiLanguage.Current + ".txt"), UiLanguage.Missing.Select(m => m.Replace("\r", "").Replace("\n", "\\n")).OrderBy(m => m));
                    }
                    catch (Exception ex) { CrashLogWriter.TryWrite(ex, "UiPreview"); }
                    finally
                    {
                        Shutdown(0);
                    }
                };
                previewWin.Show();
                return;
            }

            _instanceMutex = new Mutex(initiallyOwned: true, @"Local\AetherTranslatorTR.SingleInstance", out _ownsMutex);
            if (!_ownsMutex)
            {
                // A previous instance may still be shutting down (hidden window); wait for it instead of failing silently.
                try { _ownsMutex = _instanceMutex.WaitOne(TimeSpan.FromSeconds(12)); }
                catch (AbandonedMutexException) { _ownsMutex = true; }
            }
            if (!_ownsMutex)
            {
                MessageBox.Show("Arvelion Translator zaten açık. Mevcut pencereyi kullanın.",
                    "Arvelion Translator", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown(0);
                return;
            }

            BethesdaTrTranslator.Core.AppIdentity.MigrateData();

            DispatcherUnhandledException += (_, args) =>
            {
                CrashLogWriter.TryWrite(args.Exception, "DispatcherUnhandledException");
                args.Handled = true;
                MessageBox.Show("Beklenmeyen bir hata oluştu. Ayrıntılar yerel hata kaydına yazıldı; uygulama güvenli biçimde kapatılacak.",
                    "Arvelion Translator — Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(-1);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                CrashLogWriter.TryWrite(args.ExceptionObject as Exception ?? new Exception(args.ExceptionObject?.ToString()),
                    "AppDomain.UnhandledException", args.IsTerminating);
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                CrashLogWriter.TryWrite(args.Exception, "TaskScheduler.UnobservedTaskException");
                args.SetObserved();
            };

            base.OnStartup(e);
            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            // Varsayılan: görev çubuğu hariç bütün ekranı kaplayan pencere, doğrudan ana menü.
            if (!mainWindow.PrefersNormalWindow) mainWindow.WindowState = WindowState.Maximized;
            global::BethesdaTrTranslator.App.MainWindow.T("show-call");
            mainWindow.Show();
            try { mainWindow.Activate(); } catch (Exception) { }
            global::BethesdaTrTranslator.App.MainWindow.T("show-returned");
        }

        protected override void OnExit(ExitEventArgs e)
        {
            DynamicIconFactory.DisposeNativeIcons();
            if (_ownsMutex)
                _instanceMutex?.ReleaseMutex();
            _instanceMutex?.Dispose();
            base.OnExit(e);
        }
    }
}
