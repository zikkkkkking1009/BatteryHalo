using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MyFinderBattery
{
    // 极简纯净设备行：图标底块 + 名称 + 连接方式/状态 + 48px 光环百分比 + 充电闪电
    // 支持悬停同心圆角 14 胶囊底、ThemeMix 连续平滑深浅过渡、低电/充电呼吸动画
    public class DeviceRowView
    {
        public Border Root;
        public Border IconTile;
        public DeviceGlyph Glyph;
        public TextBlock NameText;
        public TextBlock SubText;
        public BatteryRing Ring;
        public TextBlock PercentText;
        public TextBlock BoltIcon;

        private DeviceInfo currentDevice;
        private bool isHovered;
        private double themeMix;
        private bool isWindowVisible = true;
        private bool firstBind = true;

        private static readonly FontFamily IconFont = ResolveIconFont();

        public DeviceRowView(bool isLight)
        {
            themeMix = isLight ? 1.0 : 0.0;

            Root = new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(8, 7, 8, 7),
                Margin = new Thickness(0, 1, 0, 1),
                Background = Brushes.Transparent
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Glyph = new DeviceGlyph
            {
                Width = 18,
                Height = 18,
                ThemeMix = themeMix,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            IconTile = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(10),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Glyph
            };
            Grid.SetColumn(IconTile, 0);
            grid.Children.Add(IconTile);

            var textStack = new StackPanel
            {
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            NameText = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                HorizontalAlignment = HorizontalAlignment.Left,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 162
            };

            SubText = new TextBlock
            {
                FontSize = 10.5,
                Margin = new Thickness(0, 2, 0, 0),
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                HorizontalAlignment = HorizontalAlignment.Left
            };

            textStack.Children.Add(NameText);
            textStack.Children.Add(SubText);
            Grid.SetColumn(textStack, 1);
            grid.Children.Add(textStack);

            var ringBox = new Grid
            {
                Width = 48,
                Height = 48,
                VerticalAlignment = VerticalAlignment.Center
            };

            Ring = new BatteryRing(4.5)
            {
                Width = 48,
                Height = 48
            };
            ringBox.Children.Add(Ring);

            var centerStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            PercentText = new TextBlock
            {
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };

            BoltIcon = new TextBlock
            {
                Text = "\uE945",
                FontFamily = IconFont,
                FontSize = 8.5,
                Margin = new Thickness(0, -1, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromArgb(255, BatteryPalette.GreenR, BatteryPalette.GreenG, BatteryPalette.GreenB)),
                Visibility = Visibility.Collapsed
            };

            centerStack.Children.Add(PercentText);
            centerStack.Children.Add(BoltIcon);
            ringBox.Children.Add(centerStack);

            Grid.SetColumn(ringBox, 2);
            grid.Children.Add(ringBox);

            Root.Child = grid;

            Root.MouseEnter += delegate { isHovered = true; UpdateHoverVisual(); };
            Root.MouseLeave += delegate { isHovered = false; UpdateHoverVisual(); };

            ApplyThemeMix(themeMix);
        }

        public void SetWindowActive(bool visible)
        {
            isWindowVisible = visible;
            UpdateRingStatusAnimation();
        }

        public void Update(DeviceInfo d, bool animate, bool windowVisible)
        {
            currentDevice = d;
            isWindowVisible = windowVisible;

            NameText.Text = d.Name ?? "";
            SubText.Text = (d.Transport ?? "") + (d.IsCharging ? " · 充电中" : "") + (d.IsStale ? " · 同步中" : "");

            int percent = d.BatteryLevel.HasValue ? d.BatteryLevel.Value : 0;
            Color rc = BatteryPalette.GetMediaColor(d.BatteryLevel);
            Ring.RingColor = rc;
            Ring.SetPercent(percent, animate && !firstBind);
            firstBind = false;

            PercentText.Text = d.BatteryText;
            PercentText.FontSize = d.BatteryLevel.HasValue ? (d.IsCharging ? 10.2 : 11.2) : 13;

            BoltIcon.Visibility = d.IsCharging ? Visibility.Visible : Visibility.Collapsed;
            BoltIcon.Foreground = new SolidColorBrush(rc);

            if (Glyph.Kind != d.DeviceType)
            {
                Glyph.Kind = d.DeviceType;
            }

            Root.Opacity = d.IsStale ? 0.55 : 1.0;
            UpdateRingStatusAnimation();
        }

        private void UpdateRingStatusAnimation()
        {
            if (currentDevice == null || !currentDevice.BatteryLevel.HasValue)
            {
                Ring.SetStatusAnimation(false, false, false);
                return;
            }
            bool low = !currentDevice.IsCharging && currentDevice.BatteryLevel.Value <= BatteryPalette.LowThreshold;
            bool chg = currentDevice.IsCharging;
            Ring.SetStatusAnimation(low, chg, isWindowVisible);
        }

        public void ApplyTheme(bool isLight)
        {
            ApplyThemeMix(isLight ? 1.0 : 0.0);
        }

        public void ApplyThemeMix(double mix)
        {
            themeMix = ThemeLerp.Clamp01(mix);
            Glyph.ThemeMix = themeMix;

            IconTile.Background = ThemeLerp.CreateBrush(Color.FromArgb(22, 255, 255, 255), Color.FromArgb(18, 0, 0, 0), themeMix);
            NameText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(255, 245, 245, 247), Color.FromArgb(255, 28, 28, 30), themeMix);
            SubText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(148, 235, 235, 245), Color.FromArgb(148, 28, 28, 30), themeMix);
            PercentText.Foreground = ThemeLerp.CreateBrush(Color.FromArgb(255, 245, 245, 247), Color.FromArgb(255, 28, 28, 30), themeMix);

            UpdateHoverVisual();
        }

        private void UpdateHoverVisual()
        {
            if (!isHovered)
            {
                Root.Background = Brushes.Transparent;
                return;
            }

            Root.Background = ThemeLerp.CreateBrush(
                Color.FromArgb(14, 255, 255, 255),
                Color.FromArgb(14, 0, 0, 0),
                themeMix);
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
