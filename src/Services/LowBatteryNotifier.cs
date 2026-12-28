using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace MyFinderBattery
{
    public class LowBatteryNotifier
    {
        private const int CriticalThreshold = 10;

        private readonly HashSet<string> notifiedLow = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> notifiedCritical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> notifiedFull = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly AppSettings settings;

        public LowBatteryNotifier(AppSettings settings)
        {
            this.settings = settings;
        }

        public void CheckAndNotify(NotifyIcon notifyIcon, List<DeviceInfo> devices, bool cardVisible)
        {
            if (notifyIcon == null || devices == null) return;
            if (FullscreenDetector.IsFullscreenAppActive()) return;

            int lowThreshold = settings != null ? settings.LowBatteryThreshold : BatteryPalette.LowThreshold;
            int lowReset = lowThreshold + 5;
            int criticalReset = CriticalThreshold + 5;

            var criticalMsg = new StringBuilder();
            var lowMsg = new StringBuilder();
            var fullMsg = new StringBuilder();

            foreach (var d in devices)
            {
                if (d == null || !d.BatteryLevel.HasValue) continue;

                bool charging = d.IsCharging;
                int level = d.BatteryLevel.Value;
                string label = d.Name ?? "外设";
                if (string.IsNullOrWhiteSpace(label)) label = "外设";

                // 充满电单次提醒
                if (charging && level >= 100)
                {
                    if (!notifiedFull.Contains(d.Id))
                    {
                        notifiedFull.Add(d.Id);
                        if (!cardVisible)
                        {
                            if (fullMsg.Length > 0) fullMsg.Append("、");
                            fullMsg.Append(label);
                        }
                    }
                }
                else if (!charging || level < 98)
                {
                    notifiedFull.Remove(d.Id);
                }

                // 充上电或电量回升后重置低电量/紧急低电量标记
                if (charging || level > lowReset)
                {
                    notifiedLow.Remove(d.Id);
                }
                if (charging || level > criticalReset)
                {
                    notifiedCritical.Remove(d.Id);
                }

                if (charging) continue;

                // 紧急低电量 (<=10%)
                if (level <= CriticalThreshold)
                {
                    if (!notifiedCritical.Contains(d.Id))
                    {
                        notifiedCritical.Add(d.Id);
                        notifiedLow.Add(d.Id);
                        if (!cardVisible)
                        {
                            if (criticalMsg.Length > 0) criticalMsg.Append("、");
                            criticalMsg.Append(label).Append(' ').Append(level).Append('%');
                        }
                    }
                    continue;
                }

                // 常规低电量 (<=20%)
                if (level <= lowThreshold && !notifiedLow.Contains(d.Id))
                {
                    notifiedLow.Add(d.Id);
                    if (!cardVisible)
                    {
                        if (lowMsg.Length > 0) lowMsg.Append("、");
                        lowMsg.Append(label).Append(' ').Append(level).Append('%');
                    }
                }
            }

            try
            {
                if (criticalMsg.Length > 0)
                {
                    notifyIcon.ShowBalloonTip(
                        6000,
                        "电量光环 · 紧急低电量",
                        criticalMsg.ToString() + "，即将断电，请立即充电！",
                        ToolTipIcon.Error);
                }
                else if (lowMsg.Length > 0)
                {
                    notifyIcon.ShowBalloonTip(
                        5000,
                        "电量光环 · 低电量",
                        lowMsg.ToString() + "，建议尽快充电。",
                        ToolTipIcon.Warning);
                }
                else if (fullMsg.Length > 0)
                {
                    notifyIcon.ShowBalloonTip(
                        5000,
                        "电量光环 · 已充满电",
                        fullMsg.ToString() + " 已充满 100%，可拔掉充电线。",
                        ToolTipIcon.Info);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("LowBatteryNotifier.ShowBalloonTip", ex);
            }
        }
    }
}
