using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MyFinderBattery
{
    // 图 2 同款：精准停靠在 Win11 任务栏右侧（TrayNotifyWnd 左侧）的状态栏小组件
    // - WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE：绝不抢当前窗口焦点，不进 Alt+Tab
    // - 120ms 轻量轮询同步（仅停靠态启用，零 SetWinEventHook 原生回调，彻底避免 CLR 0x80131506 崩溃）
    // - 左键点击在组件上方安全工作区展开完整液态玻璃大卡片，右键弹出托盘菜单
    public class TaskbarWidgetWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private readonly AppSettings settings;
        private readonly Border pillBorder;
        private readonly StackPanel chipPanel;
        private readonly DispatcherTimer syncTimer;
        private Rect lastTrayRect;
        private Rect lastDockedPhys;
        private int zOrderTick;
        private bool widgetEnabled = true;
        private bool isHovered;
        private bool isTaskbarLight;
        private bool pointerDown;
        private bool dragFired;
        private System.Drawing.Point pressCursor;
        private List<DeviceInfo> lastDevices = new List<DeviceInfo>();

        public event Action<System.Drawing.Point> WidgetClicked;
        public event Action<System.Drawing.Point> DragOutRequested;
        public event Action WidgetRightClicked;

        public IntPtr WindowHandle
        {
            get { return new WindowInteropHelper(this).Handle; }
        }

        public TaskbarWidgetWindow(AppSettings settings)
        {
            this.settings = settings ?? new AppSettings();
            isTaskbarLight = TaskbarHelper.IsSystemTaskbarLight();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            chipPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            pillBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0.8),
                BorderBrush = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = chipPanel
            };

            pillBorder.MouseEnter += delegate { isHovered = true; UpdatePillVisual(); };
            pillBorder.MouseLeave += delegate { isHovered = false; UpdatePillVisual(); };
            pillBorder.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                pointerDown = true;
                dragFired = false;
                pressCursor = System.Windows.Forms.Cursor.Position;
                pillBorder.CaptureMouse();
                e.Handled = true;
            };
            pillBorder.PreviewMouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
            {
                if (!pointerDown || dragFired) return;
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    pointerDown = false;
                    try { pillBorder.ReleaseMouseCapture(); } catch { }
                    return;
                }
                System.Drawing.Point cur = System.Windows.Forms.Cursor.Position;
                if (Math.Abs(cur.X - pressCursor.X) >= 6 || Math.Abs(cur.Y - pressCursor.Y) >= 6)
                {
                    dragFired = true;
                    pointerDown = false;
                    try { pillBorder.ReleaseMouseCapture(); } catch { }
                    Hide();
                    if (DragOutRequested != null) DragOutRequested(cur);
                    e.Handled = true;
                }
            };
            pillBorder.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                bool wasClick = pointerDown && !dragFired;
                pointerDown = false;
                dragFired = false;
                try { pillBorder.ReleaseMouseCapture(); } catch { }
                e.Handled = true;
                if (wasClick && WidgetClicked != null)
                {
                    WidgetClicked(System.Windows.Forms.Cursor.Position);
                }
            };
            pillBorder.LostMouseCapture += delegate
            {
                pointerDown = false;
            };
            pillBorder.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (WidgetRightClicked != null) WidgetRightClicked();
            };

            Content = pillBorder;

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            };

            Closed += delegate
            {
                if (syncTimer != null) syncTimer.Stop();
            };

            syncTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
            syncTimer.Interval = TimeSpan.FromMilliseconds(120);
            syncTimer.Tick += delegate { SyncWithTaskbar(); };

            RebuildChips();
        }

        public void SetEnabled(bool enabled)
        {
            widgetEnabled = enabled;
            if (!enabled)
            {
                if (syncTimer != null) syncTimer.Stop();
                if (IsVisible) Hide();
            }
            else
            {
                zOrderTick = 0;
                SyncWithTaskbar();
                if (syncTimer != null && !syncTimer.IsEnabled) syncTimer.Start();
            }
        }

        public void UpdateDevices(List<DeviceInfo> devices)
        {
            lastDevices = new List<DeviceInfo>();
            if (devices != null)
            {
                foreach (var d in devices)
                {
                    if (d != null && d.IsConnected)
                    {
                        lastDevices.Add(d);
                    }
                }
            }
            isTaskbarLight = TaskbarHelper.IsSystemTaskbarLight();
            RebuildChips();
            if (widgetEnabled) SyncWithTaskbar();
        }

        private void RebuildChips()
        {
            chipPanel.Children.Clear();

            Color textCol = isTaskbarLight
                ? Color.FromArgb(245, 24, 24, 28)
                : Color.FromArgb(242, 245, 245, 248);
            var textBrush = new SolidColorBrush(textCol);
            textBrush.Freeze();

            if (lastDevices.Count == 0)
            {
                var ring = new BatteryRing(2.5) { Width = 20, Height = 20 };
                ring.RingColor = Color.FromArgb(255, BatteryPalette.GrayR, BatteryPalette.GrayG, BatteryPalette.GrayB);
                ring.SetPercent(0, false);
                chipPanel.Children.Add(ring);
                chipPanel.Children.Add(new TextBlock
                {
                    Text = "—",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = new FontFamily("Segoe UI"),
                    Foreground = textBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0)
                });
                UpdatePillVisual();
                return;
            }

            int maxCount = Math.Min(lastDevices.Count, 4);
            for (int i = 0; i < maxCount; i++)
            {
                var d = lastDevices[i];
                var item = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(i == 0 ? 0 : 9, 0, 0, 0),
                    ToolTip = (d.Name ?? "") + " " + d.BatteryText + (d.IsCharging ? " 充电中" : "")
                };

                var ringBox = new Grid { Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center };
                var ring = new BatteryRing(2.4) { Width = 22, Height = 22 };
                Color rc = BatteryPalette.GetMediaColor(d.BatteryLevel);
                ring.RingColor = rc;
                ring.SetPercent(d.BatteryLevel.HasValue ? d.BatteryLevel.Value : 0, false);
                ring.HaloAlpha = 0.14;

                var glyph = new DeviceGlyph
                {
                    Width = 10,
                    Height = 10,
                    Kind = d.DeviceType,
                    IsLightTheme = isTaskbarLight,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ringBox.Children.Add(ring);
                ringBox.Children.Add(glyph);

                var pct = new TextBlock
                {
                    Text = d.BatteryLevel.HasValue ? d.BatteryLevel.Value + "%" : "—",
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    FontFamily = new FontFamily("Segoe UI"),
                    Foreground = textBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3.5, 0, 0, 0)
                };

                item.Children.Add(ringBox);
                item.Children.Add(pct);

                if (d.IsCharging)
                {
                    var boltBrush = new SolidColorBrush(rc);
                    boltBrush.Freeze();
                    item.Children.Add(new TextBlock
                    {
                        Text = "\uE945",
                        FontFamily = ResolveIconFont(),
                        FontSize = 8.5,
                        Foreground = boltBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(1.5, 1, 0, 0)
                    });
                }

                chipPanel.Children.Add(item);
            }

            UpdatePillVisual();
        }

        private void UpdatePillVisual()
        {
            if (isHovered)
            {
                pillBorder.Background = isTaskbarLight
                    ? new SolidColorBrush(Color.FromArgb(24, 0, 0, 0))
                    : new SolidColorBrush(Color.FromArgb(28, 255, 255, 255));
                pillBorder.BorderBrush = isTaskbarLight
                    ? new SolidColorBrush(Color.FromArgb(28, 0, 0, 0))
                    : new SolidColorBrush(Color.FromArgb(34, 255, 255, 255));
            }
            else
            {
                pillBorder.Background = Brushes.Transparent;
                pillBorder.BorderBrush = Brushes.Transparent;
            }
        }

        public void SyncWithTaskbar()
        {
            if (!widgetEnabled || FullscreenDetector.IsFullscreenAppActive())
            {
                if (IsVisible) Hide();
                return;
            }

            TaskbarInfo info = TaskbarHelper.GetTaskbarInfo();
            if (info.TrayHwnd == IntPtr.Zero || !info.IsVisibleOnScreen ||
                (info.Edge != TaskbarHelper.ABE_BOTTOM && info.Edge != TaskbarHelper.ABE_TOP))
            {
                if (IsVisible) Hide();
                return;
            }

            double dpiX, dpiY;
            GetDpiScale(out dpiX, out dpiY);

            double hDip = Math.Min(36.0, Math.Max(26.0, info.VisibleBarRect.Height / dpiY - 8.0));
            pillBorder.Height = hDip;

            chipPanel.Measure(new Size(double.PositiveInfinity, hDip));
            double wDip = chipPanel.DesiredSize.Width + pillBorder.Padding.Left + pillBorder.Padding.Right + 2.0;
            if (Math.Abs(ActualWidth - wDip) > 2.0) UpdateLayout();
            if (ActualWidth > 0 && Math.Abs(ActualWidth - wDip) <= 2.0) wDip = ActualWidth;

            Size widgetPhys = new Size(wDip * dpiX, hDip * dpiY);
            int gapPx = (int)Math.Round(6.0 * dpiX);
            Rect dockedPhys = TaskbarHelper.ComputeDockedRect(info.VisibleBarRect, info.TrayNotifyRect, info.RebarRect, widgetPhys, gapPx);

            if (dockedPhys.IsEmpty)
            {
                if (IsVisible) Hide();
                return;
            }

            bool posChanged = !info.TrayRect.Equals(lastTrayRect) || !dockedPhys.Equals(lastDockedPhys);
            lastTrayRect = info.TrayRect;
            lastDockedPhys = dockedPhys;

            double targetLeft = dockedPhys.Left / dpiX;
            double targetTop = dockedPhys.Top / dpiY;

            if (Math.Abs(Left - targetLeft) > 0.5) Left = targetLeft;
            if (Math.Abs(Top - targetTop) > 0.5) Top = targetTop;

            bool justShown = false;
            if (!IsVisible)
            {
                Show();
                justShown = true;
            }

            zOrderTick++;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            bool behindTray = (hwnd != IntPtr.Zero && info.TrayHwnd != IntPtr.Zero && !TaskbarHelper.IsWindowAbove(hwnd, info.TrayHwnd));
            if (justShown || posChanged || behindTray || zOrderTick >= 4)
            {
                zOrderTick = 0;
                if (hwnd != IntPtr.Zero)
                {
                    // 确保永远压在 Shell_TrayWnd 上方，且不抢焦点
                    SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                }
            }
        }

        private void GetDpiScale(out double dpiX, out double dpiY)
        {
            dpiX = 1.0;
            dpiY = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                Matrix m = source.CompositionTarget.TransformToDevice;
                dpiX = m.M11 > 0 ? m.M11 : 1.0;
                dpiY = m.M22 > 0 ? m.M22 : 1.0;
            }
        }

        private static FontFamily ResolveIconFont()
        {
            try
            {
                foreach (var ff in Fonts.SystemFontFamilies)
                {
                    if (string.Equals(ff.Source, "Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
                        return ff;
                }
            }
            catch { }
            return new FontFamily("Segoe MDL2 Assets");
        }
    }
}
