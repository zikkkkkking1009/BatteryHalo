using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // 脱敏硬件诊断导出（--diag <path>）：不输出用户名、完整 MAC 或设备路径序列号
        // ==================================================================
        public static string BuildDiagnosticReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# BatteryHalo Diagnostic Report");
            sb.AppendLine("OS=" + Environment.OSVersion.VersionString);
            sb.AppendLine("Is64BitProcess=" + Environment.Is64BitProcess);
            sb.AppendLine("GeneratedAt=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

            try
            {
                var scr = Screen.PrimaryScreen;
                sb.AppendLine(string.Format("PrimaryScreen={0}x{1} WorkArea={2}x{3}",
                    scr.Bounds.Width, scr.Bounds.Height, scr.WorkingArea.Width, scr.WorkingArea.Height));
                var tb = TaskbarHelper.GetTaskbarInfo();
                sb.AppendLine(string.Format("TaskbarEdge={0} AutoHide={1} Visible={2} BarH={3:0}",
                    tb.Edge, tb.IsAutoHide, tb.IsVisibleOnScreen, tb.VisibleBarRect.Height));
            }
            catch { }

            sb.AppendLine();
            sb.AppendLine("## Detected Devices");
            try
            {
                var detected = ScanAll();
                if (detected.Count == 0) sb.AppendLine("(none)");
                foreach (var d in detected)
                {
                    sb.AppendLine(string.Format("- {0} | type={1} | transport={2} | battery={3} | charging={4}",
                        d.Name ?? "", d.DeviceType ?? "", d.Transport ?? "", d.BatteryText, d.IsCharging));
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex.Message);
            }

            sb.AppendLine();
            sb.AppendLine("## Bluetooth PnP Groups (MAC redacted)");
            try
            {
                var groups = CollectBluetoothGroups();
                if (groups.Count == 0) sb.AppendLine("(none)");
                foreach (var g in groups)
                {
                    string maskedMac = g.Mac != null && g.Mac.Length == 12
                        ? (g.Mac.Substring(0, 4) + "******" + g.Mac.Substring(10, 2))
                        : "****";
                    string classes = string.Format("kbd={0},mouse={1},audio={2},pad={3},hid={4}",
                        g.HasKeyboardClass ? 1 : 0,
                        g.HasMouseClass ? 1 : 0,
                        g.HasAudioClass ? 1 : 0,
                        g.HasGamepadClass ? 1 : 0,
                        g.HasHidClass ? 1 : 0);
                    sb.AppendLine(string.Format("- {0} | mac={1} | le={2} | pnpBat={3} | {4}",
                        g.Name ?? "", maskedMac, g.Le,
                        g.Battery.HasValue ? g.Battery.Value.ToString() : "n/a", classes));
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex.Message);
            }

            sb.AppendLine();
            sb.AppendLine("## HID Vendor / Battery-Capable Interfaces");
            try
            {
                var ifaces = EnumerateHidInterfaces();
                int count = 0;
                foreach (var i in ifaces)
                {
                    bool interesting = i.UsagePage >= 0xFF00 || i.UsagePage == 0x0006 || i.UsagePage == 0x0085 || i.FeatureValueCapCount > 0;
                    if (!interesting) continue;
                    count++;
                    sb.AppendLine(string.Format("- VID={0:X4} PID={1:X4} UP={2:X4} U={3:X4} In={4} Out={5} Feat={6} FeatCaps={7} Product=\"{8}\"",
                        i.Vid, i.Pid, i.UsagePage, i.Usage, i.InLen, i.OutLen, i.FeatLen, i.FeatureValueCapCount, CleanName(i.Product)));
                }
                if (count == 0) sb.AppendLine("(none)");
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex.Message);
            }

            sb.AppendLine();
            sb.AppendLine("## XInput Slots");
            try
            {
                for (uint idx = 0; idx < 4; idx++)
                {
                    XINPUT_BATTERY_INFORMATION info;
                    uint rc = XInputGetBatteryInformation(idx, BATTERY_DEVTYPE_GAMEPAD, out info);
                    sb.AppendLine(string.Format("- Slot{0}: rc={1} type={2} level={3}", idx, rc, info.BatteryType, info.BatteryLevel));
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex.Message);
            }

            return sb.ToString();
        }
    }
}
