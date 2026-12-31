using BethesdaTrTranslator.Core;
using System;
using System.IO;
using System.Security;
using BethesdaTrTranslator.Core.Models;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Gerçek Windows 10/11 bildirimi (Eylem Merkezi'ne düşer) ve oyuna özel kısa bitiş sesi.
    /// Ses dosyaları orijinal haliyle %LOCALAPPDATA%\ArvelionTranslator\Sounds içinde durur; kesilmez,
    /// yalnızca ilk birkaç saniyesi çalınır ve sonu yumuşakça kısılır.
    /// </summary>
    internal static class NotificationService
    {
        private const string Aumid = "ArvelionTranslator.App";
        private static bool _registered;

        private static void EnsureRegistered()
        {
            if (_registered) return;
            _registered = true;
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + Aumid);
                key?.SetValue("DisplayName", "Arvelion Translator");
                key?.SetValue("ShowInSettings", 1, RegistryValueKind.DWord);
            }
            catch (Exception) { }
        }

        /// <summary>Paket içi bir görseli (pack URI) diske çıkarıp yolunu verir; bildirimde oyun simgesi için.</summary>
        public static string? ExtractIcon(Uri packUri)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "Icons");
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

        /// <summary>
        /// Biten işin müziğini sıraya koyar. Art arda bitenler sırayla, her biri kendi oyununun sesiyle çalar;
        /// üçü birden bittiyse tek ortak bitiş sesi çalar.
        /// </summary>
        public static void QueueCompletionSound(GameType type, double volume) =>
            Sounds.Enqueue(SoundFor(type) is { } name
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "Sounds", name)
                : string.Empty, volume <= 0 ? 0.6 : volume);

        private static readonly CompletionSoundQueue Sounds = new(CompletionSoundQueue.Play);
    }
}