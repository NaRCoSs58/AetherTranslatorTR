using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace BethesdaTrTranslator.App
{
    /// <summary>
    /// Çerçevesiz (WindowChrome) pencere tam ekranda taşma yapıp alt kısmı / başlık düğmelerini
    /// ekran dışına itiyordu. Tam ekran boyutu, penceresinin bulunduğu monitörün çalışma alanına
    /// (görev çubuğu hariç) sabitlenir; çözünürlük ve DPI ne olursa olsun içerik sığar.
    /// </summary>
    internal static class WindowMaximizeFix
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        public static void Attach(Window window)
        {
            var source = (HwndSource?)PresentationSource.FromVisual(window);
            source?.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (msg != WM_GETMINMAXINFO) return IntPtr.Zero;
                var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                    if (GetMonitorInfo(monitor, ref mi))
                    {
                        info.ptMaxPosition.x = mi.rcWork.left - mi.rcMonitor.left;
                        info.ptMaxPosition.y = mi.rcWork.top - mi.rcMonitor.top;
                        info.ptMaxSize.x = mi.rcWork.right - mi.rcWork.left;
                        info.ptMaxSize.y = mi.rcWork.bottom - mi.rcWork.top;
                        Marshal.StructureToPtr(info, lParam, true);
                    }
                }
                handled = true;
                return IntPtr.Zero;
            });
        }

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO { public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize; }
        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    }
}
