using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MyFinderBattery
{
    public class TaskbarInfo
    {
        public IntPtr TrayHwnd;
        public Rect TrayRect;
        public Rect VisibleBarRect;
        public Rect TrayNotifyRect;
        public Rect RebarRect;
        public uint Edge; // 0=Left, 1=Top, 2=Right, 3=Bottom
        public bool IsAutoHide;
        public bool IsVisibleOnScreen;
    }

    // 任务栏精确几何探测与安全工作区计算（彻底解决自动隐藏任务栏压住悬浮窗问题）
    public static class TaskbarHelper
    {
        private const uint ABM_GETSTATE = 4;
        private const uint ABM_GETTASKBARPOS = 5;
        private const int ABS_AUTOHIDE = 1;

        public const uint ABE_LEFT = 0;
        public const uint ABE_TOP = 1;
        public const uint ABE_RIGHT = 2;
        public const uint ABE_BOTTOM = 3;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const uint GW_HWNDPREV = 3;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("shell32.dll")]
        private static extern IntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        public static IntPtr GetTrayWindowHandle()
        {
            return FindWindow("Shell_TrayWnd", null);
        }

        public static uint GetTrayProcessId()
        {
            IntPtr h = GetTrayWindowHandle();
            if (h == IntPtr.Zero) return 0;
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            return pid;
        }

        public static bool IsSystemTaskbarLight()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return false;
                    object val = key.GetValue("SystemUsesLightTheme");
                    if (val is int) return ((int)val) != 0;
                }
            }
            catch { }
            return false;
        }

        public static TaskbarInfo GetTaskbarInfo()
        {
            var info = new TaskbarInfo();
            info.Edge = ABE_BOTTOM;

            try
            {
                IntPtr tray = FindWindow("Shell_TrayWnd", null);
                if (tray == IntPtr.Zero) return info;
                info.TrayHwnd = tray;

                RECT tr;
                if (!GetWindowRect(tray, out tr)) return info;
                info.TrayRect = ToRect(tr);

                uint dpi = 96;
                try { uint d = GetDpiForWindow(tray); if (d > 0) dpi = d; }
                catch { }
                double dpiScale = dpi / 96.0;

                var abd = new APPBARDATA();
                abd.cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = tray;
                IntPtr state = SHAppBarMessage(ABM_GETSTATE, ref abd);
                info.IsAutoHide = (state.ToInt64() & ABS_AUTOHIDE) != 0;

                if (SHAppBarMessage(ABM_GETTASKBARPOS, ref abd) != IntPtr.Zero)
                {
                    info.Edge = abd.uEdge;
                }

                IntPtr notify = FindWindowEx(tray, IntPtr.Zero, "TrayNotifyWnd", null);
                if (notify != IntPtr.Zero)
                {
                    RECT nr;
                    if (GetWindowRect(notify, out nr)) info.TrayNotifyRect = ToRect(nr);
                }

                IntPtr rebar = FindWindowEx(tray, IntPtr.Zero, "ReBarWindow32", null);
                if (rebar != IntPtr.Zero)
                {
                    RECT rr;
                    if (GetWindowRect(rebar, out rr)) info.RebarRect = ToRect(rr);
                }

                double barHeight = info.RebarRect.Height >= 24.0
                    ? info.RebarRect.Height
                    : Math.Round(48.0 * dpiScale);

                if (info.Edge == ABE_TOP)
                {
                    double h = Math.Min(info.TrayRect.Height > 0 ? info.TrayRect.Height : barHeight, barHeight);
                    info.VisibleBarRect = new Rect(info.TrayRect.Left, info.TrayRect.Top, info.TrayRect.Width, h);
                }
                else if (info.Edge == ABE_LEFT || info.Edge == ABE_RIGHT)
                {
                    info.VisibleBarRect = info.TrayRect;
                }
                else
                {
                    // Win11 Shell_TrayWnd 顶部含阴影透明区，真实可见图标带贴紧 Bottom 边
                    double top = info.TrayRect.Bottom - barHeight;
                    info.VisibleBarRect = new Rect(info.TrayRect.Left, top, info.TrayRect.Width, barHeight);
                }

                var primary = Screen.PrimaryScreen;
                Rect scr = new Rect(primary.Bounds.Left, primary.Bounds.Top, primary.Bounds.Width, primary.Bounds.Height);
                Rect intersect = Rect.Intersect(info.VisibleBarRect, scr);
                info.IsVisibleOnScreen = !intersect.IsEmpty && intersect.Height > 12.0 && intersect.Width > 12.0;
            }
            catch (Exception ex)
            {
                Log.Warn("TaskbarHelper.GetTaskbarInfo", ex);
            }

            return info;
        }

        // 返回安全工作区（物理像素）：即使开启自动隐藏任务栏，也扣除任务栏弹起区域，防止悬浮窗被压在后面
        public static Rect GetSafeWorkArea(Screen screen)
        {
            if (screen == null) screen = Screen.PrimaryScreen;
            Rect wa = new Rect(screen.WorkingArea.Left, screen.WorkingArea.Top, screen.WorkingArea.Width, screen.WorkingArea.Height);

            if (!screen.Primary) return wa;

            TaskbarInfo info = GetTaskbarInfo();
            if (!info.IsAutoHide || info.TrayHwnd == IntPtr.Zero) return wa;

            // 自动隐藏状态下，WorkingArea == Bounds，需按弹起态高度/宽度与 DPI 缩放主动扣出安全区
            double dpiScale = 1.0;
            try
            {
                uint dpi = GetDpiForWindow(info.TrayHwnd);
                if (dpi > 0) dpiScale = dpi / 96.0;
            }
            catch { }

            double reserve = 0.0;
            try
            {
                var abd = new APPBARDATA();
                abd.cbSize = (uint)Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = info.TrayHwnd;
                if (SHAppBarMessage(ABM_GETTASKBARPOS, ref abd) != IntPtr.Zero)
                {
                    Rect popRect = ToRect(abd.rc);
                    if (info.Edge == ABE_BOTTOM || info.Edge == ABE_TOP)
                    {
                        reserve = Math.Max(info.VisibleBarRect.Height, Math.Min(popRect.Height, Math.Round(76.0 * dpiScale)));
                    }
                    else
                    {
                        reserve = Math.Max(Math.Round(48.0 * dpiScale), Math.Min(popRect.Width, Math.Round(96.0 * dpiScale)));
                    }
                }
            }
            catch { }

            if (reserve <= 0.0)
            {
                reserve = Math.Max(Math.Round(48.0 * dpiScale), info.VisibleBarRect.Height);
            }

            Rect bounds = new Rect(screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Width, screen.Bounds.Height);
            if (info.Edge == ABE_TOP)
            {
                double newTop = Math.Max(wa.Top, bounds.Top + reserve);
                return new Rect(wa.Left, newTop, wa.Width, Math.Max(100, wa.Bottom - newTop));
            }
            if (info.Edge == ABE_LEFT)
            {
                double newLeft = Math.Max(wa.Left, bounds.Left + reserve);
                return new Rect(newLeft, wa.Top, Math.Max(100, wa.Right - newLeft), wa.Height);
            }
            if (info.Edge == ABE_RIGHT)
            {
                double newRight = Math.Min(wa.Right, bounds.Right - reserve);
                return new Rect(wa.Left, wa.Top, Math.Max(100, newRight - wa.Left), wa.Height);
            }
            // 默认底部任务栏
            double newBottom = Math.Min(wa.Bottom, bounds.Bottom - reserve);
            return new Rect(wa.Left, wa.Top, wa.Width, Math.Max(100, newBottom - wa.Top));
        }

        // 判断光标是否进入主屏任务栏停靠热区（仅底/顶任务栏支持胶囊停靠）
        public static bool IsCursorInTaskbarZone(Point cursorPhys, Rect safeWorkAreaPhys, Rect screenBoundsPhys, uint edge)
        {
            if (cursorPhys.X < screenBoundsPhys.Left || cursorPhys.X > screenBoundsPhys.Right ||
                cursorPhys.Y < screenBoundsPhys.Top || cursorPhys.Y > screenBoundsPhys.Bottom)
            {
                return false;
            }

            if (edge == ABE_BOTTOM)
            {
                return cursorPhys.Y >= safeWorkAreaPhys.Bottom - 6.0;
            }
            if (edge == ABE_TOP)
            {
                return cursorPhys.Y <= safeWorkAreaPhys.Top + 6.0;
            }
            return false;
        }

        // 纯函数：计算任务栏组件停靠矩形（紧贴 TrayNotifyWnd 左侧，垂直居中于 VisibleBarRect，空间不足返回 Rect.Empty）
        public static Rect ComputeDockedRect(Rect visibleBarRect, Rect trayNotifyRect, Rect rebarRect, Size widgetPhys, int gapPx)
        {
            if (visibleBarRect.IsEmpty || trayNotifyRect.IsEmpty || widgetPhys.Width <= 0 || widgetPhys.Height <= 0)
            {
                return Rect.Empty;
            }

            double rightLimit = trayNotifyRect.Left - gapPx;
            double leftLimit = rebarRect.IsEmpty ? (visibleBarRect.Left + gapPx) : (rebarRect.Right + gapPx);
            double available = rightLimit - leftLimit;

            if (available < widgetPhys.Width)
            {
                return Rect.Empty;
            }

            double x = rightLimit - widgetPhys.Width;
            if (x < leftLimit) x = leftLimit;
            double y = visibleBarRect.Top + (visibleBarRect.Height - widgetPhys.Height) * 0.5;

            return new Rect(x, y, widgetPhys.Width, widgetPhys.Height);
        }

        // 纯函数：计算任务栏弹起态可见条矩形（兼容自动隐藏任务栏当前藏在屏幕外的情况）
        public static Rect ComputePoppedBarRect(TaskbarInfo info, Rect primaryBoundsPhys, double dpiScale)
        {
            if (primaryBoundsPhys.IsEmpty) return Rect.Empty;
            if (dpiScale <= 0.0) dpiScale = 1.0;

            uint edge = info != null ? info.Edge : ABE_BOTTOM;
            if (edge != ABE_BOTTOM && edge != ABE_TOP) return Rect.Empty;

            double barH = (info != null && info.VisibleBarRect.Height >= 24.0)
                ? info.VisibleBarRect.Height
                : Math.Round(48.0 * dpiScale);

            if (edge == ABE_TOP)
            {
                return new Rect(primaryBoundsPhys.Left, primaryBoundsPhys.Top, primaryBoundsPhys.Width, barH);
            }
            return new Rect(primaryBoundsPhys.Left, primaryBoundsPhys.Bottom - barH, primaryBoundsPhys.Width, barH);
        }

        // 纯函数：计算拖动时任务栏上的虚线停靠提示框位置（汽水音乐同款槽位）
        public static Rect ComputeDockGuideRect(Rect poppedBarRect, Rect trayNotifyRect, Rect rebarRect, Size guidePhys, int gapPx)
        {
            if (poppedBarRect.IsEmpty || guidePhys.Width <= 0 || guidePhys.Height <= 0)
            {
                return Rect.Empty;
            }

            double rightLimit = !trayNotifyRect.IsEmpty
                ? (trayNotifyRect.Left - gapPx)
                : (poppedBarRect.Right - 220.0);
            double leftLimit = !rebarRect.IsEmpty
                ? (rebarRect.Right + gapPx)
                : (poppedBarRect.Left + gapPx);

            double available = rightLimit - leftLimit;
            if (available < 100.0)
            {
                return Rect.Empty;
            }

            double w = Math.Min(available, guidePhys.Width);
            double h = Math.Min(Math.Max(24.0, poppedBarRect.Height - 6.0), guidePhys.Height);
            double x = rightLimit - w;
            if (x < leftLimit) x = leftLimit;
            double y = poppedBarRect.Top + (poppedBarRect.Height - h) * 0.5;

            return new Rect(x, y, w, h);
        }

        // 纯函数：判断光标是否进入任务栏停靠提示槽热区（左侧开始菜单/应用栏区不误触发）
        public static bool IsInDockGuideZone(Point cursorPhys, Rect guideRectPhys, Rect poppedBarRect, Rect rebarRect, uint edge)
        {
            if (guideRectPhys.IsEmpty || poppedBarRect.IsEmpty) return false;
            if (edge != ABE_BOTTOM && edge != ABE_TOP) return false;

            double gLeft = guideRectPhys.Left - 36.0;
            double gRight = guideRectPhys.Right + 36.0;
            double gTop = edge == ABE_BOTTOM ? (guideRectPhys.Top - 18.0) : poppedBarRect.Top;
            double gBottom = edge == ABE_BOTTOM ? poppedBarRect.Bottom : (guideRectPhys.Bottom + 18.0);

            if (cursorPhys.X >= gLeft && cursorPhys.X <= gRight &&
                cursorPhys.Y >= gTop && cursorPhys.Y <= gBottom)
            {
                return true;
            }

            double rightBarLeft = !rebarRect.IsEmpty ? rebarRect.Right : (guideRectPhys.Left - 36.0);
            double barTop = edge == ABE_BOTTOM ? (poppedBarRect.Top - 12.0) : poppedBarRect.Top;
            double barBottom = edge == ABE_BOTTOM ? poppedBarRect.Bottom : (poppedBarRect.Bottom + 12.0);

            return cursorPhys.X >= rightBarLeft && cursorPhys.X <= poppedBarRect.Right &&
                   cursorPhys.Y >= barTop && cursorPhys.Y <= barBottom;
        }

        // 零 IPC 内核 Z 序判定：判断 upperHwnd 是否位于 lowerHwnd 上方
        public static bool IsWindowAbove(IntPtr upperHwnd, IntPtr lowerHwnd)
        {
            if (upperHwnd == IntPtr.Zero || lowerHwnd == IntPtr.Zero || upperHwnd == lowerHwnd) return false;
            try
            {
                IntPtr cur = GetWindow(lowerHwnd, GW_HWNDPREV);
                int guard = 0;
                while (cur != IntPtr.Zero && guard < 128)
                {
                    if (cur == upperHwnd) return true;
                    cur = GetWindow(cur, GW_HWNDPREV);
                    guard++;
                }
            }
            catch { }
            return false;
        }

        // 强制维护三层叠放顺序：cardHwnd > guideHwnd > trayHwnd（仅在顺序被破坏时调用 SetWindowPos）
        public static void EnsureDragLayering(IntPtr cardHwnd, IntPtr guideHwnd, IntPtr trayHwnd)
        {
            try
            {
                bool guideAboveTray = (guideHwnd == IntPtr.Zero || trayHwnd == IntPtr.Zero) || IsWindowAbove(guideHwnd, trayHwnd);
                bool cardAboveGuide = (cardHwnd == IntPtr.Zero || guideHwnd == IntPtr.Zero) || IsWindowAbove(cardHwnd, guideHwnd);
                bool cardAboveTray = (cardHwnd == IntPtr.Zero || trayHwnd == IntPtr.Zero) || IsWindowAbove(cardHwnd, trayHwnd);

                if (guideAboveTray && cardAboveGuide && cardAboveTray) return;

                if (guideHwnd != IntPtr.Zero)
                {
                    SetWindowPos(guideHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
                if (cardHwnd != IntPtr.Zero)
                {
                    SetWindowPos(cardHwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                }
            }
            catch { }
        }

        // 快速判定任务栏当前是否已弹出可见（仅 GetWindowRect，零跨进程 IPC）
        public static bool IsTaskbarVisibleFast(IntPtr trayHwnd, Rect primaryBoundsPhys, uint edge)
        {
            if (trayHwnd == IntPtr.Zero || primaryBoundsPhys.IsEmpty) return true;
            try
            {
                RECT tr;
                if (!GetWindowRect(trayHwnd, out tr)) return true;
                if (edge == ABE_BOTTOM) return tr.Top < primaryBoundsPhys.Bottom - 20.0;
                if (edge == ABE_TOP) return tr.Bottom > primaryBoundsPhys.Top + 20.0;
            }
            catch { }
            return true;
        }

        // 临时唤醒自动隐藏任务栏（不修改注册表或系统自动隐藏设置，失焦后由系统自然收回）
        public static void WakeAutoHideTaskbar(IntPtr trayHwnd)
        {
            if (trayHwnd == IntPtr.Zero) return;
            try
            {
                SetForegroundWindow(trayHwnd);
            }
            catch { }
        }

        private static Rect ToRect(RECT r)
        {
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) return Rect.Empty;
            return new Rect(r.Left, r.Top, w, h);
        }
    }
}
