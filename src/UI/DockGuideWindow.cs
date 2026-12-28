using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MyFinderBattery
{
    // 汽水音乐同款任务栏虚线停靠槽（纯穿透提示窗，不抢焦点、不拦截自动隐藏任务栏唤醒）
    public class DockGuideWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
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

        private readonly Rectangle borderRect;
        private readonly TextBlock labelText;

        private readonly Brush idleDarkFill;
        private readonly Brush idleDarkStroke;
        private readonly Brush idleDarkText;

        private readonly Brush idleLightFill;
        private readonly Brush idleLightStroke;
        private readonly Brush idleLightText;

        private readonly Brush activeDarkFill;
        private readonly Brush activeLightFill;
        private readonly Brush activeStroke;
        private readonly Brush activeDarkText;
        private readonly Brush activeLightText;

        private bool isActive;
        private bool isLight;

        public IntPtr WindowHandle
        {
            get { return new WindowInteropHelper(this).Handle; }
        }

        public DockGuideWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            IsHitTestVisible = false;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            idleDarkFill = FreezeBrush(Color.FromArgb(148, 20, 22, 27));
            idleDarkStroke = FreezeBrush(Color.FromArgb(204, 255, 255, 255));
            idleDarkText = FreezeBrush(Color.FromArgb(232, 255, 255, 255));

            idleLightFill = FreezeBrush(Color.FromArgb(182, 242, 244, 248));
            idleLightStroke = FreezeBrush(Color.FromArgb(132, 30, 32, 38));
            idleLightText = FreezeBrush(Color.FromArgb(204, 28, 30, 36));

            activeDarkFill = FreezeBrush(Color.FromArgb(204, 18, 42, 27));
            activeLightFill = FreezeBrush(Color.FromArgb(204, 212, 246, 222));
            activeStroke = FreezeBrush(Color.FromArgb(236, 48, 209, 88));
            activeDarkText = FreezeBrush(Color.FromArgb(245, 255, 255, 255));
            activeLightText = FreezeBrush(Color.FromArgb(245, 18, 62, 32));

            var host = new Grid { IsHitTestVisible = false };

            borderRect = new Rectangle
            {
                RadiusX = 10,
                RadiusY = 10,
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection(new double[] { 5.0, 4.0 }),
                StrokeDashCap = PenLineCap.Round,
                Margin = new Thickness(1),
                Fill = idleDarkFill,
                Stroke = idleDarkStroke,
                IsHitTestVisible = false
            };

            labelText = new TextBlock
            {
                Text = "拖至此处停靠",
                FontSize = 11.5,
                FontWeight = FontWeights.Normal,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                Foreground = idleDarkText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            host.Children.Add(borderRect);
            host.Children.Add(labelText);
            Content = host;

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT);
            };
        }

        public void ShowAt(Rect guidePhys, double dpiX, double dpiY, bool isLightTaskbar)
        {
            if (guidePhys.IsEmpty)
            {
                HideGuide();
                return;
            }
            if (dpiX <= 0) dpiX = 1.0;
            if (dpiY <= 0) dpiY = 1.0;

            isLight = isLightTaskbar;
            isActive = false;
            ApplyVisualState();

            Left = guidePhys.Left / dpiX;
            Top = guidePhys.Top / dpiY;
            Width = Math.Max(80.0, guidePhys.Width / dpiX);
            Height = Math.Max(24.0, guidePhys.Height / dpiY);

            if (!IsVisible) Show();

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
        }

        public void SetActive(bool active)
        {
            if (isActive == active) return;
            isActive = active;
            ApplyVisualState();
        }

        public void HideGuide()
        {
            isActive = false;
            if (IsVisible) Hide();
        }

        private void ApplyVisualState()
        {
            if (isActive)
            {
                borderRect.Fill = isLight ? activeLightFill : activeDarkFill;
                borderRect.Stroke = activeStroke;
                labelText.Foreground = isLight ? activeLightText : activeDarkText;
                labelText.FontWeight = FontWeights.SemiBold;
                labelText.Text = "松手停靠";
            }
            else
            {
                borderRect.Fill = isLight ? idleLightFill : idleDarkFill;
                borderRect.Stroke = isLight ? idleLightStroke : idleDarkStroke;
                labelText.Foreground = isLight ? idleLightText : idleDarkText;
                labelText.FontWeight = FontWeights.Normal;
                labelText.Text = "拖至此处停靠";
            }
        }

        private static Brush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
