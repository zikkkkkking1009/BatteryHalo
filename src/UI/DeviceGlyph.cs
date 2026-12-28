using System;
using System.Windows;
using System.Windows.Media;

namespace MyFinderBattery
{
    // 设备类型矢量图标（支持连续 ThemeMix 平滑深浅色过渡）
    public class DeviceGlyph : FrameworkElement
    {
        private string kind = "";
        private double themeMix;

        public string Kind
        {
            get { return kind; }
            set
            {
                if (kind != value)
                {
                    kind = value;
                    InvalidateVisual();
                }
            }
        }

        public bool IsLightTheme
        {
            get { return themeMix > 0.5; }
            set { ThemeMix = value ? 1.0 : 0.0; }
        }

        public double ThemeMix
        {
            get { return themeMix; }
            set
            {
                double clamped = ThemeLerp.Clamp01(value);
                if (Math.Abs(themeMix - clamped) > 0.004)
                {
                    themeMix = clamped;
                    InvalidateVisual();
                }
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;

            var mainBrush = ThemeLerp.CreateBrush(Color.FromArgb(236, 255, 255, 255), Color.FromArgb(228, 28, 28, 30), themeMix);
            var dotBrush = ThemeLerp.CreateBrush(Color.FromArgb(160, 255, 255, 255), Color.FromArgb(148, 28, 28, 30), themeMix);
            var padDotBrush = ThemeLerp.CreateBrush(Color.FromArgb(210, 255, 255, 255), Color.FromArgb(192, 28, 28, 30), themeMix);

            var pen = new Pen(mainBrush, 1.55);
            pen.StartLineCap = PenLineCap.Round;
            pen.EndLineCap = PenLineCap.Round;
            pen.LineJoin = PenLineJoin.Round;
            pen.Freeze();

            var spacePen = new Pen(dotBrush, 1.25);
            spacePen.StartLineCap = PenLineCap.Round;
            spacePen.EndLineCap = PenLineCap.Round;
            spacePen.Freeze();

            dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2.0, (ActualHeight - size) / 2.0));
            dc.PushTransform(new ScaleTransform(size / 24.0, size / 24.0));

            string k = (Kind ?? "").ToLowerInvariant();

            if (k == "keyboard")
            {
                dc.DrawRoundedRectangle(null, pen, new Rect(2.5, 7.5, 19, 9.5), 2, 2);
                for (int r = 0; r < 2; r++)
                {
                    for (int c = 0; c < 5; c++)
                    {
                        dc.DrawEllipse(dotBrush, null,
                            new Point(5.6 + c * 3.2, 10.4 + r * 2.3), 0.55, 0.55);
                    }
                }
                dc.DrawLine(spacePen, new Point(9, 15.2), new Point(15, 15.2));
            }
            else if (k == "mouse")
            {
                dc.DrawRoundedRectangle(null, pen, new Rect(7.8, 2.8, 8.4, 18.4), 4.2, 4.2);
                dc.DrawLine(pen, new Point(12, 4.2), new Point(12, 9.4));
            }
            else if (k == "headphone")
            {
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(new Point(4.6, 13), false, false);
                    ctx.ArcTo(new Point(19.4, 13), new Size(7.4, 7.4), 0, false,
                        SweepDirection.Clockwise, true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);
                dc.DrawRoundedRectangle(null, pen, new Rect(3.2, 12.2, 3.6, 6.6), 1.6, 1.6);
                dc.DrawRoundedRectangle(null, pen, new Rect(17.2, 12.2, 3.6, 6.6), 1.6, 1.6);
            }
            else if (k == "gamepad")
            {
                dc.DrawRoundedRectangle(null, pen, new Rect(2.4, 8, 19.2, 8.6), 4.2, 4.2);
                dc.DrawLine(pen, new Point(6.2, 11.2), new Point(6.2, 13.6));
                dc.DrawLine(pen, new Point(5, 12.4), new Point(7.4, 12.4));
                dc.DrawEllipse(padDotBrush, null, new Point(16.2, 11.6), 0.9, 0.9);
                dc.DrawEllipse(padDotBrush, null, new Point(18, 13.4), 0.9, 0.9);
            }
            else
            {
                dc.DrawRoundedRectangle(null, pen, new Rect(3, 7, 15.5, 10), 2.2, 2.2);
                dc.DrawRoundedRectangle(null, pen, new Rect(19.5, 10, 2.3, 4), 0.8, 0.8);
            }

            dc.Pop();
            dc.Pop();
        }
    }
}
