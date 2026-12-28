using System;
using System.Windows;
using System.Windows.Media;

namespace MyFinderBattery
{
    // 连续平滑色彩插值工具（用于 iOS 风格深浅背景无感过渡）
    public static class ThemeLerp
    {
        public static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        public static double Lerp(double a, double b, double t)
        {
            double ct = Clamp01(t);
            return a + (b - a) * ct;
        }

        public static Color LerpColor(Color dark, Color light, double mix)
        {
            double t = Clamp01(mix);
            byte a = (byte)Math.Round(dark.A + (light.A - dark.A) * t);
            byte r = (byte)Math.Round(dark.R + (light.R - dark.R) * t);
            byte g = (byte)Math.Round(dark.G + (light.G - dark.G) * t);
            byte b = (byte)Math.Round(dark.B + (light.B - dark.B) * t);
            return Color.FromArgb(a, r, g, b);
        }

        public static SolidColorBrush CreateBrush(Color dark, Color light, double mix)
        {
            var br = new SolidColorBrush(LerpColor(dark, light, mix));
            br.Freeze();
            return br;
        }
    }
}
