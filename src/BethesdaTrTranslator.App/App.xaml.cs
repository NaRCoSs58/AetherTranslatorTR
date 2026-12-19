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
        private Mutex? _instanceMutex;
        private bool _ownsMutex;

        protected override void OnStartup(StartupEventArgs e)
        {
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
                base.OnStartup(e);
                var previewWin = new MainWindow { ShowInTaskbar = false, Opacity = 0, Left = -4000, Top = -4000 };
                MainWindow = previewWin;
                previewWin.Loaded += async (_, _) =>
                {
                    try
                    {
                        await previewWin.RenderUiPreviewSnapshotsAsync(previewOutDir);
                    }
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
                MessageBox.Show("AetherTranslator TR zaten açık. Mevcut pencereyi kullanın.",
                    "AetherTranslator TR", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown(0);
                return;
            }

            DispatcherUnhandledException += (_, args) =>
            {
                CrashLogWriter.TryWrite(args.Exception, "DispatcherUnhandledException");
                args.Handled = true;
                MessageBox.Show("Beklenmeyen bir hata oluştu. Ayrıntılar yerel hata kaydına yazıldı; uygulama güvenli biçimde kapatılacak.",
                    "AetherTranslator TR — Hata", MessageBoxButton.OK, MessageBoxImage.Error);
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
