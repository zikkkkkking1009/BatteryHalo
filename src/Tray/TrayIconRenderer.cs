using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MyFinderBattery
{
    public class TrayIconRenderer : IDisposable
    {
        private Icon currentIcon;
        private int lastKey = -999;

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        // percent == null 表示暂无在线设备（仅画灰色轨道，不再和 0% 混为一谈）
        public Icon GetIcon(int? percent)
        {
            int key = percent.HasValue ? Math.Max(0, Math.Min(100, percent.Value)) : -1;
            if (key == lastKey && currentIcon != null)
            {
                return currentIcon;
            }

            Icon old = currentIcon;
            Icon created = Create(percent);
            currentIcon = created;
            lastKey = key;
            if (old != null) old.Dispose();
            return created;
        }

        public static Icon Create(int? batteryPercent)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    var rect = new RectangleF(4, 4, 24, 24);
                    Color trackColor = batteryPercent.HasValue
                        ? Color.FromArgb(90, 255, 255, 255)
                        : Color.FromArgb(140, BatteryPalette.GrayR, BatteryPalette.GrayG, BatteryPalette.GrayB);

                    using (var trackPen = new Pen(trackColor, 4.2f))
                    {
                        g.DrawEllipse(trackPen, rect);
                    }

                    if (batteryPercent.HasValue && batteryPercent.Value > 0)
                    {
                        int pct = Math.Min(100, batteryPercent.Value);
                        Color fillCol = BatteryPalette.GetDrawingColor(pct);

                        using (var pen = new Pen(fillCol, 4.2f))
                        {
                            pen.StartCap = LineCap.Round;
                            pen.EndCap = LineCap.Round;
                            if (pct >= 100)
                            {
                                g.DrawEllipse(pen, rect);
                            }
                            else
                            {
                                g.DrawArc(pen, rect, -90, 360f * pct / 100f);
                            }
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                var temp = Icon.FromHandle(hIcon);
                var clone = (Icon)temp.Clone();
                DestroyIcon(hIcon);
                return clone;
            }
        }

        public void Dispose()
        {
            if (currentIcon != null)
            {
                currentIcon.Dispose();
                currentIcon = null;
            }
        }
    }
}
