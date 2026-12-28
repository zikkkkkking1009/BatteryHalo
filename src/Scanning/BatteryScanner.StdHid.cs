using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // 标准 USB-IF HID 电池读取（品牌无关：Generic Device Controls 0x06/0x20 & Battery System 0x85/0x65..0x66）
        // ==================================================================
        private const int HidP_Feature = 2;

        internal static int ScaleHidBatteryValue(uint raw, int logicalMin, int logicalMax)
        {
            if (logicalMax <= logicalMin)
            {
                if (raw > 100) return 100;
                return (int)raw;
            }

            long val = (long)raw;
            if (val <= logicalMin) return 0;
            if (val >= logicalMax) return 100;

            double ratio = (double)(val - logicalMin) / (double)(logicalMax - logicalMin);
            int pct = (int)Math.Round(ratio * 100.0);
            if (pct < 0) return 0;
            if (pct > 100) return 100;
            return pct;
        }

        private static bool MatchesBatteryUsage(HIDP_VALUE_CAPS cap, ushort usage)
        {
            if (cap.IsRange != 0)
            {
                return usage >= cap.UsageMin && usage <= cap.UsageMax;
            }
            return cap.UsageMin == usage;
        }

        private static void ScanStandardHidBattery(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var seenGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var iface in ifaces)
            {
                if (iface == null || string.IsNullOrEmpty(iface.Path)) continue;
                if (iface.FeatLen < 2 || iface.FeatureValueCapCount == 0) continue;
                if (iface.Path.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (seenGroups.Contains(iface.GroupKey)) continue;

                IntPtr h = CreateFileW(iface.Path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (h == IntPtr.Zero || h.ToInt64() == -1)
                {
                    h = CreateFileW(iface.Path, 0x80000000u, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (h == IntPtr.Zero || h.ToInt64() == -1) continue;
                }

                IntPtr pp = IntPtr.Zero;
                try
                {
                    if (!HidD_GetPreparsedData(h, out pp) || pp == IntPtr.Zero) continue;

                    ushort capCount = iface.FeatureValueCapCount;
                    if (capCount == 0 || capCount > 256) continue;

                    var caps = new HIDP_VALUE_CAPS[capCount];
                    // HIDP_STATUS_SUCCESS = 0x00110000
                    if (HidP_GetValueCaps(HidP_Feature, caps, ref capCount, pp) != 0x00110000) continue;

                    for (int i = 0; i < capCount; i++)
                    {
                        var cap = caps[i];
                        ushort targetUsage = 0;
                        if (cap.UsagePage == 0x0006 && MatchesBatteryUsage(cap, 0x0020))
                        {
                            targetUsage = 0x0020; // Battery Strength
                        }
                        else if (cap.UsagePage == 0x0085 && MatchesBatteryUsage(cap, 0x0065))
                        {
                            targetUsage = 0x0065; // AbsoluteStateOfCharge
                        }
                        else if (cap.UsagePage == 0x0085 && MatchesBatteryUsage(cap, 0x0066))
                        {
                            targetUsage = 0x0066; // RelativeStateOfCharge
                        }
                        else
                        {
                            continue;
                        }

                        byte[] report = new byte[iface.FeatLen];
                        report[0] = cap.ReportID;
                        if (!HidD_GetFeature(h, report, report.Length)) continue;

                        uint rawVal;
                        if (HidP_GetUsageValue(HidP_Feature, cap.UsagePage, cap.LinkCollection, targetUsage, out rawVal, pp, report, (uint)report.Length) != 0x00110000)
                        {
                            continue;
                        }

                        int pct = ScaleHidBatteryValue(rawVal, cap.LogicalMin, cap.LogicalMax);
                        if (pct <= 0 || pct > 100) continue;

                        string name = CleanName(iface.Product);
                        if (string.IsNullOrEmpty(name)) name = string.Format("HID 设备 ({0:X4}:{1:X4})", iface.Vid, iface.Pid);

                        string type, category;
                        Classify(name, out type, out category);
                        if (type == "other") category = "无线外设";

                        var d = new DeviceInfo();
                        d.Id = string.Format("hid:{0:X4}:{1:X4}:{2}", iface.Vid, iface.Pid, iface.GroupKey);
                        d.Name = name;
                        d.BatteryLevel = pct;
                        d.IsCharging = false;
                        d.Transport = "HID";
                        d.DeviceType = type;
                        d.CategoryName = category;
                        d.UpdateTime = DateTime.Now;
                        output.Add(d);
                        seenGroups.Add(iface.GroupKey);
                        break;
                    }
                }
                catch { }
                finally
                {
                    if (pp != IntPtr.Zero) HidD_FreePreparsedData(pp);
                    CloseHandle(h);
                }
            }
        }
    }
}
