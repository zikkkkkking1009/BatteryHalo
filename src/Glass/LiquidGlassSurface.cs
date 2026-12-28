using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MyFinderBattery
{
    // 液态玻璃表面 3.0：
    // - 复用 WriteableBitmap 原地 WritePixels，实现 60-240Hz 零 GC 实时拖动渲染
    // - 连续平滑 ThemeMix (0.0 深色 <-> 1.0 浅色) 插值，告别文字黑/白硬切
    // - 克制自然的焦散描边与微光（去掉廉价均匀白框）
    public class LiquidGlassSurface : Grid
    {
        public const double DefaultCornerRadius = 24.0;

        private readonly Border shadowBorder;
        private readonly DropShadowEffect shadowEffect;
        private readonly Border backdropBorder;
        private readonly Border innerGlowBorder;
        private readonly Border cursorGlowBorder;
        private readonly RadialGradientBrush cursorGlowBrush;
        private readonly Border specularBorder;
        private readonly Border outerRimBorder;
        private readonly ContentPresenter contentPresenter;

        private WriteableBitmap liveBitmap;
        private ImageBrush liveBrush;
        private int liveW;
        private int liveH;

        private double cornerRadius = DefaultCornerRadius;
        private bool isLightTheme;
        private bool dockHighlight;
        private double currentMix; // 0 = dark, 1 = light
        private double targetMix;
        private DispatcherTimer mixTimer;

        public bool IsLightTheme { get { return isLightTheme; } }
        public double ThemeMix { get { return currentMix; } }
        public double CornerRadiusValue { get { return cornerRadius; } }

        public event Action<bool> ThemeChanged;
        public event Action<double> ThemeMixChanged;

        public object InnerContent
        {
            get { return contentPresenter.Content; }
            set { contentPresenter.Content = value; }
        }

        public LiquidGlassSurface()
        {
            // 1. 独立阴影层（控制扩散半径在窗口边距内，避免边缘裁切横线）
            shadowEffect = new DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 5,
                Direction = 270,
                Color = Colors.Black,
                Opacity = 0.38
            };
            shadowBorder = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius),
                Margin = new Thickness(0.5),
                Background = Brushes.Black,
                Effect = shadowEffect,
                IsHitTestVisible = false
            };

            // 2. 光学背景层（复用 WriteableBitmap）
            backdropBorder = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius),
                Background = CreateDarkFallbackBrush(),
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(backdropBorder, BitmapScalingMode.HighQuality);

            // 3. 顶部轻柔内发光（不再铺满过白）
            innerGlowBorder = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius),
                Background = CreateInnerGlowBrush(0.0),
                IsHitTestVisible = false
            };

            // 4. 跟随鼠标的镜面高光
            cursorGlowBrush = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                RadiusX = 145,
                RadiusY = 145,
                Center = new Point(0, 0),
                GradientOrigin = new Point(0, 0)
            };
            cursorGlowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.0));
            cursorGlowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0));

            cursorGlowBorder = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius),
                Background = cursorGlowBrush,
                Opacity = 0.0,
                IsHitTestVisible = false
            };

            // 5. 克制的焦散高光描边（直边极淡，仅左上/右下角自然亮起）
            specularBorder = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius),
                BorderThickness = new Thickness(0.9),
                BorderBrush = CreateSpecularBorderBrush(0.0),
                IsHitTestVisible = false
            };

            // 5b. 0.5px 外侧轮廓微描边，提升浅色壁纸边缘清晰度
            outerRimBorder = new Border
            {
                CornerRadius = new CornerRadius(cornerRadius + 0.5),
                Margin = new Thickness(-0.5),
                BorderThickness = new Thickness(0.5),
                BorderBrush = CreateOuterRimBrush(0.0),
                IsHitTestVisible = false
            };

            contentPresenter = new ContentPresenter();

            Children.Add(shadowBorder);
            Children.Add(backdropBorder);
            Children.Add(innerGlowBorder);
            Children.Add(cursorGlowBorder);
            Children.Add(specularBorder);
            Children.Add(outerRimBorder);
            Children.Add(contentPresenter);

            mixTimer = new DispatcherTimer(DispatcherPriority.Render, Dispatcher);
            mixTimer.Interval = TimeSpan.FromMilliseconds(16);
            mixTimer.Tick += OnMixTick;
        }

        public void SetCornerRadius(double radius)
        {
            if (Math.Abs(cornerRadius - radius) < 0.1) return;
            cornerRadius = radius;
            var cr = new CornerRadius(radius);
            shadowBorder.CornerRadius = cr;
            backdropBorder.CornerRadius = cr;
            innerGlowBorder.CornerRadius = cr;
            cursorGlowBorder.CornerRadius = cr;
            specularBorder.CornerRadius = cr;
            outerRimBorder.CornerRadius = new CornerRadius(radius + 0.5);
        }

        public void SetDockHighlight(bool active)
        {
            if (dockHighlight == active) return;
            dockHighlight = active;
            ApplyMixVisuals(currentMix, false);
        }

        // 原地写入像素（零分配，供拖动期间 60-240Hz 实时刷新）
        public void UpdateLivePixels(int[] pixels, int width, int height, bool targetLight, bool snapTheme)
        {
            if (pixels == null || width <= 0 || height <= 0) return;

            if (liveBitmap == null || liveW != width || liveH != height)
            {
                liveW = width;
                liveH = height;
                liveBitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
                liveBrush = new ImageBrush(liveBitmap);
                liveBrush.Stretch = Stretch.Fill;
                RenderOptions.SetBitmapScalingMode(liveBrush, BitmapScalingMode.HighQuality);
                backdropBorder.Background = liveBrush;
            }
            else if (backdropBorder.Background != liveBrush)
            {
                backdropBorder.Background = liveBrush;
            }

            liveBitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);

            innerGlowBorder.Visibility = Visibility.Visible;
            cursorGlowBorder.Visibility = Visibility.Visible;
            SetTargetTheme(targetLight, snapTheme);
        }

        public void ApplyGlassResult(GlassResult result)
        {
            ApplyGlassResult(result, false);
        }

        public void ApplyGlassResult(GlassResult result, bool snapTheme)
        {
            if (result == null || result.Pixels == null || result.Width <= 0 || result.Height <= 0)
            {
                ApplyFallback(false, false);
                return;
            }
            UpdateLivePixels(result.Pixels, result.Width, result.Height, result.IsLight, snapTheme);
        }

        public void ApplyFallback(bool highContrast, bool isLight)
        {
            mixTimer.Stop();
            if (highContrast)
            {
                var bg = new SolidColorBrush(SystemColors.WindowColor);
                bg.Freeze();
                backdropBorder.Background = bg;
                var borderBrush = new SolidColorBrush(SystemColors.WindowTextColor);
                borderBrush.Freeze();
                specularBorder.BorderBrush = borderBrush;
                outerRimBorder.BorderBrush = Brushes.Transparent;
                innerGlowBorder.Visibility = Visibility.Collapsed;
                cursorGlowBorder.Visibility = Visibility.Collapsed;
                shadowEffect.Opacity = 0.25;
                isLightTheme = isLight;
                currentMix = isLight ? 1.0 : 0.0;
                targetMix = currentMix;
                if (ThemeMixChanged != null) ThemeMixChanged(currentMix);
                if (ThemeChanged != null) ThemeChanged(isLight);
                return;
            }

            innerGlowBorder.Visibility = Visibility.Visible;
            cursorGlowBorder.Visibility = Visibility.Visible;
            backdropBorder.Background = isLight ? CreateLightFallbackBrush() : CreateDarkFallbackBrush();
            SetTargetTheme(isLight, true);
        }

        public void SetCursorGlow(Point position, bool visible)
        {
            cursorGlowBrush.Center = position;
            cursorGlowBrush.GradientOrigin = position;

            double target = visible ? 1.0 : 0.0;
            if (Math.Abs(cursorGlowBorder.Opacity - target) < 0.01) return;

            if (SystemParameters.ClientAreaAnimation)
            {
                var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(200));
                cursorGlowBorder.BeginAnimation(OpacityProperty, anim);
            }
            else
            {
                cursorGlowBorder.BeginAnimation(OpacityProperty, null);
                cursorGlowBorder.Opacity = target;
            }
        }

        public void AdvanceMixImmediate()
        {
            if (Math.Abs(targetMix - currentMix) < 0.005) return;
            currentMix = currentMix + (targetMix - currentMix) * 0.22;
            if (Math.Abs(targetMix - currentMix) < 0.01) currentMix = targetMix;
            ApplyMixVisuals(currentMix, false);
        }

        private void SetTargetTheme(bool light, bool snap)
        {
            targetMix = light ? 1.0 : 0.0;
            bool themeFlipped = (light != isLightTheme);
            isLightTheme = light;

            if (snap || !SystemParameters.ClientAreaAnimation)
            {
                mixTimer.Stop();
                currentMix = targetMix;
                ApplyMixVisuals(currentMix, false);
            }
            else if (Math.Abs(targetMix - currentMix) > 0.005 && !mixTimer.IsEnabled)
            {
                mixTimer.Start();
            }

            if (themeFlipped && ThemeChanged != null)
            {
                ThemeChanged(light);
            }
        }

        private void OnMixTick(object sender, EventArgs e)
        {
            double diff = targetMix - currentMix;
            if (Math.Abs(diff) < 0.012)
            {
                currentMix = targetMix;
                mixTimer.Stop();
            }
            else
            {
                currentMix += diff * 0.22;
            }
            ApplyMixVisuals(currentMix, false);
        }

        private void ApplyMixVisuals(double mix, bool highContrast)
        {
            shadowEffect.Opacity = ThemeLerp.Lerp(0.42, 0.20, mix);
            innerGlowBorder.Background = CreateInnerGlowBrush(mix);
            if (!highContrast)
            {
                if (dockHighlight)
                {
                    var dockBrush = new SolidColorBrush(Color.FromArgb(220, 48, 209, 88));
                    dockBrush.Freeze();
                    specularBorder.BorderBrush = dockBrush;
                    specularBorder.BorderThickness = new Thickness(1.8);
                    outerRimBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(110, 48, 209, 88));
                }
                else
                {
                    specularBorder.BorderBrush = CreateSpecularBorderBrush(mix);
                    specularBorder.BorderThickness = new Thickness(0.9);
                    outerRimBorder.BorderBrush = CreateOuterRimBrush(mix);
                }
            }
            if (ThemeMixChanged != null) ThemeMixChanged(mix);
        }

        private static Brush CreateOuterRimBrush(double mix)
        {
            return ThemeLerp.CreateBrush(
                Color.FromArgb(42, 0, 0, 0),
                Color.FromArgb(24, 0, 0, 0),
                mix);
        }

        private static Brush CreateDarkFallbackBrush()
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(242, 26, 27, 34), 0.0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(246, 16, 17, 22), 1.0));
            g.Freeze();
            return g;
        }

        private static Brush CreateLightFallbackBrush()
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(238, 248, 249, 252), 0.0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(244, 232, 235, 242), 1.0));
            g.Freeze();
            return g;
        }

        private static Brush CreateInnerGlowBrush(double mix)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            byte topAlpha = (byte)Math.Round(ThemeLerp.Lerp(18, 50, mix));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(topAlpha, 255, 255, 255), 0.0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.32));
            g.Freeze();
            return g;
        }

        private static Brush CreateSpecularBorderBrush(double mix)
        {
            byte a0 = (byte)Math.Min(230, Math.Round(ThemeLerp.Lerp(145, 210, mix)));
            byte a1 = (byte)Math.Min(120, Math.Round(ThemeLerp.Lerp(16, 48, mix)));
            byte a2 = (byte)Math.Round(ThemeLerp.Lerp(0, 10, mix));
            byte a3 = (byte)Math.Min(160, Math.Round(ThemeLerp.Lerp(62, 118, mix)));

            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(a0, 255, 255, 255), 0.0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(a1, 255, 255, 255), 0.28));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(a2, 255, 255, 255), 0.60));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(a3, 255, 255, 255), 1.0));
            g.Freeze();
            return g;
        }
    }
}
