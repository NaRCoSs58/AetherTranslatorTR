using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace BethesdaTrTranslator.App
{
    public partial class MainWindow
    {
        private sealed record Placement(double Left, double Top, double Width, double Height, bool Maximized);
        private DispatcherTimer? _placementTimer;

        /// <summary>Ana ekrandaysa çalışma alanına sığdırılıp ortalanır; ikinci ekrandaki yer olduğu gibi kalır.</summary>
        internal static (double, double, double, double) OpeningPlace(Rect saved, Rect area)
        {
            if (!area.Contains(new Point(saved.Left + saved.Width / 2, saved.Top + 20))) return (saved.Left, saved.Top, saved.Width, saved.Height);
            double w = Math.Min(saved.Width, area.Width), h = Math.Min(saved.Height, area.Height);
            return (area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
        }

        /// <summary>Pencere kapandığı boyutta, ana ekranda ortalı açılır (iki yanda eşit boşluk); ilk açılışta ekranı kaplar.</summary>
        private void KeepWindowPlacement()
        {
            if (App.IsPreview) return;
            string file = Path.Combine(_appDataRoot, "pencere.json");
            try
            {
                var p = File.Exists(file) ? JsonSerializer.Deserialize<Placement>(File.ReadAllText(file)) : null;
                var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                if (p != null && p.Width >= MinWidth && p.Height >= MinHeight && p.Width <= screen.Width + 40 && p.Height <= screen.Height + 40 && screen.Contains(new Point(p.Left + p.Width / 2, p.Top + 20)))
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    (Left, Top, Width, Height) = OpeningPlace(new Rect(p.Left, p.Top, p.Width, p.Height), SystemParameters.WorkArea);
                }
                if (p?.Maximized != false) WindowState = WindowState.Maximized;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException) { }

            // Program zorla kapatılsa da son durum kalsın diye değişiklikten kısa süre sonra yazılır.
            _placementTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _placementTimer.Tick += (_, _) =>
            {
                _placementTimer.Stop();
                if (WindowState == WindowState.Minimized || !IsVisible) return;
                var b = WindowState == WindowState.Maximized ? RestoreBounds : new Rect(Left, Top, Width, Height);
                if (b.IsEmpty) return;
                try { File.WriteAllText(file, JsonSerializer.Serialize(new Placement(b.Left, b.Top, b.Width, b.Height, WindowState == WindowState.Maximized))); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
            };
            void Later() { _placementTimer.Stop(); _placementTimer.Start(); }
            SizeChanged += (_, _) => Later();
            LocationChanged += (_, _) => Later();
            StateChanged += (_, _) => Later();
        }
    }
}
