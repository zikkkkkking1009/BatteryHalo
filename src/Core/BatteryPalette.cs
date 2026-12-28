using System;

namespace MyFinderBattery
{
    // 统一电量配色：>20 绿 #30D158，<=20 红 #FF453A，未知灰 #8E8E93
    // 使用纯 RGB 值，不依赖 WPF / GDI，方便 Core 与 SelfTest 直接复用
    public static class BatteryPalette
    {
        public const byte GreenR = 48;
        public const byte GreenG = 209;
        public const byte GreenB = 88;

        public const byte RedR = 255;
        public const byte RedG = 69;
        public const byte RedB = 58;

        public const byte GrayR = 142;
        public const byte GrayG = 142;
        public const byte GrayB = 147;

        public const int LowThreshold = 20;

        public static string GetHex(int? level)
        {
            if (!level.HasValue) return "#8E8E93";
            if (level.Value > LowThreshold) return "#30D158";
            return "#FF453A";
        }

        public static void GetRgb(int? level, out byte r, out byte g, out byte b)
        {
            if (!level.HasValue)
            {
                r = GrayR; g = GrayG; b = GrayB;
                return;
            }
            if (level.Value > LowThreshold)
            {
                r = GreenR; g = GreenG; b = GreenB;
                return;
            }
            r = RedR; g = RedG; b = RedB;
        }

        public static System.Drawing.Color GetDrawingColor(int? level)
        {
            byte r, g, b;
            GetRgb(level, out r, out g, out b);
            return System.Drawing.Color.FromArgb(255, r, g, b);
        }

        public static System.Windows.Media.Color GetMediaColor(int? level)
        {
            byte r, g, b;
            GetRgb(level, out r, out g, out b);
            return System.Windows.Media.Color.FromArgb(255, r, g, b);
        }
    }
}
