using System;
using System.Collections.Generic;

namespace MyFinderBattery
{
    public static partial class BatteryScanner
    {
        // ==================================================================
        // Sony PlayStation 手柄（VID=0x054C，Linux hid-playstation.c 协议）
        // DualShock 4: 0x05C4 / 0x09CC / 0x0BA0
        // DualSense / DualSense Edge: 0x0CE6 / 0x0DF2
        // ==================================================================
        private const ushort SonyVid = 0x054C;

        private static void ScanPlayStationHid(List<HidIface> ifaces, List<DeviceInfo> output)
        {
            if (ifaces == null || ifaces.Count == 0) return;

            var seenGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var iface in ifaces)
            {
                if (iface == null || iface.Vid != SonyVid) continue;
                if (iface.UsagePage != 0x0001) continue;
                if (iface.Usage != 0x0005 && iface.Usage != 0x0004) continue;
                if (iface.InLen < 64) continue;

                bool isDs4 = IsDualShock4Pid(iface.Pid);
                bool isDs = IsDualSensePid(iface.Pid);
                if (!isDs4 && !isDs) continue;
                if (!seenGroups.Add(iface.GroupKey)) continue;

                byte[] report = ReadInputReport(iface, 200, delegate(byte[] buf, int read)
                {
                    if (read < 64) return false;
                    byte id = buf[0];
                    if (isDs4) return (id == 0x01 && read >= 64) || (id == 0x11 && read >= 78);
                    return (id == 0x01 && read >= 64) || (id == 0x31 && read >= 78);
                });
                if (report == null) continue;

                int level;
                bool charging;
                bool ok = isDs4
                    ? TryParseDualShock4Battery(report, report.Length, out level, out charging)
                    : TryParseDualSenseBattery(report, report.Length, out level, out charging);
                if (!ok || level <= 0 || level > 100) continue;

                bool isBt = iface.Path.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            report[0] == 0x11 || report[0] == 0x31;

                string name = iface.Pid == 0x0DF2 ? "DualSense Edge"
                            : isDs ? "DualSense"
                            : "DualShock 4";

                var d = new DeviceInfo();
                d.Id = string.Format("ps:{0:X4}:{1}", iface.Pid, iface.GroupKey);
                d.Name = name;
                d.BatteryLevel = level;
                d.IsCharging = charging;
                d.Transport = isBt ? "蓝牙" : "HID";
                d.DeviceType = "gamepad";
                d.CategoryName = "游戏手柄";
                d.UpdateTime = DateTime.Now;
                output.Add(d);
            }
        }

        private static bool IsDualShock4Pid(ushort pid)
        {
            return pid == 0x05C4 || pid == 0x09CC || pid == 0x0BA0;
        }

        private static bool IsDualSensePid(ushort pid)
        {
            return pid == 0x0CE6 || pid == 0x0DF2;
        }

        internal static bool TryParseDualShock4Battery(byte[] report, int len, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (report == null || len <= 0 || report.Length < len) return false;

            byte status0;
            if (report[0] == 0x01 && len >= 32)
            {
                status0 = report[30];
            }
            else if (report[0] == 0x11 && len >= 34)
            {
                status0 = report[32];
            }
            else
            {
                return false;
            }

            bool cable = (status0 & 0x10) != 0;
            int raw = status0 & 0x0F;

            if (cable)
            {
                if (raw < 10)
                {
                    level = raw * 10 + 5;
                    charging = true;
                    return true;
                }
                if (raw == 10)
                {
                    level = 100;
                    charging = true;
                    return true;
                }
                if (raw == 11)
                {
                    level = 100;
                    charging = false;
                    return true;
                }
                return false;
            }

            if (raw < 10)
            {
                level = raw * 10 + 5;
                charging = false;
                return true;
            }
            if (raw == 10)
            {
                level = 100;
                charging = false;
                return true;
            }
            return false;
        }

        internal static bool TryParseDualSenseBattery(byte[] report, int len, out int level, out bool charging)
        {
            level = 0;
            charging = false;
            if (report == null || len <= 0 || report.Length < len) return false;

            byte status0;
            if (report[0] == 0x01 && len >= 55)
            {
                status0 = report[53];
            }
            else if (report[0] == 0x31 && len >= 56)
            {
                status0 = report[54];
            }
            else
            {
                return false;
            }

            int raw = status0 & 0x0F;
            int chg = (status0 >> 4) & 0x0F;

            switch (chg)
            {
                case 0x0:
                    level = Math.Min(raw * 10 + 5, 100);
                    charging = false;
                    return true;
                case 0x1:
                    level = Math.Min(raw * 10 + 5, 100);
                    charging = true;
                    return true;
                case 0x2:
                    level = 100;
                    charging = false;
                    return true;
                default:
                    return false;
            }
        }
    }
}
