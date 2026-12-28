using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MyFinderBattery
{
    public static class FullscreenDetector
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO monitorInfo);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        public static bool IsFullscreenAppActive()
        {
            try
            {
                IntPtr hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero || hwnd == GetShellWindow()) return false;

                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == (uint)Process.GetCurrentProcess().Id) return false;

                var cls = new StringBuilder(128);
                GetClassName(hwnd, cls, cls.Capacity);
                string className = cls.ToString();
                if (string.Equals(className, "Progman", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(className, "WorkerW", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(className, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(className, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                RECT windowRect;
                if (!GetWindowRect(hwnd, out windowRect)) return false;

                IntPtr monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
                if (monitor == IntPtr.Zero) return false;

                var info = new MONITORINFO();
                info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(monitor, ref info)) return false;

                const int tolerance = 3;
                return windowRect.Left <= info.rcMonitor.Left + tolerance &&
                       windowRect.Top <= info.rcMonitor.Top + tolerance &&
                       windowRect.Right >= info.rcMonitor.Right - tolerance &&
                       windowRect.Bottom >= info.rcMonitor.Bottom - tolerance;
            }
            catch (Exception ex)
            {
                Log.Warn("FullscreenDetector.IsFullscreenAppActive", ex);
                return false;
            }
        }
    }
}
