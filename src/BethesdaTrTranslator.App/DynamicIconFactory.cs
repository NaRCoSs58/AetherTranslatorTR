using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BethesdaTrTranslator.App
{
    public enum AppVisualMode
    {
        Bethesda,
        Skyrim,
        Fallout4,
        Fallout76,
        Fallout3,
        FalloutNV,
        OblivionClassic,
        OblivionRemastered
    }

    /// <summary>
    /// Renders high-DPI dynamic Window & Windows Taskbar icons from real embedded game artworks
    /// (Bethesda Cog -> Skyrim Seal -> Fallout 4 Power Armor -> Fallout 76 -> Fallout 3 -> Fallout: New Vegas).
    /// </summary>
    public static class DynamicIconFactory
    {
        private const int WM_SETICON = 0x0080;
        private static readonly IntPtr ICON_SMALL = new(0);
        private static readonly IntPtr ICON_BIG = new(1);
        private static readonly Dictionary<AppVisualMode, (IntPtr Small, IntPtr Big, ImageSource Wpf)> Cache = new();
        private static readonly Dictionary<string, ImageSource?> AssetCache = new(StringComparer.OrdinalIgnoreCase);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static void ApplyWindowAndTaskbarIcon(Window window, AppVisualMode mode)
        {
            try
            {
                var entry = GetOrCreate(mode);
                window.Icon = entry.Wpf;
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    if (entry.Small != IntPtr.Zero) SendMessage(hwnd, WM_SETICON, ICON_SMALL, entry.Small);
                    if (entry.Big != IntPtr.Zero) SendMessage(hwnd, WM_SETICON, ICON_BIG, entry.Big);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or ExternalException or ObjectDisposedException) { }
        }

        public static void DisposeNativeIcons()
        {
            foreach (var entry in Cache.Values)
            {
                if (entry.Small != IntPtr.Zero) DestroyIcon(entry.Small);
                if (entry.Big != IntPtr.Zero && entry.Big != entry.Small) DestroyIcon(entry.Big);
            }
            Cache.Clear();
        }

        private static ImageSource? LoadAsset(string fileName)
        {
            if (AssetCache.TryGetValue(fileName, out var cached))
                return cached;
            try
            {
                var uri = new Uri($"pack://application:,,,/AetherTranslatorTR;component/Assets/{fileName}", UriKind.Absolute);
                var bmp = new BitmapImage(uri);
                bmp.Freeze();
                AssetCache[fileName] = bmp;
                return bmp;
            }
            catch
            {
                AssetCache[fileName] = null;
                return null;
            }
        }

        private static (IntPtr Small, IntPtr Big, ImageSource Wpf) GetOrCreate(AppVisualMode mode)
        {
            if (Cache.TryGetValue(mode, out var cached))
                return cached;

            BitmapFrame wpf;
            IntPtr hSmall = IntPtr.Zero;
            IntPtr hBig = IntPtr.Zero;
            try
            {
                wpf = CreateBitmapFrame(mode, 64);
                hSmall = CreateNativeHIcon(mode, 32);
                hBig = CreateNativeHIcon(mode, 64);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or ExternalException or IOException or ObjectDisposedException)
            {
                if (hSmall != IntPtr.Zero) DestroyIcon(hSmall);
                if (hBig != IntPtr.Zero && hBig != hSmall) DestroyIcon(hBig);
                wpf = CreateFallbackFrame();
            }
            var entry = (hSmall, hBig, (ImageSource)wpf);
            Cache[mode] = entry;
            return entry;
        }

        public static ImageSource CreateWindowIcon(AppVisualMode mode) => GetOrCreate(mode).Wpf;

        private static BitmapFrame CreateFallbackFrame()
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(24, 27, 34)), null, new Rect(0, 0, 64, 64));
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(220, 226, 235)), null, new Point(32, 32), 22, 22);
            }
            var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return BitmapFrame.Create(bitmap);
        }

        private static BitmapFrame CreateBitmapFrame(AppVisualMode mode, int size)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                DrawModeIcon(dc, mode, size);
            }

            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);

            using var ms = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            encoder.Save(ms);
            ms.Position = 0;

            var decoder = new PngBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }

        private static IntPtr CreateNativeHIcon(AppVisualMode mode, int size)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                DrawModeIcon(dc, mode, size);
            }

            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);

            using var ms = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            encoder.Save(ms);
            ms.Position = 0;

            using var bmp = new System.Drawing.Bitmap(ms);
            return bmp.GetHicon();
        }

        private static void DrawModeIcon(DrawingContext dc, AppVisualMode mode, int size)
        {
            double scale = size / 64.0;
            dc.PushTransform(new ScaleTransform(scale, scale));
            switch (mode)
            {
                case AppVisualMode.Skyrim:
                    DrawCircularAssetIcon(dc, "skyrim_seal_metallic.png", Color.FromRgb(4, 5, 7), Color.FromRgb(220, 226, 235), inset: 6);
                    break;
                case AppVisualMode.Fallout4:
                    DrawCroppedCoverIcon(dc, "fallout4_vaultboy_icon.png", Color.FromRgb(234, 179, 8), new Rect(0, 0, 1, 1));
                    break;
                case AppVisualMode.Fallout76:
                    DrawCroppedCoverIcon(dc, "Slides/f76_cobra.jpg", Color.FromRgb(74, 222, 128), new Rect(0.24, 0.08, 0.52, 0.84));
                    break;
                case AppVisualMode.Fallout3:
                    DrawCroppedCoverIcon(dc, "fallout3_cover.jpg", Color.FromRgb(74, 222, 128), new Rect(0.24, 0.08, 0.54, 0.86));
                    break;
                case AppVisualMode.FalloutNV:
                    DrawCroppedCoverIcon(dc, "fallout_nv_cover.jpg", Color.FromRgb(255, 179, 71), new Rect(0.54, 0.04, 0.44, 0.74));
                    break;
                case AppVisualMode.OblivionClassic:
                    DrawCroppedCoverIcon(dc, "oblivion_logo.png", Color.FromRgb(194, 160, 91), new Rect(0.02, 0.02, 0.96, 0.96));
                    break;
                case AppVisualMode.OblivionRemastered:
                    DrawCroppedCoverIcon(dc, "oblivion_logo.png", Color.FromRgb(174, 195, 211), new Rect(0.02, 0.02, 0.96, 0.96));
                    break;
                default:
                    var cog = LoadAsset("bethesda_cog_icon.png");
                    if (cog != null)
                        dc.DrawImage(cog, new Rect(0, 0, 64, 64));
                    break;
            }
            dc.Pop();
        }

        private static void DrawCircularAssetIcon(DrawingContext dc, string fileName, Color bgCol, Color borderCol, double inset)
        {
            dc.DrawEllipse(new SolidColorBrush(bgCol), new Pen(new SolidColorBrush(borderCol), 3.0), new Point(32, 32), 29, 29);
            var img = LoadAsset(fileName);
            if (img != null)
                dc.DrawImage(img, new Rect(inset, inset, 64 - 2 * inset, 64 - 2 * inset));
        }

        private static void DrawCroppedCoverIcon(DrawingContext dc, string fileName, Color borderCol, Rect viewbox)
        {
            var img = LoadAsset(fileName);
            var bg = new SolidColorBrush(Color.FromRgb(10, 12, 16));
            var clip = new RectangleGeometry(new Rect(3, 3, 58, 58), 11, 11);
            dc.PushClip(clip);
            dc.DrawRectangle(bg, null, new Rect(3, 3, 58, 58));
            if (img != null)
            {
                var brush = new ImageBrush(img)
                {
                    Viewbox = viewbox,
                    ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
                    Stretch = Stretch.UniformToFill
                };
                dc.DrawRectangle(brush, null, new Rect(3, 3, 58, 58));
            }
            dc.Pop();
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(borderCol), 2.8), new Rect(3, 3, 58, 58), 11, 11);
        }
    }
}
