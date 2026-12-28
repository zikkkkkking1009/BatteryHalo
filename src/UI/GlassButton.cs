using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MyFinderBattery
{
    public class GlassButton : Button
    {
        private readonly Border bgBorder;
        private readonly TextBlock iconText;
        private readonly ScaleTransform scaleTransform;
        private double themeMix;
        private bool isHovered;
        private bool isActive;
        private static readonly FontFamily IconFont = ResolveIconFont();

        public GlassButton(string glyph, string toolTip)
        {
            Width = 28;
            Height = 28;
            Margin = new Thickness(6, 0, 0, 0);
            Cursor = Cursors.Hand;
            ToolTip = toolTip;
            Focusable = false;
            Background = Brushes.Transparent;
            BorderThickness = new Thickness(0);

            scaleTransform = new ScaleTransform(1.0, 1.0);
            RenderTransform = scaleTransform;
            RenderTransformOrigin = new Point(0.5, 0.5);

            bgBorder = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(0.8)
            };

            iconText = new TextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            bgBorder.Child = iconText;
            Template = BuildTemplate();
            Content = bgBorder;

            MouseEnter += delegate { isHovered = true; UpdateVisuals(); };
            MouseLeave += delegate { isHovered = false; AnimateScale(1.0, false); UpdateVisuals(); };
            PreviewMouseLeftButtonDown += delegate { AnimateScale(0.90, false); };
            PreviewMouseLeftButtonUp += delegate { AnimateScale(1.0, true); };

            UpdateVisuals();
        }

        public string Glyph
        {
            get { return iconText.Text; }
            set { iconText.Text = value; }
        }

        public bool IsActive
        {
            get { return isActive; }
            set
            {
                isActive = value;
                UpdateVisuals();
            }
        }

        public FrameworkElement IconElement { get { return iconText; } }

        public void SetSpinning(bool spinning)
        {
            if (spinning)
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                var rt = iconText.RenderTransform as RotateTransform;
                if (rt == null)
                {
                    rt = new RotateTransform(0);
                    iconText.RenderTransform = rt;
                    iconText.RenderTransformOrigin = new Point(0.5, 0.5);
                }
                var anim = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900));
                anim.RepeatBehavior = RepeatBehavior.Forever;
                rt.BeginAnimation(RotateTransform.AngleProperty, anim);
            }
            else
            {
                var rt = iconText.RenderTransform as RotateTransform;
                if (rt != null)
                {
                    rt.BeginAnimation(RotateTransform.AngleProperty, null);
                    rt.Angle = 0;
                }
            }
        }

        public void ApplyTheme(bool isLight)
        {
            ApplyThemeMix(isLight ? 1.0 : 0.0);
        }

        public void ApplyThemeMix(double mix)
        {
            themeMix = ThemeLerp.Clamp01(mix);
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (isActive)
            {
                bgBorder.Background = ThemeLerp.CreateBrush(Color.FromArgb(62, 48, 209, 88), Color.FromArgb(44, 0, 122, 255), themeMix);
                bgBorder.BorderBrush = ThemeLerp.CreateBrush(Color.FromArgb(135, 48, 209, 88), Color.FromArgb(115, 0, 122, 255), themeMix);
                iconText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(255, 126, 242, 154), Color.FromArgb(255, 0, 102, 224), themeMix);
                return;
            }

            Color darkFill = isHovered ? Color.FromArgb(42, 255, 255, 255) : Color.FromArgb(24, 255, 255, 255);
            Color lightFill = isHovered ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(22, 255, 255, 255);
            bgBorder.Background = ThemeLerp.CreateBrush(darkFill, lightFill, themeMix);

            var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            rim.GradientStops.Add(new GradientStop(ThemeLerp.LerpColor(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(135, 255, 255, 255), themeMix), 0.0));
            rim.GradientStops.Add(new GradientStop(ThemeLerp.LerpColor(Color.FromArgb(18, 255, 255, 255), Color.FromArgb(45, 255, 255, 255), themeMix), 0.5));
            rim.GradientStops.Add(new GradientStop(ThemeLerp.LerpColor(Color.FromArgb(48, 255, 255, 255), Color.FromArgb(80, 255, 255, 255), themeMix), 1.0));
            rim.Freeze();
            bgBorder.BorderBrush = rim;

            Color darkFg = isHovered ? Color.FromArgb(255, 248, 248, 252) : Color.FromArgb(220, 245, 245, 247);
            Color lightFg = isHovered ? Color.FromArgb(245, 24, 24, 28) : Color.FromArgb(198, 28, 28, 30);
            iconText.Foreground = ThemeLerp.CreateBrush(darkFg, lightFg, themeMix);
        }

        private void AnimateScale(double target, bool spring)
        {
            if (!SystemParameters.ClientAreaAnimation)
            {
                scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scaleTransform.ScaleX = target;
                scaleTransform.ScaleY = target;
                return;
            }

            var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(spring ? 260 : 90));
            if (spring)
            {
                var ease = new BackEase();
                ease.EasingMode = EasingMode.EaseOut;
                ease.Amplitude = 0.45;
                anim.EasingFunction = ease;
            }
            scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        private ControlTemplate BuildTemplate()
        {
            var template = new ControlTemplate(typeof(Button));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            template.VisualTree = presenter;
            return template;
        }

        private static FontFamily ResolveIconFont()
        {
            try
            {
                foreach (var ff in Fonts.SystemFontFamilies)
                {
                    if (string.Equals(ff.Source, "Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase))
                    {
                        return ff;
                    }
                }
            }
            catch { }
            return new FontFamily("Segoe MDL2 Assets");
        }
    }
}
