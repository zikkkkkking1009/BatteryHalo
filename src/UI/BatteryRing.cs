using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MyFinderBattery
{
    // iOS 液态玻璃风格电量圆环：光环微辉（Halo）+ 状态呼吸动画 + 可配置线宽
    public class BatteryRing : FrameworkElement
    {
        private readonly double strokeWidth;

        public static readonly DependencyProperty PercentProperty =
            DependencyProperty.Register(
                "Percent",
                typeof(double),
                typeof(BatteryRing),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty RingColorProperty =
            DependencyProperty.Register(
                "RingColor",
                typeof(Color),
                typeof(BatteryRing),
                new FrameworkPropertyMetadata(
                    Color.FromArgb(255, BatteryPalette.GreenR, BatteryPalette.GreenG, BatteryPalette.GreenB),
                    FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty HaloAlphaProperty =
            DependencyProperty.Register(
                "HaloAlpha",
                typeof(double),
                typeof(BatteryRing),
                new FrameworkPropertyMetadata(0.20, FrameworkPropertyMetadataOptions.AffectsRender));

        private double targetPercent = -1;
        private int currentAnimMode; // 0=none, 1=lowPulse, 2=chargingGlow

        public BatteryRing() : this(4.5)
        {
        }

        public BatteryRing(double stroke)
        {
            strokeWidth = Math.Max(2.0, stroke);
        }

        public double Percent
        {
            get { return (double)GetValue(PercentProperty); }
            set { SetValue(PercentProperty, Math.Max(0.0, Math.Min(100.0, value))); }
        }

        public Color RingColor
        {
            get { return (Color)GetValue(RingColorProperty); }
            set { SetValue(RingColorProperty, value); }
        }

        public double HaloAlpha
        {
            get { return (double)GetValue(HaloAlphaProperty); }
            set { SetValue(HaloAlphaProperty, Math.Max(0.0, Math.Min(0.65, value))); }
        }

        public void SetPercent(double value, bool animate)
        {
            double clamped = Math.Max(0.0, Math.Min(100.0, value));
            if (Math.Abs(clamped - targetPercent) < 0.01 && animate) return;
            targetPercent = clamped;

            if (!animate || !SystemParameters.ClientAreaAnimation)
            {
                BeginAnimation(PercentProperty, null);
                Percent = clamped;
                return;
            }

            var ease = new CubicEase();
            ease.EasingMode = EasingMode.EaseOut;
            var anim = new DoubleAnimation(clamped, TimeSpan.FromMilliseconds(400));
            anim.EasingFunction = ease;
            BeginAnimation(PercentProperty, anim);
        }

        public void SetStatusAnimation(bool lowBatteryPulse, bool chargingGlow, bool active)
        {
            int nextMode = 0;
            if (active && SystemParameters.ClientAreaAnimation)
            {
                if (lowBatteryPulse) nextMode = 1;
                else if (chargingGlow) nextMode = 2;
            }

            if (nextMode == currentAnimMode) return;
            currentAnimMode = nextMode;

            BeginAnimation(HaloAlphaProperty, null);
            BeginAnimation(OpacityProperty, null);
            HaloAlpha = 0.20;
            Opacity = 1.0;

            if (nextMode == 1)
            {
                var pulse = new DoubleAnimation(0.55, 1.0, TimeSpan.FromMilliseconds(1100));
                pulse.AutoReverse = true;
                pulse.RepeatBehavior = RepeatBehavior.Forever;
                BeginAnimation(OpacityProperty, pulse);

                var halo = new DoubleAnimation(0.14, 0.36, TimeSpan.FromMilliseconds(1100));
                halo.AutoReverse = true;
                halo.RepeatBehavior = RepeatBehavior.Forever;
                BeginAnimation(HaloAlphaProperty, halo);
            }
            else if (nextMode == 2)
            {
                var halo = new DoubleAnimation(0.16, 0.38, TimeSpan.FromMilliseconds(1500));
                halo.AutoReverse = true;
                halo.RepeatBehavior = RepeatBehavior.Forever;
                BeginAnimation(HaloAlphaProperty, halo);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= strokeWidth + 3) return;

            double radius = size / 2.0 - strokeWidth / 2.0 - 2.0;
            if (radius <= 2.0) return;

            var center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
            Color rc = RingColor;

            // 轨道颜色 = 环颜色 α0.22
            var trackBrush = new SolidColorBrush(Color.FromArgb(56, rc.R, rc.G, rc.B));
            trackBrush.Freeze();
            var trackPen = new Pen(trackBrush, strokeWidth);
            trackPen.Freeze();
            dc.DrawEllipse(null, trackPen, center, radius, radius);

            double pct = Percent;
            if (pct <= 0.1) return;

            // 光环微辉（Halo）：同色柔和宽弧，随线宽等比缩放确保迷你胶囊同样精致
            byte haloA = (byte)Math.Round(Math.Max(0.0, Math.Min(1.0, HaloAlpha)) * 255.0);
            var haloBrush = new SolidColorBrush(Color.FromArgb(haloA, rc.R, rc.G, rc.B));
            haloBrush.Freeze();
            var haloPen = new Pen(haloBrush, strokeWidth * 1.9 + 0.6);
            haloPen.StartLineCap = PenLineCap.Round;
            haloPen.EndLineCap = PenLineCap.Round;
            haloPen.Freeze();

            var fillBrush = new SolidColorBrush(rc);
            fillBrush.Freeze();
            var fillPen = new Pen(fillBrush, strokeWidth);
            fillPen.StartLineCap = PenLineCap.Round;
            fillPen.EndLineCap = PenLineCap.Round;
            fillPen.Freeze();

            if (pct >= 99.9)
            {
                dc.DrawEllipse(null, haloPen, center, radius, radius);
                dc.DrawEllipse(null, fillPen, center, radius, radius);
                return;
            }

            double sweep = 360.0 * pct / 100.0;
            Point start = PointOnCircle(center, radius, -90.0);
            Point end = PointOnCircle(center, radius, -90.0 + sweep);

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(start, false, false);
                ctx.ArcTo(end, new Size(radius, radius), 0, sweep > 180.0,
                    SweepDirection.Clockwise, true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, haloPen, geo);
            dc.DrawGeometry(null, fillPen, geo);
        }

        private static Point PointOnCircle(Point center, double radius, double angleDeg)
        {
            double rad = angleDeg * Math.PI / 180.0;
            return new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
        }
    }
}
