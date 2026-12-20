using System;
using System.IO;
using System.Security;
using System.Windows.Media;
using System.Windows.Threading;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Gerçek Windows 10/11 bildirimi (Eylem Merkezi'ne düşer) ve oyuna özel kısa bitiş sesi.
    /// Ses dosyaları orijinal haliyle %LOCALAPPDATA%\AetherTranslatorTR\Sounds içinde durur; kesilmez,
    /// yalnızca ilk birkaç saniyesi çalınır ve sonu yumuşakça kısılır.
    /// </summary>
    internal static class NotificationService
    {
        private const string Aumid = "AetherTranslatorTR.App";
        private static bool _registered;
        private static MediaPlayer? _player;
        private static DispatcherTimer? _fadeTimer;

        private static void EnsureRegistered()
        {
            if (_registered) return;
            _registered = true;
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + Aumid);
                key?.SetValue("DisplayName", "AetherTranslator TR");
                key?.SetValue("ShowInSettings", 1, RegistryValueKind.DWord);
            }
            catch (Exception) { }
        }

        /// <summary>Paket içi bir görseli (pack URI) diske çıkarıp yolunu verir; bildirimde oyun simgesi için.</summary>
        public static string? ExtractIcon(Uri packUri)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherTranslatorTR", "Icons");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, Path.GetFileName(packUri.AbsolutePath));
                if (!File.Exists(path))
                {
                    var info = System.Windows.Application.GetResourceStream(packUri);
                    if (info == null) return null;
                    using var src = info.Stream; using var dst = File.Create(path);
                    src.CopyTo(dst);
                }
                return path;
            }
            catch (Exception) { return null; }
        }

        public static bool ShowToast(string title, string text, string? iconPath = null)
        {
            try
            {
                EnsureRegistered();
                var doc = new XmlDocument();
                string logo = !string.IsNullOrEmpty(iconPath) && File.Exists(iconPath)
                    ? "<image placement=\"appLogoOverride\" src=\"" + SecurityElement.Escape(new Uri(iconPath).AbsoluteUri) + "\"/>" : "";
                doc.LoadXml("<toast><visual><binding template=\"ToastGeneric\">" + logo + "<text>" + SecurityElement.Escape(title) +
                            "</text><text>" + SecurityElement.Escape(text) + "</text></binding></visual><audio silent=\"true\"/></toast>");
                ToastNotificationManager.CreateToastNotifier(Aumid).Show(new ToastNotification(doc));
                return true;
            }
            catch (Exception) { return false; }
        }

        private static string? SoundFor(GameType type) => type switch
        {
            GameType.SkyrimSE or GameType.SkyrimLE or GameType.SkyrimVR => "skyrim.mp3",
            GameType.OblivionClassic => "oblivion_classic.mp3",
            GameType.OblivionRemastered => "oblivion_remastered.mp3",
            GameType.Fallout3 => "fallout3.mp3",
            GameType.FalloutNV => "falloutnv.mp3",
            GameType.Fallout4 or GameType.Fallout4VR => "fallout4.mp3",
            GameType.Fallout76 => "fallout76.mp3",
            _ => null
        };

        /// <summary>Bitiş sesini ~5 saniye çalar, son 1,2 saniyede kısarak keser. UI iş parçacığından çağrılmalı.</summary>
        public static void PlayCompletionSound(GameType type, double volume)
        {
            try
            {
                string? name = SoundFor(type);
                if (name == null) return;
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AetherTranslatorTR", "Sounds", name);
                if (!File.Exists(path)) return;
                StopSound();
                double vol = Math.Clamp(volume <= 0 ? 0.6 : volume, 0.1, 1.0);
                var player = new MediaPlayer { Volume = vol };
                _player = player;
                player.Open(new Uri(path));
                player.Play();
                var started = DateTime.UtcNow;
                const double total = 5.0, fade = 1.2;
                _fadeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
                _fadeTimer.Tick += (_, _) =>
                {
                    double t = (DateTime.UtcNow - started).TotalSeconds;
                    if (t >= total) { StopSound(); return; }
                    if (t > total - fade) player.Volume = vol * Math.Max(0, (total - t) / fade);
                };
                _fadeTimer.Start();
            }
            catch (Exception) { }
        }

        private static void StopSound()
        {
            try { _fadeTimer?.Stop(); } catch { }
            _fadeTimer = null;
            try { _player?.Stop(); _player?.Close(); } catch { }
            _player = null;
        }
    }
}
