using System;
using System.Collections.Generic;
using System.Text;

namespace MyFinderBattery
{
    // Windows 托盘 NotifyIcon.Text 上限为 63 字符，优先按设备类型简称展示每台在线电量
    public static class TrayTooltipFormatter
    {
        public const int MaxLength = 63;

        public static string Format(List<DeviceInfo> devices, Dictionary<string, string> aliases)
        {
            var online = new List<DeviceInfo>();
            int lowest = 100;

            if (devices != null)
            {
                foreach (var d in devices)
                {
                    if (d == null || !d.IsConnected || !d.BatteryLevel.HasValue) continue;
                    online.Add(d);
                    if (d.BatteryLevel.Value < lowest) lowest = d.BatteryLevel.Value;
                }
            }

            if (online.Count == 0) return "电量光环 · 暂无在线外设";

            var sb = new StringBuilder();
            for (int i = 0; i < online.Count; i++)
            {
                var d = online[i];
                if (i > 0) sb.Append(" · ");

                string label = ShortLabel(d, aliases);
                sb.Append(label);
                sb.Append(' ');
                sb.Append(d.BatteryLevel.Value);
                sb.Append('%');
                if (d.IsCharging) sb.Append('⚡');
            }

            string detailed = sb.ToString();
            if (detailed.Length <= MaxLength) return detailed;

            // 超长回退到精简汇总
            string compact = string.Format("电量光环 · {0} 台 · 最低 {1}%", online.Count, lowest);
            if (compact.Length > MaxLength) compact = compact.Substring(0, MaxLength);
            return compact;
        }

        private static string ShortLabel(DeviceInfo d, Dictionary<string, string> aliases)
        {
            switch ((d.DeviceType ?? "").ToLowerInvariant())
            {
                case "headphone": return "耳机";
                case "keyboard": return "键盘";
                case "mouse": return "鼠标";
                case "gamepad": return "手柄";
            }

            string alias;
            if (aliases != null && !string.IsNullOrEmpty(d.Id) && aliases.TryGetValue(d.Id, out alias) && !string.IsNullOrWhiteSpace(alias))
            {
                string a = alias.Trim();
                return a.Length > 6 ? a.Substring(0, 6) : a;
            }

            string name = (d.Name ?? "外设").Trim();
            return name.Length > 6 ? name.Substring(0, 6) : name;
        }
    }
}
